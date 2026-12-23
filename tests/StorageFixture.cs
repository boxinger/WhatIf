using System;
using System.IO;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;

// Offline only. Use the installed game's real ModStorage in a fresh temporary
// root. Only Godot path redaction and logging require a live engine.
internal sealed class StorageFixture : IDisposable
{
    private readonly Harmony hooks = new("WhatIf.storage-tests");
    private readonly string root;
    internal ModStorage Storage { get; }

    internal StorageFixture(string root)
    {
        this.root = root;
        hooks.Patch(AccessTools.Method(typeof(ModStorage), "PathsToHide"),
            prefix: new HarmonyMethod(typeof(StorageFixture), nameof(NoGodotPaths)));
        // Refuse logs through Godot and returns false. Keep the same failure result.
        hooks.Patch(AccessTools.Method(typeof(ModStorage), "Refuse"),
            prefix: new HarmonyMethod(typeof(StorageFixture), nameof(NoGodotLog)));
        hooks.Patch(AccessTools.Method(typeof(MegaCrit.Sts2.Core.Logging.Log), "Warn"),
            prefix: new HarmonyMethod(typeof(StorageFixture), nameof(NoGodotLog)));
        Storage = Reopen();
    }

    internal ModStorage Reopen() => (ModStorage)Activator.CreateInstance(typeof(ModStorage),
        BindingFlags.NonPublic | BindingFlags.Instance, null,
        new object[] {"WhatIf", root, Path.Combine(root,"storage")}, null)!;

    internal string Local(string key) => Path.Combine(root,"storage","data",key);
    private static bool NoGodotPaths(ref (string,string)[] __result) { __result=[]; return false; }
    private static bool NoGodotLog() => false;
    public void Dispose() => hooks.UnpatchAll(hooks.Id);
}
