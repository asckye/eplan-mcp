using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using EplanMcp.Workbench.Commands;
using EplanMcp.Workbench.Shell;
using EplanMcp.Workbench.Status;
using EplanMcp.Workbench.Tests.Commands;
using TiaOpenness.Gui.Localization;
using static EplanMcp.Workbench.Tests.Shell.TestWindows;

namespace EplanMcp.Workbench.Tests.Status;

/// <summary>
/// The status page in a real window (M5 design 4.4 item 4, NAV-05, STS-02, STS-03, STS-06, ERR-04, ERR-07): doctor runs
/// each time the page opens and on F5, never on its own; its groups are named cards; a suspension and a failure each have
/// their Banner.
/// </summary>
[Collection(WpfTestGroup.Name)]
[Trait("Size", "Medium")]
public sealed class StatusPageTests(WpfContext wpf)
{
    private const string Suspended = """
        {"schemaVersion":1,"hostVersion":"0.1.0","status":"warning","checks":[
          {"id":"suspension","status":"warning","zh":"写入已暂停：Line1","en":"Writes suspended: Line1"},
          {"id":"bridge.licence","status":"ok","zh":"已授权","en":"Licensed"}
        ]}
        """;

    private readonly FakeHost _host = new();

    [Fact]
    public void OpeningThePage_RunsDoctorOnce_AndShowsItsGroupsAsNamedCards_SeverityInWords()
    {
        _host.Answer = args => Reply(args, 1, Suspended);
        wpf.RunWithLanguage(AppLanguage.Chinese, () => WithPage((window, page) =>
        {
            Assert.Empty(_host.Runs); // not before the page is opened

            window.Navigate(WorkbenchPage.Status, NavigationOrigin.Shortcut);
            WpfContext.Drain();

            Assert.Equal(2, _host.Runs.Count);
            Assert.Equal("eplanmcp 0.1.0：有检查给出警告", ((TextBlock)page.FindName("Caption")).Text);
            // Workbench 4.0: what needs handling first, then what passed, each check with its group as a tag.
            CheckRow[] failing = [.. ((ItemsControl)page.FindName("FailRows")).Items.Cast<CheckRow>()];
            CheckRow[] passed = [.. ((ItemsControl)page.FindName("PassRows")).Items.Cast<CheckRow>()];
            Assert.All(failing, r => Assert.True(r.NeedsAction));
            Assert.Equal(["下一次审批", "写入暂停", "授权"], failing.Concat(passed).Select(r => r.Category).Distinct().Order(StringComparer.Ordinal));
            Assert.Contains(passed, r => r.Category == "授权" && r.Severity == "正常");
            Assert.True(((FrameworkElement)page.FindName("SuspensionBanner")).IsVisible);
            Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting((TextBlock)page.FindName("Caption")));
            Assert.Same(page.FindName("PageTitle"), System.Windows.Input.Keyboard.FocusedElement);
        }));
    }

    [Fact]
    public void RegisteringWhileEplanRuns_SaysWhyInAToast_AndKeepsTheLinesOnThePage()
    {
        const string refused = """
            {"schemaVersion":1,"action":"install","dll":"D:\\EplanMcp\\bridge\\net481\\EplanMcp.Bridge.Eplan.dll","problem":null,"results":[
              {"eplan":"C:\\Program Files\\EPLAN\\Platform\\2026.0.3\\Bin\\EPLAN.exe","version":"2026.0.3.25421","variant":"Pro Panel","result":"refused","processId":null,"notes":[],
               "problem":{"code":"eplan_running","zh":"EPLAN 正在运行（进程 5228）：请先关闭所有 EPLAN","en":"EPLAN is running (process 5228): close every EPLAN"}}]}
            """;
        _host.Answer = args => args[0] == "install-addin" ? new(1, refused) : Reply(args, 0, Snapshots.Read("doctor-json"));
        var toasts = new List<(string Text, ToastTone Tone)>();
        void Seen(string text, ToastTone tone) => toasts.Add((text, tone));
        Toasts.Wanted += Seen;
        try
        {
            wpf.RunWithLanguage(AppLanguage.Chinese, () => WithPage((window, page) =>
            {
                window.Navigate(WorkbenchPage.Status, NavigationOrigin.Shortcut);
                Until(() => _host.Runs.Count >= 2 && ((ItemsControl)page.FindName("PassRows")).Items.Count > 0);

                page.FixAsync().GetAwaiter().GetResult();
                WpfContext.Drain();

                Assert.Contains(("未完成：EPLAN 正在运行（进程 5228）：请先关闭所有 EPLAN", ToastTone.Error), toasts);
                Assert.Contains(((ItemsControl)page.FindName("FailRows")).Items.Cast<CheckRow>(), r => r.Text.Contains("已拒绝：EPLAN 正在运行", StringComparison.Ordinal));
            }));
        }
        finally
        {
            Toasts.Wanted -= Seen;
        }
    }
    [Fact]
    public void F5_AndOpeningAgain_RunDoctorAgain()
    {
        _host.Answer = args => Reply(args, 0, Snapshots.Read("doctor-json"));
        wpf.Run(() => WithPage((window, page) =>
        {
            window.Navigate(WorkbenchPage.Status, NavigationOrigin.Menu);
            WpfContext.Drain();
            MainWindow.RefreshCommand.Execute(null, window);
            WpfContext.Drain();
            window.Navigate(WorkbenchPage.Approvals, NavigationOrigin.Menu);
            window.Navigate(WorkbenchPage.Status, NavigationOrigin.Menu);
            WpfContext.Drain();

            Assert.Equal(6, _host.Runs.Count);
        }));
    }

    [Fact]
    public void WhileDoctorRuns_TheProgressShows_AndRefreshWaits()
    {
        _host.Answer = args => Reply(args, 0, Snapshots.Read("doctor-json"));
        TaskCompletionSource<HostRun> held = _host.Hold();
        wpf.Run(() => WithPage((window, page) =>
        {
            window.Navigate(WorkbenchPage.Status, NavigationOrigin.Menu);
            WpfContext.Drain();

            Assert.True(((FrameworkElement)page.FindName("Working")).IsVisible);
            Assert.False(((Button)page.FindName("RefreshButton")).IsEnabled);
            held.SetResult(new HostRun(0, Snapshots.Read("doctor-json")));
            Until(() => !((FrameworkElement)page.FindName("Working")).IsVisible);
            Assert.True(((Button)page.FindName("RefreshButton")).IsEnabled);
        }));
    }

    [Fact]
    public void ADoctorThatGivesNoResult_ShowsTheErrorBanner_WithTheCommandLine()
    {
        _host.Answer = _ => throw new HostCommandException(HostFailure.TimedOut, "eplanmcp did not finish within 60 s.");
        wpf.RunWithLanguage(AppLanguage.Chinese, () => WithPage((window, page) =>
        {
            window.Navigate(WorkbenchPage.Status, NavigationOrigin.Menu);
            WpfContext.Drain();

            Assert.StartsWith("错误：eplanmcp.exe 没有按时完成", ((TextBlock)page.FindName("ErrorText")).Text, StringComparison.Ordinal);
            Assert.StartsWith(_host.Executable + " doctor --format json", ((TextBox)page.FindName("ErrorDetails")).Text, StringComparison.Ordinal);
            Assert.False(((FrameworkElement)page.FindName("PassSection")).IsVisible); // no checks to list
        }));
    }

    [Fact]
    public void WithoutAHost_NothingRuns_AndThePageSaysWhy()
    {
        wpf.RunWithLanguage(AppLanguage.Chinese, () => WithPage(
            (window, page) =>
            {
                window.Navigate(WorkbenchPage.Status, NavigationOrigin.Menu);
                WpfContext.Drain();

                Assert.Equal("Workbench 旁边没有 eplanmcp.exe。请重新安装 EplanMcp。", ((TextBlock)page.FindName("Caption")).Text);
                Assert.False(((Button)page.FindName("RefreshButton")).IsEnabled);
                Assert.NotEmpty(AutomationProperties.GetHelpText((Button)page.FindName("RefreshButton")));
            },
            new HostCommands(null)));
        Assert.Empty(_host.Runs);
    }

    [Fact]
    public void EveryCardAndLine_HasAName_ForScreenReaders()
    {
        _host.Answer = args => Reply(args, 1, Suspended);
        wpf.Run(() => WithPage((window, page) =>
        {
            window.Navigate(WorkbenchPage.Status, NavigationOrigin.Menu);
            WpfContext.Drain();
            var peers = new List<AutomationPeer>();
            void Walk(AutomationPeer peer)
            {
                peers.Add(peer);
                foreach (AutomationPeer child in peer.GetChildren() ?? [])
                {
                    Walk(child);
                }
            }

            Walk(UIElementAutomationPeer.CreatePeerForElement(page));
            Assert.DoesNotContain(peers, p => p.GetAutomationControlType() is AutomationControlType.Group or AutomationControlType.Button && string.IsNullOrWhiteSpace(p.GetName()));
        }));
    }

    [Theory]
    [InlineData(AppLanguage.Chinese)]
    [InlineData(AppLanguage.English)]
    public void VariantCheckboxesAndActions_AreNamedAndResponsiveWhileTheHostRuns(AppLanguage language)
    {
        _host.Answer = args => Reply(args, 0, AddinViewTests.Doctor);
        wpf.RunWithLanguage(language, () => WithPage((window, page) =>
        {
            window.Navigate(WorkbenchPage.Status, NavigationOrigin.Menu);
            WpfContext.Drain();
            var register = (Button)page.FindName("RegisterButton");
            var unregister = (Button)page.FindName("UnregisterButton");
            CheckBox box = Descendants<CheckBox>(page).First();
            Assert.Equal("Electric P8", UIElementAutomationPeer.CreatePeerForElement(box).GetName());
            Assert.True(box.IsChecked); // the default choice on a machine with nothing registered
            box.IsChecked = false;
            WpfContext.Drain();
            Assert.False(register.IsEnabled);
            Assert.True(unregister.IsEnabled);
            Assert.NotEmpty(AutomationProperties.GetHelpText(register));
            box.IsChecked = true;
            WpfContext.Drain();
            TaskCompletionSource<HostRun> held = _host.Hold();
            Click(register);

            Assert.False(register.IsEnabled);
            Assert.False(unregister.IsEnabled);
            Assert.True(((FrameworkElement)page.FindName("Working")).IsVisible);
            Assert.Equal(["install-addin", "--variant", "Electric P8", "--format", "json"], _host.Runs[^1].Arguments);
            held.SetResult(AddinViewTests.Result("notConfirmed"));
            Until(() => register.IsEnabled);
            Assert.Contains(Descendants<TextBlock>(page), t => t.Text.Contains(language == AppLanguage.Chinese ? "未确认" : "Not confirmed", StringComparison.Ordinal));
            Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting((TextBlock)page.FindName("Caption")));
            Assert.NotEmpty(UIElementAutomationPeer.CreatePeerForElement(unregister).GetName());
        }));
    }

    [Fact]
    public void AnEplanWithoutTheAddin_ShowsABanner_WhoseButtonKeepsItsVariantForAfterEplanCloses()
    {
        _host.Answer = args => Reply(args, 0, AddinViewTests.Doctor);
        wpf.RunWithLanguage(AppLanguage.Chinese, () => With(window =>
        {
            var view = new StatusView(new HostCommands(_host), () => true);
            var watch = new AddinWatch(_ => throw new InvalidOperationException("not asked"), () => [], () => false, TimeProvider.System);
            window.AttachStatus(view, watch);
            var page = (StatusPage)window.FindName("StatusPage");
            window.Navigate(WorkbenchPage.Status, NavigationOrigin.Menu);
            Until(() => _host.Runs.Count >= 2);
            var banner = (Border)page.FindName("MissingBanner");
            var afterClose = (Button)page.FindName("AfterCloseButton");
            Assert.False(banner.IsVisible);

            view.Missing = new(4000, null);
            WpfContext.Drain();
            Assert.True(banner.IsVisible);
            Assert.False(afterClose.IsVisible); // which variant it is, the engineer ticks below
            Assert.Contains("看不出它是哪个变体", ((TextBlock)page.FindName("MissingText")).Text, StringComparison.Ordinal);

            view.Missing = new(5292, "Electric P8");
            watch.PendingChanged += () => view.Pending = [.. watch.Pending];
            WpfContext.Drain();
            Assert.Contains("EPLAN Electric P8（进程 5292）没有加载 EplanMcp 插件", ((TextBlock)page.FindName("MissingText")).Text, StringComparison.Ordinal);
            Click(afterClose);
            WpfContext.Drain();

            Assert.Equal(["Electric P8"], watch.Pending);
            Assert.Null(view.Missing);
            Assert.Contains("关闭全部 EPLAN 后", ((TextBlock)page.FindName("MissingText")).Text, StringComparison.Ordinal);
            Assert.Equal("取消", ((Button)page.FindName("DismissButton")).Content);
            Click((Button)page.FindName("DismissButton"));
            WpfContext.Drain();
            Assert.Empty(watch.Pending);
            Assert.False(banner.IsVisible);
        }));
    }

    private void WithPage(Action<MainWindow, StatusPage> test, HostCommands? host = null) => With(window =>
    {
        window.AttachStatus(new StatusView(host ?? new HostCommands(_host), () => true));
        test(window, (StatusPage)window.FindName("StatusPage"));
    });

    private static void Until(Func<bool> condition) => WpfContext.DrainUntil(condition, "Not in time.");

    private static HostRun Reply(string[] args, int code, string doctor) => args[0] == "addin-variants"
        ? new(0, """{"schemaVersion":2,"variants":["Electric P8","Pro Panel"],"registered":[],"running":[]}""") : new(code, doctor);

    private static List<T> Descendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        var found = new List<T>();
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is T match)
            {
                found.Add(match);
            }

            found.AddRange(Descendants<T>(child));
        }

        return found;
    }
}
