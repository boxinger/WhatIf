using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Multiplayer;
using static Checks;

internal static class CombatInterruptChecks
{
    private static Task supplied = Task.CompletedTask;

    // Model a QuickSL-style prefix. No timer or Godot engine runs in these checks.
    private static bool ReplaceTimer(ref Task __result)
    {
        __result = supplied;
        return false;
    }

    internal static void Run(Assembly mod, IEnumerable<MethodBase> methods)
    {
        var timer = AccessTools.Method(typeof(Cmd),"WaitInternal");
        Check(methods.Contains(timer) && methods.Any(m=>m.DeclaringType?.Name=="NPlayerHand" &&
            m.Name=="OnHolderUnfocused"),"combat timer and old hand guards installed");
        var pending = AccessTools.Method(mod.GetType("WhatIf.Session",true)!,"SyncPending")
            .CreateDelegate<Func<CombatStateSynchronizer,bool>>();
        var sync = (CombatStateSynchronizer)RuntimeHelpers.GetUninitializedObject(typeof(CombatStateSynchronizer));
        var source = new TaskCompletionSource();
        Check(!pending(sync),"no combat synchronization requested");
        AccessTools.Field(typeof(CombatStateSynchronizer),"_syncCompletionSource").SetValue(sync,source);
        Check(pending(sync),"pending native sync detected without applying its state");
        source.SetResult();
        Check(!pending(sync),"completed synchronization releases the gate");

        var manager = CombatManager.Instance;
        var field = AccessTools.Field(typeof(CombatManager),"_turnState");
        var original = field.GetValue(manager);
        void BeginCombat()
        {
            var state = RuntimeHelpers.GetUninitializedObject(typeof(CombatState));
            var turn = Activator.CreateInstance(field.FieldType,state)!;
            AccessTools.Property(field.FieldType,"IsInProgress").SetValue(turn,true);
            field.SetValue(manager,turn);
        }
        var cancel = AccessTools.Method(mod.GetType("WhatIf.CombatInterrupt",true)!,"CancelCurrent")
            .CreateDelegate<Action>();
        Task Wait(Task task)
        {
            supplied = task;
            return (Task)timer.Invoke(null,new object?[]{null,CancellationToken.None})!;
        }
        var other = new Harmony("WhatIf.test.wait-provider");
        try
        {
            other.Patch(timer,prefix:new HarmonyMethod(typeof(CombatInterruptChecks),nameof(ReplaceTimer)));
            var underlying = new TaskCompletionSource();
            Check(ReferenceEquals(Wait(underlying.Task),underlying.Task),"out-of-combat timers left alone");
            BeginCombat();
            var first = Wait(underlying.Task);
            var second = Wait(underlying.Task);
            int damage = 0;
            async Task Attack()
            {
                await Wait(underlying.Task);
                damage += 20;
            }
            var oldAttack = Attack();
            Check(!first.IsCompleted && !second.IsCompleted,"normal gameplay leaves timers pending");
            cancel();
            Check(first.IsCanceled && second.IsCanceled && !underlying.Task.IsCompleted,
                "commit cancels old waits without cancelling another mod's task");
            Check(Wait(underlying.Task).IsCanceled,"late wait from the retired fight is cancelled");
            BeginCombat();
            var next = Wait(underlying.Task);
            var newAttack = Attack();
            Check(!next.IsCompleted,"new combat has an independent wait");
            underlying.SetResult();
            newAttack.GetAwaiter().GetResult();
            try { oldAttack.GetAwaiter().GetResult(); }
            catch (OperationCanceledException) { }
            Check(oldAttack.IsCanceled && damage==20,"only the new fight resolves damage after the shared timer fires");
            Check(next.IsCompletedSuccessfully && first.IsCanceled,"timer completion cannot resume old combat");
            var cancelled = new TaskCompletionSource();
            var wrapped = Wait(cancelled.Task);
            cancelled.SetCanceled();
            Check(wrapped.IsCanceled,"native or other-mod cancellation still propagates");
        }
        finally
        {
            other.UnpatchAll(other.Id);
            field.SetValue(manager,original);
            supplied = Task.CompletedTask;
        }
    }
}
