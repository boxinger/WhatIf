using Godot;
using Environment = System.Environment;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Combat;
using System.Security.Cryptography;

namespace WhatIf;

internal enum Kind : byte { Offer, Ack, Progress, Prepare, Proceed, Abort }

// A distinct envelope prevents our in-run messages from reaching the vanilla lobby
// or another mod's handlers. The body uses the native run packet serializer.
public struct RewindMessage : INetMessage
{
    internal string Id, Text;
    internal Kind Kind;
    internal RestoreKind Restore;
    internal string? Destination;
    internal Step Step;
    internal int Count, Total;
    internal SerializableRun? Save;
    public bool ShouldBroadcast => false;
    public bool ShouldBuffer => false;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;

    public void Serialize(PacketWriter w)
    {
        w.WriteString(Id);
        w.WriteByte((byte)Kind, 8);
        w.WriteByte((byte)Step, 8);
        w.WriteInt(Count, 32);
        w.WriteInt(Total, 32);
        w.WriteString(Text ?? "");
        w.WriteByte((byte)Restore,8);
        if (Kind == Kind.Offer) w.WriteString(Destination ?? "");
        if (Kind == Kind.Prepare) Save!.Serialize(w);
    }

    public void Deserialize(PacketReader r)
    {
        Id = r.ReadString();
        Kind = (Kind)r.ReadByte(8);
        Step = (Step)r.ReadByte(8);
        Count = r.ReadInt(32);
        Total = r.ReadInt(32);
        Text = r.ReadString();
        Restore = (RestoreKind)r.ReadByte(8);
        if (Kind == Kind.Offer) Destination = r.ReadString();
        if (Kind == Kind.Prepare)
        {
            Save = new SerializableRun();
            Save.Deserialize(r);
        }
    }
}

internal static class Session
{
    internal static INetGameService? Net { get; private set; }
    internal static Rewind? Active { get; private set; }
    private static SceneTree? tree;
    private static readonly Queue<(RewindMessage message, ulong sender)> Inbox = new();

    [HarmonyPatch(typeof(RunManager), nameof(RunManager.Launch))]
    private static class Hook
    {
        static void Postfix(RunManager __instance)
        {
            try { Attach(__instance.NetService); }
            catch (Exception ex) { Entry.Error(ex); }
        }
    }

    private static void Attach(INetGameService service)
    {
        if (ReferenceEquals(Net, service)) return;
        if (Net != null)
        {
            Net.UnregisterMessageHandler<RewindMessage>(Receive);
            Net.Disconnected -= Gone;
            if (Net is INetHostGameService old) old.ClientDisconnected -= PeerGone;
        }
        Inbox.Clear();
        Net = null;
        if (service.Type is not (NetGameType.Host or NetGameType.Client)) return;
        Net = service;
        service.RegisterMessageHandler<RewindMessage>(Receive);
        service.Disconnected += Gone;
        if (service is INetHostGameService host) host.ClientDisconnected += PeerGone;
        if (tree == null)
        {
            tree = (SceneTree)Engine.GetMainLoop();
            tree.ProcessFrame += Tick;
        }
        Entry.Info("Network attached: " + service.Type);
    }

    private static void Gone(NetErrorInfo _) => Active?.Fail("Disconnected / 已断开连接");
    private static void PeerGone(ulong _, NetErrorInfo __) => Active?.Fail("Player left / 玩家离线");
    private static void Receive(RewindMessage message, ulong sender)
    {
        if (Inbox.Count < 128) Inbox.Enqueue((message,sender));
    }

    internal static bool CanRequestRewind()
    {
        var r = RunManager.Instance;
        if (!r.IsInProgress || Saves.Switching || r.IsGameOver || r.HasRunEnded || r.IsCleaningUp || r.IsChangingRooms)
            return false;
        if (Saves.Solo)
        {
            if (!Saves.CanManage || r.DebugOnlyGetState()?.Players.Count != 1) return false;
        }
        else if (Net?.IsConnected != true || !ReferenceEquals(r.NetService, Net) || r.RunLobby == null ||
            !r.RunLobby.PlayerIds.ToHashSet().SetEquals(r.DebugOnlyGetState()!.Players.Select(p=>p.NetId))) return false;
        // Map travel is locked in an unfinished room. That does not prevent loading a prior save.
        return NGame.Instance?.Transition.InTransition == false && NMapScreen.Instance is {IsTraveling:false} &&
            !CombatManager.Instance.IsAboutToLose && NTargetManager.Instance?.IsInSelection != true;
    }

    // WaitForSync also applies received player/RNG data. Only observe its pending task.
    private static readonly System.Reflection.FieldInfo? syncCompletion =
        AccessTools.Field(typeof(CombatStateSynchronizer), "_syncCompletionSource");

