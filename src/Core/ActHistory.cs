using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs.History;
using MegaCrit.Sts2.Core.Saves;

namespace WhatIf;

internal static class ActHistory
{
    // Coordinates restart in each act. For a prior act the live run remembers
    // room history, while the checkpoint owns the original map and route.
    internal static bool Matches(SerializableRun save, int currentAct, IReadOnlyList<ModelId> actIds,
        IReadOnlyList<MapCoord> currentRoute, IReadOnlyList<IReadOnlyList<MapPointHistoryEntry>> history)
    {
        int act = save.CurrentActIndex;
        if (act < 0 || act > currentAct || act >= actIds.Count || act >= save.Acts.Count ||
            save.VisitedMapCoords.Count == 0 || !save.Acts.Take(act+1).Select(a=>a.Id).SequenceEqual(actIds.Take(act+1)))
            return false;
        if (act == currentAct)
            return save.VisitedMapCoords.SequenceEqual(currentRoute.Take(save.VisitedMapCoords.Count));

        if (history.Count <= act || save.VisitedMapCoords.Count > history[act].Count) return false;
        // Entry snapshots can precede the addition of the newest room to history.
        for (int i=0; i<=act; i++)
        {
            int count = save.MapPointHistory.Count > i ? save.MapPointHistory[i].Count : 0;
            if (i < act && count != history[i].Count) return false;
            if (count > history[i].Count) return false;
            if (count > 0 && !save.MapPointHistory[i].Select(p=>p.MapPointType)
                .SequenceEqual(history[i].Take(count).Select(p=>p.MapPointType))) return false;
        }
        return ValidMap(save);
    }

    // Bookmarks can be on a sibling branch or in a later act. Check the destination
    // against its own saved map, never the route or map of the branch being left.
    internal static bool ValidDestination(SerializableRun save, IReadOnlyList<ModelId> actIds)
    {
        int act = save.CurrentActIndex;
        return act >= 0 && act < actIds.Count && act < save.Acts.Count &&
            save.Acts.Take(act+1).Select(a=>a.Id).SequenceEqual(actIds.Take(act+1)) &&
            save.VisitedMapCoords.Count > 0 && ValidMap(save);
    }

    private static bool ValidMap(SerializableRun save)
    {
        var map = save.Acts[save.CurrentActIndex].SavedMap;
        if (map?.StartingPoint == null || map.BossPoint == null || map.Points == null ||
            map.GridWidth <= 0 || map.GridHeight <= 0 || (long)map.GridWidth * map.GridHeight > 65536)
            return false;
        var coords = map.Points.Select(p=>p.Coord).ToHashSet();
        coords.Add(map.StartingPoint.Coord);
        coords.Add(map.BossPoint.Coord);
        if (map.SecondBossPoint != null) coords.Add(map.SecondBossPoint.Coord);
        return save.VisitedMapCoords.All(coords.Contains);
    }

    internal static SavedActMap RestoreMap(SerializableRun save)
    {
        var map = save.Acts[save.CurrentActIndex].SavedMap ?? throw new InvalidDataException("Missing historical map");
        return new SavedActMap(map);
    }

    // Child lists originate from sets. Peers may enumerate the same edges in a different order.
    internal static string Layout(SerializableRun save)
    {
        var map = save.Acts[save.CurrentActIndex].SavedMap;
        if (map == null) return "";
        static string Key(MapCoord coord) => $"{coord.col},{coord.row}";
        static string ListOf(IEnumerable<MapCoord>? coords) =>
            string.Join(";",(coords ?? Array.Empty<MapCoord>()).Select(Key).OrderBy(k=>k,StringComparer.Ordinal));
        var points = map.Points.Append(map.StartingPoint).Append(map.BossPoint).Append(map.SecondBossPoint)
            .OfType<MegaCrit.Sts2.Core.Saves.Runs.SerializableMapPoint>()
            .OrderBy(p=>p.Coord.row).ThenBy(p=>p.Coord.col)
            .Select(p=>$"{Key(p.Coord)}:{(int)p.PointType}:{ListOf(p.ChildCoords)}");
        return $"{map.GridWidth},{map.GridHeight}|{ListOf(map.StartMapPointCoords)}|" + string.Join("|",points);
    }

    internal static List<Checkpoint> Visible(IEnumerable<Checkpoint> branch, int act, IReadOnlyList<MapCoord> route) =>
        branch.Where(p=>p.Meta.Act==act && route.Any(c=>c.col==p.Meta.Col && c.row==p.Meta.Row)).ToList();
}
