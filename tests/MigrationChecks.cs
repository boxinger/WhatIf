using System;
using System.IO;
using System.Linq;
using WhatIf;
using static Checks;

static class MigrationChecks
{
    internal static void Run(string folder, Snapshot snap)
    {
        var local = Path.Combine(folder, "upgrade");
        string Slot(string mod, bool solo) => Archive.Root(Path.Combine(local, mod), solo, 42, 1);
        void Fail(Exception ex) => throw ex;
        Archive Continue(bool solo) => Archive.OpenProfile(local, solo, 42, 1, snap.Identity, false, Fail);
        Archive Fresh(byte[] data) => Archive.OpenProfile(local, false, 42, 1, snap.Identity, true, ex => { if (ex is not InvalidDataException) throw ex; }, (snap, data));

        // Model the legacy layout, including a rewind, an abandoned branch and a recovery save.
        (string dir, RunIndex index, Checkpoint other) Prepare(bool solo)
        {
            var source = new Archive(Slot("NodeRewind", solo), snap.Identity, false, Fail);
            var first = source.Append(snap, new byte[]{1});
            var other = source.Append(snap, new byte[]{2});
            source.Select(first);
            source.Append(snap, new byte[]{3});
            var dir = Path.GetDirectoryName(source.Backup(new byte[]{9}))!;
            File.Move(Path.Combine(dir, ".whatif"), Path.Combine(dir, ".noderewind"));
            foreach (var file in Directory.GetFiles(dir, "*.snapshot"))
                File.Move(file, Path.ChangeExtension(file, ".nr"));
            return (dir, source.Index, other);
        }

        var host = Prepare(false);
        var single = Prepare(true);
        var oldBackup = Path.Combine(host.dir, "recovery.nr");
        var unknown = Path.Combine(host.dir, "personal.txt");
        File.WriteAllText(unknown, "keep");
        var store = Continue(false);
        var dest = Path.Combine(Slot("WhatIf", false), store.Index.Run.ToString("N"));
        Check(store.Index == host.index && store.Branch(Fail).Select(c => store.Read(c)[0]).SequenceEqual(new byte[]{3,1}),
            "legacy run, head and branch imported");
        Check(store.Read(host.other)[0] == 2 && File.ReadAllBytes(Path.Combine(dest,"recovery.snapshot"))[0] == 9,
            "other branches and recovery imported");
        Check(File.Exists(oldBackup) && File.Exists(Path.Combine(dest, ".whatif")) &&
            !File.Exists(Path.Combine(dest, "personal.txt")) && !Directory.Exists(Slot("WhatIf",true)),
            "import leaves originals and unrelated files and modes alone");
        var head = store.Append(snap, new byte[]{4});
        Check(Continue(false).Index.Head == head.Id, "existing WhatIf pointer wins over legacy state");

        var marker = Path.Combine(single.dir, ".noderewind");
        File.WriteAllBytes(marker, Guid.NewGuid().ToByteArray());
        try { Continue(true); throw new Exception("Expected ownership failure"); }
        catch (InvalidDataException) { }
        Check(!File.Exists(Path.Combine(Slot("WhatIf",true),"current.json")),
            "wrong legacy marker cannot publish an index");
        File.WriteAllBytes(marker, single.index.Run.ToByteArray());
        var bad = Path.Combine(single.dir, "recovery.nr");
        File.WriteAllBytes(bad, new byte[]{7});
        try { Continue(true); throw new Exception("Expected recovery digest failure"); }
        catch (InvalidDataException) { }
        Check(!File.Exists(Path.Combine(Slot("WhatIf",true),"current.json")) && File.Exists(bad),
            "failed import leaves legacy run and does not publish a pointer");
        File.WriteAllBytes(bad, new byte[]{9});
        Check(Continue(true).Index == single.index, "interrupted import retries after repair");
        try { Fresh(Array.Empty<byte>()); throw new Exception("Expected invalid first checkpoint"); }
        catch (InvalidDataException) { }
        Check(File.Exists(oldBackup) && Continue(false).Index.Head == head.Id,
            "failed new run retains both archive layouts");
        var fresh = Fresh(new byte[]{8});
        Check(!File.Exists(oldBackup) && !Directory.Exists(dest) && File.Exists(bad) &&
            File.ReadAllText(unknown) == "keep" && fresh.Branch(Fail).Count == 1,
            "verified new run prunes both layouts only for the matching slot");
    }
}
