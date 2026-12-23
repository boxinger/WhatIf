using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using static Checks;
using WhatIf;

static class BookmarkChecks
{
    static void Reject(Action action, string label)
    {
        try { action(); }
        catch (InvalidDataException) { Check(true,label); return; }
        throw new Exception("Accepted invalid operation: "+label);
    }

    internal static void Run(StorageFixture fixture, Snapshot meta)
    {
        var fs = fixture.Storage;
        const string slot = "marks";
        void Fail(Exception e) => throw e;
        Archive Open() => new(fs,slot,meta.Identity,false,Fail);
        var store = Open();
        var prefix = slot+"/"+Archive.Key(store.Index.Run)+"-";
        var file = prefix+"bookmarks.json";
        var a = store.Append(meta,new byte[]{1});
        fs.WriteBytes(slot+"/current.json",JsonSerializer.SerializeToUtf8Bytes(new {
            store.Index.Run, store.Index.Identity, store.Index.Head
        }));
        store = Open();
        Check(store.Bookmarks().Count==0 && store.Index.ReturnPoint==null && store.ReadActive(a)[0]==1,
            "v0.6 index without bookmarks or a return point remains readable");
        var b = store.Append(meta with {Phase="After"},new byte[]{2});
        var c = store.Append(meta with {Act=2},new byte[]{3});
        store.AddBookmark(a,"入口");
        store.AddBookmark(b,"完成");
        store.AddBookmark(c,"later");
        Reject(()=>store.AddBookmark(c,"duplicate"),"one bookmark per exact snapshot");
        var entry = store.Bookmarks()[0];
        Reject(()=>store.EditBookmark(entry,"  "),"blank name rejected");
        Reject(()=>store.EditBookmark(entry,new string('x',37)),"oversized name rejected");
        store.EditBookmark(entry,"  战斗开始  ");
        Reject(()=>store.EditBookmark(entry,null),"stale edit rejected");
        store = Open();
        Check(store.Bookmarks()[0] == entry with { Name="战斗开始" } && store.Bookmarks()[1].CheckpointId==b.Id &&
            store.Index.Head==c.Id,"phase-specific names persist without changing the head");
        store.Select(a);
        Check(store.Index.ReturnPoint==c.Id,"rewind records previous position");
        var d = store.Append(meta with {Floor=5},new byte[]{4});
        store = Open();
        Check(store.Resolve(c.Id,RestoreKind.Return)==c && store.Index.Head==d.Id,
            "return survives append, restart and selection without commit");
        Reject(()=>store.ReadTarget(b,RestoreKind.Return),"cannot substitute a different return destination");
        Reject(()=>store.ReadTarget(c,RestoreKind.Rewind),"ordinary rewind cannot use a bookmarked abandoned branch");
        Reject(()=>store.ReadTarget(d,RestoreKind.Bookmark),"unmarked snapshot cannot use bookmark authorization");
        Reject(()=>store.ReadTarget(c,(RestoreKind)99),"unknown restore kind rejected");
        var before = store.Index;
        try
        {
            store.CommitRestore(c,RestoreKind.Bookmark,d,()=>throw new IOException("failed final send"));
            throw new Exception("expected failed release");
        }
        catch (IOException) { Check(store.Index==before && Open().Index==before,"failed release restores head and previous shortcut"); }
        using (File.Open(fixture.Local(slot+"/current.json"),FileMode.Open,FileAccess.Read,FileShare.Read))
        {
            bool released = false;
            try
            {
                store.CommitRestore(c,RestoreKind.Bookmark,d,()=>released=true);
                throw new Exception("expected locked pointer failure");
            }
            catch (IOException) { Check(!released && store.Index==before && Open().Index==before,"failed commit cannot release peers or alter pointers"); }
        }
        store.CommitRestore(c,RestoreKind.Bookmark,d);
        Check(store.Branch(Fail).SequenceEqual(new[]{c,b,a}) && store.Index.ReturnPoint==d.Id,
            "restore reactivates the saved parent chain");
        Reject(()=>store.AddBookmark(d,"stale"),"cannot bookmark an abandoned selection");
        store.CommitRestore(d,RestoreKind.Return,c);
        Check(store.Index.ReturnPoint==c.Id && store.Index.Head==d.Id,"return swaps the two positions");
        store.Select(d);
        Check(store.Index.ReturnPoint==c.Id,"reloading current head retains the previous return point");
        store.EditBookmark(store.Bookmarks()[1],null);
        Reject(()=>store.CommitRestore(b,RestoreKind.Bookmark,d),"revocation checked again at commit");
        Check(store.Read(b)[0]==2 && Open().Index==store.Index && store.Index.Head==d.Id &&
            store.Index.ReturnPoint==c.Id,"revocation retains snapshot and both pointers");
        store.CommitRestore(c,RestoreKind.Return,d);
        var e = store.Append(meta,new byte[]{5});
        Check(e.Parent==c.Id && !store.Branch(Fail).Contains(d),"new progress attaches to restored route");

        fs.WriteBytes(prefix+Archive.Key(e.Id)+".snapshot",new byte[]{9});
        var tolerated = new Archive(fs,slot,meta.Identity,false,_=>{});
        Check(tolerated.FindOrigin(p=>tolerated.ReadActive(p))==c,"skip damaged origin and find readable predecessor");
        fs.WriteBytes(prefix+Archive.Key(e.Id)+".snapshot",new byte[]{5});
        fs.WriteBytes(prefix+Archive.Key(d.Id)+".snapshot",new byte[]{9});
        Reject(()=>store.CommitRestore(d,RestoreKind.Return,e),"damaged return rejected before commit");
        Check(Open().Index==store.Index && store.Index.Head==e.Id,"failed restore preserves persistent state");
        fs.WriteText(file,"{");
        try { store.Bookmarks(); throw new Exception("accepted corrupt bookmarks"); }
        catch (JsonException) { Check(true,"corrupt bookmarks reported"); }
        store.Select(a);
        Check(store.Index.Head==a.Id && store.Index.ReturnPoint==e.Id && fs.ReadText(file)=="{",
            "corrupt bookmarks cannot prevent ordinary rewind or overwrite the list");
        fs.WriteBytes(file,JsonSerializer.SerializeToUtf8Bytes(new BookmarkFile(1,Guid.NewGuid(),new[]{entry})));
        Reject(()=>store.Bookmarks(),"foreign run bookmark list rejected");
        var next = new Archive(fs,slot,meta.Identity,true,Fail,(meta,new byte[]{6}));
        Check(!fs.Exists(file) && next.Index.ReturnPoint==null && next.Bookmarks().Count==0,
            "confirmed new run cleans old bookmarks even if damaged");
        Check(Open().Index==next.Index,"new run pointer remains intact");
    }
}
