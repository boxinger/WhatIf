using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using WhatIf;

static class Checks
{
    static int passed;
    internal static void Check(bool condition, string test)
    {
        if (!condition) throw new Exception("FAILED " + test);
        Console.WriteLine("PASS " + test);
        passed++;
    }

    static void Main(string[] args)
    {
        string folder = Path.Combine(Path.GetTempPath(), "WhatIf-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            using var fixture = new StorageFixture(folder);
            var fs = fixture.Storage;
            const string slot = "basic";
            var errors = new List<Exception>();
            var store = new Archive(fs, slot, "one", false, errors.Add);
            var old = slot + "/" + Archive.Key(store.Index.Run) + "-";
            var snap = new Snapshot("one", 22, "test", 1, 3, 2, 3, "Unknown", "Entry", 60, 600);
            var a = store.Append(snap, new byte[]{1,2});
            var b = store.Append(snap with {Phase="After"}, new byte[]{2,3});
            var c = store.Append(snap with {Floor=4}, new byte[]{3,4});
            Check(store.Branch(errors.Add).Count == 3, "multiple phases at a single coordinate");
            store = new Archive(fs, slot, "one", false, errors.Add);
            Check(store.Index.Head == c.Id, "continue attaches to saved head");
            store.Select(a);
            var f = store.Append(snap, new byte[]{5});
            Check(store.Branch(errors.Add).SequenceEqual(new[]{f,a}), "rewind creates a new branch");
            Check(store.Read(c)[0] == 3, "old branch remains on disk");
            fs.WriteBytes(old + Archive.Key(f.Id) + ".snapshot", new byte[]{99});
            Check(store.Branch(errors.Add).SequenceEqual(new[]{a}) && errors.Count == 1, "skip corrupt payload");
            var recovery = store.Backup(new byte[]{15,16});
            Check(fs.ReadBytes(recovery)![1] == 16, "verified recovery file");
            var foreign = old+"current_run_mp.save";
            fs.WriteText(foreign,"untouched");
            try
            {
                _ = new Archive(fs, slot,"other",true,errors.Add,(snap,Array.Empty<byte>()));
                throw new Exception("Expected failure");
            }
            catch (InvalidDataException) { }
            Check(new Archive(fs, slot,"one",false,errors.Add).Index.Run == store.Index.Run &&
                fs.Exists(recovery),"failed new archive initialization retains previous run");
            var next = new Archive(fs, slot,"one",true,errors.Add,(snap,new byte[]{16}));
            Check(!fs.Exists(recovery) && !fs.List(slot).Any(f => f.StartsWith(old) && f.EndsWith(".snapshot")), "confirmed new run prunes owned files");
            Check(fs.ReadText(foreign) == "untouched", "foreign files survive");
            var d = next.Append(snap,new byte[]{17});
            _ = new Archive(fs, slot,"different",false,errors.Add);
            Check(next.Read(d)[0] == 17, "ambiguous continuation cannot prune");
            Check(errors.Count == 2 && errors.Last() is InvalidDataException, "unknown files are reported");
            Check(next.Index.Run != store.Index.Run, "fresh run independent of seed");
            BookmarkChecks.Run(fixture, snap);
            RetryChecks.Run(fixture, snap);
            CleanupChecks.Run(fixture, snap);
            ModeChecks.Run(fs, snap);
            RewindGateChecks.Run();
            ActChecks.Run(fs);
            ProtocolChecks.Run(); try { GameChecks.Run(args[0]); } catch (Exception e) { Console.Error.WriteLine(e); Environment.ExitCode=1; return; }
            Console.WriteLine($"{passed} checks passed.");
        }
        finally { Directory.Delete(folder,true); }
    }
}
