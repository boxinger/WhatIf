using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Quality;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Saves.Managers;

namespace WhatIf;

// Installed only for the synchronous CleanUp call. A real disconnect, peer
// departure or transport failure still propagates through the underlying service.
internal sealed class KeepSession(INetGameService inner) : INetGameService
{
    public ulong NetId => inner.NetId;
    public bool IsConnected => inner.IsConnected;
    public bool IsGameLoading => inner.IsGameLoading;
    public NetGameType Type => inner.Type;
    public PlatformType Platform => inner.Platform;
    public PeerVersionInfo LocalVersion => inner.LocalVersion;
    public event Action<NetErrorInfo>? Disconnected
    {
        add => inner.Disconnected += value;
        remove => inner.Disconnected -= value;
    }
    public void Disconnect(NetError reason, bool now) { /* Scoped teardown only. */ }
    public void Update() => inner.Update();
    public void SendMessage<T>(T m) where T : INetMessage => inner.SendMessage(m);
    public void SendMessage<T>(T m, ulong id) where T : INetMessage => inner.SendMessage(m,id);
    public void RegisterMessageHandler<T>(MessageHandlerDelegate<T> f) where T : INetMessage =>
        inner.RegisterMessageHandler(f);
    public void UnregisterMessageHandler<T>(MessageHandlerDelegate<T> f) where T : INetMessage =>
        inner.UnregisterMessageHandler(f);
    public ConnectionStats? GetStatsForPeer(ulong id) => inner.GetStatsForPeer(id);
    public void SetGameLoading(bool value) => inner.SetGameLoading(value);
    public void SetBufferMessages(bool value) => inner.SetBufferMessages(value);
    public string? GetRawLobbyIdentifier() => inner.GetRawLobbyIdentifier();
}

internal static class Reload
{
    private static void StopRun(NGame game, RunManager rm, bool multiplayer)
    {
        CombatInterrupt.CancelCurrent();
        rm.ActionExecutor.Cancel();
        rm.ActionQueueSet.Reset();
        NRun.Instance?.RunMusicController?.StopMusic();
        if (multiplayer)
        {
            game.RemoteCursorContainer.Deinitialize();
            game.ReactionContainer.DeinitializeNetworking();
        }
        rm.CombatStateSynchronizer.Dispose();
        rm.EventSynchronizer.Dispose();
        rm.OneOffSynchronizer.Dispose();
        if (rm.CombatReplayWriter.IsRecordingReplay) rm.CombatReplayWriter.StopRecording();
    }

    internal static SerializableRun Verify(RunState state, SerializableRun target)
    {
        var rm = RunManager.Instance;
        if (rm.DebugOnlyGetState() != state || state.CurrentActIndex != target.CurrentActIndex ||
            !state.Act.Id.Equals(target.Acts[target.CurrentActIndex].Id) ||
            state.CurrentMapCoord != target.VisitedMapCoords.Last())
            throw new InvalidDataException("Wrong destination");
        var restored = rm.ToSave(null);
        if (restored.StartTime != target.StartTime || restored.CurrentActIndex != target.CurrentActIndex ||
            !restored.VisitedMapCoords.SequenceEqual(target.VisitedMapCoords))
            throw new InvalidDataException("Restored a different run or route");
        return restored;
    }

