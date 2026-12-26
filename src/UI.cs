using Godot;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.PauseMenu;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.addons.mega_text;

namespace WhatIf;

internal static partial class UI
{
    internal static string T(string en, string zh) =>
        LocManager.Instance?.Language is "zhs" or "zht" or "zh" or "zh_CN" ? zh : en;
    private static readonly Color Gold = new("f3cd82"), Mint = new("7ce1bc"), Ink = new("13222d");
    private static CanvasLayer? layer;
    private static Control? inputBlock;
    private static Label? status;
    private static Action? escape;
    private static Font? face;
    private static bool selecting;
    internal static bool Busy => GodotObject.IsInstanceValid(layer);

    [HarmonyPatch(typeof(NPauseMenu), "_Ready")]
    private static class Pause
    {
        static void Postfix(NPauseMenu __instance)
        {
            try
            {
                if (!Saves.CanManage) return;
                var panel = __instance.GetNode<Control>("%ButtonContainer");
                if (panel.HasNode("WhatIf")) return;
                var resume = panel.GetNode<NPauseMenuButton>("Resume");
                // No signal connections are copied from Resume.
                var duplicate = resume.Duplicate((int)Node.DuplicateFlags.Scripts);
                if (duplicate is not NPauseMenuButton button)
                {
                    duplicate?.QueueFree();
                    var fallback = Btn(panel,T("Rewind to Node","节点回溯"),OpenMap);
                    fallback.Name = "WhatIf";
                    panel.MoveChild(fallback,resume.GetIndex()+1);
                    return;
                }
                button.Name = "WhatIf";
                panel.AddChild(button);
                panel.MoveChild(button,resume.GetIndex()+1);
                var label = button.GetNode<MegaLabel>("Label");
                label.SetTextAutoSize(T("Rewind to Node","节点回溯"));
                face = label.GetThemeFont("font");
                if (panel is not Container)
                    button.Position = new Vector2(resume.Position.X, panel.GetChildren().OfType<Control>()
                        .Where(v=>v!=button && v.Visible).Max(v=>v.Position.Y+v.Size.Y)+6);
                button.Show();
                button.Enable();
                button.Released += _ => Safe(OpenMap);
                __instance.TreeExiting += () => { if (selecting && Session.Active == null) Close(); };
            }
            catch (Exception e) { Entry.Error(e); }
        }
    }

    // Never route history clicks to the game's travel/voting handler.
    [HarmonyPatch(typeof(NMapScreen), nameof(NMapScreen.OnMapPointSelectedLocally))]
    private static class MapGuard { static bool Prefix() => !Busy; }

    // The hand reads controller actions directly, outside the native hotkey manager.
    [HarmonyPatch(typeof(NPlayerHand), "_UnhandledInput")]
    private static class HandGuard { static bool Prefix() => !Busy; }

    [HarmonyPatch(typeof(NGame), "_Input")]
    private static class Input
    {
        static bool Prefix(NGame __instance, InputEvent __0)
        {
            if (!Busy) return true;
            if (__0 is InputEventKey { Pressed:true, Echo:false, Keycode:Key.Escape })
            {
                __instance.GetViewport().SetInputAsHandled();
                escape?.Invoke();
                return false;
            }
            return true;
        }
    }

    private static void Safe(Action callback)
    {
        try { callback(); }
        catch (Exception ex) { Entry.Error(ex); Notice(T("Could not open checkpoint.","无法打开检查点。")); }
    }

    internal static void Close()
    {
        if (GodotObject.IsInstanceValid(inputBlock))
            NHotkeyManager.Instance?.RemoveBlockingScreen(inputBlock!);
        inputBlock = null;
        if (Busy)
        {
            layer!.Hide();
            layer.QueueFree();
        }
        layer = null;
        status = null;
        escape = null;
        selecting = false;
    }

    private static TNode Add<TNode>(Node parent,TNode child) where TNode:Node
    {
        parent.AddChild(child);
        return child;
    }

    private static StyleBoxFlat Box(Color bg, Color edge, int pad=10)
    {
        var style = new StyleBoxFlat { BgColor=bg,BorderColor=edge };
        style.SetBorderWidthAll(2);
        style.SetCornerRadiusAll(9);
        style.SetContentMarginAll(pad);
        return style;
    }

