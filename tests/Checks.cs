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
            var errors = new List<Exception>();
            var store = new Archive(folder, "one", false, errors.Add);
            var old = Path.Combine(folder, store.Index.Run.ToString("N"));
            var snap = new Snapshot("one", 22, "test", 1, 3, 2, 3, "Unknown", "Entry", 60, 600);
            var a = store.Append(snap, new byte[]{1,2});
            var b = store.Append(snap with {Phase="After"}, new byte[]{2,3});
            var c = store.Append(snap with {Floor=4}, new byte[]{3,4});
            Check(store.Branch(errors.Add).Count == 3, "multiple phases at a single coordinate");
            store = new Archive(folder, "one", false, errors.Add);
            Check(store.Index.Head == c.Id, "continue attaches to saved head");
            store.Select(a);
            var f = store.Append(snap, new byte[]{5});
            Check(store.Branch(errors.Add).SequenceEqual(new[]{f,a}), "rewind creates a new branch");
            Check(store.Read(c)[0] == 3, "old branch remains on disk");
            File.WriteAllBytes(Path.Combine(old, f.Id.ToString("N")+".snapshot"), new byte[]{99});
            Check(store.Branch(errors.Add).SequenceEqual(new[]{a}) && errors.Count == 1, "skip corrupt payload");
            var recovery = store.Backup(new byte[]{15,16});
            Check(File.ReadAllBytes(recovery)[1] == 16, "verified recovery file");
            var foreign = Path.Combine(old,"current_run_mp.save");
            File.WriteAllText(foreign,"untouched");
            try
            {
                _ = new Archive(folder,"other",true,errors.Add,(snap,Array.Empty<byte>()));
                throw new Exception("Expected failure");
            }
            catch (InvalidDataException) { }
            Check(new Archive(folder,"one",false,errors.Add).Index.Run == store.Index.Run &&
                File.Exists(recovery),"failed new archive initialization retains previous run");
            var next = new Archive(folder,"one",true,errors.Add,(snap,new byte[]{16}));
            Check(!File.Exists(recovery) && !Directory.EnumerateFiles(old,"*.snapshot").Any(), "confirmed new run prunes owned files");
            Check(File.ReadAllText(foreign) == "untouched", "foreign files survive");
            var d = next.Append(snap,new byte[]{17});
            _ = new Archive(folder,"different",false,errors.Add);
            Check(next.Read(d)[0] == 17, "ambiguous continuation cannot prune");
            Check(errors.Count == 2 && errors.Last() is InvalidDataException, "unknown files are reported");
            Check(next.Index.Run != store.Index.Run, "fresh run independent of seed");
            CleanupChecks.Run(folder, snap);
            ModeChecks.Run(folder, snap);
            MigrationChecks.Run(folder, snap);
            RewindGateChecks.Run();
            ActChecks.Run(folder);
            ProtocolChecks.Run(); try { GameChecks.Run(args[0]); } catch (Exception e) { Console.Error.WriteLine(e); Environment.ExitCode=1; return; }
            Console.WriteLine($"{passed} checks passed.");
        }
        finally { Directory.Delete(folder,true); }
    }
}

