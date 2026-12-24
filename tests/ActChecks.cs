using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Runs.History;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using WhatIf;
using static Checks;

static class ActChecks
{
    static SerializableActMap SampleMap()
    {
        var start = new SerializableMapPoint { Coord=new(1,0), PointType=MapPointType.Ancient, ChildCoords=new(){new(2,1)} };
        var fight = new SerializableMapPoint { Coord=new(2,1), PointType=MapPointType.Monster, ChildCoords=new(){new(1,2)} };
        var boss = new SerializableMapPoint { Coord=new(1,2), PointType=MapPointType.Boss, ChildCoords=new(){new(1,3)} };
        var second = new SerializableMapPoint { Coord=new(1,3), PointType=MapPointType.Boss, ChildCoords=new() };
        return new SerializableActMap { GridWidth=4, GridHeight=3, Points=new(){fight}, StartingPoint=start,
            BossPoint=boss, SecondBossPoint=second, StartMapPointCoords=new(){fight.Coord} };
    }

    public static void Run(MegaCrit.Sts2.Core.Modding.ModStorage fs)
    {
        foreach (var (type,icon) in new[]
        {
            (MapPointType.Unknown,"map_unknown"), (MapPointType.RestSite,"map_rest"),
            (MapPointType.Monster,"map_monster"), (MapPointType.Elite,"map_elite"),
            (MapPointType.Treasure,"map_chest"), (MapPointType.Shop,"map_shop")
        })
            Check(MapIcons.NativePath(type)?.EndsWith("/map/icons/"+icon+".tres",StringComparison.Ordinal)==true,
                "native map icon for "+type);
        Check(MapIcons.NativePath(MapPointType.Boss)==null && MapIcons.NativePath(MapPointType.Ancient)==null &&
            MapIcons.NativePath(MapPointType.Unassigned)==null,"special nodes avoid native travel scenes");
        Check(Enum.GetValues<MapPointType>().Where(t=>t!=MapPointType.Unassigned).Select(MapIcons.Shape)
            .Distinct().Count()==8,"each room type has its own fallback silhouette");
        Check(MapIcons.Shape(MapPointType.Unassigned)==MapIcons.Shape(MapPointType.Unknown) &&
            MapIcons.Diameter(MapPointType.Boss)>MapIcons.Diameter(MapPointType.Elite),
            "unknown type fallback and larger boss marker");

        var ids = new[]{ new ModelId("ACT","FIRST"), new ModelId("ACT","SECOND"), new ModelId("ACT","THIRD") };
        MapPointHistoryEntry Entry(MapPointType type) => new(){MapPointType=type};
        var completed = new[]{Entry(MapPointType.Ancient),Entry(MapPointType.Monster),Entry(MapPointType.Boss),Entry(MapPointType.Boss)};
        var history = new IReadOnlyList<MapPointHistoryEntry>[]{completed,completed,Array.Empty<MapPointHistoryEntry>()};
        var live = new MapCoord[]{new(1,0),new(0,1)};
        var save = new SerializableRun { CurrentActIndex=0, SchemaVersion=22, StartTime=12345,
            SerializableRng=new(){Seed="TEST"}, SerializableOdds=new(), SerializableSharedRelicGrabBag=new(),
            Players=new(), Acts=ids.Select(x=>new SerializableActModel{Id=x}).ToList() };
        save.Acts[0].SavedMap=SampleMap();
        save.VisitedMapCoords.Add(new(1,0));
        bool Matches(int act=2) => ActHistory.Matches(save,act,ids,live,history);
        Check(Matches(), "act 3 to first act starting point before history append");
        save.VisitedMapCoords.Add(new(2,1));
        save.MapPointHistory.Add(new(){completed[0]});
        Check(Matches() && Matches(1), "previous act uses historical route, independent of live coordinates");
        Check(ActHistory.ValidDestination(save,ids),"bookmark allows a different route in the same act");
        Check(!Matches(0), "same act still requires a matching route prefix");
        Check(ActHistory.Matches(save,0,ids,save.VisitedMapCoords,history), "same act matching route allowed");
        var json = SaveManager.ToJson(save);
        var copy = SaveManager.FromJson<SerializableRun>(json);
        Check(copy.Success && copy.SaveData != null && ActHistory.Matches(copy.SaveData,2,ids,live,history) &&
            ActHistory.RestoreMap(copy.SaveData).StartingMapPoint.Children.Single().coord==new MapCoord(2,1),
            "native save JSON round trip preserves historical act map and route");
        var map = ActHistory.RestoreMap(save);
        Check(map.StartingMapPoint.Children.Single().coord==new MapCoord(2,1) &&
            map.BossMapPoint.Children.Single().coord==map.SecondBossMapPoint!.coord, "native saved map restores edges and second boss");
        string layout=ActHistory.Layout(save);
        var writer = new PacketWriter();
        writer.Reset();
        save.Acts[0].SavedMap!.Serialize(writer);
        var reader = new PacketReader();
        reader.Reset(writer.Buffer);
        var wire = new SerializableActMap();
        wire.Deserialize(reader);
        save.Acts[0].SavedMap=wire;
        Check(Matches() && ActHistory.RestoreMap(save).StartingMapPoint.Children.Single().PointType==MapPointType.Monster,
            "native map packet preserves the historical selection");
        Check(layout==ActHistory.Layout(save),"map layout matches after network serialization");
        wire.Points[0].PointType=MapPointType.Elite;
        Check(layout!=ActHistory.Layout(save),"peer comparison detects different historical node types");
        wire.Points[0].PointType=MapPointType.Monster;
        save.VisitedMapCoords.Add(new(3,1));
        Check(!ActHistory.ValidDestination(save,ids),"bookmarks reject missing map coordinates");
        Check(!Matches(), "missing historical coordinate rejected");
        save.VisitedMapCoords.RemoveAt(2);
        save.Acts[0].SavedMap=null;
        Check(!ActHistory.ValidDestination(save,ids),"bookmarks reject missing destination map");
        Check(!Matches(), "missing previous act map rejected");
        save.Acts[0].SavedMap=wire;
        save.MapPointHistory[0][0]=Entry(MapPointType.Shop);
        Check(!Matches(), "unrelated room history rejected");
        save.MapPointHistory[0]=completed.ToList();
        save.CurrentActIndex=1;
        save.Acts[1].SavedMap=SampleMap();
        Check(ActHistory.ValidDestination(save,ids),"bookmark can return to a later act");
        Check(Matches() && !Matches(0), "act 3 can rewind to act 2 but act 1 cannot jump forward");
        save.Acts[1].Id=ids[2];
        Check(!ActHistory.ValidDestination(save,ids),"bookmark rejects different act model");
        Check(!Matches(), "different act model rejected at the same index");
        save.Acts[1].Id=ids[1];
        save.MapPointHistory[0].RemoveAt(0);
        Check(!Matches(), "incomplete previous act history rejected");

        const string root="acts";
        void Fail(Exception e) => throw e;
        var store = new Archive(fs,root,"one",false,Fail);
        var snap = new Snapshot("one",22,"v0.115.0",0,2,2,1,"Monster","Entry",60,600);
        var first=store.Append(snap,System.Text.Encoding.UTF8.GetBytes(json));
        var after=store.Append(snap with {Phase="After"},new byte[]{2});
        var old=store.Append(snap with {Act=1,Floor=17},new byte[]{3});
        store.Append(snap with {Act=2,Floor=32},new byte[]{4});
        var branch=store.Branch(Fail);
        Check(ActHistory.Visible(branch,0,save.VisitedMapCoords).SequenceEqual(new[]{after,first}) &&
            ActHistory.Visible(branch,1,save.VisitedMapCoords).Single()==old, "act tabs isolate identical coordinates and preserve phases");
        store.Select(first);
        store = new Archive(fs,root,"one",false,Fail);
        Check(store.Branch(Fail).Single()==first && store.Read(old)[0]==3, "cross-act rewind hides later acts on continue but keeps payloads");
        var reopened=SaveManager.FromJson<SerializableRun>(System.Text.Encoding.UTF8.GetString(store.ReadActive(first)));
        Check(reopened.Success && reopened.SaveData?.CurrentActIndex==0 &&
            ActHistory.Matches(reopened.SaveData,2,ids,live,history),"restored head contains a loadable act 1 snapshot");
        var next=store.Append(snap with {Act=1,Floor=17},new byte[]{5});
        Check(next.Parent==first.Id && ActHistory.Visible(store.Branch(Fail),1,save.VisitedMapCoords).Single()==next,
            "entering act 2 again uses only the new branch");
        bool rejected=false;
        try { store.Select(old); } catch (InvalidDataException) { rejected=true; }
        Check(rejected && store.Index.Head==next.Id, "stale previous timeline cannot become the active head");
    }
}
