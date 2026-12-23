using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace WhatIf;

internal record Snapshot(string Identity, int Schema, string Version, int Act, int Floor,
    int Col, int Row, string Room, string Phase, long Seconds, long SavedAt);

internal record Checkpoint(Guid Id, Guid? Parent, Snapshot Meta, string Digest);
internal record RunIndex(Guid Run, string Identity, Guid? Head);

// Only paths generated from trusted numeric IDs and GUIDs are ever written or removed.
internal sealed partial class Archive
{
    // Keep the original hosted-run layout so upgrades retain existing history.
    internal static string Root(string baseDir, bool solo, ulong owner, int profile) =>
        Path.Combine(solo ? Path.Combine(baseDir, "singleplayer") : baseDir,
            owner.ToString(), profile.ToString());

    private readonly string root;
    private readonly string? legacyRoot;
    private string Pointer => Path.Combine(root, "current.json");
    private string Folder(Guid id) => Path.Combine(root, id.ToString("N"));
    private string FileFor(Guid id, string ext) => Path.Combine(Folder(Index.Run), id.ToString("N") + ext);
    public RunIndex Index { get; private set; }
    private const string Marker = ".whatif";
    public const int MaxSize = 16 * 1024 * 1024;

    private static void RejectDirectoryLinks(string path)
    {
        for (var dir = new DirectoryInfo(path); dir != null; dir = dir.Parent)
            if (dir.Exists && (dir.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Unexpected directory link");
    }

    private static void SafeDir(string path)
    {
        RejectDirectoryLinks(path);
        Directory.CreateDirectory(path);
    }

    private static void Atomic(string path, byte[] data, bool overwrite = true)
    {
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                file.Write(data);
                file.Flush(true);
            }
            File.Move(temp, path, overwrite);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    public Archive(string root, string identity, bool confirmedNew, Action<Exception> warn, (Snapshot meta, byte[] data)? first = null, string? legacyRoot = null)
    {
        if (confirmedNew && first == null)
            throw new InvalidDataException("A new run requires a first checkpoint");
        this.root = root;
        this.legacyRoot = legacyRoot;
        this.warn = warn;
        SafeDir(root);
        if (!confirmedNew && legacyRoot != null && !File.Exists(Pointer))
            ImportPreviousRun(legacyRoot, identity);
        RunIndex? old = null;
        // New runs never depend on the previous pointer for discovery or deletion.
        if (!confirmedNew && File.Exists(Pointer))
        {
            try { old = JsonSerializer.Deserialize<RunIndex>(File.ReadAllBytes(Pointer)); }
            catch (JsonException ex) { warn(ex); }
        }
        if (!confirmedNew && old != null && old.Identity == identity)
        {
            Index = old;
            VerifyOwner(old.Run);
            return;
        }
        Index = new(Guid.NewGuid(), identity, null);
        var folder = Folder(Index.Run);
        SafeDir(folder);
        Atomic(Path.Combine(folder, Marker), Index.Run.ToByteArray());
        if (first is { } initial) Append(initial.meta,initial.data);
        else Publish(Index);
        if (confirmedNew)
        {
            scanPending = true;
            CleanOldRuns();
        }
    }

    private void VerifyOwner(Guid run) => VerifyOwner(Folder(run), run, Marker);

    private static void VerifyOwner(string dir, Guid run, string markerName)
    {
        var marker = new FileInfo(Path.Combine(dir, markerName));
        if (!Directory.Exists(dir) || (File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0 ||
            !marker.Exists || (marker.Attributes & FileAttributes.ReparsePoint) != 0 || marker.Length != 16 ||
            !File.ReadAllBytes(marker.FullName).SequenceEqual(run.ToByteArray()))
            throw new InvalidDataException($"Archive ownership could not be verified for {run:N}");
    }

    private void Publish(RunIndex next)
    {
        Atomic(Pointer, JsonSerializer.SerializeToUtf8Bytes(next));
        Index = next;
    }

    public Checkpoint Append(Snapshot meta, byte[] data)
    {
        if (meta.Identity != Index.Identity || data.Length is 0 or > MaxSize)
            throw new InvalidDataException("Invalid run or payload");
        VerifyOwner(Index.Run);
        var point = new Checkpoint(Guid.NewGuid(), Index.Head, meta, Convert.ToHexString(SHA256.HashData(data)));
        Atomic(FileFor(point.Id, ".snapshot"), data);
        Atomic(FileFor(point.Id, ".json"), JsonSerializer.SerializeToUtf8Bytes(point));
        // Verify the first payload and metadata before replacing the previous pointer.
        if (Index.Head == null) Read(point);
        Publish(Index with { Head = point.Id });
        if (scanPending || retry.Count != 0) CleanOldRuns();
        return point;
    }

    private Checkpoint Get(Guid id)
    {
        var p = JsonSerializer.Deserialize<Checkpoint>(File.ReadAllBytes(FileFor(id, ".json")));
        if (p?.Id != id || p.Meta?.Identity != Index.Identity) throw new InvalidDataException("Bad checkpoint");
        return p;
    }

    public byte[] Read(Checkpoint point)
    {
        VerifyOwner(Index.Run);
        if (Get(point.Id) != point) throw new InvalidDataException("Changed checkpoint");
        var path = FileFor(point.Id, ".snapshot");
        if (new FileInfo(path).Length is 0 or > MaxSize) throw new InvalidDataException("Invalid size");
        var data = File.ReadAllBytes(path);
        if (Convert.ToHexString(SHA256.HashData(data)) != point.Digest)
            throw new InvalidDataException("Damaged checkpoint");
        return data;
    }

    private IEnumerable<Checkpoint> Ancestors(Action<Exception> warn)
    {
        var seen = new HashSet<Guid>();
        var next = Index.Head;
        while (next is Guid id && seen.Add(id))
        {
            Checkpoint p;
            try { p = Get(id); }
            catch (Exception ex) { warn(ex); break; }
            next = p.Parent;
            yield return p;
        }
    }

    public List<Checkpoint> Branch(Action<Exception> warn)
    {
        var result = new List<Checkpoint>();
        foreach (var p in Ancestors(warn))
        {
            try { Read(p); result.Add(p); }
            catch (Exception ex) { warn(ex); }
        }
        return result;
    }

    // A previously displayed selection cannot jump into an abandoned branch.
    public byte[] ReadActive(Checkpoint point)
    {
        if (!Ancestors(ex => throw new InvalidDataException("Broken branch", ex)).Contains(point))
            throw new InvalidDataException("Target is no longer on the current branch");
        return Read(point);
    }

    public void Select(Checkpoint point)
    {
        ReadActive(point);
        Publish(Index with { Head = point.Id });
    }

    public string Backup(byte[] data)
    {
        VerifyOwner(Index.Run);
        if (data.Length is 0 or > MaxSize) throw new InvalidDataException("Invalid recovery save");
        var path = Path.Combine(Folder(Index.Run), "recovery.snapshot");
        Atomic(path, data);
        var hash = SHA256.HashData(data);
        if (!SHA256.HashData(File.ReadAllBytes(path)).SequenceEqual(hash))
            throw new IOException("Backup verification failed");
        Atomic(Path.Combine(Folder(Index.Run), "recovery.sha256"), hash);
        return path;
    }
}
