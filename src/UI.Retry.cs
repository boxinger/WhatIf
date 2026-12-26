using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;

namespace WhatIf;

internal sealed record RetryContext(NGameOverScreen Screen, RunState State, Archive Archive, int Profile)
{
    internal bool Available() => UnavailableReason() == null;

    internal string? UnavailableReason()
    {
        var rm = RunManager.Instance;
        var manager = SaveManager.Instance;
        if (Saves.Switching || Session.Active != null) return "restore already in progress";
        if (!Saves.Solo || !Saves.CanManage) return "not a save-enabled solo run";
        if (State != rm.DebugOnlyGetState()) return "run changed";
        if (!Retry.Supports(State.GameMode,State.Players.Count,rm.DailyTime != null)) return "unsupported mode";
        if (!rm.HasRunEnded || !rm.IsGameOver) return "defeat not settled";
        if (rm.IsAbandoned || rm.IsCleaningUp) return "abandoned or cleaning up";
        if (rm.History is not { Win:false } history) return "no defeat history";
        if (history.StartTime != Saves.StartTime) return "history belongs to another attempt";
        if (Archive != Saves.Current || Archive.Index.Head == null) return "no current checkpoint";
        if (Profile != manager.CurrentProfileId || !Archive.OwnsSlot(Saves.CurrentSlot())) return "profile changed";
        if (manager.HasRunSave) return "resumable save exists";
        if (manager.CurrentRunSaveTask is { IsCompleted:false }) return "save pending";
        if (!GodotObject.IsInstanceValid(Screen) || !Screen.IsInsideTree() || !Screen.IsVisibleInTree() ||
            Screen.IsQueuedForDeletion()) return "summary not visible";
        if (NOverlayStack.Instance?.Peek() != Screen) return "summary is not the top overlay";
        if (!Screen.GetNode<NClickableControl>("%MainMenuButton").IsEnabled) return "Main Menu disabled";
        if (NGame.Instance?.Transition.InTransition != false) return "scene transition";
        return null;
    }

    internal void Dismiss()
    {
        var stack = NOverlayStack.Instance;
        if (stack?.Peek() != Screen) throw new InvalidOperationException("Defeat screen changed");
        stack.Remove(Screen);
    }
}

internal static partial class UI
{
    private static string RetryTitle => T("Retry from Node","从节点重试");
    private static string RetryWarning => T("Your defeat stays in run history.\nLoading starts a new attempt.",
        "本次失败将保留在战绩中。\n加载存档后将开始新的尝试。");

    internal static void LoadingRetry() =>
        LabelOf(Window(RetryTitle),T("Loading the saved node…","正在加载节点存档……"),20,Mint);

    private static Rect2 RetryRect(Rect2 menu) =>
        new(menu.Position - new Vector2(0,menu.Size.Y + 16),menu.Size);

    private static void StyleRetry(Button button)
    {
        // The shared scene contains the artwork and MegaLabel. The game attaches
        // Main Menu's hotkey and movement script separately in the summary scene.
        const string path = "res://scenes/screens/game_over_screen/game_over_button.tscn";
        var skin = ResourceLoader.Load<PackedScene>(path)?.Instantiate<Control>();
        if (skin == null) { Entry.Info("Retry using fallback style: native button unavailable"); return; }
        var label = skin.GetNodeOrNull<MegaLabel>("Label");
        var image = skin.GetNodeOrNull<TextureRect>("Image");
        if (label == null || image?.Material is not ShaderMaterial hsv)
        {
            skin.Free();
            Entry.Info("Retry using fallback style: native button layout changed");
            return;
        }
        skin.GetNodeOrNull<Control>("HotkeyIcon")?.Free();
        skin.MouseFilter = image.MouseFilter = label.MouseFilter = Control.MouseFilterEnum.Ignore;
        button.AddChild(skin);
        skin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        label.SetTextAutoSize(RetryTitle);
        button.Text = "";
        var empty = new StyleBoxEmpty();
        foreach (var state in new[]{"normal","hover","pressed","focus","disabled"})
            button.AddThemeStyleboxOverride(state,empty);

        // Animate only this scene's local material and artwork, keeping the hit box fixed.
        Tween? tween = null;
        void Highlight(bool active)
        {
            tween?.Kill();
            tween = skin.CreateTween().SetParallel().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            double duration = active ? 0.05 : 1.0;
            tween.TweenProperty(skin,"scale",Vector2.One * (active ? 1.1f : 1f),duration);
            tween.TweenProperty(hsv,"shader_parameter/s",active ? 1.2f : 1f,duration);
            tween.TweenProperty(hsv,"shader_parameter/v",active ? 1.4f : 1f,duration);
        }
        button.MouseEntered += () => Highlight(true);
        button.MouseExited += () => Highlight(false);
        button.FocusEntered += () => Highlight(true);
        button.FocusExited += () => Highlight(false);
        button.ButtonDown += () => Highlight(false);
    }

    [HarmonyPatch(typeof(NGameOverScreen),"AnimateRunSummary")]
    private static class Defeat
    {
        static void Postfix(NGameOverScreen __instance, Task __result)
        {
            if (!Saves.Solo) return;
            if (Saves.Current is not { } archive || RunManager.Instance.DebugOnlyGetState() is not { } state)
            {
                Entry.Info("Retry skipped: no archive or run state");
                return;
            }
            _ = Offer(__result,new(__instance,state,archive,SaveManager.Instance.CurrentProfileId));
        }

        private static async Task Offer(Task summary, RetryContext context)
        {
            try
            {
                await summary;
                var screen = context.Screen;
                if (context.UnavailableReason() is string reason)
                {
                    Entry.Info("Retry skipped: " + reason);
                    return;
                }
                var native = screen.GetNode<Control>("%MainMenuButton");
                var parent = native.GetParent();
                if (parent.HasNode("WhatIfRetry")) return;
                face ??= native.FindChildren("*","Label",true,false).OfType<Label>().FirstOrDefault()?.GetThemeFont("font");
                var button = Btn(parent,RetryTitle,()=>OpenMap(context),true);
                button.Name = "WhatIfRetry";
                button.TooltipText = RetryWarning;
                // Both controls share the native UI's coordinate space, including screen shake.
                // Main Menu can shift sideways when another summary action is available.
                void Align()
                {
                    var rect = RetryRect(native.GetRect());
                    button.Size = rect.Size;
                    button.Position = rect.Position;
                }
                native.ItemRectChanged += Align;
                Align();
                StyleRetry(button);
                Entry.Info($"Retry added above Main Menu: retry={button.GetRect()}, menu={native.GetRect()}");
                screen.TreeExiting += () => { if (selecting && !Saves.Switching) Close(); };
            }
            catch (Exception ex) { Entry.Error(ex); }
        }
    }
}