    internal static bool SyncPending(CombatStateSynchronizer? synchronizer)
    {
        if (synchronizer == null || syncCompletion == null)
            throw new InvalidOperationException("Cannot verify combat synchronization");
        return syncCompletion.GetValue(synchronizer) switch
        {
            null => false,
            TaskCompletionSource source => !source.Task.IsCompletedSuccessfully,
            _ => throw new InvalidOperationException("Unsupported combat synchronization state")
        };
    }

    internal static Readiness ExecutionStatus()
    {
        if (!CanRequestRewind()) return Readiness.Invalid;
        var run = RunManager.Instance;
        var combat = CombatManager.Instance;
        bool fighting = combat.IsInProgress;
        return new RoomStatus(
            Saving: SaveManager.Instance.CurrentRunSaveTask is { IsCompleted:false },
            Queued: !fighting && !run.ActionQueueSet.IsEmpty,
            Executing: !fighting && run.ActionExecutor.IsRunning,
            Starting: combat.IsStarting,
            Ending: fighting && combat.IsEnding,
            InCombat: fighting,
            Synchronizing: !Saves.Solo && SyncPending(run.CombatStateSynchronizer)
        ).Check();
    }

    internal static void Request(Checkpoint point, RestoreKind kind = RestoreKind.Rewind)
    {
        try
        {
            if (Active != null || !CanRequestRewind()) throw new InvalidOperationException("Not ready");
            if (Saves.Solo)
            {
                _ = Reload.Solo(point,kind);
                return;
            }
            if (Net is not INetHostGameService) throw new InvalidOperationException("Host only");
            var request = Rewind.Start(Net,point,kind);
            Active = request;
            request.Offer();
        }
        catch (Exception ex) { Entry.Error(ex); Active?.Fail("Invalid save"); UI.Notice("Unable to start / 无法发起回溯"); }
    }

    private static void Tick()
    {
        try
        {
            while (Inbox.TryDequeue(out var item))
            {
                var m = item.message;
                if (!Guid.TryParseExact(m.Id,"N",out _)) continue;
                if (Net is INetClientGameService client && item.sender == client.NetClient!.HostNetId &&
                    m.Kind == Kind.Offer && Active == null)
                {
                    if (!Enum.IsDefined(m.Restore) || m.Destination?.Length != 64 ||
                        !CanRequestRewind() || UI.Busy || m.Total != RunManager.Instance.RunLobby!.PlayerIds.Count())
                    {
                        client.SendMessage(new RewindMessage { Id=m.Id, Kind=Kind.Abort, Text="Not ready" });
                        continue;
                    }
                    Active = Rewind.Join(client, m);
                    Active.ShowVote();
                }
                else Active?.Receive(m,item.sender);
            }
            Active?.Tick();
        }
        catch (Exception e) { Entry.Error(e); Active?.Fail("Protocol error / 通信异常"); }
    }
    internal static void End(Rewind request)
    {
        if (Active == request) { Active = null; UI.Close(); }
    }
}

internal sealed class Rewind
{
    private readonly INetGameService net;
    private readonly ulong[] players;
    private readonly ulong host;
    private readonly string id, description;
    private readonly Consensus? votes;
    private readonly Checkpoint? point;
    private readonly RestoreKind kind;
    private string? destination;
    private Checkpoint? back;
    private readonly RunState origin;
    private readonly int originFloor;
    private readonly int originAct;
    private readonly long originStart;
    private readonly int profile;
    private readonly long started = Environment.TickCount64;
    private long deadline;
    private Step stage;
    private Step released;
    private bool agreed, executing;
    private bool interrupted;
    private string? failure;
    private SerializableRun? target;
    private RunState? prepared;
    private SerializableRun? recovery;
    private string? loadedDigest;
    private readonly Dictionary<ulong,string> reports = new();
    private int count = 1;
    private bool Host => votes != null;

    private Rewind(INetGameService net, string id, string description, Checkpoint? point, RestoreKind kind)
    {
        this.net = net;
        this.id = id;
        this.description = description;
        this.point = point;
        this.kind = kind;
        origin = RunManager.Instance.DebugOnlyGetState()!;
        originFloor = origin.TotalFloor;
        originAct = origin.CurrentActIndex;
        profile = SaveManager.Instance.CurrentProfileId;
        originStart = Saves.StartTime;
        players = origin.Players.Select(p=>p.NetId).OrderBy(x=>x).ToArray();
        host = net is INetClientGameService client ? client.NetClient!.HostNetId : net.NetId;
        if (!players.Contains(host) || !players.Contains(net.NetId)) throw new InvalidDataException("Roster");
        if (point != null) { votes = new Consensus(id,players,host); agreed = true; }
        deadline = started + 30000;
    }

