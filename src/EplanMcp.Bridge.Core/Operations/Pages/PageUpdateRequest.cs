using System.Globalization;
using EplanMcp.Contracts;
using Newtonsoft.Json;

namespace EplanMcp.Bridge.Core.Operations;

/// <summary>
/// The checked arguments of page.update.plan and page.update.execute, with each page found by its name the way
/// eplan_page_get finds it: exactly, or ignoring case when only one page matches (docs/tools/eplan_page_update.md).
/// </summary>
internal sealed class PageUpdateRequest
{
    public const int MaxPages = 50;
    public const int MaxDescription = 500;

    private PageUpdateRequest(OpenProject project, string language, List<Page> pages)
    {
        Project = project;
        Language = language;
        Pages = pages;
    }

    public OpenProject Project { get; }

    /// <summary>The code of the language that changes, also when the tool's language was omitted.</summary>
    public string Language { get; }

    public IReadOnlyList<Page> Pages { get; }

    public Dictionary<string, PagePlotFrameState> Frames { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, double> Grids { get; } = new(StringComparer.Ordinal);

    private List<string> AvailableFrames { get; set; } = [];

    public static PageUpdateRequest Check(PageUpdateArgs args, IProjectCatalog catalog, IPageReader reader, IPageDescriptions descriptions, IPagePlotFrames? frames = null)
    {
        var violations = new List<string>();
        WriteArguments.RequireProject(args.Project, violations);
        List<PageUpdateItem> items = args.Pages ?? [];
        if (items.Count is < 1 or > MaxPages)
        {
            violations.Add($"'pages' must hold 1 to {MaxPages.ToString(CultureInfo.InvariantCulture)} pages.");
        }

        for (int i = 0; i < items.Count && i < MaxPages; i++)
        {
            string at = "pages[" + i.ToString(CultureInfo.InvariantCulture) + "]";
            if (items[i] is null)
            {
                violations.Add($"{at} must be a page object.");
                continue;
            }

            int same = items.FindIndex(0, i, p => string.Equals(p?.Name, items[i].Name, StringComparison.OrdinalIgnoreCase));
            AddIf(violations, string.IsNullOrEmpty(items[i].Name), $"{at}.name is required: a full page name as eplan_page_list returns it.");
            AddIf(violations, same >= 0 && !string.IsNullOrEmpty(items[i].Name), $"{at}.name repeats pages[{same.ToString(CultureInfo.InvariantCulture)}].name (letter case does not count).");
            AddIf(violations, items[i].Description is null && items[i].DescriptionTranslations is null && items[i].PlotFrame is null && items[i].GridSizeMm is null, $"{at}.description is required when plot_frame and grid_size_mm are omitted; an empty string clears it.");
            AddIf(violations, items[i].Description?.Length > MaxDescription, $"{at}.description must have at most {MaxDescription.ToString(CultureInfo.InvariantCulture)} characters.");
            AddIf(violations, items[i].GridSizeMm is double grid && (double.IsNaN(grid) || double.IsInfinity(grid) || grid <= 0), $"{at}.grid_size_mm must be finite and positive.");
            PageDescriptionMap.Check(items[i].DescriptionTranslations, code => descriptions.LanguageCode(code) is not null, at + ".description", violations);
            AddIf(violations, items[i].PlotFrame is not null && string.IsNullOrWhiteSpace(items[i].PlotFrame), $"{at}.plot_frame must be a nonempty exact frame name.");
        }

        string? language = descriptions.LanguageCode(string.IsNullOrWhiteSpace(args.Language) ? null : args.Language!.Trim());
        AddIf(violations, language is null, "'language' is not a language EPLAN knows; use a code like zh_CN or en_US, or omit it for EPLAN's user interface language.");
        if (violations.Count > 0)
        {
            throw WriteArguments.Invalid(violations);
        }

        OpenProject project = WriteArguments.Writable(catalog, args.Project);
        IReadOnlyList<string> names = reader.PageNames(project.Path);
        var missing = new List<string>();
        var pages = new List<Page>();
        foreach (PageUpdateItem item in items)
        {
            OperationContext.Current.ThrowIfCancellationRequested();
            string? name = Find(names, item.Name);
            if (name is null)
            {
                missing.Add(item.Name);
            }
            else
            {
                pages.Add(new Page(name, item.Description?.Length == 0 ? null : item.Description, item.Description is not null || item.DescriptionTranslations is not null, item.PlotFrame, item.DescriptionTranslations, item.GridSizeMm));
            }
        }

        if (missing.Count > 0)
        {
            throw new BridgeErrorException(
                args.Fingerprint is not null && items.Any(p => p.PlotFrame is not null || p.GridSizeMm is not null) ? ErrorReason.PlanStale : ErrorReason.PageNotFound,
                "No page has these names, so nothing was changed. Use eplan_page_list with name_prefix to find the exact page names.",
                retryable: false,
                new Dictionary<string, string> { ["project"] = project.Name, ["missing"] = string.Join("\n", missing) });
        }

        var request = new PageUpdateRequest(project, language!, pages);
        if (pages.Any(p => p.PlotFrame is not null))
        {
            if (frames is null)
            {
                throw new BridgeErrorException(ErrorReason.EplanOperationFailed, "Plot-frame access is unavailable; ask the engineer to update the Bridge.");
            }

            request.AvailableFrames = frames.Available(project.Path).Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal).ToList();
            foreach (Page page in pages.Where(p => p.PlotFrame is not null))
            {
                OperationContext.Current.ThrowIfCancellationRequested();
                // the test NFPA project 2026-11-07: after the last page with a frame is deleted the frame is no longer discoverable, yet EPLAN
                // still resolves it by name. A frame not used on a page is written and must resolve, or the batch rolls back.
                // A name that differs from a used frame only in case is a typo, refused before writing.
                if (!request.FrameInUse(page.PlotFrame!) && request.AvailableFrames.Contains(page.PlotFrame!, StringComparer.OrdinalIgnoreCase))
                {
                    throw new BridgeErrorException(args.Fingerprint is null ? ErrorReason.InvalidArgument : ErrorReason.PlanStale,
                        "The requested frame differs from a frame used by project pages only in case. Use the exact name; nothing was changed.",
                        metadata: request.UnknownFrame(page.PlotFrame!).Error.Metadata);
                }

                request.Frames[page.Name] = frames.Read(project.Path, page.Name);
            }
        }

        if (pages.Any(p => p.GridSizeMm is not null) && frames is not IPageGrid)
        { throw new BridgeErrorException(ErrorReason.EplanOperationFailed, "Page grid access is unavailable; ask the engineer to update the Bridge."); }
        foreach (Page page in pages.Where(p => p.GridSizeMm is not null))
        { request.Grids[page.Name] = ((IPageGrid)frames!).ReadGrid(project.Path, page.Name); }
        return request;
    }

