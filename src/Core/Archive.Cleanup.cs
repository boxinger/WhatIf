using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace WhatIf;

internal sealed partial class Archive
{
    private readonly Action<Exception> warn;
    // Only names found by a confirmed new run can be retried on later saves.
    private bool scanPending;
    private readonly HashSet<string> retry = new(StringComparer.Ordinal);

    private static bool IsId(string text) =>
        text.Length == 32 && Guid.TryParseExact(text, "N", out _);

    private static bool OwnedFile(string name) =>
        name is "recovery.snapshot" or "recovery.sha256" ||
        (Path.GetExtension(name) is ".snapshot" or ".json" && IsId(Path.GetFileNameWithoutExtension(name)));

    // Atomic() creates <destination>.<32 hex digits>.tmp. Do not glob arbitrary temp files.
    private static bool OwnedTemp(string name, bool atRoot)
    {
        if (!name.EndsWith(".tmp", StringComparison.Ordinal)) return false;
        string stem = Path.GetFileNameWithoutExtension(name);
        int dot = stem.LastIndexOf('.');
        if (dot < 1 || !IsId(stem[(dot+1)..])) return false;
        string destination = stem[..dot];
        return atRoot ? destination == "current.json" : destination == Marker || OwnedFile(destination);
    }

    private void CleanOldRuns()
    {
        try
        {
            SafeDir(root);
            // Keep the committed pointer pinned during cleanup on Windows.
            using var pointer = File.Open(Pointer, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (JsonSerializer.Deserialize<RunIndex>(pointer) != Index || Index.Head == null)
                throw new InvalidDataException("The active archive changed before cleanup");
            VerifyOwner(Index.Run);
            if (scanPending)
            {
                QueueOldRuns();
                scanPending = false;
            }

            foreach (var name in retry.ToArray())
            {
                try
                {
                    RejectDirectoryLinks(root);
                    if (IsId(name))
                    {
                        if (!Prune(Guid.ParseExact(name,"N"))) continue;
                    }
                    else
                    {
                        var path = Path.Combine(root,name);
                        if (File.Exists(path)) DeleteRegularFile(path);
                    }
                    retry.Remove(name);
                }
                catch (InvalidDataException ex) { retry.Remove(name); warn(ex); }
                catch (Exception ex) { warn(ex); }
            }
        }
        catch (Exception ex) { warn(ex); }
    }

    private void QueueOldRuns()
    {
        RejectDirectoryLinks(root);
        foreach (var path in Directory.EnumerateFileSystemEntries(root))
        {
            var name = Path.GetFileName(path);
            if ((IsId(name) && Guid.ParseExact(name,"N") != Index.Run) || OwnedTemp(name, true))
                retry.Add(name);
        }
    }

    private static void DeleteRegularFile(string path)
    {
        if ((File.GetAttributes(path) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0)
            throw new InvalidDataException($"Skipping link or directory: {path}");
        File.Delete(path);
    }

    // Returns false only for transient failures. Never descend into child directories.
    private bool Prune(Guid old)
    {
        if (old == Index.Run) return true;
        var dir = Folder(old);
        if (!Directory.Exists(dir)) return true;
        VerifyOwner(old);
        bool blocked = false;
        foreach (var file in Directory.EnumerateFiles(dir))
        {
            var name = Path.GetFileName(file);
            if (!OwnedFile(name) && !OwnedTemp(name, false)) continue;
            try { DeleteRegularFile(file); }
            catch (InvalidDataException ex) { warn(ex); }
            catch (Exception ex) { blocked = true; warn(ex); }
        }
        if (blocked) return false;
        if (Directory.EnumerateFileSystemEntries(dir).Any(p => Path.GetFileName(p) != Marker))
        {
            warn(new InvalidDataException($"Preserving unrecognized entries in {old:N}"));
            return true;
        }

        // Keep the marker until the last file is gone so an interruption is recoverable.
        var marker = Path.Combine(dir, Marker);
        DeleteRegularFile(marker);
        try { Directory.Delete(dir, recursive: false); }
        catch
        {
            // If the directory itself is locked, preserve ownership for the retry.
            if (Directory.Exists(dir) && (File.GetAttributes(dir) & FileAttributes.ReparsePoint) == 0 &&
                !Directory.EnumerateFileSystemEntries(dir).Any())
            {
                using var file = new FileStream(marker, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                file.Write(old.ToByteArray());
            }
            throw;
        }
        return true;
    }
}
