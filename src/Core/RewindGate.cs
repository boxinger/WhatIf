namespace NodeRewind;

// A request is reversible. No task, queue or combat is cancelled while waiting.
internal enum Readiness { Invalid, Waiting, Ready }

internal readonly record struct RoomStatus(
    bool Saving = false, bool Queued = false, bool Executing = false,
    bool Starting = false, bool Ending = false, bool InCombat = false, bool PlayerTurn = false,
    bool EnemyActing = false, bool EndingTurn = false, bool ResolvingEffect = false)
{
    internal Readiness Check()
    {
        if (Saving || Queued || Executing || Starting || Ending ||
            (InCombat && (!PlayerTurn || EnemyActing || EndingTurn || ResolvingEffect)))
            return Readiness.Waiting;
        return Readiness.Ready;
    }
}

// Require consecutive idle frames to avoid gaps between actions in a turn.
internal sealed class RewindGate
{
    private bool idleLastFrame;
    internal Readiness Poll(Readiness status, bool sameRoom, bool cancelled, long now, long deadline)
    {
        if (!sameRoom || cancelled || now >= deadline || status == Readiness.Invalid)
            return Readiness.Invalid;
        bool ready = idleLastFrame && status == Readiness.Ready;
        idleLastFrame = status == Readiness.Ready;
        return ready ? Readiness.Ready : Readiness.Waiting;
    }
}
