using System;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using HarmonyLib;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Saves.Managers;
using MegaCrit.Sts2.Core.Saves.Test;

using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Saves;
using static Checks;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Entities.Multiplayer;

public class FakeService : DispatchProxy
{
    public int Disconnects, Updates;
    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        switch (method!.Name)
        {
            case "get_NetId": return 123UL;
            case "Disconnect": Disconnects++; break;
            case "Update": Updates++; break;
            default: throw new NotSupportedException(method.Name);
        }
        return null;
    }
}

static class GameChecks
{
    public static void Run(string path)
    {
        Console.WriteLine($"Smoke testing the compiled DLL on {Environment.Version}");
        using (var pe = new PEReader(System.IO.File.OpenRead(path)))
        {
            var md = pe.GetMetadataReader();
            var calls = md.MemberReferences.Select(handle => md.GetMemberReference(handle))
                .Where(m => m.Parent.Kind == HandleKind.TypeReference)
                .Select(m => (Type: md.GetTypeReference((TypeReferenceHandle)m.Parent), Method: md.GetString(m.Name)))
                .Select(m => $"{md.GetString(m.Type.Namespace)}.{md.GetString(m.Type.Name)}.{m.Method}")
                .ToHashSet();
            Check(new[]{"For","WriteBytes","ReadBytes","List","Delete"}.All(method =>
                calls.Contains("MegaCrit.Sts2.Core.Modding.ModStorage."+method)) &&
                calls.Contains("MegaCrit.Sts2.Core.Modding.ModHelper.GetGameVersion"),
                "packaged mod references the game's storage and version APIs");
            Check(!calls.Any(c => c.StartsWith("System.IO.File.") || c.StartsWith("System.IO.FileStream.") ||
                c.StartsWith("System.IO.Directory.") || c.StartsWith("System.IO.FileInfo.") ||
                c.StartsWith("System.IO.DirectoryInfo.") || c == "System.Environment.GetFolderPath"),
                "packaged mod has no direct archive filesystem calls");
        }
        var assembly = Assembly.LoadFrom(path);
        using var manifest = System.Text.Json.JsonDocument.Parse(
            System.IO.File.ReadAllBytes(System.IO.Path.ChangeExtension(path, ".json")));
        var mod = manifest.RootElement;
        Check(mod.GetProperty("name").GetString() == "WhatIf" &&
            assembly.GetCustomAttribute<AssemblyProductAttribute>()?.Product == "WhatIf",
            "WhatIf display name matches the packaged product");
        Check(mod.GetProperty("id").GetString() == "WhatIf" && assembly.GetName().Name == "WhatIf",
            "mod ID and assembly use the WhatIf identity");
        Check(mod.GetProperty("version").GetString() == assembly.GetName().Version?.ToString(3),
            "manifest and DLL versions agree");
        Check(assembly.GetType("WhatIf.Entry") != null &&
            System.IO.Path.GetFileName(path) == "WhatIf.dll" &&
            mod.GetProperty("author").GetString() == "boxing" &&
            assembly.GetCustomAttribute<AssemblyCompanyAttribute>()?.Company == "boxing",
            "WhatIf entry point, DLL and author credit");
        var patches = new Harmony("WhatIf.offline-tests");
        try
        {
            patches.PatchAll(assembly);
            var methods = patches.GetPatchedMethods().ToArray();
            foreach (var method in methods) Console.WriteLine($"  {method.DeclaringType!.Name}.{method.Name}");
            Check(methods.Length >= 13,"Harmony targets patched on the bundled CLR");
            Check(methods.Any(m=>m.DeclaringType?.Name=="NGameOverScreen" && m.Name=="AnimateRunSummary" &&
                m is MethodInfo { ReturnType:var result } && result==typeof(System.Threading.Tasks.Task)),
                "retry hook installed on the native summary task");
            Check(methods.Any(m=>m.DeclaringType?.Name=="NPlayerHand" && m.Name=="_UnhandledInput"),
                "gamepad hand actions guarded during rewind");
            CombatInterruptChecks.Run(assembly,methods);
            Check(new[]{"SetUpNewSingleplayer","SetUpSavedSingleplayer","SetUpNewMultiplayer","SetUpSavedMultiplayer"}
                .All(name => methods.Any(m => m.DeclaringType == typeof(MegaCrit.Sts2.Core.Runs.RunManager) && m.Name == name)),
                "both new and continue hooks installed for each mode");
        }
        finally { patches.UnpatchAll(patches.Id); }
        Check(!patches.GetPatchedMethods().Any(), "test patches removed");

        var retryRect = AccessTools.Method(assembly.GetType("WhatIf.UI",true)!,"RetryRect")
            .CreateDelegate<Func<Godot.Rect2,Godot.Rect2>>();
        foreach (var (width,height) in new[]{(1280,720),(1920,1080),(2560,1080)})
        foreach (var offset in new[]{-130,-2})
        {
            var menu = new Godot.Rect2(width/2 + offset,height-171,260,58);
            var retry = retryRect(menu);
            Check(retry.Size == menu.Size && retry.GetCenter().X == menu.GetCenter().X &&
                retry.End.Y == menu.Position.Y - 16 &&
                retry.Position.Y > 100 && retry.Position.X >= 0 && retry.End.X <= width,
                $"retry matches Main Menu size and alignment at {width}x{height}, offset {offset}");
        }

        var saves = assembly.GetType("WhatIf.Saves",true)!;
        var slot = AccessTools.Method(saves,"MatchesSlot").CreateDelegate<Func<NetGameType?,bool,bool>>();
        var file = AccessTools.Method(saves,"MatchesFile").CreateDelegate<Func<string,bool,bool>>();
        Check(slot(NetGameType.Singleplayer,false) && !slot(NetGameType.Singleplayer,true),"solo only observes local solo writes");
        Check(slot(NetGameType.Host,true) && !slot(NetGameType.Host,false),"host only observes hosted writes");
        Check(new NetGameType?[]{null,NetGameType.Client,NetGameType.Replay}.All(t=>!slot(t,true) && !slot(t,false)),
            "disconnected, client and replay roles cannot archive");
        var service = DispatchProxy.Create<INetGameService,FakeService>();
        var original = (FakeService)service;
        var proxyType = assembly.GetType("WhatIf.KeepSession",true)!;
        for (int i=0; i<10; i++)
        {
            var proxy = (INetGameService)Activator.CreateInstance(proxyType,service)!;
            proxy.Update();
            proxy.Disconnect(NetError.Quit,true);
            if (proxy.NetId!=123UL) throw new Exception("Wrong net ID");
        }
        Check(original.Disconnects==0 && original.Updates==10,"proxy forwards identity and updates while suppressing cleanup disconnects");
        service.Disconnect(NetError.Quit,true);
        Check(original.Disconnects==1,"real disconnect remains available");
        var type = assembly.GetType("WhatIf.RewindMessage",true)!;
        var f = BindingFlags.Instance|BindingFlags.NonPublic;
        // Seed only this process's type registry. No running game or real profiles.
        MegaCrit.Sts2.Core.Modding.AssemblyInfo.Init();
        MegaCrit.Sts2.Core.Modding.AssemblyInfo.MockTypes = new() { [type] = (null!,true) };
        var field = AccessTools.Field(typeof(MessageTypes),"_cache");
        field.SetValue(null,new NetTypeCache<INetMessage>(new(){type}));
        // The normal constructor accesses the Godot OS logger. Exercise just the
        // native framing methods with isolated, initialized packet buffers.
        var bus = (NetMessageBus)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(NetMessageBus));
        AccessTools.Field(typeof(NetMessageBus),"_reader").SetValue(bus,new PacketReader());
        AccessTools.Field(typeof(NetMessageBus),"_writer").SetValue(bus,new PacketWriter());
        var id = Guid.NewGuid().ToString("N");
        foreach (var mode in new[]{"Rewind","Bookmark","Return"})
        foreach (string kind in new[]{"Offer","Ack","Progress","Proceed","Abort","Prepare"})
        {
            object send = Activator.CreateInstance(type)!;
            void Assign(string key,object value) => type.GetField(key,f)!.SetValue(send,value);
            Assign("Id",id);
            Assign("Text","Node 3 · 回溯");
            Assign("Restore",Enum.Parse(type.GetField("Restore",f)!.FieldType,mode));
            Assign("Destination",new string('a',64));
            Assign("Count",2);
            Assign("Total",3);
            Assign("Kind",Enum.Parse(type.GetField("Kind",f)!.FieldType,kind));
            if (kind=="Prepare")
            {
                var sample = new SerializableRun { StartTime=12345, CurrentActIndex=1, SchemaVersion=22,
                    Players=new(), SerializableRng=new(){Seed="TEST"}, SerializableOdds=new(),
                    SerializableSharedRelicGrabBag=new() };
                sample.VisitedMapCoords.Add(new(2,3));
                Assign("Save",sample);
                if (mode=="Rewind")
                {
                    var m = new MockGodotFileIo("offline");
                    var store = new RunSaveManager(1,m,null!,false);
                    int completed=0;
                    store.Saved += () => completed++;
                    store.SaveRun(sample,true).GetAwaiter().GetResult();
                    var mp = RunSaveManager.GetRunSavePath(1,RunSaveManager.multiplayerRunSaveFileName,null);
                    var json = m.ReadFile(mp);
                    var decode = assembly.GetType("WhatIf.Saves")!.GetMethod("Decode",BindingFlags.Static|BindingFlags.NonPublic)!;
                    var copy = (SerializableRun)decode.Invoke(null,new object[]{System.Text.Encoding.UTF8.GetBytes(json!)})!;
                    Check(completed==1 && copy.StartTime==12345 && copy.VisitedMapCoords.Single().row==3,
                        "native save -> in-memory file -> WhatIf decode");
                    var solo = RunSaveManager.GetRunSavePath(1,RunSaveManager.runSaveFileName,null);
                    Check(file(solo,false) && !file(solo,true) && file(mp,true) && !file(mp,false) &&
                        !file(solo+".backup",false), "native filename filter separates modes and ignores backups");
                    var individual = new SerializableRun { StartTime=67890, CurrentActIndex=0, SchemaVersion=22,
                        Players=new(){ new(){NetId=1} }, SerializableRng=new(){Seed="SOLO"}, SerializableOdds=new(),
                        SerializableSharedRelicGrabBag=new() };
                    individual.VisitedMapCoords.Add(new(1,2));
                    store.SaveRun(individual,false).GetAwaiter().GetResult();
                    var singleJson = m.ReadFile(solo);
                    SerializableRun Decode(string raw) => (SerializableRun)decode.Invoke(null,new object[]{System.Text.Encoding.UTF8.GetBytes(raw)})!;
                    var resumed = Decode(singleJson!);
                    Check(completed==2 && resumed.StartTime==67890 && resumed.Players.Single().NetId==1 &&
                        resumed.VisitedMapCoords.Single().row==2 && m.ReadFile(mp)==json,
                        "native solo save and decode leave multiplayer data untouched");
                    resumed.VisitedMapCoords.Add(new(2,3));
                    store.SaveRun(resumed,false).GetAwaiter().GetResult();
                    var recovery = m.ReadFile(solo);
                    for (int i=0; i<3; ++i)
                    {
                        store.SaveRun(Decode(singleJson!),false).GetAwaiter().GetResult();
                        Check(Decode(m.ReadFile(solo)!).VisitedMapCoords.Count==1 && m.ReadFile(mp)==json,
                            "solo checkpoint round trip "+(i+1));
                        store.SaveRun(Decode(recovery!),false).GetAwaiter().GetResult();
                    }
                    Check(Decode(m.ReadFile(solo)!).VisitedMapCoords.Count==2 && m.ReadFile(mp)==json,
                        "restoring solo backup leaves hosted save intact");
                    var attempt = Decode(singleJson!);
                    attempt.RunTime = 234;
                    long retryStart = WhatIf.Retry.Prepare(attempt,70000,new[]{"70000.run"});
                    store.SaveRun(attempt,false).GetAwaiter().GetResult();
                    var retried = Decode(m.ReadFile(solo)!);
                    Check(retryStart==70001 && retried.StartTime==retryStart && retried.SaveTime==retryStart &&
                        retried.RunTime==234 && retried.SerializableRng.Seed=="SOLO" && retried.Players.Single().NetId==1 &&
                        retried.VisitedMapCoords.SequenceEqual(individual.VisitedMapCoords) &&
                        Decode(singleJson!).StartTime==67890 && m.ReadFile(mp)==json,
                        "native retry round trip keeps route, seed, elapsed time, player and original checkpoint");
                    store.SaveRun(Decode(recovery!),false).GetAwaiter().GetResult();
                    var priorCount = completed;
                    m.ShouldFailWrites = true;
                    bool failed=false;
                    try { store.SaveRun(sample,true).GetAwaiter().GetResult(); }
                    catch (Exception) { failed=true; }
                    Check(completed==priorCount && failed,"failed native write did not report success");
                    failed=false;
                    try { store.SaveRun(individual,false).GetAwaiter().GetResult(); }
                    catch (Exception) { failed=true; }
                    Check(failed && completed==priorCount && m.ReadFile(solo)==recovery && m.ReadFile(mp)==json,
                        "failed solo write preserves both native saves");
                }
            }
            var serializer = typeof(NetMessageBus).GetMethod("SerializeMessage")!.MakeGenericMethod(type);
            object[] parameters = { (ulong)42,send,0 };
            var packet = (byte[])serializer.Invoke(bus,parameters)!;
            Check(bus.TryDeserializeMessage(packet,out var decoded,out var sender) && sender==42 &&
                decoded?.GetType()==type && (string?)type.GetField("Id",f)!.GetValue(decoded)==id,
                mode+" "+kind+" framed bus packet");
            var writer = new PacketWriter();
            writer.Reset();
            ((INetMessage)send).Serialize(writer);
            var reader = new PacketReader();
            reader.Reset(writer.Buffer);
            var receive = (INetMessage)Activator.CreateInstance(type)!;
            receive.Deserialize(reader);
            object? Read(string key) => type.GetField(key,f)!.GetValue(receive);
            Check((string?)Read("Id")==id && (string?)Read("Text")=="Node 3 · 回溯" &&
                Read("Restore")?.ToString()==mode &&
                (kind!="Offer" || (string?)Read("Destination")==new string('a',64)) &&
                Read("Kind")?.ToString()==kind && (int)Read("Total")! == 3 &&
                (kind!="Prepare" || Read("Save") is SerializableRun {StartTime:12345,CurrentActIndex:1}),
                mode+" "+kind+" native packet round trip");
        }
    }
}
