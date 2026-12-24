using System;
using System.Collections.Generic;
using System.Linq;

namespace RemnantPriceCheck.Scanning;

internal sealed class IslandSurvey
{
    private readonly Dictionary<string,Rumour> found = new();
    private string? previous, counted, shortList;
    private int repeats;
    private bool complete;
    public int Stale { get; private set; }
    public int Count => found.Count;
    public int Expeditions => found.Values.Count(r => r.Kind == "Экспедиция");
    public string Advice => Expeditions >= 4 || found.Values.Any(r => r.Order is >= 0 and <= 2)
        ? "Открыть" : complete ? "Пропустить" : "Сканировать ещё";

    public RumourPanel? Observe(RumourPanel? raw, RumourPanel? stable)
    {
        if (raw == null && stable != null) return Render(stable);
        if (raw == null || raw.Opened)
        {
            previous = counted = null;
            repeats = 0;
        }
        else
        {
            string key = string.Join("|",raw.Rows.Select(r=>r.Rating=="?" ? "?" : r.Name)) + (raw.LayoutVerified ? "+" : "-");
            repeats = previous == key ? repeats + 1 : 1;
            previous = key;
            if (repeats >= 2 && counted != key && stable != null && !stable.Opened &&
                stable.Rows.Select(r=>r.Name).SequenceEqual(raw.Rows.Select(r=>r.Name)))
            {
                var known = raw.Rows.Where(r=>r.Rating != "?" && r.Map.Length > 0 && r.Mods != "Boss Node").ToArray();
                bool valid = raw.LayoutVerified && known.Length == raw.Rows.Length && known.Length is >= 1 and <= 3
                    && known.Select(r=>r.Map).Distinct().Count() == known.Length;
                int before = Count;
                foreach (var item in known) found[item.Map] = item;
                if (before != Count) { Stale = 0; complete = false; shortList = null; }
                else if (valid) Stale++;
                if (valid && known.Length < 3 && Count == known.Length)
                {
                    complete = shortList == key;
                    shortList = key;
                }
                else { complete = false; shortList = null; }
                counted = key;
            }
        }
        return stable == null ? null : Render(stable);
    }

    private RumourPanel Render(RumourPanel stable)
    {
        if (stable.Opened) return stable;
        var extra = found.Values.Where(r => !stable.Rows.Any(s => s.Map == r.Map)).OrderBy(r=>r.Order)
            .Select(r => r.Rating + " " + r.Name);
        string advice = repeats < 2 || previous != counted ? "Проверка…" :
            (stable.Rows.Any(r=>r.Rating=="?") && Advice!="Открыть" ? "Сканировать ещё" : Advice);
        return stable with { Earlier = string.Join("  ·  ",extra),
            Summary = $"{advice}   ·   F7 новая область\nВсего {Count}   Экспедиций {Expeditions}   Без новых {Stale}" };
    }
}
