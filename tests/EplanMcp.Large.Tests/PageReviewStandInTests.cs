using System.Text.Json;

namespace EplanMcp.Large.Tests;

/// <summary>
/// v1.4.0 batch 3 (owner 2026-12-05) on a scratch page: a title-high text and a frame around a generated-by note are
/// reported by the decoration check; the official fixture pages carry no error from any of the three new checks.
/// </summary>
[Trait("Size", "Large")]
public sealed class PageReviewStandInTests(LiveEplan eplan, WriteHost host, ITestOutputHelper output) : IClassFixture<WriteHost>
{
    private static readonly string[] _checks = ["blank_black_box", "decoration", "duplicate_plc_comment"];

    [Fact]
    public async Task DecorationOnAScratchPage_IsReported()
    {
        Assert.NotNull(host);
        await using PlanStepLiveSession session = await PlanStepLiveSession.StartAsync(eplan);
        string page = (await session.CreatePagesAsync(1))[0];
        object[] items =
        [
            new { kind = "text", position = new[] { 120.0, 240.0 }, contents = new Dictionary<string, string> { ["??_??"] = "电机控制原理图" }, height_mm = 8.0 },
            new { kind = "rectangle", corners = new[] { new[] { 200.0, 40.0 }, new[] { 320.0, 72.0 } } },
            new { kind = "text", position = new[] { 208.0, 52.0 }, contents = new Dictionary<string, string> { ["??_??"] = "本图由 AI 自动生成，仅供参考" }, height_mm = 3.5 },
        ];
        await eplan.CallAsync("eplan_placement_create", new() { ["project"] = session.Project, ["page"] = page, ["items"] = items, ["layout_guard"] = "warn", ["dry_run"] = false });
        JsonElement review = await eplan.CallAsync("eplan_page_review", new() { ["project"] = session.Project, ["page"] = page, ["checks"] = _checks, ["limit"] = 50 });
        JsonElement[] issues = [.. review.GetProperty("issues").EnumerateArray()];
        output.WriteLine(string.Join("\n", issues.Select(i => i.GetRawText())));
        Assert.Contains(issues, i => i.GetProperty("code").GetString() == "title_text" && i.GetProperty("severity").GetString() == "warning");
        Assert.Contains(issues, i => i.GetProperty("code").GetString() == "note_frame" && i.GetProperty("severity").GetString() == "warning");
    }

    [Fact]
    public async Task OfficialFixturePages_HaveNoStandInErrors()
    {
        JsonElement pages = (await eplan.CallAsync("eplan_page_list", new() { ["project"] = eplan.ProjectPath, ["page_type"] = "Circuit", ["limit"] = 12 })).GetProperty("pages");
        var errors = new List<string>();
        foreach (string page in pages.EnumerateArray().Select(p => p.GetProperty("name").GetString()!))
        {
            JsonElement review = await eplan.CallAsync("eplan_page_review", new() { ["project"] = eplan.ProjectPath, ["page"] = page, ["checks"] = _checks, ["limit"] = 200 });
            JsonElement[] issues = [.. review.GetProperty("issues").EnumerateArray()];
            output.WriteLine(page + ": " + string.Join(", ", issues.GroupBy(i => i.GetProperty("code").GetString() + "/" + i.GetProperty("severity").GetString()).Select(g => g.Key + " x" + g.Count())));
            errors.AddRange(issues.Where(i => i.GetProperty("severity").GetString() == "error").Select(i => page + " " + i.GetRawText()));
        }
        Assert.Empty(errors);
    }
}
