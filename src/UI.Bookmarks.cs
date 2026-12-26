using Godot;

namespace WhatIf;

internal static partial class UI
{
    private static string Location(Snapshot s) =>
        T($"Act {s.Act+1} · Floor {s.Floor}",$"第 {s.Act+1} 章 · 第 {s.Floor} 层") +
        $" · {Room(s.Room)} · {Phase(s)}";

    internal static string RestoreDescription(Checkpoint point, RestoreKind kind)
    {
        if (kind == RestoreKind.Rewind) return Describe(point.Meta);
        var title = kind == RestoreKind.Return ? T("Return to previous checkpoint","返回上次切换前") :
            T("Restore bookmark","恢复书签") + " · " +
            Saves.Current!.Bookmarks().Single(b=>b.CheckpointId == point.Id).Name;
        return title + "\n" + Location(point.Meta) + "\n" +
            T("Switch to the saved route","切换至此存档的路线") +
            $"  ·  {TimeSpan.FromSeconds(point.Meta.Seconds):hh\\:mm\\:ss}";
    }

    private static void ShowBookmarks(VBoxContainer box, Archive archive, IReadOnlyList<Bookmark>? marks,
        Func<bool> current, Action refresh, Action back, RetryContext? retry)
    {
        var active = archive.Branch(Entry.Error).Select(p=>p.Id).ToHashSet();
        var scroll = Add(box,new ScrollContainer { CustomMinimumSize=new Vector2(900,360),
            HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled, FollowFocus=true });
        var list = Add(scroll,new VBoxContainer { SizeFlagsHorizontal=Control.SizeFlags.ExpandFill });
        list.AddThemeConstantOverride("separation",12);

        void Item(Guid id, Bookmark? mark)
        {
            var kind = mark == null ? RestoreKind.Return : RestoreKind.Bookmark;
            Checkpoint? point = null;
            try
            {
                var candidate = archive.Resolve(id,kind);
                Saves.Validate(Saves.ReadSnapshot(candidate,kind),RunManager.Instance.DebugOnlyGetState()!,Saves.StartTime,kind);
                point = candidate;
            }
            catch (Exception e) { Entry.Error(e); }
            var row = Add(list,new HBoxContainer());
            var info = Add(row,new VBoxContainer { SizeFlagsHorizontal=Control.SizeFlags.ExpandFill });
            var title = mark == null ? T("Return to previous checkpoint","返回上次切换前") : "★ " + mark.Name;
            var name = LabelOf(info,title,19,mark == null ? Mint : Gold);
            name.HorizontalAlignment = HorizontalAlignment.Left;
            name.ClipText = true;
            name.TooltipText = title;
            var line = point == null ? T("Save missing or incompatible","存档丢失、损坏或不兼容") :
                Location(point.Meta) + "  ·  " + (active.Contains(id) ? T("Active route","当前路线") : T("Other route","历史分支"));
            LabelOf(info,line,16).HorizontalAlignment = HorizontalAlignment.Left;
            if (mark != null && retry == null) Btn(row,T("Edit","编辑"),()=>EditMark(archive,mark,current,refresh));
            var restore = Btn(row,retry != null ? T("Retry","重试") : T("Restore","恢复"),() =>
            {
                if (!current() || point == null) { Close(); return; }
                var confirm = Window(retry != null ? RetryTitle : T("Confirm restore","确认恢复"));
                selecting = true;
                LabelOf(confirm,retry != null ? title + "\n" + Location(point.Meta) : RestoreDescription(point,kind));
                LabelOf(confirm,retry != null ? RetryWarning : T("Unsaved progress will be lost.","将放弃未保存的进度。"),17,Gold);
                var buttons = Add(confirm,new HBoxContainer());
                escape = refresh;
                Btn(buttons,T("Cancel","取消"),refresh).GrabFocus();
                Btn(buttons,retry != null ? T("Load and retry","加载并重试") :
                    Saves.Solo ? T("Restore","恢复") : T("Start vote","发起投票"),() =>
                {
                    if (!current()) { Close(); return; }
                    Close();
                    if (retry != null) _ = Reload.RetrySolo(retry,point,kind);
                    else Session.Request(point,kind);
                },true);
            },true);
            restore.Disabled = point == null;
            Add(list,new HSeparator());
        }

        if (retry == null && archive.Index.ReturnPoint is Guid id) Item(id,null);
        if (marks == null)
            LabelOf(list,T("Could not read bookmarks. Your saves are unchanged.","书签列表无法读取，存档未改动。"),18,Gold);
        else if (marks.Count == 0)
            LabelOf(list,retry != null ? T("No saved bookmarks.","暂无书签。") : T("Choose a saved node and phase, then click ☆ Bookmark.",
                "在地图上选择节点与阶段，再点击 ☆ 添加书签。"),18,Mint);
        else foreach (var mark in marks.Reverse()) Item(mark.CheckpointId,mark);
        escape = back;
        Btn(box,T("Back to map","返回地图"),back).GrabFocus();
    }

    private static void EditMark(Archive archive,Bookmark mark,Func<bool> current,Action back)
    {
        if (!current()) { Close(); return; }
        var box = Window(T("Edit bookmark","编辑书签"));
        selecting = true;
        escape = back;
        var input = Add(box,new LineEdit { MaxLength=Archive.NameLimit, Text=mark.Name,
            CustomMinimumSize=new Vector2(500,44) });
        if (face!=null) input.AddThemeFontOverride("font",face);
        input.AddThemeFontSizeOverride("font_size",20);
        var buttons = Add(box,new HBoxContainer());
        void Change(string? name)
        {
            if (!current()) { Close(); return; }
            archive.EditBookmark(mark,name);
            back();
        }
        Btn(buttons,T("Cancel","取消"),back);
        Btn(buttons,T("Remove bookmark","移除书签"),() =>
        {
            var confirm = Window(T("Remove bookmark?","移除书签？"));
            selecting = true;
            escape = back;
            LabelOf(confirm,mark.Name);
            LabelOf(confirm,T("The snapshot stays, but this route may become inaccessible.",
                "快照会保留，但你可能无法再切换到这条路线。"),17,Gold);
            var row = Add(confirm,new HBoxContainer());
            Btn(row,T("Cancel","取消"),back).GrabFocus();
            Btn(row,T("Remove","确认移除"),()=>Change(null));
        });
        var save = Btn(buttons,T("Save name","保存名称"),()=>Change(input.Text),true);
        input.TextChanged += value => save.Disabled = string.IsNullOrWhiteSpace(value) || value.Trim().Length > Archive.NameLimit;
        input.GrabFocus();
        input.SelectAll();
    }
}
