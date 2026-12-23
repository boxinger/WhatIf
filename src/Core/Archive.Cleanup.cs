using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace WhatIf;

internal sealed partial class Archive
{
    private readonly Action<Exception> warn;
    private readonly HashSet<string> retry = new(StringComparer.Ordinal);

    private static bool IsKey(string name) => name.Length == KeyLength &&
        name.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    private static bool OwnedFile(string name) =>
        name is "bookmarks.json" or "recovery.snapshot" or "recovery.sha256" ||
        (name.Length > KeyLength && IsKey(name[..KeyLength]) && name[KeyLength..] is ".snapshot" or ".json");

    private void CleanOldRuns(bool discover)
    {
        try
        {
            if (Index.Head == null || JsonSerializer.Deserialize<RunIndex>(Require(Pointer)) != Index)
                throw new InvalidDataException("The active archive changed before cleanup");
            VerifyOwner();

            // List is recursive and returns full storage-relative names. Ignore
            // subfolders and only discover new deletion candidates on a new run.
            string start = slot + "/";
            var groups = storage.List(slot)
                .Where(path => path.StartsWith(start,StringComparison.Ordinal))
                .Select(path => path[start.Length..])
                .Where(name => name.Length > KeyLength && name[KeyLength] == '-' &&
                    !name.Contains('/') && IsKey(name[..KeyLength]))
                .GroupBy(name => name[..KeyLength], name => name[(KeyLength+1)..]);
            foreach (var group in groups)
            {
                string oldPrefix = start + group.Key + "-";
                if (oldPrefix == prefix || (!discover && !retry.Contains(group.Key))) continue;
                try
                {
                    var marker = storage.ReadBytes(oldPrefix + Marker);
                    if (marker == null && storage.Exists(oldPrefix + Marker))
                        throw new IOException($"Cannot read ownership marker for {group.Key}");
                    if (marker?.Length != 16 || Key(new Guid(marker)) != group.Key)
                        throw new InvalidDataException($"Skipping unverified archive {group.Key}");
                    bool blocked = false, unknown = false;
                    foreach (var name in group)
                    {
                        if (name == Marker) continue;
                        if (!OwnedFile(name)) { unknown = true; continue; }
                        if (!storage.Delete(oldPrefix + name)) blocked = true;
                    }
                    // Retain ownership until all recognized files are gone.
                    if (blocked || (!unknown && !storage.Delete(oldPrefix + Marker)))
                        throw new IOException($"ModStorage cleanup incomplete for {group.Key}");
                    if (unknown) warn(new InvalidDataException($"Preserving unknown files in {group.Key}"));
                    retry.Remove(group.Key);
                }
                catch (InvalidDataException ex) { retry.Remove(group.Key); warn(ex); }
                catch (Exception ex) { retry.Add(group.Key); warn(ex); }
            }
        }
        catch (Exception ex) { warn(ex); }
    }
}