    internal static async Task Solo(Checkpoint point, RestoreKind kind)
    {
        SerializableRun? backup = null;
        int profile = -1;
        bool committed = false, failed = false, expired = false;
        try
        {
            var game = NGame.Instance ?? throw new InvalidOperationException("Scene unavailable");
            var rm = RunManager.Instance;
            var origin = rm.DebugOnlyGetState()!;
            var archive = Saves.Current ?? throw new InvalidOperationException("No archive");
            profile = SaveManager.Instance.CurrentProfileId;
            int act = origin.CurrentActIndex, floor = origin.TotalFloor;
            var deadline = Environment.TickCount64 + 30000;
            bool cancelled = false;
            bool waiting = false;
            UI.Wait();
            while (true)
            {
                // Leave the button signal before removing its scene. No idle-turn delay.
                await game.ToSignal(game.GetTree(), Godot.SceneTree.SignalName.ProcessFrame);
                bool sameRoom = Saves.Solo && rm.DebugOnlyGetState() == origin &&
                    origin.CurrentActIndex == act && origin.TotalFloor == floor &&
                    Saves.Current == archive && profile == SaveManager.Instance.CurrentProfileId;
                var status = RewindGate.Poll(Session.ExecutionStatus(), sameRoom, cancelled, Environment.TickCount64, deadline);
                if (cancelled) return;
                if (status == Readiness.Invalid)
                {
                    failed = true;
                    expired = Environment.TickCount64 >= deadline;
                    Entry.Info("Solo rewind cancelled before cleanup: state changed or timed out");
                    return;
                }
                if (status == Readiness.Ready) break;
                if (!waiting)
                {
                    waiting = true;
                    UI.Readying(() => cancelled = true);
                }
            }
            if (waiting) UI.Wait();
            var target = Saves.Target(point,kind);
            Saves.Validate(target, origin, Saves.StartTime,kind);
            var state = RunState.FromSerializable(target);
            backup = Saves.Backup(target, origin, null);
            var back = Saves.ReturnOrigin(origin);

            committed = Saves.Switching = true;
            StopRun(game, rm, false);
            rm.CleanUp(true);
            // The native single-player setup also persists the resumed save.
            await rm.SetUpSavedSingleplayer(state, target);
            await game.LoadRun(state, target.PreFinishedRoom);
            Verify(state, target);
            if (!Saves.Solo || profile != SaveManager.Instance.CurrentProfileId || Saves.Current != archive)
                throw new InvalidOperationException("Profile changed");
            archive.CommitRestore(point,kind,back);
            Entry.Info("Single-player rewind completed");
        }
        catch (Exception ex)
        {
            failed = true;
            Entry.Error(ex);
            if (committed) await Recover(null, backup, profile);
        }
        finally
        {
            if (committed) Saves.Switching = false;
            UI.Close();
            if (expired) UI.Notice(UI.T("Rewind preparation timed out. Try again.",
                "回溯准备超时，请稍后重试。"));
            else if (failed) UI.Notice(committed
                ? UI.T("Load failed. Check the recovery save before continuing.","读档失败，请先检查恢复存档。")
                : UI.T("Cannot load this checkpoint. Your run is unchanged.","无法加载该检查点，本局未更改。"));
        }
    }

    // The native loss has already been settled and its active save removed.
    // Never run the live rewind's backup/restore or wait for the dead player's turn.
    internal static async Task RetrySolo(RetryContext context, Checkpoint point, RestoreKind kind)
    {
        if (Saves.Switching) return;
        Action? rollback = null;
        bool failed = false;
        try
        {
            UI.LoadingRetry();
            var game = NGame.Instance ?? throw new InvalidOperationException("Scene unavailable");
            var rm = RunManager.Instance;
            var manager = SaveManager.Instance;
            // Leave the UI signal handler before removing the game-over screen.
            await game.ToSignal(game.GetTree(), Godot.SceneTree.SignalName.ProcessFrame);
            if (!context.Available()) throw new InvalidOperationException("Defeat screen expired");
            var target = Saves.ReadSnapshot(point,kind);
            Saves.Validate(target,context.State,Saves.StartTime,kind);
            long start = Retry.Prepare(target,DateTimeOffset.UtcNow.ToUnixTimeSeconds(),manager.GetAllRunHistoryNames());
            var state = RunState.FromSerializable(target);
            if (!context.Available() || manager.HasRunSave)
                throw new InvalidOperationException("Cannot replace an active save");

            // Bind Continue to the new identity before native setup persists it.
            rollback = context.Archive.BeginRetry(point,kind,start);
            Saves.Switching = true;
            context.Dismiss();
            StopRun(game,rm,false);
            rm.CleanUp(true);
            await rm.SetUpSavedSingleplayer(state,target);
            await game.LoadRun(state,target.PreFinishedRoom);
            Verify(state,target);
            if (!Saves.Solo || Saves.Current != context.Archive || !context.Archive.OwnsSlot(Saves.CurrentSlot()) ||
                context.Archive.Index.ActiveIdentity != Saves.Identity(target) || rm.HasRunEnded)
                throw new InvalidOperationException("Retry session changed");
            Entry.Info($"Started single-player retry at {point.Meta.Act+1}/{point.Meta.Floor}");
        }
        catch (Exception ex)
        {
            failed = true;
            Entry.Error(ex);
            if (rollback != null)
            {
                await Recover(null,null,context.Profile);
                // Setup may already have written a playable Continue save. Keep its matching
                // pointer in that case, and never delete or overwrite a native save here.
                var manager = SaveManager.Instance;
                if (manager.CurrentProfileId == context.Profile && manager.CurrentRunSaveTask is not { IsCompleted:false }
                    && !manager.HasRunSave && context.Archive == Saves.Current)
                {
                    try { rollback(); }
                    catch (Exception error) { Entry.Error(error); }
                }
            }
        }
        finally
        {
            if (rollback != null) Saves.Switching = false;
            UI.Close();
            if (failed) UI.Notice(rollback != null
                ? UI.T("Retry failed. Check whether Continue is available in the main menu.",
                    "重试加载失败，请检查主菜单是否可以继续游戏。")
                : UI.T("Cannot retry from this save. The run was not changed.",
                    "无法从此存档重试，对局未更改。"));
        }
    }