    private static VBoxContainer Window(string? title=null,bool wide=false)
    {
        Close();
        var tree = (SceneTree)Engine.GetMainLoop();
        layer = Add(tree.Root,new CanvasLayer { Layer=110, ProcessMode=Node.ProcessModeEnum.Always });
        var dim = Add(layer,new ColorRect {Color=new Color(0.015f,0.028f,0.05f,0.84f),MouseFilter=Control.MouseFilterEnum.Stop});
        dim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        dim.GetViewport().GuiReleaseFocus();
        inputBlock = dim;
        NHotkeyManager.Instance?.AddBlockingScreen(dim);
        var center = Add(dim,new CenterContainer());
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var panel = Add(center,new PanelContainer());
        panel.AddThemeStyleboxOverride("panel",Box(Ink,new Color("b89660"),22));
        var box = Add(panel,new VBoxContainer { CustomMinimumSize=new Vector2(wide?920:530,0) });
        box.AddThemeConstantOverride("separation",14);
        LabelOf(box,title == null ? Entry.DisplayName : $"{Entry.DisplayName} · {title}",28,Gold);
        Add(box,new HSeparator());
        return box;
    }

    private static Label LabelOf(Node parent,string text,int size=19,Color? color=null)
    {
        var label = Add(parent,new Label {Text=text,HorizontalAlignment=HorizontalAlignment.Center});
        if (face!=null) label.AddThemeFontOverride("font",face);
        label.AddThemeFontSizeOverride("font_size",size);
        label.AddThemeColorOverride("font_color",color??new Color("f3eee0"));
        return label;
    }

    private static Button Btn(Node parent,string text,Action? action,bool primary=false)
    {
        var b = Add(parent,new Button {Text=text,CustomMinimumSize=new Vector2(0,44),
            SizeFlagsHorizontal=Control.SizeFlags.ExpandFill});
        if (face!=null) b.AddThemeFontOverride("font",face);
        b.AddThemeFontSizeOverride("font_size",18);
        b.AddThemeStyleboxOverride("normal",Box(new Color(primary?"235446":"243947"),primary?Mint:new Color("63808a"),7));
        b.AddThemeStyleboxOverride("hover",Box(new Color("395967"),Gold,7));
        b.AddThemeStyleboxOverride("pressed",Box(new Color("1b3239"),Mint,7));
        if (action != null) OnPress(b,action);
        return b;
    }

    private static void OnPress(Button b, Action action) =>
        b.Pressed += () => { if (b.IsInsideTree() && b.IsVisibleInTree()) Safe(action); };

    private static string Room(string name) => name switch
    {
        "Monster"=>T("Combat","战斗"), "Elite"=>T("Elite","精英"), "Boss"=>T("Boss","首领"),
        "Event"=>T("Event","事件"), "Unknown"=>T("Unknown event","未知事件"),
        "Shop"=>T("Shop","商店"), "RestSite"=>T("Rest","休息处"),
        "Treasure"=>T("Treasure","宝箱"), "Ancient"=>T("Ancient","先古之民"), _=>T("Unknown","未知")
    };
    private static string Phase(Snapshot s) => s.Phase=="Entry" ? T("Entry","进入节点") : T("After room","完成阶段");
    internal static string Describe(Snapshot s, bool retry=false)
    {
        var r = RunManager.Instance;
        var time = TimeSpan.FromSeconds(Math.Max(0,r.RunTime-s.Seconds));
        return T($"Act {s.Act+1}  •  Floor {s.Floor}",$"第 {s.Act+1} 章  ·  第 {s.Floor} 层") +
            $"\n{Room(s.Room)}  ·  {Phase(s)}\n" + (retry ? T("Saved at ","存档时间 ") +
            TimeSpan.FromSeconds(s.Seconds).ToString(@"hh\:mm\:ss") :
            T($"Rewind ~{(int)time.TotalMinutes}m {time.Seconds}s",$"约回撤 {(int)time.TotalMinutes} 分 {time.Seconds} 秒"));
    }

