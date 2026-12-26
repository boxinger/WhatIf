using System.Runtime.CompilerServices;
using System.Threading;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace WhatIf;

internal static class CombatInterrupt
{
    // A restored fight has a distinct CombatState even when reloading the same node.
    // Weak keys let ordinary combat exits release their registrations without a global reset.
    private static readonly ConditionalWeakTable<CombatState,CancellationTokenSource> waits = new();
    private static readonly ConditionalWeakTable<NPlayerHand,object> retiredHands = new();

    [HarmonyPatch(typeof(Cmd), "WaitInternal")]
    private static class TimedWait
    {
        // Wrap the result, including a task supplied by a QuickSL prefix. Don't replace the
        // native timer, suppress other patches, or change the caller's cancellation token.
        static void Postfix(ref Task __result)
        {
            if (__result is not { IsCompleted:false }) return;
            var manager = CombatManager.Instance;
            if (manager.IsInProgress && manager.DebugOnlyGetState() is { } fight)
                __result = __result.WaitAsync(waits.GetOrCreateValue(fight).Token);
        }
    }

    // Only called after committing to teardown, never during a vote or save preparation.
    internal static void CancelCurrent()
    {
        var manager = CombatManager.Instance;
        if (!manager.IsInProgress || manager.DebugOnlyGetState() is not { } fight) return;
        if (NPlayerHand.Instance is { } hand) retiredHands.GetOrCreateValue(hand);
        waits.GetOrCreateValue(fight).Cancel();
    }

    [HarmonyPatch(typeof(NPlayerHand), "OnHolderUnfocused")]
    private static class HandFocus
    {
        // Unfocus can be delivered after the old hand leaves the scene. Its handler
        // would notify the new run's hover tracker and refresh a detached container.
        static bool Prefix(NPlayerHand __instance) => !retiredHands.TryGetValue(__instance,out _);
    }
}
