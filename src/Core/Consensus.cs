using System;
using System.Collections.Generic;
using System.Linq;

namespace NodeRewind;

internal enum Step : byte { Vote, Transfer, Detached, Setup, Loaded, Complete, Cancelled }

// Only the host owns this ledger. Acknowledgements are scoped to a single step.
internal sealed class Consensus
{
    private readonly HashSet<ulong> players;
    private readonly HashSet<ulong> yes = new();
    public readonly string Id;
    public Step Stage { get; private set; }
    public int Count => yes.Count;
    public int Total => players.Count;
    public bool All => Count == Total;
    public Consensus(string id, IEnumerable<ulong> participants, ulong host)
    {
        players = new(participants);
        if (players.Count < 2 || !players.Contains(host)) throw new ArgumentException("Invalid participants");
        Id = id;
        yes.Add(host);
    }

    public bool Record(string id, ulong player, Step step, bool result)
    {
        if (Id != id || Stage != step || Stage >= Step.Complete || !players.Contains(player)) return false;
        if (!result) { Stage = Step.Cancelled; return true; }
        return yes.Add(player);
    }
    public void Advance()
    {
        if (!All || Stage >= Step.Complete) throw new InvalidOperationException("Not all players are ready");
        Stage++;
        yes.Clear();
    }
    public bool Valid(IEnumerable<ulong> online, long now, long deadline)
    {
        if (now >= deadline || !players.SetEquals(online)) Stage = Step.Cancelled;
        return Stage < Step.Complete;
    }
}