    /// <summary>The plan's state: each page's name and raw description, so any change to them is PLAN_STALE.</summary>
    public string FingerprintOf(IEnumerable<(Page Page, PageDescription Before)> pages)
    {
        string descriptions = Fingerprint.Of(pages.Select(p => p.Page.Name + "\t" + (p.Before.Raw ?? string.Empty)));
        if (Grids.Count > 0)
        { descriptions = Fingerprint.Of([descriptions, JsonConvert.SerializeObject(Grids.OrderBy(p => p.Key, StringComparer.Ordinal))]); }
        return Frames.Count == 0 ? descriptions : Fingerprint.Of([descriptions,
            JsonConvert.SerializeObject(new { Project.Path, Frames = Frames.OrderBy(p => p.Key, StringComparer.Ordinal), AvailableFrames })]);
    }

    public bool GridChanges(Page page) => page.GridSizeMm is double grid && Grids[page.Name] != grid;

    /// <summary>Whether the frame is used on a project page; other names must resolve when written.</summary>
    public bool FrameInUse(string frame) => AvailableFrames.Contains(frame, StringComparer.Ordinal);

    /// <summary>INVALID_ARGUMENT for a frame EPLAN did not resolve, with the frames used on project pages.</summary>
    public BridgeErrorException UnknownFrame(string frame) => new(ErrorReason.InvalidArgument,
        $"EPLAN found no frame named '{frame}' in the project or the system master data; the entire batch was rolled back. Choose an available name or a frame file name.",
        metadata: new Dictionary<string, string>
        {
            ["available"] = string.Join("\n", AvailableFrames.Take(20).Select(n => n.Length > 200 ? n.Substring(0, 200) : n)),
            ["availableCount"] = AvailableFrames.Count.ToString(CultureInfo.InvariantCulture),
        });

    public bool FrameChanges(Page page) => page.PlotFrame is not null && Frames[page.Name].Effective != page.PlotFrame;

    /// <summary>The exact name, or the one name equal ignoring case; AMBIGUOUS_NAME when several are.</summary>
    internal static string? Find(IReadOnlyList<string> names, string wanted)
    {
        if (names.Contains(wanted, StringComparer.Ordinal))
        {
            return wanted;
        }

        string[] matches = [.. names.Where(n => string.Equals(n, wanted, StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.Ordinal)];
        return matches.Length > 1
            ? throw ProjectResolver.Ambiguous("page", wanted, matches, "Several pages have this name in different letter case; pass one of the candidates exactly.")
            : matches.FirstOrDefault();
    }

    private static void AddIf(List<string> violations, bool condition, string violation)
    {
        if (condition)
        {
            violations.Add(violation);
        }
    }

    /// <summary>One page to change: its name as EPLAN has it and the new text (null clears it).</summary>
    internal sealed class Page(string name, string? text, bool hasDescription, string? plotFrame, Dictionary<string, string>? translations, double? gridSizeMm)
    {
        public string Name { get; } = name;

        public string? Text { get; } = text;

        public bool HasDescription { get; } = hasDescription;

        public string? PlotFrame { get; } = plotFrame;
        public double? GridSizeMm { get; } = gridSizeMm;

        public IEnumerable<KeyValuePair<string, string?>> Edits(string language) => translations is null
            ? [new(language, Text)] : translations.Select(t => new KeyValuePair<string, string?>(t.Key, t.Value.Length == 0 ? null : t.Value));
    }
}
