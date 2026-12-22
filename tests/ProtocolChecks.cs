using NodeRewind;
using static Checks;
static class ProtocolChecks
{
    public static void Run()
    {
        ulong[] peers = {1,2,3};
        Consensus New() => new("id", peers, 1);
        var c = New();
        Check(c.Count == 1 && !c.All, "host accepts once");
        Check(!c.Record("stale",2,Step.Vote,true) && !c.Record("id",4,Step.Vote,true), "ignore stale or foreign vote");
        Check(c.Record("id",2,Step.Vote,true) && !c.Record("id",2,Step.Vote,true) && !c.All,"duplicate votes");
        c.Record("id",3,Step.Vote,false);
        Check(c.Stage == Step.Cancelled && !c.Record("id",3,Step.Vote,true),"veto is final");
        Check(!New().Valid(peers,30,30),"deadline");
        Check(!New().Valid(new ulong[]{1,2},1,30),"disconnect");
        Check(!New().Valid(new ulong[]{1,2,4},1,30),"changed roster");
        c = New();
        foreach (var p in peers) c.Record("id",p,Step.Vote,true);
        c.Advance();
        Check(!c.Record("id",2,Step.Vote,true) && c.Count==0,"barrier rejects late acknowledgement");
        for (int i=1;i<=4;i++)
        {
            foreach (var p in peers) c.Record("id",p,(Step)i,true);
            c.Advance();
        }
        Check(c.Stage==Step.Complete,"all barriers complete in order");
    }
}
