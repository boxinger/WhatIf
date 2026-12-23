using System;
using System.IO;
using MegaCrit.Sts2.Core.Modding;
using System.Linq;
using WhatIf;
using static Checks;

static class ModeChecks
{
    internal static void Run(ModStorage fs, Snapshot snap)
    {
        var host = Archive.Slot(false,42,1);
        var solo = Archive.Slot(true,42,1);
        var profile = Archive.Slot(true,42,2);
        var account = Archive.Slot(true,43,1);
        var longest = Archive.Slot(false,ulong.MaxValue,int.MaxValue);
        Check(host != solo && solo != account && solo != profile, "mode, account and profile keys are isolated");
        void Fail(Exception e) => throw e;
        Archive New(string path, byte value) => new(fs,path,snap.Identity,true,Fail,(snap,new[]{value}));
        Archive Continue(string path) => new(fs,path,snap.Identity,false,Fail);
        byte Head(string path)
        {
            var a = Continue(path);
            return a.Read(a.Branch(Fail).First())[0];
        }

        New(longest,42);
        Check(Head(longest) == 42 && fs.List(longest).Max(name => name.Length) == 72, "longest path round trips in game ModStorage");
        var sibling = "sibling";
        var outside = New(sibling, 10);
        var outsideRecovery = outside.Backup(new byte[]{11});
        Check(Continue(host).Index.Head == null, "continuing does not import another slot's checkpoints");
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
        try { _ = new Archive(fs,solo,"new",true,Fail,(snap,Array.Empty<byte>())); }
        catch (InvalidDataException) { }
        Check(Head(solo)==2 && Head(host)==1 && fs.Exists(soloRecovery) && fs.Exists(hostRecovery),
            "invalid first solo snapshot cannot prune either archive");
        var next = New(solo,8);
        Check(!fs.Exists(soloRecovery) && fs.Exists(hostRecovery) && Head(host)==1 &&
            Head(solo)==8 && Head(profile)==3 && Head(account)==4, "new solo run prunes only its own previous run");
        var nextRecovery = next.Backup(new byte[]{55});
        New(host,9);
        Check(!fs.Exists(hostRecovery) && fs.Exists(nextRecovery) && Head(solo)==8 &&
            Head(host)==9, "new hosted run cannot prune solo history");
        Check(Head(sibling)==10 && fs.Exists(outsideRecovery), "new runs leave other folders untouched");
    }
}
