using System;
using System.IO;
using System.Linq;
using WhatIf;
using static Checks;

static class ModeChecks
{
    internal static void Run(string folder, Snapshot snap)
    {
        var root = Path.Combine(folder,"modes");
        var host = Archive.Root(root,false,42,1);
        var solo = Archive.Root(root,true,42,1);
        var profile = Archive.Root(root,true,42,2);
        var account = Archive.Root(root,true,43,1);
        Check(host == Path.Combine(root,"WhatIf","42","1"), "hosted checkpoints stay under WhatIf");
        Check(solo == Path.Combine(root,"WhatIf","singleplayer","42","1"), "solo checkpoints stay under WhatIf");
        try { Archive.Root("", false, 42, 1); throw new Exception("Expected missing local data path to fail"); }
        catch (IOException) { Check(true, "missing local data cannot fall back to the working directory"); }
        void Fail(Exception e) => throw e;
        Archive New(string path, byte value) => new(path,snap.Identity,true,Fail,(snap,new[]{value}));
        Archive Continue(string path) => new(path,snap.Identity,false,Fail);
        byte Head(string path)
        {
            var a = Continue(path);
            return a.Read(a.Branch(Fail).First())[0];
        }

        var sibling = Path.Combine(root, "OtherApp", "42", "1");
        var outside = New(sibling, 10);
        var outsideRecovery = outside.Backup(new byte[]{11});
        Check(Continue(host).Index.Head == null, "continuing does not import another application's checkpoints");
        var multiplayer = New(host,1);
        var single = New(solo,2);
        New(profile,3);
        New(account,4);
        Check(Head(host)==1 && Head(solo)==2 && Head(profile)==3 && Head(account)==4,
            "same identity isolated across solo, multiplayer, accounts and profiles");
        var first = single.Branch(Fail).Single();
        for (byte i=5; i<=7; i++)
        {
            single.Append(snap with {Floor=4},new[]{i});
            single.Select(first);
            single = Continue(solo);
            Check(single.Index.Head==first.Id && single.Branch(Fail).Count==1 && Head(host)==1,
                "solo rewind and continuation preserve target branch and hosted history "+(i-4));
        }
        var soloRecovery = single.Backup(new byte[]{33});
        var hostRecovery = multiplayer.Backup(new byte[]{44});
        try { _ = new Archive(solo,"new",true,Fail,(snap,Array.Empty<byte>())); }
        catch (InvalidDataException) { }
        Check(Head(solo)==2 && Head(host)==1 && File.Exists(soloRecovery) && File.Exists(hostRecovery),
            "invalid first solo snapshot cannot prune either archive");
        var next = New(solo,8);
        Check(!File.Exists(soloRecovery) && File.Exists(hostRecovery) && Head(host)==1 &&
            Head(solo)==8 && Head(profile)==3 && Head(account)==4, "new solo run prunes only its own previous run");
        var nextRecovery = next.Backup(new byte[]{55});
        New(host,9);
        Check(!File.Exists(hostRecovery) && File.Exists(nextRecovery) && Head(solo)==8 &&
            Head(host)==9, "new hosted run cannot prune solo history");
        Check(Head(sibling)==10 && File.Exists(outsideRecovery), "new runs leave other application folders untouched");
    }
}
