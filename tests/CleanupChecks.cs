using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using WhatIf;
using static Checks;

static class CleanupChecks
{
    public static void Run(string folder, Snapshot snap)
    {
        string slot = Path.Combine(folder,"cleanup");
        string pointer = Path.Combine(slot,"current.json");
        string Dir(Archive a) => Path.Combine(slot,a.Index.Run.ToString("N"));
        var errors = new List<Exception>();
        Archive Start(string id) => new(slot,id,true,errors.Add,(snap with {Identity=id},new byte[]{10}));
        Archive Continue(string id) => new(slot,id,false,errors.Add);
        static string Temp(string path) => path+"."+Guid.NewGuid().ToString("N")+".tmp";
        static void Put(string path) => File.WriteAllText(path,"test");

        var a = Start("one");
        var recovery = a.Backup(new byte[]{2});
        var orphan = Continue("another");
        orphan.Append(snap with {Identity="another"},new byte[]{4});
        Check(File.Exists(recovery),"continuation never triggers orphan cleanup");
        File.Delete(pointer);
        var b = Start("two");
        Check(!Directory.Exists(Dir(a)) && !Directory.Exists(Dir(orphan)) && Directory.Exists(Dir(b)),
            "missing pointer still clears every marked prior run");
        var lost = Continue("unrelated");
        File.WriteAllText(pointer,"{invalid");
        var c = Start("three");
        Check(!Directory.Exists(Dir(b)) && !Directory.Exists(Dir(lost)) && Continue("three").Index==c.Index,
            "corrupt pointer cannot hide previous runs");
        try { _ = new Archive(slot,"missing",true,errors.Add); throw new Exception("expected missing checkpoint rejection"); }
        catch (InvalidDataException) { }
        Check(Continue("three").Index==c.Index, "no first checkpoint cannot authorize deletion");

        var stale = Temp(pointer);
        Put(stale);
        var foreign = pointer+".other.tmp";
        Put(foreign);
        var dir = Dir(c);
        Put(Temp(Path.Combine(dir,Guid.NewGuid().ToString("N")+".snapshot")));
        Put(Temp(Path.Combine(dir,Guid.NewGuid().ToString("N")+".json")));
        Put(Temp(Path.Combine(dir,"recovery.sha256")));
        Put(Temp(Path.Combine(dir,".whatif")));
        var d = Start("four");
        Check(!Directory.Exists(dir) && !File.Exists(stale) && File.Exists(foreign),
            "clean interrupted atomic writes but preserve unrelated temps");
        var bad = Continue("bad-marker");
        string invalid=bad.Backup(new byte[]{8});
        File.WriteAllBytes(Path.Combine(Dir(bad),".whatif"),Guid.NewGuid().ToByteArray());
        var unknown = Continue("no-marker");
        string kept=unknown.Backup(new byte[]{7});
        File.Delete(Path.Combine(Dir(unknown),".whatif"));
        var notes=Path.Combine(Dir(d),"readme.tmp");
        var sub=Directory.CreateDirectory(Path.Combine(Dir(d),"unrelated"));
        var nested=Path.Combine(sub.FullName,"recovery.snapshot");
        Put(notes);
        Put(nested);
        var e=Start("five");
        Check(File.Exists(invalid) && File.Exists(kept) && errors.Count>=2,
            "missing and mismatched markers are preserved and reported");
        Check(File.Exists(notes) && File.Exists(nested) && !Directory.EnumerateFiles(Dir(d),"*.snapshot").Any(),
            "cleanup never descends into foreign folders or deletes unknown files");
        Check(e.Branch(errors.Add).Count==1 && File.Exists(pointer), "active run and index survive full scan");

        if (!OperatingSystem.IsWindows()) return;
        string lockedSlot = Path.Combine(folder,"locked");
        Archive Create(string id) => new(lockedSlot,id,true,errors.Add,(snap with {Identity=id},new byte[]{9}));
        var old=Create("old");
        string locked=old.Backup(new byte[]{5});
        string oldDir=Path.GetDirectoryName(locked)!;
        var second = new Archive(lockedSlot,"other",false,errors.Add);
        string other=second.Backup(new byte[]{6});
        Archive current;
        errors.Clear();
        using (File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            current=Create("new");
            Check(errors.Any(ex=>ex is IOException) && File.Exists(locked) && File.Exists(Path.Combine(oldDir,".whatif")),
                "locked file logged, ownership survives for retry");
            Check(!File.Exists(other) && !File.Exists(Path.Combine(oldDir,"recovery.sha256")) &&
                current.Branch(errors.Add).Count==1, "one locked file cannot block other files, runs or the new checkpoint");
        }
        current.Append(snap with {Identity="new"},new byte[]{11});
        Check(!Directory.Exists(oldDir) && current.Branch(errors.Add).Count==2, "next successful checkpoint retries unlocked file");

        var pending = current.Backup(new byte[]{11});
        using (File.Open(pending, FileMode.Open, FileAccess.Read, FileShare.Read)) { _=Create("later"); }
        var resumed=new Archive(lockedSlot,"later",false,errors.Add);
        resumed.Append(snap with {Identity="later"},new byte[]{12});
        Check(File.Exists(pending), "continuation does not initiate a cleanup sweep");
        var newest=Create("newest");
        Check(!File.Exists(pending) && newest.Branch(errors.Add).Count==1, "new run rediscovers orphan after retry state was lost");
    }
}
