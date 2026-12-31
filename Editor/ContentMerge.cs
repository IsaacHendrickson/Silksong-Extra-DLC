using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SilksongExtraDLC.Editor;

/// <summary>
/// Combines two changed versions of one Architect file, given the version both started from. Works object by
/// object, so an edit to one wall doesn't hold back an update to the enemy next to it. When both sides changed
/// the same object, "mine" wins and the object is reported.
/// </summary>
public static class ContentMerge
{
    // The lists in a room or prefab file, and what tells their entries apart.
    private static readonly (string Name, Func<JToken, string> Key)[] RoomLists =
    [
        ("placements", o => Text(o["placement"]?["pid"]) ?? Canonical(o)),
        ("tilemap", Canonical),
        ("script", o => Text(o["block_id"]) ?? Canonical(o)),
        ("comments", Canonical)
    ];

    // The one in workshop.json
    private static readonly (string Name, Func<JToken, string> Key)[] WorkshopLists =
        [("items", o => $"{Text(o["type"])} {Text(o["name"])}")];

    /// <summary>Each text may be null, which means the file doesn't exist. So may the result.</summary>
    public static string? Merge(string file, string? start, string? mine, string? theirs, ICollection<string> conflicts)
    {
        var workshop = file == "workshop.json";
        var lists = workshop ? WorkshopLists : RoomLists;
        var (from, own, other) = (Parse(file, start), Parse(file, mine), Parse(file, theirs));

        // Keeps the exact text when there is nothing to combine.
        if (Same(own, from, lists) || Same(own, other, lists)) return theirs;
        if (Same(other, from, lists)) return mine;

        var result = new JObject();
        foreach (var (name, key) in lists)
        {
            var merged = MergeList(Index(from, name, key), Index(own, name, key), Index(other, name, key),
                k => conflicts.Add($"{file}: {k}"));
            if (merged.Count > 0 || name != "comments") result[name] = merged;
        }

        // Architect deletes a room's file when nothing is left in it.
        if (!workshop && result.Properties().All(p => !p.Value.HasValues)) return null;
        return result.ToString(Formatting.Indented);
    }

    private static JArray MergeList(Dictionary<string, JToken> from, Dictionary<string, JToken> own,
        Dictionary<string, JToken> other, Action<string> onConflict)
    {
        var merged = new JArray();
        // An object that is in neither list was removed on both sides.
        foreach (var key in own.Keys.Concat(other.Keys.Where(k => !own.ContainsKey(k))))
        {
            var (before, mine, theirs) = (Find(from, key), Find(own, key), Find(other, key));
            var picked = mine;
            if (Same(mine, before)) picked = theirs;
            else if (!Same(theirs, before) && !Same(mine, theirs)) onConflict(key);
            if (picked != null) merged.Add(picked);
        }

        return merged;
    }

    private static JToken? Find(Dictionary<string, JToken> list, string key) => list.TryGetValue(key, out var o) ? o : null;

    private static Dictionary<string, JToken> Index(JObject file, string list, Func<JToken, string> key)
    {
        var index = new Dictionary<string, JToken>();
        if (file[list] is not JArray entries) return index;
        foreach (var entry in entries.Where(e => e.Type != JTokenType.Null))
        {
            var name = key(entry);
            var unique = name;
            for (var copy = 2; index.ContainsKey(unique); copy++) unique = $"{name} #{copy}";
            index[unique] = entry;
        }

        return index;
    }

    private static JObject Parse(string file, string? text)
    {
        if (text == null) return new JObject();
        try
        {
            // Dates must stay text, or they'd be written back differently.
            using var reader = new JsonTextReader(new System.IO.StringReader(text)) { DateParseHandling = DateParseHandling.None };
            // Architect's oldest room files are only the list of objects.
            return JToken.ReadFrom(reader) switch
            {
                JObject content => content,
                JArray placements => new JObject { ["placements"] = placements },
                _ => throw new JsonException("it holds no content")
            };
        }
        catch (JsonException problem)
        {
            throw new InvalidOperationException($"{file} is damaged: {problem.Message}", problem);
        }
    }

    private static bool Same(JObject a, JObject b, (string Name, Func<JToken, string> Key)[] lists) => lists.All(list =>
    {
        var (x, y) = (Index(a, list.Name, list.Key), Index(b, list.Name, list.Key));
        return x.Count == y.Count && x.All(o => Same(o.Value, Find(y, o.Key)));
    });

    private static bool Same(JToken? a, JToken? b) =>
        a == null || b == null ? a == b : Canonical(a) == Canonical(b);

    private static string? Text(JToken? value) => value?.Type == JTokenType.String ? (string?)value : null;

    /// <summary>
    /// The same text for the same content, however it was written. Architect rewrites numbers and leaves out
    /// empty lists whenever it saves a room, which mustn't look like an edit.
    /// </summary>
    private static string Canonical(JToken value)
    {
        switch (value)
        {
            case JObject o:
                var parts = o.Properties()
                    .Where(p => p.Value.Type != JTokenType.Null && (p.Value is not JContainer c || c.HasValues))
                    .OrderBy(p => p.Name, StringComparer.Ordinal)
                    .Select(p => $"{JsonConvert.ToString(p.Name)}:{Canonical(p.Value)}");
                return "{" + string.Join(",", parts) + "}";
            case JArray a:
                return "[" + string.Join(",", a.Select(Canonical)) + "]";
        }

        // Settings are stored as text even when they are numbers, switches or positions.
        var text = Convert.ToString(((JValue)value).Value, CultureInfo.InvariantCulture) ?? "";
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
        {
            // Adding zero turns -0 into 0.
            return (Math.Round(number, 3) + 0.0).ToString("0.###", CultureInfo.InvariantCulture);
        }

        if (bool.TryParse(text, out var on)) return on ? "true" : "false";
        if (text.StartsWith("{", StringComparison.Ordinal))
        {
            try
            {
                return Canonical(JObject.Parse(text));
            }
            catch (JsonException)
            {
                // Ordinary text that happens to start with a brace
            }
        }

        return JsonConvert.ToString(text);
    }
}
