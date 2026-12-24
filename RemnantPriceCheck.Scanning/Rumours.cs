using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.VisualBasic.FileIO;
using RemnantPriceCheck.Pricing;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("RumourTests")]
namespace RemnantPriceCheck.Scanning;

internal record Rumour(string Name, string Map, string Mods, string Rating)
{
    public string Kind => Map switch
    {
        "The Jade Isles" or "Obscure Island" or "Secluded Temple" or "Mournful Cliffside" or "Sprawling Jungle" => "Босс",
        "The Fractured Lake" or "Castaway" or "Untainted Paradise" or "Moment of Zen" => "Уникальная карта",
        _ => "Экспедиция"
    };
    public int Order => Array.IndexOf(new[]{"S+","S","A+","A","B+","B","C","D","F"},Rating);
}
internal record RumourPanel(double Left, double Right, double Top, Rumour[] Rows,
    bool Opened = false, string Summary = "", bool LayoutVerified = false,
    OcrLineBox[]? Bounds = null, string Earlier = "");

internal static class Rumours
{
    private const string Url = "https://docs.google.com/spreadsheets/d/16YU8mSS7TdLPdmOunVjiPn_NrKVGfcnMkuMQDy8jgZA/export?format=csv&gid=0";
    private static string Cache => Path.Combine(AppPaths.DataDir, "rumours.csv");
    private static volatile Rumour[] entries = Merge(Load());
    public static Rumour[] Islands => entries.Where(r => r.Map.Length > 0 && r.Mods != "Boss Node")
        .OrderBy(r => r.Order).ThenBy(r => r.Map).ToArray();

    // Keep island identities stable when the older community sheet uses different names.
    private static Rumour[] Merge(Rumour[] sheet)
    {
        using var reader = new StreamReader(typeof(Rumours).Assembly.GetManifestResourceStream("rumours.csv")!);
        var source = sheet.ToDictionary(r => Key(r.Name));
        var rows = Parse(reader.ReadToEnd()).Select(r => source.TryGetValue(Key(r.Name),out var update)
            && update.Map == r.Map && update.Rating.Length <= 2 && update.Order >= 0
            ? r with { Rating = update.Rating } : r).ToDictionary(r => Key(r.Name));
        void Set(string name,string map,string reward,string tier) => rows[Key(name)] = new(name,map,reward,tier);
        Set("Fallen Stars","Moor of Fallen Skies","Runestones · 8–10 рун","S+");
        Set("Crazed Chieftain","The Jade Isles","Manoki · Rakiata’s Flow","S+");
        Set("Something Fishy","Barren Atoll","Золото (данные расходятся)","B+");
        Set("Wild Roaming Free","Lush Isle","Опыт / Beyond / Hoards","B");
        Set("Bleak and Awful","Bleached Shoals","Strongboxes","D");
        Set("Warm but risky","Grazed Prairie","Azmeri Spirits","D");
        Set("Reflective Waters","The Fractured Lake","Кольца / зеркальные предметы","A");
        Set("Stardrinker","Secluded Temple","Uhtred · Depleted Mana Rune","B");
        rows.Remove(Key("It's Warm"));
        return rows.Values.ToArray();
    }

    internal static Rumour[] Parse(string csv)
    {
        using var parser = new TextFieldParser(new StringReader(csv));
        parser.SetDelimiters(",");
        var result = new Dictionary<string, Rumour>();
        while (!parser.EndOfData)
        {
            if (parser.ReadFields() is not [var name, var map, var mods, var rank]) continue;
            if (rank.Length == 0 || !"SABCDF".Contains(rank[0]) || name.Length < 3) continue;
            if (name == "Medhed") name = "Medved";
            result[Key(name)] = new(name, map, mods, rank);
        }
        if (result.Count < 20) throw new InvalidDataException("Справочник Rumours неполный");
        return result.Values.ToArray();
    }

    private static Rumour[] Load()
    {
        try { if (File.Exists(Cache)) return Parse(File.ReadAllText(Cache)); }
        catch (Exception e) { ScanEngine.WriteActivity(e.Message); }
        using var reader = new StreamReader(typeof(Rumours).Assembly.GetManifestResourceStream("rumours.csv")!);
        return Parse(reader.ReadToEnd());
    }

