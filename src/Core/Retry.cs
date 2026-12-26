using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

namespace WhatIf;

internal static class Retry
{
    internal static bool Supports(GameMode mode, int players, bool daily) =>
        players == 1 && mode != GameMode.Daily && !daily;

    // The caller supplies a freshly decoded, verified checkpoint. Keep the run's elapsed
    // time, route, seed and RNG streams intact while assigning a separate history key.
    internal static long Prepare(SerializableRun target, long now, IEnumerable<string> history)
    {
        if (!Supports(target.GameMode,target.Players.Count,target.DailyTime != null))
            throw new InvalidDataException("Unsupported retry mode");
        var start = NextStart(now,target.StartTime,history);
        target.StartTime = start;
        target.SaveTime = start;
        return start;
    }

    // The game keys each .run history file by StartTime in Unix seconds.
    internal static long NextStart(long now, long previous, IEnumerable<string> history)
    {
        var used = history.Select(Path.GetFileNameWithoutExtension).ToHashSet(StringComparer.Ordinal);
        long candidate = Math.Max(now, checked(previous + 1));
        while (used.Contains(candidate.ToString(System.Globalization.CultureInfo.InvariantCulture)))
            candidate = checked(candidate + 1);
        return candidate;
    }
}