    public static Rewind Start(INetGameService net, Checkpoint p, RestoreKind kind)
    {
        var r = new Rewind(net, Guid.NewGuid().ToString("N"), UI.RestoreDescription(p,kind),p,kind);
        r.target = Saves.Target(p,kind);
        r.destination = Summary(r.target);
        r.Validate(r.target);
        return r;
    }
    public static Rewind Join(INetGameService net, RewindMessage m) =>
        new(net,m.Id,m.Text,null,m.Restore) { destination=m.Destination };

    private RewindMessage Msg(Kind kind, Step? step=null) => new()
        {Id=id, Kind=kind, Restore=this.kind, Step=step ?? stage, Count=count, Total=players.Length, Text=""};

    private void Send(RewindMessage message)
    {
        if (!Host) net.SendMessage(message);
        else foreach (var player in players) if (player != host) net.SendMessage(message,player);
    }

    public void Offer()
    {
        var m = Msg(Kind.Offer);
        m.Text = description;
        m.Destination = destination;
        Send(m);
        ShowVote();
    }

    public void ShowVote() => UI.Vote(host, description, Host, agreed, () =>
    {
        if (stage != Step.Vote || agreed || failure != null) return;
        if (!Session.CanRequestRewind()) { Fail("Not ready / 尚未就绪"); return; }
        agreed = true;
        Send(Msg(Kind.Ack));
        ShowVote();
    }, () => Fail("Cancelled / 已取消"));

    public void Fail(string reason)
    {
        if (failure != null) return;
        failure = reason;
        try { if (net.IsConnected) Send(Msg(Kind.Abort)); }
        catch (Exception ex) { Entry.Error(ex); }
        Entry.Info("Stopped: " + reason);
    }

    public void Receive(RewindMessage m, ulong sender)
    {
        if (failure != null || m.Id != id || !players.Contains(sender) || sender == net.NetId) return;
        if (!Host && sender != host) return;
        if (m.Kind == Kind.Abort) { Fail("Cancelled by a participant / 玩家取消或未就绪"); return; }
        if (m.Restore != kind) { Fail("Restore mode changed / 恢复方式已变更"); return; }
        if (Host)
        {
            if (m.Kind != Kind.Ack || !votes!.Record(m.Id,sender,m.Step,true)) return;
            if (m.Step == Step.Transfer && (target == null || m.Text != Summary(target))) { Fail("Save mismatch / 存档不一致"); return; }
            if (m.Step == Step.Loaded) reports[sender] = m.Text;
            if (m.Step == Step.Vote) { count = votes.Count; Send(Msg(Kind.Progress)); }
            return;
        }
        if (m.Kind == Kind.Progress && stage == Step.Vote) count = m.Count;
        if (m.Kind == Kind.Prepare && stage == Step.Vote && agreed)
        {
            target = m.Save!;
            Validate(target);
            stage = Step.Transfer;
            deadline = Environment.TickCount64 + 30000;
            UI.Readying(null);
        }
        if (m.Kind == Kind.Proceed && m.Step == stage && stage >= Step.Transfer && prepared != null)
            released = stage + 1;
    }

    // Clients timestamp a new run locally. Only the owner compares the original timestamp.
    private void Validate(SerializableRun save)
    {
        Saves.Validate(save, origin, Host ? originStart : null,kind);
        if (Summary(save) != destination) throw new InvalidDataException("Destination changed after offer");
    }

    private static string Summary(SerializableRun s)
    {
        var data = new
        {
            id = Saves.Identity(s), act = s.CurrentActIndex, actId = s.Acts[s.CurrentActIndex].Id?.ToString(),
            phase = s.PreFinishedRoom?.RoomType, layout = ActHistory.Layout(s),
            nodes = s.VisitedMapCoords.Select(c=>new {c.col,c.row}),
            rng = s.SerializableRng.Rngs.OrderBy(x=>x.Key).Select(x=>new {x.Key,x.Value.counter}),
            players = s.Players.Select(p=>new {
                p.NetId,p.CurrentHp,p.MaxHp,p.Gold,
                deck=p.Deck.Select(c=>new {id=c.Id?.ToString(),c.CurrentUpgradeLevel}),
                relics=p.Relics.Select(r=>r.Id?.ToString()),
                potions=p.Potions.Select(q=>new {id=q.Id?.ToString(),q.SlotIndex})
            })
        };
        return Convert.ToHexString(SHA256.HashData(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(data)));
    }

