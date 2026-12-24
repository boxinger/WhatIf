using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;

namespace WhatIf;

internal static class MapIcons
{
    // Use the map's point type, even when a save reveals the encounter behind a '?'.
    // Boss and Ancient have their own native scenes. Never instantiate those here.
    internal static string? NativePath(MapPointType type) => type switch
    {
        MapPointType.Unknown or MapPointType.Monster or MapPointType.Elite or
        MapPointType.RestSite or MapPointType.Shop or MapPointType.Treasure =>
            NNormalMapPoint.IconPath(NNormalMapPoint.IconName(type)),
        _ => null
    };

    // Original 32-unit silhouettes. The holes use even-odd fill.
    internal static string Shape(MapPointType type) => type switch
    {
        MapPointType.RestSite => "M15 1 C19 4 22 8 20 13 Q24 11 24 8 C31 18 25 24 16 24 C5 24 2 16 10 7 Q9 12 12 13 Q17 8 15 1 Z M16 14 Q9 22 16 22 Q22 22 16 14 Z M4 24 L15 26 L27 24 L28 27 L21 28 L27 29 L26 31 L15 29 L5 31 L4 29 L10 28 L3 27 Z",
        MapPointType.Monster => "M3 22 Q2 16 7 13 L6 7 L12 10 Q16 8 20 10 L26 7 L25 13 Q30 17 29 23 Q28 29 21 26 L16 28 L10 26 Q3 29 3 22 Z M8 16 Q9 23 14 19 Z M24 16 Q23 23 18 19 Z",
        MapPointType.Elite => "M2 2 Q7 11 12 8 L16 4 L20 8 Q25 11 30 2 Q31 12 25 15 L27 21 L22 19 L24 25 L16 30 L8 25 L10 19 L5 21 L7 15 Q1 12 2 2 Z M8 13 L14 16 Q12 20 8 13 Z M24 13 L18 16 Q20 20 24 13 Z M12 22 L16 24 L20 22 L16 27 Z",
        MapPointType.Boss => "M5 3 Q1 12 10 11 L8 5 L13 8 L16 1 L19 8 L24 5 L22 11 Q31 12 27 3 Q36 12 27 17 Q29 24 23 24 L22 29 L19 30 L19 26 L17 26 L17 31 L15 31 L15 26 L13 26 L13 30 L10 29 L9 24 Q3 24 5 17 Q-4 12 5 3 Z M8 15 Q7 23 15 19 Z M24 15 Q25 23 17 19 Z M16 20 L14 23 L18 23 Z",
        MapPointType.Shop => "M6 4 H26 L31 13 Q28 19 24 14 Q20 19 16 14 Q12 19 8 14 Q4 19 1 13 Z M5 18 H9 V25 H14 V19 H22 V25 H24 V18 H28 V29 H5 Z",
        MapPointType.Treasure => "M3 14 V10 Q3 5 9 5 H23 Q29 5 29 10 V14 H20 V12 H12 V14 Z M3 16 H12 V21 H20 V16 H29 V27 H3 Z M14 14 H18 V19 H14 Z",
        MapPointType.Ancient => "M16 1 L28 9 L25 24 L16 31 L7 24 L4 9 Z M16 5 L13 10 L16 14 L19 10 Z M8 13 L14 16 L13 19 L9 18 Z M24 13 L18 16 L19 19 L23 18 Z M12 23 L16 21 L20 23 L16 25 Z",
        _ => "M6 11 C6 0 26 0 26 11 C26 18 18 17 18 22 H13 C13 15 20 15 20 11 C20 7 12 7 12 11 Z M13 25 H19 V30 H13 Z"
    };

    internal static int Diameter(MapPointType type) => type == MapPointType.Boss ? 60 : 46;
}
