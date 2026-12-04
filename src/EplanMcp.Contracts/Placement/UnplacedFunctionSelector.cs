namespace EplanMcp.Contracts;

/// <summary>
/// One unplaced function picked out of a device (owner 2026-12-04: a touch panel with two duplicate unplaced functions next
/// to its placed ones): the exact function name, optionally its connection point designations in native order and its
/// object identifier from a previous preview. It must match exactly one unplaced function.
/// </summary>
public sealed class UnplacedFunctionSelector
{
    public string? Tag { get; set; }
    public string[]? Pins { get; set; }
    public long? Oid { get; set; }

    public const string Path = "/unplaced_functions";

    /// <summary>Checks 1..20 well-formed, distinct selectors; a null entry is one the caller could not parse as an object.</summary>
    public static void Validate(IReadOnlyList<UnplacedFunctionSelector?>? selectors, List<string> errors)
    {
        if (selectors is null || selectors.Count is < 1 or > 20)
        {
            errors.Add(Path + " requires an array of 1..20 objects {tag, pins?, oid?}.");
        }
        if (selectors is null)
        {
            return;
        }
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < selectors.Count; i++)
        {
            string at = Path + "/" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
            UnplacedFunctionSelector? selector = selectors[i];
            if (selector is null)
            {
                errors.Add(at + " requires an object with tag and optional pins and oid only.");
                continue;
            }
            if (selector.Tag is not { Length: >= 2 and <= 128 } tag || tag.Any(char.IsControl) || string.IsNullOrWhiteSpace(tag))
            {
                errors.Add(at + "/tag requires a full function name of 2..128 characters without control characters.");
            }
            if (selector.Pins is { } pins && (pins.Length > 64 || pins.Any(p => p is null || p.Length > 64 || p.Any(char.IsControl))))
            {
                errors.Add(at + "/pins requires at most 64 connection point designations of at most 64 characters without control characters.");
            }
            if (selector.Oid is < 1)
            {
                errors.Add(at + "/oid requires a positive object identifier from a previous preview.");
            }
            string key = selector.Tag + "\n" + (selector.Pins is null ? "*" : string.Join("\n", selector.Pins)) + "\n" + selector.Oid;
            if (seen.TryGetValue(key, out int first))
            {
                errors.Add(at + " duplicates " + Path + "/" + first.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".");
            }
            else
            {
                seen.Add(key, i);
            }
        }
    }
}