    private sealed class Listener : ILoadRunLobbyListener
    {
        public Task<bool> ShouldAllowRunToBegin() => Task.FromResult(false);
        public void BeginRun() { }
        public void PlayerReadyChanged(ulong id) { }
        public void PlayerConnected(LoadRunLobbyPlayer p) { }
        public void RemotePlayerDisconnected(ulong id) => Session.Active?.Fail("Player disconnected");
        public void LocalPlayerDisconnected(NetErrorInfo error) => Session.Active?.Fail("Disconnected");
    }

    internal static async Task Apply(INetGameService net, SerializableRun save, RunState state,
        Func<Step,Task> barrier, Func<bool> aborted)
    {
        var game = NGame.Instance ?? throw new InvalidOperationException("Scene unavailable");
        var rm = RunManager.Instance;
        var roster = rm.RunLobby!.Players.ToArray();
        var setter = AccessTools.PropertySetter(typeof(RunManager), nameof(RunManager.NetService))
            ?? throw new MissingMemberException("NetService setter");
        void Check()
        {
            if (aborted() || !net.IsConnected || !ReferenceEquals(net,rm.NetService))
                throw new IOException("Session changed");
        }
        Check();
        using var loading = new NetLoadingHandle(net);
        // The modal overlay hides the scene swap. Leave normal fade handling to NGame.
        Entry.Info("Preserving the active session while detaching the old run");
        StopRun(game, rm, true);
        try
        {
            setter.Invoke(rm, new object[] { new KeepSession(net) });
            rm.CleanUp(true);
        }
        finally { setter.Invoke(rm,new object[]{net}); }
        Check();

        var lobby = new LoadRunLobby(net,new Listener(),save);
        try
        {
            foreach (var p in roster)
                lobby.Players.Add(new LoadRunLobbyPlayer { id=p.id, isReady=true, isModded=p.isModded });
            if (!lobby.PlayerIds.ToHashSet().SetEquals(save.Players.Select(p=>p.NetId)))
                throw new InvalidDataException("Missing player");
            game.RemoteCursorContainer.Initialize(lobby.InputSynchronizer,lobby.PlayerIds);
            game.ReactionContainer.InitializeNetworking(net);
            await barrier(Step.Detached);
            Check();
            await rm.SetUpSavedMultiplayer(state,lobby);
            await barrier(Step.Setup);
            Check();
            await game.LoadRun(state,save.PreFinishedRoom);
            Check();
        }
        finally { lobby.CleanUp(false); }
    }

    internal static async Task Recover(INetGameService? net, SerializableRun? backup, int profile, ulong? hostId = null)
    {
        // After commitment a disconnected party cannot be rolled back atomically.
        // Stop gameplay and restore the resumable save via the original backend.
        try
        {
            if (net?.IsConnected == true) net.Disconnect(NetError.InternalError,true);
            if (NGame.Instance is { } game) await game.ReturnToMainMenu();
        }
        catch (Exception ex) { Entry.Error(ex); }
        if (backup == null) return;
        try
        {
            var manager = SaveManager.Instance;
            if (manager.CurrentRunSaveTask is Task pending) await pending;
            if (manager.CurrentProfileId != profile || RunManager.Instance.IsInProgress || Saves.Current?.Index.ActiveIdentity != Saves.Identity(backup))
                throw new InvalidOperationException("Recovery guard: run changed");
            if ((net != null) != hostId.HasValue) throw new InvalidOperationException("Recovery slot mismatch");
            var active = hostId.HasValue ? manager.LoadAndCanonicalizeMultiplayerRunSave(hostId.Value) : manager.LoadRunSave();
            if (active.Success && active.SaveData != null && Saves.Identity(active.SaveData) != Saves.Identity(backup))
                throw new InvalidOperationException("Refusing to replace a different active save");
            var store = (RunSaveManager)AccessTools.Field(typeof(SaveManager),"_runSaveManager").GetValue(manager)!;
            await store.SaveRun(backup,hostId.HasValue);
            Entry.Info("Restored the pre-rewind save. Use Continue from the menu.");
        }
        catch (Exception ex) { Entry.Error(ex); }
    }
}
