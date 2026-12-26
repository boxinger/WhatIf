namespace WhatIf;

// A request is reversible. No task, queue or combat is cancelled while waiting.
internal enum Readiness { Invalid, Waiting, Ready }

internal readonly record struct RoomStatus(
    bool Saving = false, bool Queued = false, bool Executing = false,
    bool Starting = false, bool Ending = false, bool InCombat = false, bool Synchronizing = false)
{
    internal Readiness Check()
    {
        // Only a live fight has interruptible combat waits. Keep shop/event actions intact.
        if (Ending) return Readiness.Invalid;
        if (Saving || Starting || Synchronizing || (!InCombat && (Queued || Executing))) return Readiness.Waiting;
        return Readiness.Ready;
    }
}

internal static class RewindGate
{
    internal static Readiness Poll(Readiness status, bool sameRoom, bool cancelled, long now, long deadline)
    {
        if (!sameRoom || cancelled || now >= deadline) return Readiness.Invalid;
        return status;
    }
}
