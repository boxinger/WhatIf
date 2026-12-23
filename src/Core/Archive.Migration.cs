using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace WhatIf;

internal sealed partial class Archive
{
    private const string LegacyMarker = ".noderewind";
    private const string LegacyExtension = ".nr";

    internal static Archive OpenProfile(string local, bool solo, ulong owner, int profile, string identity,
        bool confirmedNew, Action<Exception> warn, (Snapshot meta, byte[] data)? first = null)
    {
        if (!Path.IsPathFullyQualified(local)) throw new IOException("Local app data is unavailable");
        string Slot(string name) => Root(Path.Combine(local, name), solo, owner, profile);
        return new Archive(Slot("WhatIf"), identity, confirmedNew, warn, first, Slot("NodeRewind"));
    }

    private static byte[] ReadRegular(string path, int limit)
    {
        var file = new FileInfo(path);
        if (!file.Exists || (file.Attributes & FileAttributes.ReparsePoint) != 0 ||
            file.Length <= 0 || file.Length > limit)
            throw new InvalidDataException($"Missing, linked or invalid archive file: {file.Name}");
        return File.ReadAllBytes(path);
    }

    // Reuse matching files after an interrupted copy. Never replace divergent data.
    private static void ImportFile(string path, byte[] bytes)
    {
        if (!File.Exists(path)) Atomic(path, bytes, overwrite: false);
        if (!ReadRegular(path, bytes.Length).SequenceEqual(bytes))
            throw new IOException($"Conflicting or incomplete import: {Path.GetFileName(path)}");
    }

    // The old slot stays intact. Publish current.json last, after verifying every copied pair.
    private void ImportPreviousRun(string slot, string identity)
    {
        var pointer = Path.Combine(slot, "current.json");
        if (!File.Exists(pointer)) return;
        RejectDirectoryLinks(slot);
        RunIndex? index;
        try { index = JsonSerializer.Deserialize<RunIndex>(ReadRegular(pointer, 65536)); }
        catch (Exception ex) when (ex is JsonException or InvalidDataException) { warn(ex); return; }
        if (index == null || index.Identity != identity || index.Run == Guid.Empty) return;
        var dir = Path.Combine(slot, index.Run.ToString("N"));
        VerifyOwner(dir, index.Run, LegacyMarker);
        var target = Folder(index.Run);
        if (Directory.Exists(target)) VerifyOwner(index.Run);
        else
        {
            SafeDir(target);
            ImportFile(Path.Combine(target, Marker), index.Run.ToByteArray());
        }

        foreach (var file in Directory.EnumerateFiles(dir, "*.json"))
        {
            var stem = Path.GetFileNameWithoutExtension(file);
            if (!IsId(stem)) continue;
            var meta = ReadRegular(file, 65536);
            var point = JsonSerializer.Deserialize<Checkpoint>(meta);
            if (point?.Id != Guid.ParseExact(stem, "N") || point.Meta?.Identity != identity)
                throw new InvalidDataException("Legacy checkpoint belongs to a different run");
            var payload = ReadRegular(Path.Combine(dir, stem + LegacyExtension), MaxSize);
            if (Convert.ToHexString(SHA256.HashData(payload)) != point.Digest)
                throw new InvalidDataException("Legacy checkpoint digest mismatch");
            ImportFile(Path.Combine(target, stem + ".snapshot"), payload);
            ImportFile(Path.Combine(target, stem + ".json"), meta);
        }

        var backup = Path.Combine(dir, "recovery" + LegacyExtension);
        var digest = Path.Combine(dir, "recovery.sha256");
        if (File.Exists(backup) || File.Exists(digest))
        {
            var bytes = ReadRegular(backup, MaxSize);
            var hash = ReadRegular(digest, 32);
            if (!SHA256.HashData(bytes).SequenceEqual(hash))
                throw new InvalidDataException("Legacy recovery digest mismatch");
            ImportFile(Path.Combine(target, "recovery.snapshot"), bytes);
            ImportFile(Path.Combine(target, "recovery.sha256"), hash);
        }
        Index = index;
        if (index.Head is Guid head) Read(Get(head));
        if (File.Exists(Pointer) || JsonSerializer.Deserialize<RunIndex>(ReadRegular(pointer, 65536)) != index)
            throw new IOException("Archive changed during migration");
        Atomic(Pointer, JsonSerializer.SerializeToUtf8Bytes(index), overwrite: false);
    }

    // Called only after the replacement run is committed and the old marker was verified.
    private void RemoveLegacyPointer(string slot, Guid old)
    {
        var path = Path.Combine(slot, "current.json");
        if (!File.Exists(path)) return;
        try
        {
            if (JsonSerializer.Deserialize<RunIndex>(ReadRegular(path, 65536))?.Run == old)
                DeleteRegularFile(path);
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException) { warn(ex); }
    }
}
