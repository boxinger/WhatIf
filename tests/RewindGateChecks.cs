using NodeRewind;
using static Checks;

static class RewindGateChecks
{
    internal static void Run()
    {
        var room = new RoomStatus();
        var turn = room with { InCombat=true, PlayerTurn=true };
        Check(room.Check()==Readiness.Ready, "unfinished noncombat room needs no travel permission or completion save");
        Check(turn.Check()==Readiness.Ready, "idle player turn allows interrupting a living combat");
        Check((turn with {PlayerTurn=false}).Check()==Readiness.Waiting, "no load outside player turn");
        Check((turn with {EnemyActing=true}).Check()==Readiness.Waiting, "enemy animation delays cleanup");
        Check((turn with {EndingTurn=true}).Check()==Readiness.Waiting, "end of turn delays cleanup");
        Check((turn with {ResolvingEffect=true}).Check()==Readiness.Waiting, "card and potion effects delay cleanup");
        Check((room with {Starting=true}).Check()==Readiness.Waiting &&
              (turn with {Ending=true}).Check()==Readiness.Waiting, "combat setup and settlement delay cleanup");
        Check((room with {Saving=true}).Check()==Readiness.Waiting, "existing native write must finish");
        Check((room with {Queued=true}).Check()==Readiness.Waiting &&
              (turn with {Executing=true}).Check()==Readiness.Waiting, "queue and executor independently block cleanup");

        var gate = new RewindGate();
        Readiness Frame(RoomStatus s, bool same=true, bool cancel=false, long now=10) =>
            gate.Poll(s.Check(),same,cancel,now,30);
        Check(Frame(turn)==Readiness.Waiting && Frame(turn with {Executing=true})==Readiness.Waiting &&
              Frame(turn)==Readiness.Waiting && Frame(turn)==Readiness.Ready,
              "an idle gap inside an action chain cannot release the rewind");
        Check(Frame(turn,cancel:true)==Readiness.Invalid,"cancel wins even on the commit frame");
        Check(Frame(turn,same:false)==Readiness.Invalid,"new room or profile invalidates pending request");
        Check(Frame(turn,now:30)==Readiness.Invalid,"timeout wins over readiness");
        Check(gate.Poll(Readiness.Invalid,true,false,10,30)==Readiness.Invalid,"invalid run overrides previous readiness");

        var votes = new Consensus("fight", new ulong[]{1,2}, 1);
        votes.Record("fight",2,Step.Vote,true);
        votes.Advance();
        var host = new RewindGate();
        var guest = new RewindGate();
        void Poll(ulong player, RewindGate gate, RoomStatus s)
        {
            if (gate.Poll(s.Check(),true,false,10,30)==Readiness.Ready)
                votes.Record("fight",player,Step.Transfer,true);
        }
        Poll(1,host,turn);
        Poll(1,host,turn);
        Poll(2,guest,turn with {ResolvingEffect=true});
        Poll(2,guest,turn);
        Check(!votes.All && votes.Count==1, "unanimous vote cannot interrupt a busy peer");
        Poll(2,guest,turn);
        Check(votes.All, "all peers ready after the last effect finishes");
    }
}