    public void Tick()
    {
        var now = Environment.TickCount64;
        if (!net.IsConnected || now >= deadline) Fail("Timeout or disconnect / 超时或断线");
        if (Host && failure == null && net is INetHostGameService server &&
            !votes!.Valid(server.ConnectedPeers.Select(p=>p.peerId).Append(host),now,deadline))
            Fail("Party changed / 玩家发生变化");
        if (failure != null)
        {
            if (!executing) { Session.End(this); UI.Notice(failure); }
            else if (!interrupted && net.IsConnected)
            {
                // A native wait may be blocked on a peer that already failed.
                interrupted = true;
                net.Disconnect(MegaCrit.Sts2.Core.Entities.Multiplayer.NetError.InternalError,true);
            }
            return;
        }
        if (executing) return;
        bool sameRoom = RunManager.Instance.DebugOnlyGetState()==origin && origin.TotalFloor==originFloor &&
            origin.CurrentActIndex==originAct && SaveManager.Instance.CurrentProfileId==profile &&
            ReferenceEquals(net, Session.Net);
        if (!sameRoom || !Session.CanRequestRewind())
        { Fail("Run changed / 游戏状态已变化"); return; }

        if (stage == Step.Vote)
        {
            UI.Progress(count, players.Length, (int)((deadline-now+999)/1000));
            if (!Host || !votes!.All) return;
            votes.Advance();
            stage = Step.Transfer;
            deadline = now + 30000;
            UI.Readying(() => Fail("Cancelled / 已取消"));
            target = Saves.Target(point!,kind);
            Validate(target);
            var data = Msg(Kind.Prepare);
            data.Save = target;
            Send(data);
        }
        if (stage != Step.Transfer) return;

        // Every peer must validate the snapshot before anyone interrupts the old fight.
        var status = RewindGate.Poll(Session.ExecutionStatus(), sameRoom, failure != null, now, deadline);
        if (status == Readiness.Invalid || (prepared != null && status != Readiness.Ready))
        { Fail("Room changed during preparation / 准备期间房间状态已变化"); return; }
        if (status == Readiness.Waiting) return;
        if (prepared == null)
        {
            Validate(target!);
            prepared = RunState.FromSerializable(target!);
            if (Host) votes!.Record(id,host,stage,true);
            else
            {
                var ack = Msg(Kind.Ack);
                ack.Text = Summary(target!);
                Send(ack);
            }
        }
        if (Host && votes!.All)
        {
            recovery = Saves.Backup(target!, origin, host);
            back = Saves.ReturnOrigin(origin);
            ReleaseHost();
        }
        if (released == Step.Detached)
        {
            UI.Wait();
            executing = true;
            Saves.Switching = true;
            _ = Execute();
        }
    }

    private void ReleaseHost()
    {
        var m = Msg(Kind.Proceed);
        votes!.Advance();
        released = votes.Stage;
        Send(m);
    }

    private async Task Barrier(Step next)
    {
        stage = next;
        deadline = Environment.TickCount64 + 45000;
        if (Host) votes!.Record(id,host,stage,true);
        else
        {
            var msg = Msg(Kind.Ack);
            msg.Text = loadedDigest ?? "";
            Send(msg);
        }
        while (released <= stage)
        {
            if (failure != null || Environment.TickCount64 >= deadline) throw new IOException(failure ?? "Timeout");
            if (Host && votes!.All)
            {
                if (stage == Step.Loaded)
                {
                    if (reports.Count != players.Length-1 || reports.Values.Any(s=>s!=loadedDigest))
                        throw new InvalidDataException("Loaded states diverged");
                    // Persist the branch before releasing the clients back to play.
                    if (profile != SaveManager.Instance.CurrentProfileId)
                        throw new InvalidOperationException("Profile changed");
                    Saves.Current!.CommitRestore(point!,kind,back,() =>
                    {
                        ReleaseHost();
                        if (!net.IsConnected || failure != null) throw new IOException("Failed final release");
                    });
                }
                else ReleaseHost();
                break;
            }
            await Task.Delay(16);
        }
    }

    private async Task Execute()
    {
        try
        {
            deadline = Environment.TickCount64 + 45000;
            await Reload.Apply(net,target!,prepared!,Barrier,() => failure != null);
            loadedDigest = Summary(Reload.Verify(prepared!,target!));
            await Barrier(Step.Loaded);
            Entry.Info("Rewind completed");
        }
        catch (Exception ex)
        {
            Entry.Error(ex);
            Fail("Load failed / 读档失败");
            await Reload.Recover(net,recovery,profile,host);
        }
        finally
        {
            Saves.Switching = false;
            Session.End(this);
            if (failure != null) UI.Notice(failure);
        }
    }
}
