using EplanMcp.Contracts;
using Newtonsoft.Json.Linq;

namespace EplanMcp.Bridge.Core.Operations;

/// <summary>Resolves unplaced_functions selectors to exactly one unplaced function each (owner 2026-12-04, touch panel 8PH1).</summary>
internal static class UnplacedFunctionSelection
{
    internal static UnplacedFunctionSelector? Parse(JToken token)
    {
        if (token is not JObject row || row.Properties().Any(p => p.Name is not ("tag" or "pins" or "oid"))
            || row["tag"]?.Type != JTokenType.String
            || row["pins"] is { } pins && (pins is not JArray list || list.Any(p => p.Type != JTokenType.String))
            || row["oid"] is { } oid && oid.Type != JTokenType.Integer)
        {
            return null;
        }
        long? id = null;
        if (row["oid"] is { } value)
        {
            if (!long.TryParse(value.ToString(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out long parsed))
            { return null; }
            id = parsed;
        }
        return new UnplacedFunctionSelector { Tag = (string?)row["tag"], Pins = (row["pins"] as JArray)?.Values<string>().Select(p => p!).ToArray(), Oid = id };
    }

    internal static NamedFunctionRow[] Targets(UnplacedFunctionSelector[] selectors, NamedFunctionRow[] before)
    {
        var targets = new List<NamedFunctionRow>();
        var invalid = new List<string>();
        var missing = new List<string>();
        for (int i = 0; i < selectors.Length; i++)
        {
            UnplacedFunctionSelector selector = selectors[i];
            string at = UnplacedFunctionSelector.Path + "/" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
            NamedFunctionRow[] named = [.. before.Where(row => row.Name == selector.Tag && (selector.Oid is null || row.Oid == selector.Oid)
                && (selector.Pins is null || row.Pins is { } pins && pins.SequenceEqual(selector.Pins, StringComparer.Ordinal)))];
            NamedFunctionRow[] unplaced = [.. named.Where(row => !row.Placed)];
            if (unplaced.Length == 1)
            {
                if (targets.Any(row => row.Type == unplaced[0].Type && row.Oid == unplaced[0].Oid))
                { invalid.Add($"{at} selects the same function as an earlier selector."); }
                else
                { targets.Add(unplaced[0]); }
                continue;
            }
            if (unplaced.Length > 1)
            {
                invalid.Add($"{at} matches {unplaced.Length} unplaced functions; add oid (or pins) to pick one: " + string.Join(", ", unplaced.Select(Candidate)) + ".");
            }
            else if (named.Length > 0)
            {
                invalid.Add($"{at} matches only placed functions or functions without a verified unplaced status ("
                    + string.Join(", ", named.Select(row => Candidate(row) + (row.Page is null ? "" : " on page " + row.Page))) + "). Delete placed functions with items from eplan_page_get include_drawings.");
            }
            else
            {
                NamedFunctionRow[] sameName = [.. before.Where(row => row.Name == selector.Tag && !row.Placed)];
                missing.Add($"{at} No unplaced function '{selector.Tag}' matches" + (sameName.Length == 0 ? "." : "; unplaced functions with this name: " + string.Join(", ", sameName.Select(Candidate)) + "."));
            }
        }
        if (invalid.Count > 0)
        {
            invalid.AddRange(missing);
            throw WriteArguments.Invalid(invalid);
        }
        if (missing.Count > 0)
        {
            throw new BridgeErrorException(ErrorReason.DeviceNotFound, string.Join(" ", missing));
        }
        return [.. targets];
    }

    internal static string Describe(string[]? pins) => pins is null ? "unread" : "[" + string.Join(", ", pins.Select(p => "\"" + p + "\"")) + "]";

    private static string Candidate(NamedFunctionRow row) => $"oid {row.Oid} ({row.Category}, pins {Describe(row.Pins)})";
}