    internal static void Notice(string text)
    {
        var box = Window();
        LabelOf(box,text);
        escape = Close;
        Btn(box,T("Close","关闭"), Close).GrabFocus();
    }
    internal static void Readying(Action? cancel)
    {
        var box = Window(T("Preparing rewind","准备回溯"));
        LabelOf(box, T("Waiting for actions and saves to finish…","正在等待动作结算和存档写入结束……"));
        if (!Saves.Solo) LabelOf(box,T("All players must be ready.","需等待所有玩家就绪。"));
        if (cancel != null)
        {
            escape = cancel;
            Btn(box,T("Cancel","取消"),cancel).GrabFocus();
        }
    }

    internal static void Wait() => LabelOf(Window(T("Rewinding","正在回溯")),
        Saves.Solo ? T("Restoring checkpoint…","正在恢复检查点……") :
        T("Waiting for all players…","等待所有玩家就绪……"),20,Mint);

    internal static void Vote(ulong host,string text,bool isHost,bool accepted,Action yes,Action cancel)
    {
        var box = Window(T("Rewind to Node","节点回溯"));
        LabelOf(box,T($"Host  {host}",$"房主  {host}"),16,Gold);
        LabelOf(box,text,22);
        LabelOf(box,T("Unsaved progress will be lost.","回溯后将放弃未保存的进度。"),17,Gold);
        status = LabelOf(box,accepted ? T("Waiting for players…","等待其他玩家……") : "",18,Mint);
        var row = Add(box,new HBoxContainer());
        escape = cancel;
        Btn(row,isHost ? T("Cancel","取消申请") : T("Decline","拒绝"),cancel).GrabFocus();
        if (!accepted) Btn(row,T("Accept","同意"),yes,true);
    }

    internal static void Progress(int yes,int total,int seconds)
    {
        if (GodotObject.IsInstanceValid(status))
            status!.Text=T($"{yes} / {total} agreed     {seconds}s",$"{yes} / {total} 已同意     {seconds} 秒");
    }

    private static void OpenMap() => OpenMap(null);

    private static void OpenMap(RetryContext? retry)
    {
        if (Busy || Session.Active != null) return;
        if (Saves.Current == null)
        {
            Notice(T("No checkpoint recorded for this run yet.","本局尚未记录检查点。"));
            return;
        }
        if (retry != null && !retry.Available()) return;
        if (retry == null && !Session.CanRequestRewind())
        {
            Notice(T("Cannot rewind now. Try again after the transition or selection.",
                "暂时无法回溯，请在场景切换或目标选择结束后重试。"));
            return;
        }
        var state = RunManager.Instance.DebugOnlyGetState()!;
        var branch = Saves.Current.Branch(Entry.Error)
            .Where(p=>p.Meta.Version==Saves.Version && p.Meta.Act>=0 && p.Meta.Act<=state.CurrentActIndex).ToList();
        var pages = new Dictionary<int,ActPage>();
        pages[state.CurrentActIndex] = new(state.Map, state.VisitedMapCoords,
            ActHistory.Visible(branch, state.CurrentActIndex, state.VisitedMapCoords));
        // The newest valid snapshot in each earlier act supplies its map and visited route.
        // Reading it must not switch the live run, advance its RNG or generate a new map.
        foreach (var cp in branch)
        {
            int act = cp.Meta.Act;
            if (pages.ContainsKey(act)) continue;
            try
            {
                var saved = Saves.ReadSnapshot(cp);
                Saves.Validate(saved, state, Saves.StartTime);
                pages[act] = new(ActHistory.RestoreMap(saved), saved.VisitedMapCoords,
                    ActHistory.Visible(branch, act, saved.VisitedMapCoords));
            }
            catch (Exception ex) { Entry.Error(ex); }
        }
        ShowAct(state, pages, state.CurrentActIndex, retry);
    }

    private sealed record ActPage(ActMap Map, IReadOnlyList<MapCoord> Route, List<Checkpoint> Points);