    public static async Task<int> Refresh()
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(18), MaxResponseContentBufferSize = 256000 };
        string csv = await client.GetStringAsync(Url);
        var next = Parse(csv);
        await File.WriteAllTextAsync(Cache + ".tmp", csv);
        File.Move(Cache + ".tmp", Cache, true);
        entries = Merge(next);
        return Islands.Length;
    }

    private static string Key(string text) => new string(text.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray())
        .Replace('0','o').Replace('1','i').Replace('l','i');

    private static bool Like(string text, params string[] labels) =>
        labels.Any(label => DamerauLevenshtein.Bounded(Key(text), Key(label), Math.Max(1,label.Length/4)) >= 0);

    public static bool Atlas(string text) => text.Split(' ').Any(t => Like(t,"world","atlas"));

    // The tooltip uses contractions while the price sheet spells out the names.
    // Compare both forms with the same edit budget, keeping a single hit per island.
    private static int NameDistance(string key, string name, int limit)
    {
        int distance = DamerauLevenshtein.Bounded(key, Key(name), limit);
        string alias = name switch
        {
            "Something Fishy" => "Somethin' fishy",
            "Nothing to drink" => "Nothin' to drink",
            "Last To Fall" => "The last to fall",
            _ => null
        };
        if (alias == null || distance == 0) return distance;
        int alternate = DamerauLevenshtein.Bounded(key, Key(alias), limit);
        return alternate >= 0 && (distance < 0 || alternate < distance) ? alternate : distance;
    }

    internal static Rumour Resolve(string text)
    {
        string key = Key(text.Normalize(System.Text.NormalizationForm.FormKC).Replace('$','s'));
        // Handwriting can merge several strokes in "Somethin'". Only trust the
        // intact fish stem when the other word also retains its ordered anchors.
        int fish = key.IndexOf("fish", StringComparison.Ordinal);
        if (fish >= 0 && key.Length - fish > 6) return new(text,"","","?");
        if (fish is >= 6 and <= 10 && key.Length - fish <= 6 && key[0] == 's')
        {
            string first = key[..fish];
            int et = first.IndexOf("et", StringComparison.Ordinal);
            if (et is >= 1 and <= 4 && (first.IndexOf('i',et+2) >= 0 ||
                (first.StartsWith("so",StringComparison.Ordinal) && first.Length-et>=4)))
                key = Key("Something Fishy");
        }
        var hits = entries.Select(r => (Row:r, Distance:NameDistance(key,r.Name,Math.Max(1,key.Length/5))))
            .Where(x => x.Distance >= 0).OrderBy(x => x.Distance).Take(2).ToArray();
        if (hits.Length > 0 && (hits.Length == 1 || hits[0].Distance < hits[1].Distance)) return hits[0].Row;
        if (key.Length >= 8)
        {
            var candidates = Islands.Where(r => HandwritingMatch(key,r.Name)).Take(2).ToArray();
            if (candidates.Length == 1) return candidates[0];
        }
        if (key.Length>=8 && RankHandwriting(text,true) is { } clear) return clear;
        var prefix = entries.Where(r => Key(r.Name).StartsWith(key, StringComparison.Ordinal)).Take(2).ToArray();
        return key.Length >= 5 && prefix.Length == 1 ? prefix[0] : new(text,"","","?");
    }

    // Reserve low-confidence handwriting matches for agreement across OCR passes.
    internal static Rumour? RankHandwriting(string text, bool strict = false)
    {
        static string Fold(string value)
        {
            string s = Key(value).Replace("rn","m").Replace("ru","m");
            return new string(s.Select(c => "wmuvhbk".Contains(c) ? 'n' : c).ToArray());
        }
        string input = Fold(text);
        if (input.Length is < 6 or > 32 || input.Distinct().Count()<3) return null;
        double Score(string name)
        {
            string target = Fold(name);
            int length = Math.Max(input.Length,target.Length);
            return 1.0 - (double)DamerauLevenshtein.Bounded(input,target,length)/length;
        }
        var ranked = Islands.Select(row => (Row:row, Score:Score(row.Name)))
            .OrderByDescending(x=>x.Score).Take(2).ToArray();
        double best = ranked[0].Score, margin = best-ranked[1].Score;
        if (strict) return best>=.9 && margin>=.25 ? ranked[0].Row : null;
        return (best>=.60 && margin>=.10 || best>=.45 && margin>=.25) ? ranked[0].Row : null;
    }

    private static bool HandwritingMatch(string key, string name)
    {
        var words = name.Split(' ');
        if (words.Length < 2) return false;
        // A dropped short interior word is safe only with an exact remaining phrase.
        for (int i=1;i<words.Length-1;i++)
            if (words[i].Length <= 3 && key == Key(string.Concat(words.Where((_,j)=>j!=i)))) return true;
        static string Strokes(string s) => s.Replace('w','n').Replace('u','m');
        var target = Key(name);
        if (key[0]!=target[0] || Math.Abs(key.Length-target.Length)>1) return false;
        return DamerauLevenshtein.Bounded(Strokes(key),Strokes(target),2)>=0;
    }

    internal static (OcrLineBox Header, OcrLineBox Footer)? Locate(IReadOnlyList<OcrLineBox> lines)
    {
        foreach (var header in lines.Where(l=>Like(l.Text,"Island Rumours")))
        {
            double width = header.Right-header.Left;
            var footer = lines.Where(l=>l.CenterY-header.CenterY > width*.65 &&
                l.CenterY-header.CenterY < width*1.35 &&
                Math.Abs(l.Left+l.Right-header.Left-header.Right)<width*.4 &&
                Like(l.Text,"Requires","Consumes")).OrderBy(l=>l.Top).FirstOrDefault();
            if (footer!=null) return (header,footer);
        }
        // The pale tab can vanish in OCR. Estimate its position from the two
        // dark labels bracketing the paper instead.
        foreach (var intro in lines.Where(l=>Like(l.Text,"Use a logbook to chart the area")))
        {
            double width = intro.Right-intro.Left;
            double mid = (intro.Left+intro.Right)/2;
            var footer = lines.FirstOrDefault(l=>Like(l.Text,"Requires","Consumes") &&
                Math.Abs((l.Left+l.Right)/2-mid)<width*.12 &&
                l.CenterY-intro.CenterY>width*.49 && l.CenterY-intro.CenterY<width*.82);
            if (footer==null) continue;
            double y = intro.CenterY + (footer.CenterY-intro.CenterY)*.18;
            return (new("Island Rumours",mid-width*.28,y-intro.Height/2,
                mid+width*.28,y+intro.Height/2),footer);
        }
        return null;
    }

    public static RumourPanel? Detect(IEnumerable<OcrLineBox> lines, bool maps = false)
    {
        var ordered = lines.OrderBy(l => l.Top).ToArray();
        foreach (var header in ordered.Reverse().Where(l => Like(l.Text,"Island Rumours","Uncharted Waters")))
        {
            double center = (header.Left + header.Right)/2;
            double radius = Math.Max(header.Right-header.Left, header.Height*7);
            var column = ordered.Where(l => l.CenterY > header.Bottom &&
                Math.Abs((l.Left+l.Right)/2-center) < radius).ToArray();
            int end = Array.FindIndex(column,l => Like(l.Text,"Requires","Consumes","Expedition Logbook"));
            if (end < 1) continue;
            var rows = column.Take(end).Where(l => Key(l.Text).Length >= 3 &&
                !Like(l.Text,"Use a logbook to chart the area","Island Rumours","Requires","Consumes")).ToArray();
            if (rows.Length is < 1 or > 10) continue;
            return new(Math.Min(header.Left,rows.Min(l=>l.Left)),Math.Max(header.Right,rows.Max(l=>l.Right)),
                header.Top, rows.Select(l => Resolve(l.Text)).ToArray(),
                LayoutVerified: Like(header.Text,"Island Rumours") && Like(column[end].Text,"Consumes","Requires"),
                Bounds: rows);
        }
        if (maps && !ordered.Any(l => Like(l.Text,"Island Rumours","Uncharted Waters")))
        {
            var catalog = Islands;
            foreach (var line in ordered)
            {
                var match = catalog.FirstOrDefault(r => Key(r.Map) == Key(line.Text));
                if (match != null) return new(line.Left,line.Right,line.Top,[match],true,"Открытая карта");
            }
        }
        return null;
    }
}

internal sealed class RumourHistory
{
    private RumourPanel? current, pending;
    private int misses;

    public RumourPanel? Update(RumourPanel? read)
    {
        if (read == null)
        {
            pending = null;
            if (++misses >= 2) current = null;
            return current;
        }
        misses = 0;
        if (current != null && current.Opened == read.Opened && current.Rows.Length == read.Rows.Length &&
            Math.Abs(current.Top-read.Top) < 30 && Math.Abs(current.Left-read.Left) < 60)
        {
            var stable = (Rumour[])read.Rows.Clone();
            for (int i=0; i<read.Rows.Length; i++)
            {
                var old = current.Rows[i];
                var next = read.Rows[i];
                if (old.Rating != "?" && next != old && pending?.Rows[i] != next &&
                    (next.Rating != "?" || pending?.Rows[i].Rating != "?"))
                {
                    stable[i] = old;
                }
            }
            pending = read;
            return current = read with { Rows = stable };
        }
        pending = null;
        return current = read;
    }
}
