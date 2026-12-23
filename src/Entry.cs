global using System;
global using System.Collections.Generic;
global using System.IO;
global using System.Linq;
global using System.Threading.Tasks;
global using HarmonyLib;
global using MegaCrit.Sts2.Core.Runs;
global using MegaCrit.Sts2.Core.Saves;
global using MegaCrit.Sts2.Core.Multiplayer.Game;
global using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Logging;

#if OFFLINE
[assembly: System.Reflection.AssemblyVersion("0.5.0.0")]
[assembly: System.Reflection.AssemblyTitle(WhatIf.Entry.DisplayName)]
[assembly: System.Reflection.AssemblyCompany("boxing")]
[assembly: System.Reflection.AssemblyProduct(WhatIf.Entry.DisplayName)]
#endif

namespace WhatIf;

[ModInitializer(nameof(Initialize))]
public static class Entry
{
    internal const string DisplayName = "WhatIf";
    private static bool loaded;
    public static void Initialize()
    {
        if (loaded) return;
        var harmony = new Harmony("WhatIf");
        try
        {
            if (AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "NodeRewind") ||
                File.Exists(Path.Combine(Path.GetDirectoryName(typeof(Entry).Assembly.Location) ?? "",
                    "..", "NodeRewind", "NodeRewind.json")))
            {
                Info("Old NodeRewind installation detected. Move it outside mods and restart to enable WhatIf.");
                return;
            }
            var location = Path.GetDirectoryName(typeof(RunManager).Assembly.Location);
            if (string.IsNullOrEmpty(location)) throw new IOException("Unknown game directory");
            using var release = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(
                Path.Combine(location,"..","release_info.json")));
            if (release.RootElement.GetProperty("version").GetString() != Saves.Version)
            {
                Info("Unsupported game version. Rewind is disabled.");
                return;
            }
            harmony.PatchAll(typeof(Entry).Assembly);
            loaded = true;
            Info($"Loaded {typeof(Entry).Assembly.GetName().Version?.ToString(3)}");
        }
        catch (Exception ex)
        {
            harmony.UnpatchAll(harmony.Id);
            Error(ex);
        }
    }

    internal static void Info(string text) => Log.Info($"[{DisplayName}] " + text);
    internal static void Error(Exception ex) => Log.Error($"[{DisplayName}] " + ex);
}