    private static void ShowAct(RunState state, Dictionary<int,ActPage> pages, int act, RetryContext? retry)
    {
        bool Allowed() => retry?.Available() ?? Session.CanRequestRewind();
        if (state != RunManager.Instance.DebugOnlyGetState() || !Allowed())
        {
            Close();
            return;
        }
        var archive = Saves.Current ?? throw new InvalidOperationException("Archive unavailable");
        var box = Window(retry != null ? RetryTitle : T("Rewind to Node","节点回溯"),true);
        selecting = true;
        escape = Close;
        var tabs = Add(box,new HBoxContainer());
        for (int i=0; i<state.Acts.Count; i++)
        {
            int index = i;
            bool current = index == state.CurrentActIndex;
            var name = T($"Act {index+1}",$"第 {index+1} 章") + (current ? T("  ·  Current","  ·  当前") : "");
            var tab = Btn(tabs,name,() =>
            {
                if (index != act) ShowAct(state,pages,index,retry);
            },index==act);
            tab.Disabled = !pages.ContainsKey(index);
            if (tab.Disabled) tab.TooltipText = T("No available checkpoints","暂无可用检查点");
            else if (index==act) tab.AddThemeColorOverride("font_color",Mint);
        }
        Btn(tabs,T("★ Bookmarks","★ 书签"),()=>ShowAct(state,pages,-1,retry),act<0);
        bool Current() => archive == Saves.Current && state == RunManager.Instance.DebugOnlyGetState()
            && Saves.CanManage && Session.Active == null && Allowed();
        IReadOnlyList<Bookmark>? marks = null;
        try { marks = archive.Bookmarks(); }
        catch (Exception e) { Entry.Error(e); }
        if (act < 0)
        {
            ShowBookmarks(box,archive,marks,Current,()=>ShowAct(state,pages,-1,retry),
                ()=>ShowAct(state,pages,state.CurrentActIndex,retry),retry);
            return;
        }
        var page = pages[act];
        var points = page.Points;
        var map = page.Map;
        var body = Add(box,new HBoxContainer());
        body.AddThemeConstantOverride("separation",20);
        var scroll = Add(body,new ScrollContainer {CustomMinimumSize=new Vector2(590,440),
            HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled});
        var plot = Add(scroll,new Control {MouseFilter=Control.MouseFilterEnum.Ignore});
        var sidebar = Add(body,new VBoxContainer {CustomMinimumSize=new Vector2(296,0)});
        sidebar.AddThemeConstantOverride("separation",9);
        LabelOf(sidebar,T($"ACT {act+1}",$"第 {act+1} 章"),20,Gold);
        LabelOf(sidebar,retry != null ? T("Mint · saved    Gray · unavailable","绿色 · 可重试    灰色 · 不可选") :
            T("Mint · saved    Gray · unavailable","绿色 · 可回溯    灰色 · 不可选"),16,Mint);
        LabelOf(sidebar,T("Gold ring · here    ★ · bookmark","金环 · 当前位置    ★ · 书签"),16,Gold);
        var detail = LabelOf(sidebar,points.Count==0 ? T("No checkpoints","暂无检查点") :
            T("Select a saved node","请选择已保存的节点"),19);
        var history = Add(sidebar,new OptionButton {CustomMinimumSize=new Vector2(0,42),Disabled=true});
        LabelOf(sidebar,retry != null ? RetryWarning : T("Unsaved progress will be lost.","回溯后将放弃未保存的进度。"),16,Gold);
        Checkpoint? selection = null;
        List<Checkpoint> group = new();
        var stars = new Dictionary<MapCoord,Label>();
        var marked = (marks ?? Array.Empty<Bookmark>()).Select(b=>b.CheckpointId).ToHashSet();
        var toggle = Btn(sidebar,T("☆ Bookmark","☆ 添加书签"),null);
        toggle.Visible = retry == null;
        toggle.Disabled = true;
        void ToggleBookmark()
        {
            if (!Current() || selection == null || marks == null) return;
            var existing = marks.FirstOrDefault(b => b.CheckpointId == selection.Id);
            if (existing != null)
            {
                EditMark(archive,existing,Current,()=>ShowAct(state,pages,act,retry));
                return;
            }
            var s = selection.Meta;
            var name = T($"Act {s.Act+1} · {s.Floor}",$"第{s.Act+1}章 · {s.Floor}层") +
                $" · {Room(s.Room)} · {Phase(s)}";
            archive.AddBookmark(selection,name);
            marks = archive.Bookmarks();
            marked.Add(selection.Id);
            stars[new MapCoord(s.Col,s.Row)].Show();
            Choose(group.IndexOf(selection));
        }
        var confirm = Btn(sidebar,retry != null ? T("Load and retry","加载并重试") :
            Saves.Solo ? T("Rewind here","确认回溯") : T("Request rewind","确认并发起投票"),() =>
        {
            if (selection == null) return;
            if (!Current()) { Close(); return; }
            Close();
            if (retry != null) _ = Reload.RetrySolo(retry,selection,RestoreKind.Rewind);
            else Session.Request(selection);
        },true);
        confirm.Disabled = true;
        OnPress(toggle,ToggleBookmark);
        var cancel = Btn(sidebar,T("Back","返回"),Close);
        cancel.GrabFocus();
        void Choose(int index)
        {
            selection = group[index];
            detail.Text = Describe(selection.Meta,retry != null);
            toggle.Disabled = marks == null;
            toggle.Text = marks == null ? T("Bookmarks unavailable","书签不可用") :
                marked.Contains(selection.Id) ? T("★ Edit bookmark","★ 编辑书签") : T("☆ Bookmark","☆ 添加书签");
            for (int i=0;i<group.Count;i++)
            {
                var cp = group[i];
                history.SetItemText(i,(marked.Contains(cp.Id) ? "★ " : "") +
                    $"{Phase(cp.Meta)}  {TimeSpan.FromSeconds(cp.Meta.Seconds):hh\\:mm\\:ss}");
            }
            confirm.Disabled = false;
        }
        history.ItemSelected += i=>Choose((int)i);
        // A separate read-only projection of native coordinates and edge lists.
        var nodes = map.GetAllMapPoints().Append(map.StartingMapPoint).Append(map.BossMapPoint)
            .Append(map.SecondBossMapPoint).OfType<MapPoint>().DistinctBy(p=>p.coord).ToList();
        int minCol=nodes.Min(p=>p.coord.col), maxCol=nodes.Max(p=>p.coord.col);
        int minRow=nodes.Min(p=>p.coord.row), maxRow=nodes.Max(p=>p.coord.row);
        Vector2 Pos(MapCoord c) => new(minCol==maxCol ? 282 : 42+(c.col-minCol)*480f/(maxCol-minCol),
            44+(maxRow-c.row)*72);
        plot.CustomMinimumSize = new Vector2(564,(maxRow-minRow)*72+88);
        var icons = new Dictionary<MapPointType,Texture2D?>();
        var choices = new ButtonGroup { AllowUnpress=false };
        foreach (var node in nodes)
        foreach (var child in node.Children)
        {
            var visited = page.Route;
            bool used = visited.Zip(visited.Skip(1)).Any(pair=>pair.First==node.coord && pair.Second==child.coord);
            var from = Pos(node.coord);
            var to = Pos(child.coord);
            var direction = from.DirectionTo(to);
            from += direction*(MapIcons.Diameter(node.PointType)/2f+3);
            to -= direction*(MapIcons.Diameter(child.PointType)/2f+3);
            if ((to-from).Dot(direction) > 0)
                Add(plot,new Line2D {Points=new[]{from,to},Width=used?3:2,Antialiased=true,
                    DefaultColor=used?new Color("76ae99"):new Color("364c56")});
        }
        foreach (var node in nodes)
        {
            var c = node.coord;
            var local = points.Where(p=>p.Meta.Row==c.row && p.Meta.Col==c.col).ToList();
            var current = act==state.CurrentActIndex && state.CurrentMapCoord==c;
            var type = node.PointType;
            if (!icons.TryGetValue(type,out var icon)) icons[type] = icon = LoadMapIcon(type);
            var b = MapButton(plot,choices,Pos(c),type,icon,current,local.FirstOrDefault(),out var star);
            star.Visible = local.Any(cp=>marked.Contains(cp.Id));
            stars[c] = star;
            b.Pressed += () =>
            {
                group = local;
                history.Clear();
                foreach (var cp in local) history.AddItem(Phase(cp.Meta));
                history.Disabled = local.Count < 2;
                int initial = Math.Max(0,local.FindIndex(p=>p.Meta.Phase=="Entry"));
                history.Select(initial);
                Choose(initial);
            };
        }
        MapCoord? focus = act==state.CurrentActIndex ? state.CurrentMapCoord : page.Route.Last();
        if (focus is MapCoord here)
            Callable.From(()=> { if (GodotObject.IsInstanceValid(scroll)) scroll.ScrollVertical=(int)Pos(here).Y-165; }).CallDeferred();
    }
}
