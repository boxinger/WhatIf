using WhatIf;
using static Checks;

internal static class RewindGateChecks
{
    internal static void Run()
    {
        var room = new RoomStatus();
        var fight = room with { InCombat=true, Queued=true, Executing=true };
        Check(room.Check()==Readiness.Ready, "unfinished room requires no forced save");
        Check(RewindGate.Poll(fight.Check(),true,false,10,30)==Readiness.Ready,
            "busy combat can rewind on the first check without turn or idle frames");
        Check((room with {Queued=true}).Check()==Readiness.Waiting &&
              (room with {Executing=true}).Check()==Readiness.Waiting,
            "shop and event actions still finish before cleanup");
        Check((fight with {Saving=true}).Check()==Readiness.Waiting,"combat waits for the native write");
        Check((fight with {Starting=true}).Check()==Readiness.Waiting,"combat setup blocks interruption");
        Check((fight with {Ending=true}).Check()==Readiness.Invalid,"settlement invalidates a pending rewind");
        Check((fight with {Synchronizing=true}).Check()==Readiness.Waiting,"network sync blocks interruption");
        Check(RewindGate.Poll(fight.Check(),true,true,10,30)==Readiness.Invalid,"cancel wins before commit");
        Check(RewindGate.Poll(fight.Check(),false,false,10,30)==Readiness.Invalid,"room or profile change aborts");
        Check(RewindGate.Poll(fight.Check(),true,false,30,30)==Readiness.Invalid,"timeout wins over readiness");
        Check(RewindGate.Poll(Readiness.Invalid,true,false,10,30)==Readiness.Invalid,"invalid run cannot commit");

        var declined = new Consensus("no",new ulong[]{1,2},1);
        declined.Record("no",2,Step.Vote,false);
        Check(declined.Stage==Step.Cancelled && !declined.All,"a veto prevents combat interruption");
        var votes = new Consensus("fight",new ulong[]{1,2},1);
        votes.Record("fight",2,Step.Vote,true);
        votes.Advance();
        void Poll(ulong player, RoomStatus status)
        {
            if (RewindGate.Poll(status.Check(),true,false,10,30)==Readiness.Ready)
                votes.Record("fight",player,Step.Transfer,true);
        }
        Poll(1,fight);
        Poll(2,fight with {Synchronizing=true});
        Check(!votes.All && votes.Count==1,"unanimous vote cannot bypass a peer's pending sync");
        Poll(2,fight);
        Check(votes.All,"each peer can prepare during action resolution once sync finishes");
    }
}
