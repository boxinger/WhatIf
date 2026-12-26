using System.Text;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Modding;
using System.Threading;
using MegaCrit.Sts2.Core.Saves.Managers;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;

namespace WhatIf;

internal static class Saves
{
    internal const string Version = "v0.115.0";
    internal static Archive? Current { get; private set; }
    internal static bool Switching;
    private static RunState? fresh;
    private static RunState? live;
    private static SerializableRun? continuation;
    private static bool entered;
    private static int generation;
    private static readonly List<(Snapshot meta, byte[] data)> Pending = new();
    internal static string Identity(SerializableRun s) => string.Join("|", s.StartTime, s.GameMode,
        s.SerializableRng.Seed, string.Join(",", s.Players.Select(p => p.NetId).OrderBy(i => i)));
    internal static bool Solo => RunManager.Instance.NetService?.Type == NetGameType.Singleplayer;
    internal static bool CanManage => RunManager.Instance.ShouldSave &&
        RunManager.Instance.NetService?.Type is NetGameType.Singleplayer or NetGameType.Host;

    internal static bool MatchesSlot(NetGameType? role, bool multiplayer) =>
        role == (multiplayer ? NetGameType.Host : NetGameType.Singleplayer);

    internal static bool MatchesFile(string path, bool multiplayer) =>
        Path.GetFileName(path) == (multiplayer ? RunSaveManager.multiplayerRunSaveFileName : RunSaveManager.runSaveFileName);

    [HarmonyPatch(typeof(RunManager), nameof(RunManager.SetUpNewSingleplayer))]
    private static class NewSolo
    {
        static void Prefix(RunState state, bool shouldSave)
        {
            fresh = shouldSave ? state : null;
            continuation = null;
        }
    }

    [HarmonyPatch(typeof(RunManager), nameof(RunManager.SetUpSavedSingleplayer))]
    private static class ContinueSolo
    {
        static void Prefix(SerializableRun save)
        {
            if (!Switching) { fresh = null; continuation = save; }
        }
    }

    [HarmonyPatch(typeof(RunManager), nameof(RunManager.SetUpNewMultiplayer))]
    private static class NewGame
    {
        static void Prefix(RunState state) { fresh = state; continuation = null; }
    }

    [HarmonyPatch(typeof(RunManager), nameof(RunManager.SetUpSavedMultiplayer))]
    private static class Load
    {
        static void Prefix(LoadRunLobby lobby)
        {
            if (!Switching) { fresh = null; continuation = lobby.Run; }
        }
    }

    [HarmonyPatch(typeof(RunManager), nameof(RunManager.Launch))]
    private static class Launch
    {
        static void Postfix(RunState __result)
        {
            try
            {
                generation++;
                live = __result;
                if (Switching) return;
                Pending.Clear();
                Current = null;
                entered = false;
                if (!CanManage) return;
                if (continuation != null && fresh == null)
                {
                    Current = Open(Identity(continuation), false);
                    continuation = null;
                    Entry.Info("Continued run " + Current.Index.Run);
                }
            }
            catch (Exception e) { Entry.Error(e); }
        }
    }

    internal static string CurrentSlot()
    {
        // Solo's network ID is always 1. Use the platform account that owns the native profile.
        var owner = Solo ? PlatformUtil.GetLocalPlayerId(PlatformUtil.PrimaryPlatform) : RunManager.Instance.NetService.NetId;
        return Archive.Slot(Solo, owner, SaveManager.Instance.CurrentProfileId);
    }

    private static Archive Open(string identity, bool isNew) =>
        new(ModStorage.For(Entry.DisplayName), CurrentSlot(), identity, isNew, Entry.Error, isNew ? Pending[0] : null);

    [HarmonyPatch(typeof(NGame), "StartRun")]
    private static class Enter
    {
        static void Postfix(Task __result, RunState runState) => _ = Confirm(__result, runState);
        static async Task Confirm(Task task, RunState state)
        {
            try
            {
                await task;
                var rm = RunManager.Instance;
                if (!CanManage || Switching || state != fresh || state != live || !rm.IsInProgress ||
                    rm.IsCleaningUp || NGame.Instance?.CurrentRunNode == null || rm.DebugOnlyGetState() != state) return;
                if (Solo ? state.Players.Count != 1 : state.Players.Count < 2 || !rm.NetService.IsConnected) return;
                entered = true;
                // A successful scene entry AND a native progress write are required.
                if (Pending.Count != 0) Activate(Pending[0].meta.Identity);
            }
            catch (Exception e) { Entry.Error(e); }
        }
    }

