using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using MegaCrit.Sts2.Core.Modding;

namespace WhatIf;

internal record Snapshot(string Identity, int Schema, string Version, int Act, int Floor,
    int Col, int Row, string Room, string Phase, long Seconds, long SavedAt);

internal record Checkpoint(Guid Id, Guid? Parent, Snapshot Meta, string Digest, long? RetryStart = null);
internal record RunIndex(Guid Run, string Identity, Guid? Head, Guid? ReturnPoint = null, long? RetryStart = null)
{
    // A retry shares the archive, but each native attempt owns a different history file.
    // Existing checkpoints retain the identity and unmodified bytes of their original attempt.
    internal string ActiveIdentity => IdentityAt(RetryStart);
    internal string IdentityAt(long? start)
    {
        if (start == null) return Identity;
        int separator = Identity.IndexOf('|');
        if (separator <= 0 || start <= 0) throw new InvalidDataException("Invalid retry identity");
        return start.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) + Identity[separator..];
    }
}

internal sealed partial class Archive
{
    // ModStorage limits the entire relative name to 72 characters. One flat
    // slot keeps cleanup file-by-file, without recursive folder deletion.
    internal static string Slot(bool solo, ulong owner, int profile) =>
        $"{(solo ? 's' : 'm')}{owner:x16}{profile:x8}";
    private const int KeyLength = 18;
    // Include every byte of an ownership marker when checking a compact name.
    internal static string Key(Guid id) =>
        Convert.ToHexString(SHA256.HashData(id.ToByteArray()))[..KeyLength].ToLowerInvariant();
    private readonly ModStorage storage;
    private readonly string slot;
    internal bool OwnsSlot(string current) => slot == current;
    private string Pointer => slot + "/current.json";
    private readonly string prefix;
    private string FileFor(Guid id, string ext) => prefix + Key(id) + ext;
    public RunIndex Index { get; private set; }
    private const string Marker = "owner";
    public const int MaxSize = 16 * 1024 * 1024;

    private byte[] Require(string name) =>
        storage.ReadBytes(name) ?? throw new IOException($"Missing or unreadable ModStorage file: {name}");

    private void Write(string name, byte[] data)
    {
        // WriteBytes replaces the destination via ModStorage's temporary file.
        if (!storage.WriteBytes(name, data)) throw new IOException($"ModStorage write failed: {name}");
    }

    public Archive(ModStorage storage, string slot, string identity, bool confirmedNew, Action<Exception> warn,
        (Snapshot meta, byte[] data)? first = null)
    {
        if (confirmedNew && first == null)
            throw new InvalidDataException("A new run requires a first checkpoint");
        this.storage = storage;
        this.slot = slot;
        this.warn = warn;
        RunIndex? old = null;
        // New runs never depend on the previous pointer for discovery or deletion.
        if (!confirmedNew && storage.Exists(Pointer))
        {
            try { old = JsonSerializer.Deserialize<RunIndex>(Require(Pointer)); }
            catch (JsonException ex) { warn(ex); }
        }
        if (old?.ActiveIdentity != identity) old = null;
        Index = old ?? new(Guid.NewGuid(), identity, null);
        prefix = $"{slot}/{Key(Index.Run)}-";
        if (old != null)
        {
            VerifyOwner();
            return;
        }
        if (storage.Exists(prefix + Marker) ||
            storage.List(slot).Any(name => name.StartsWith(prefix, StringComparison.Ordinal)))
            throw new IOException("Archive key collision");
        Write(prefix + Marker, Index.Run.ToByteArray());
        VerifyOwner();
        if (first is { } initial) Append(initial.meta,initial.data);
        else Publish(Index);
        if (confirmedNew) CleanOldRuns(discover: true);
    }

    private void VerifyOwner()
    {
        if (!Require(prefix + Marker).SequenceEqual(Index.Run.ToByteArray()))
            throw new InvalidDataException($"Archive ownership could not be verified for {Index.Run:N}");
    }

    private void Publish(RunIndex next)
    {
        Write(Pointer, JsonSerializer.SerializeToUtf8Bytes(next));
        Index = next;
    }

    public Checkpoint Append(Snapshot meta, byte[] data)
    {
        if (meta.Identity != Index.ActiveIdentity || data.Length is 0 or > MaxSize)
            throw new InvalidDataException("Invalid run or payload");
        VerifyOwner();
        var point = new Checkpoint(Guid.NewGuid(), Index.Head, meta, Convert.ToHexString(SHA256.HashData(data)), Index.RetryStart);
        // Full GUIDs stay in the index and metadata. Never overwrite a short key.
        if (storage.Exists(FileFor(point.Id, ".snapshot")) || storage.Exists(FileFor(point.Id, ".json")))
            throw new IOException("Checkpoint key collision");
        Write(FileFor(point.Id, ".snapshot"), data);
        Write(FileFor(point.Id, ".json"), JsonSerializer.SerializeToUtf8Bytes(point));
        // Verify the first payload and metadata before replacing the previous pointer.
        if (Index.Head == null) Read(point);
        Publish(Index with { Head = point.Id });
        if (retry.Count != 0) CleanOldRuns(discover: false);
        return point;
    }

    private Checkpoint Get(Guid id)
    {
        var p = JsonSerializer.Deserialize<Checkpoint>(Require(FileFor(id, ".json")));
        if (p?.Id != id || p.Meta?.Identity != Index.IdentityAt(p.RetryStart)) throw new InvalidDataException("Bad checkpoint");
        return p;
    }

    public byte[] Read(Checkpoint point)
    {
        VerifyOwner();
        if (Get(point.Id) != point) throw new InvalidDataException("Changed checkpoint");
        var data = Require(FileFor(point.Id, ".snapshot"));
        if (data.Length is 0 or > MaxSize) throw new InvalidDataException("Invalid size");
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

    public void Select(Checkpoint point) =>
        CommitRestore(point, RestoreKind.Rewind, FindOrigin(p => Read(p)));

    internal Action BeginRetry(Checkpoint point, RestoreKind kind, long start)
    {
        var before = Index;
        if (kind is not (RestoreKind.Rewind or RestoreKind.Bookmark) || start <= before.RetryStart ||
            before.IdentityAt(start) == before.Identity)
            throw new InvalidDataException("Invalid retry target");
        ReadTarget(point,kind);
        var next = before with { Head = point.Id, ReturnPoint = null, RetryStart = start };
        Publish(next);
        return () =>
        {
            if (Index != next) throw new InvalidOperationException("Retry advanced");
            VerifyCurrent();
            Publish(before);
        };
    }

    public string Backup(byte[] data)
    {
        VerifyOwner();
        if (data.Length is 0 or > MaxSize) throw new InvalidDataException("Invalid recovery save");
        var path = prefix + "recovery.snapshot";
        Write(path, data);
        var hash = SHA256.HashData(data);
        if (!SHA256.HashData(Require(path)).SequenceEqual(hash))
            throw new IOException("Backup verification failed");
        Write(prefix + "recovery.sha256", hash);
        return path;
    }
}
