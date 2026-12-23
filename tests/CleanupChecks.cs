using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using WhatIf;
using static Checks;

static class CleanupChecks
{
    public static void Run(StorageFixture fixture, Snapshot snap)
    {
        var fs = fixture.Storage;
        const string slot = "cleanup", pointer = slot+"/current.json";
        string Prefix(Archive a) => slot+"/"+Archive.Key(a.Index.Run)+"-";
        bool Present(Archive a) => fs.List(slot).Any(f => f.StartsWith(Prefix(a)));
        var errors = new List<Exception>();
        Archive Start(string id) => new(fs,slot,id,true,errors.Add,(snap with {Identity=id},new byte[]{10}));
        Archive Continue(string id) => new(fs,slot,id,false,errors.Add);

        var a = Start("one");
        var recovery = a.Backup(new byte[]{2});
        var orphan = Continue("another");
        orphan.Append(snap with {Identity="another"},new byte[]{4});
        Check(fs.Exists(recovery),"continuation never triggers orphan cleanup");
        fs.Delete(pointer);
        var b = Start("two");
        Check(!Present(a) && !Present(orphan) && Present(b),
            "missing pointer still clears every marked prior run");
        var lost = Continue("unrelated");
        fs.WriteText(pointer,"{invalid");
        var c = Start("three");
        Check(!Present(b) && !Present(lost) && Continue("three").Index==c.Index,
            "corrupt pointer cannot hide previous runs");
        try { _ = new Archive(fs,slot,"missing",true,errors.Add); throw new Exception("expected missing checkpoint rejection"); }
        catch (InvalidDataException) { }
        Check(Continue("three").Index==c.Index, "no first checkpoint cannot authorize deletion");

        var stale = fixture.Local(slot+"/.current.json.tmp");
        File.WriteAllText(stale,"interrupted");
        fs.WriteText(pointer+".other.tmp","untouched");
        fs = fixture.Reopen();
        Check(!File.Exists(stale) && fs.Exists(pointer+".other.tmp") &&
            Continue("three").Branch(errors.Add).Single().Id == c.Index.Head,
            "ModStorage reopens on disk, removes interrupted writes and preserves unrelated files");
        var d = Start("four");
        Check(!Present(c) && fs.Exists(pointer+".other.tmp"), "new run leaves unrelated files alone");
        var bad = Continue("bad-marker");
        string invalid=bad.Backup(new byte[]{8});
        var damaged = bad.Index.Run.ToByteArray();
        damaged[^1] ^= 1;
        fs.WriteBytes(Prefix(bad)+"owner",damaged);
        var unknown = Continue("no-marker");
        string kept=unknown.Backup(new byte[]{7});
        fs.Delete(Prefix(unknown)+"owner");
        var notes=Prefix(d)+"readme.tmp";
        var nested=Prefix(d)+"unrelated/recovery.snapshot";
        fs.WriteText(notes,"test");
        fs.WriteText(nested,"test");
        errors.Clear();
        var e=Start("five");
        Check(fs.Exists(invalid) && fs.Exists(kept) && errors.Count>=2,
            "missing and mismatched markers are preserved and reported");
        Check(fs.Exists(notes) && fs.Exists(nested) && !fs.List(slot).Any(name =>
                name.StartsWith(Prefix(d)) && !name[(slot.Length+1)..].Contains('/') && name.EndsWith(".snapshot")),
            "cleanup never descends into foreign folders or deletes unknown files");
        Check(e.Branch(errors.Add).Count==1 && fs.Exists(pointer), "active run and index survive full scan");

        if (!OperatingSystem.IsWindows()) return;
        const string lockedSlot = "locked";
        Archive Create(string id) => new(fs,lockedSlot,id,true,errors.Add,(snap with {Identity=id},new byte[]{9}));
        var old=Create("old");
        string locked=old.Backup(new byte[]{5});
        string oldPrefix=lockedSlot+"/"+Archive.Key(old.Index.Run)+"-";
        using (File.Open(fixture.Local(lockedSlot+"/current.json"),FileMode.Open,FileAccess.Read,FileShare.Read))
        {
            try { Create("blocked"); throw new Exception("Expected ModStorage pointer failure"); }
            catch (IOException) { }
            Check(new Archive(fs,lockedSlot,"old",false,errors.Add).Index==old.Index && fs.Exists(locked),
                "failed ModStorage pointer replacement leaves previous run recoverable");
        }
        var second = new Archive(fs,lockedSlot,"other",false,errors.Add);
        string other=second.Backup(new byte[]{6});
        Archive current;
        errors.Clear();
        using (File.Open(fixture.Local(locked), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            current=Create("new");
            Check(errors.Any(ex=>ex is IOException) && fs.Exists(locked) && fs.Exists(oldPrefix+"owner"),
                "locked file logged, ownership survives for retry");
            Check(!fs.Exists(other) && !fs.Exists(oldPrefix+"recovery.sha256") &&
                current.Branch(errors.Add).Count==1, "one locked file cannot block other files, runs or the new checkpoint");
        }
        current.Append(snap with {Identity="new"},new byte[]{11});
        Check(!fs.List(lockedSlot).Any(f=>f.StartsWith(oldPrefix)) && current.Branch(errors.Add).Count==2,
            "next successful checkpoint retries unlocked file");

        var pending = current.Backup(new byte[]{11});
        using (File.Open(fixture.Local(pending), FileMode.Open, FileAccess.Read, FileShare.Read)) { _=Create("later"); }
        var resumed=new Archive(fs,lockedSlot,"later",false,errors.Add);
        resumed.Append(snap with {Identity="later"},new byte[]{12});
        Check(fs.Exists(pending), "continuation does not initiate a cleanup sweep");
        var newest=Create("newest");
        Check(!fs.Exists(pending) && newest.Branch(errors.Add).Count==1, "new run rediscovers orphan after retry state was lost");
    }
}