    private static void Activate(string identity)
    {
        if (Pending.Count == 0 || live == null || fresh != live ||
            Pending.Any(item => Identity(Decode(item.data)) != identity))
            throw new InvalidDataException("New run could not be validated");
        // A late write from a previous run must never authorize pruning this slot.
        var first = Decode(Pending[0].data);
        if (first.CurrentActIndex != live.CurrentActIndex) throw new InvalidDataException("Wrong initial act");
        Validate(first, live, StartTime);
        Current = Open(identity, true);
        fresh = null;
        Entry.Info("Confirmed new run " + Current.Index.Run);
        foreach (var item in Pending.Skip(1)) Current.Append(item.meta, item.data);
        Pending.Clear();
    }

    internal static SerializableRun Decode(byte[] data)
    {
        var result = SaveManager.FromJson<SerializableRun>(Encoding.UTF8.GetString(data));
        if (!result.Success || result.SaveData == null) throw new InvalidDataException("Invalid native save");
        return result.SaveData;
    }

    internal static SerializableRun ReadSnapshot(Checkpoint cp, RestoreKind kind = RestoreKind.Rewind)
    {
        var save = Decode(Current!.ReadTarget(cp,kind));
        var pos = save.VisitedMapCoords.Last();
        if (cp.Meta.Version != Version || cp.Meta.Schema != save.SchemaVersion ||
            cp.Meta.Phase != (save.PreFinishedRoom == null ? "Entry" : "After") ||
            save.SchemaVersion != SaveManager.Instance.GetLatestSchemaVersion<SerializableRun>()
            || Identity(save) != cp.Meta.Identity || save.CurrentActIndex != cp.Meta.Act ||
            pos.col != cp.Meta.Col || pos.row != cp.Meta.Row)
            throw new InvalidDataException("Incompatible target");
        // Only rebase a verified, freshly decoded copy. Never edit archived native saves.
        if (Current.Index.RetryStart is long start) save.StartTime = start;
        return save;
    }

    internal static SerializableRun Target(Checkpoint cp, RestoreKind kind)
    {
        var save = ReadSnapshot(cp,kind);
        return Solo ? save : RunManager.CanonicalizeSave(save, RunManager.Instance.NetService.NetId);
    }

    internal static long StartTime => (long)AccessTools.Field(typeof(RunManager), "_startTime").GetValue(RunManager.Instance)!;

    internal static Checkpoint? ReturnOrigin(RunState origin) =>
        Current!.FindOrigin(cp =>
        {
            var save = ReadSnapshot(cp);
            Validate(save,origin,StartTime);
            if (!ActHistory.ValidDestination(save,origin.Acts.Select(a=>a.Id).ToArray()))
                throw new InvalidDataException("Origin lacks a restorable map");
        });

    internal static void Validate(SerializableRun save, RunState origin, long? startTime,
        RestoreKind kind = RestoreKind.Rewind)
    {
        var ids = origin.Acts.Select(a=>a.Id).ToArray();
        bool validRoute = kind switch
        {
            RestoreKind.Rewind => ActHistory.Matches(save,origin.CurrentActIndex,ids,
                origin.VisitedMapCoords,origin.MapPointHistory),
            RestoreKind.Bookmark or RestoreKind.Return => ActHistory.ValidDestination(save,ids),
            _ => false
        };
        if ((startTime.HasValue && save.StartTime != startTime) || save.SerializableRng.Seed != origin.Rng.StringSeed ||
            !origin.Players.Select(p=>p.NetId).OrderBy(x=>x).SequenceEqual(save.Players.Select(p=>p.NetId).OrderBy(x=>x)) ||
            save.SchemaVersion != SaveManager.Instance.GetLatestSchemaVersion<SerializableRun>() ||
            save.GameMode != origin.GameMode || !validRoute)
            throw new InvalidDataException("Incompatible run or party");
    }

