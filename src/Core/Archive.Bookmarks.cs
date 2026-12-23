using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace WhatIf;

internal enum RestoreKind : byte { Rewind, Bookmark, Return }
internal sealed record Bookmark(Guid CheckpointId, string Name, long CreatedAt);
internal sealed record BookmarkFile(int SchemaVersion, Guid RunId, Bookmark[] Bookmarks);

internal sealed partial class Archive
{
    internal const int NameLimit = 36;
    private string BookmarkPath => prefix + "bookmarks.json";

    private static bool ValidName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= NameLimit &&
        !name.Any(c => char.IsControl(c) || c is '\u2028' or '\u2029');

    // Read again on each mutation and restore. Never replace an unreadable file with an empty list.
    internal IReadOnlyList<Bookmark> Bookmarks()
    {
        VerifyOwner();
        if (!storage.Exists(BookmarkPath)) return Array.Empty<Bookmark>();
        var file = JsonSerializer.Deserialize<BookmarkFile>(Require(BookmarkPath));
        var ids = new HashSet<Guid>();
        if (file?.SchemaVersion != 1 || file.RunId != Index.Run || file.Bookmarks == null ||
            file.Bookmarks.Any(b => b == null || !ValidName(b.Name) ||
                b.CheckpointId == Guid.Empty || !ids.Add(b.CheckpointId)))
            throw new InvalidDataException("Invalid bookmark index");
        return file.Bookmarks;
    }

    private void VerifyCurrent()
    {
        VerifyOwner();
        if (JsonSerializer.Deserialize<RunIndex>(Require(Pointer)) != Index)
            throw new InvalidDataException("The active archive changed");
    }

    private void SaveBookmarks(IEnumerable<Bookmark> items)
    {
        VerifyCurrent();
        Write(BookmarkPath, JsonSerializer.SerializeToUtf8Bytes(new BookmarkFile(1,Index.Run,items.ToArray())));
    }

    internal void AddBookmark(Checkpoint point, string name)
    {
        ReadActive(point);
        var items = Bookmarks();
        name = name.Trim();
        if (!ValidName(name) || items.Any(b => b.CheckpointId == point.Id))
            throw new InvalidDataException("Invalid or duplicate bookmark");
        SaveBookmarks(items.Append(new Bookmark(point.Id,name,DateTimeOffset.UtcNow.ToUnixTimeSeconds())));
    }

    internal void EditBookmark(Bookmark previous, string? name)
    {
        var items = Bookmarks();
        if (!items.Contains(previous)) throw new InvalidDataException("Stale bookmark");
        if (name == null) SaveBookmarks(items.Where(b => b != previous));
        else
        {
            name = name.Trim();
            if (!ValidName(name)) throw new InvalidDataException("Invalid bookmark name");
            SaveBookmarks(items.Select(b => b == previous ? b with { Name=name } : b));
        }
    }

    internal Checkpoint Resolve(Guid id, RestoreKind kind)
    {
        var point = Get(id);
        ReadTarget(point,kind);
        return point;
    }

    internal byte[] ReadTarget(Checkpoint point, RestoreKind kind)
    {
        VerifyCurrent();
        return kind switch
        {
            RestoreKind.Rewind => ReadActive(point),
            RestoreKind.Bookmark when Bookmarks().Any(b => b.CheckpointId == point.Id) => Read(point),
            RestoreKind.Return when Index.ReturnPoint == point.Id => Read(point),
            _ => throw new InvalidDataException("Expired or unauthorized restore target")
        };
    }

    // Resolve the most recent readable, compatible origin before detaching the live game.
    internal Checkpoint? FindOrigin(Action<Checkpoint> validate)
    {
        foreach (var point in Ancestors(warn))
        {
            try { validate(point); return point; }
            catch (Exception e) { warn(e); }
        }
        return null;
    }

    // One replace commits the new head and return point. A same-position reload keeps the shortcut.
    internal void CommitRestore(Checkpoint point, RestoreKind kind, Checkpoint? origin, Action? release = null)
    {
        ReadTarget(point,kind);
        if (origin != null && origin != point) ReadActive(origin);
        Guid? back = origin == null || origin == point ? Index.ReturnPoint : origin.Id;
        var before = Index;
        Publish(before with { Head = point.Id, ReturnPoint = back == point.Id ? null : back });
        try { release?.Invoke(); }
        catch
        {
            // The native recovery path restores the previous save on a failed final send.
            // Keep its archive pointer aligned unless a different run has taken over.
            VerifyCurrent();
            Publish(before);
            throw;
        }
    }
}
