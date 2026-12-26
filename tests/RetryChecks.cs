using System;
using System.IO;
using System.Linq;
using MegaCrit.Sts2.Core.Runs;
using WhatIf;
using static Checks;

static class RetryChecks
{
    private static void Reject(Action action, string label)
    {
        try { action(); }
        catch (InvalidDataException) { Check(true,label); return; }
        throw new Exception("Unexpected success: " + label);
    }

    internal static void Run(StorageFixture fixture, Snapshot sample)
    {
        Check(Retry.Supports(GameMode.Standard,1,false) && !Retry.Supports(GameMode.Standard,2,false) &&
            !Retry.Supports(GameMode.Daily,1,false) && !Retry.Supports(GameMode.Standard,1,true),
            "retry excludes multiplayer and daily challenges");
        Check(Retry.NextStart(98,100,new[]{"101.run","history/102.run","other.run"})==103,
            "retry avoids previous loss and existing history even after clock rollback");
        Check(Retry.NextStart(500,100,Array.Empty<string>())==500,"retry uses current Unix time");
        const string slot = "retry";
        const string original = "100|Standard|seed|1", second = "200|Standard|seed|1", third = "300|Standard|seed|1";
        Archive Open(string identity) => new(fixture.Reopen(),slot,identity,false,e=>throw e);
        var meta = sample with {Identity=original};
        var store = Open(original);
        var first = store.Append(meta,new byte[]{1});
        var marked = store.Append(meta with {Floor=4},new byte[]{2});
        store.AddBookmark(marked,"Old route");
        store.Select(first);
        var last = store.Append(meta with {Floor=5},new byte[]{3});
        var before = store.Index;
        Reject(()=>store.BeginRetry(first,RestoreKind.Rewind,100),"retry cannot reuse the loss timestamp");
        Reject(()=>store.BeginRetry(marked,RestoreKind.Return,200),"retry rejects previous return shortcut");
        Reject(()=>store.BeginRetry(marked,RestoreKind.Rewind,200),"retry respects branch authorization");
        Check(Open(original).Index==before,"invalid retry leaves the previous pointer untouched");
        var cancel = store.BeginRetry(first,RestoreKind.Rewind,200);
        cancel();
        Check(Open(original).Index==before,"retry without a native save can roll back the pointer");
        var stale = Open(original);
        store.BeginRetry(first,RestoreKind.Rewind,200);
        Reject(()=>stale.BeginRetry(last,RestoreKind.Rewind,300),"stale retry screen cannot switch the active run");
        store = Open(second);
        Check(store.Index.Run==before.Run && store.Index.Head==first.Id && store.Index.ReturnPoint==null &&
            store.Index.ActiveIdentity==second,"retry survives restart with selected head and no stale shortcut");
        Check(store.ReadActive(first)[0]==1 && store.Resolve(marked.Id,RestoreKind.Bookmark)==marked,
            "retry keeps original bytes and other-route bookmarks");
        Reject(()=>store.Append(meta,new byte[]{4}),"retry rejects writes from the settled run");
        var fresh = store.Append(meta with {Identity=second},new byte[]{5});
        Check(Open(second).Branch(e=>throw e).SequenceEqual(new[]{fresh,first}),
            "retry branch can span two attempts after Continue");
        store.Select(first);
        Check(store.Index.ActiveIdentity==second && store.Resolve(fresh.Id,RestoreKind.Return)==fresh,
            "in-run rewind preserves the current retry identity");
        store.BeginRetry(marked,RestoreKind.Bookmark,300);
        store = Open(third);
        Check(store.Index.Head==marked.Id && store.ReadActive(first)[0]==1 && store.Read(fresh)[0]==5,
            "repeat retry can start from a bookmark and retain all attempts");
        Reject(()=>store.BeginRetry(first,RestoreKind.Rewind,200),"retry cannot reuse an earlier attempt");
        string path = slot+"/"+Archive.Key(store.Index.Run)+"-"+Archive.Key(first.Id)+".snapshot";
        fixture.Storage.WriteBytes(path,new byte[]{9});
        Reject(()=>store.BeginRetry(first,RestoreKind.Rewind,400),"retry rejects damaged snapshot before switching");
        Check(Open(third).Index==store.Index,"damaged retry leaves active identity untouched");
    }
}