    internal static SerializableRun Backup(SerializableRun target, RunState origin, ulong? host)
    {
        if (!CanManage || !MatchesSlot(RunManager.Instance.NetService?.Type, host.HasValue)) throw new InvalidOperationException("Save mode changed");
        var manager = SaveManager.Instance;
        // Copy the last persisted room boundary. Never save or serialize the ongoing fight here.
        var current = host.HasValue ? manager.LoadAndCanonicalizeMultiplayerRunSave(host.Value) : manager.LoadRunSave();
        if (!current.Success || current.SaveData == null || Identity(current.SaveData) != Identity(target))
            throw new InvalidDataException("No compatible recovery save");
        var bytes = Encoding.UTF8.GetBytes(SaveManager.ToJson(current.SaveData));
        Validate(Decode(bytes), origin, StartTime);
        Entry.Info("Recovery: " + Current!.Backup(bytes));
        return current.SaveData;
    }

    // The asynchronous game serializer inherits this operation's execution context.
    // It excludes unrelated sync/download writes to the same filename.
    private sealed class Write(int epoch, bool multiplayer, Snapshot metadata)
    {
        public readonly bool Multiplayer = multiplayer;
        public readonly int Epoch = epoch;
        public readonly Snapshot Meta = metadata;
        public byte[]? Bytes;
    }
    private static readonly AsyncLocal<Write?> Active = new();

    [HarmonyPatch(typeof(RunSaveManager), nameof(RunSaveManager.SaveRun), new[] { typeof(SerializableRun), typeof(bool) })]
    private static class Save
    {
        static void Prefix(SerializableRun save, bool isMultiplayer, out Write? __state)
        {
            __state = Active.Value;
            Active.Value = null;
            try
            {
                if (Switching || !CanManage || !MatchesSlot(RunManager.Instance.NetService?.Type, isMultiplayer) ||
                    live == null || live != RunManager.Instance.DebugOnlyGetState() ||
                    save.VisitedMapCoords.Count == 0 || (Current == null && fresh != live)) return;
                var c = save.VisitedMapCoords.Last();
                var room = save.PreFinishedRoom?.RoomType.ToString() ?? live.CurrentMapPoint?.PointType.ToString() ?? "Unknown";
                var phase = save.PreFinishedRoom == null ? "Entry" : "After";
                // The native history entry can be appended AFTER the entry save.
                int floor = save.MapPointHistory.Take(save.CurrentActIndex).Sum(act=>act.Count)
                    + save.VisitedMapCoords.Count;
                Active.Value = new Write(generation, isMultiplayer, new Snapshot(Identity(save), save.SchemaVersion, Version,
                    save.CurrentActIndex, floor, c.col, c.row, room, phase, save.RunTime, save.SaveTime));
            }
            catch (Exception e) { Entry.Error(e); }
        }

        static void Postfix(Task __result)
        {
            if (Active.Value is Write w) _ = Record(__result, w);
        }
        static void Finalizer(Write? __state) => Active.Value = __state;

        static async Task Record(Task original, Write w)
        {
            try
            {
                await original;
                if (w.Epoch != generation || Switching || !CanManage || live != RunManager.Instance.DebugOnlyGetState() ||
                    !MatchesSlot(RunManager.Instance.NetService?.Type, w.Multiplayer)) return;
                if (w.Bytes == null) { Entry.Info("No matching native local write observed"); return; }
                if (Current == null)
                {
                    if (fresh != live) return;
                    Pending.Add((w.Meta, w.Bytes));
                    if (entered) Activate(w.Meta.Identity);
                }
                else Current.Append(w.Meta, w.Bytes);
                Entry.Info($"Saved {w.Meta.Act + 1}/{w.Meta.Floor} {w.Meta.Phase}");
            }
            catch (Exception e) { Entry.Error(e); }
        }
    }

    private static void Observe(string path, byte[] bytes)
    {
        try
        {
            if (Active.Value is Write w && MatchesFile(path, w.Multiplayer))
                w.Bytes = (byte[])bytes.Clone();
        }
        catch (Exception e) { Entry.Error(e); }
    }

    [HarmonyPatch(typeof(GodotFileIo), nameof(GodotFileIo.WriteFile), new[] { typeof(string), typeof(byte[]) })]
    private static class Sync { static void Postfix(string path, byte[] bytes) => Observe(path, bytes); }
    [HarmonyPatch(typeof(GodotFileIo), nameof(GodotFileIo.WriteFileAsync), new[] { typeof(string), typeof(byte[]) })]
    private static class Async { static void Postfix(string path, byte[] bytes) => Observe(path, bytes); }
}
