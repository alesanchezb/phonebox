using Microsoft.AspNetCore.Http;
using PhoneBox.Agent;
using Xunit;

// niri's event stream as NiriState reads it: lines in the shape niri 26.04 sends them
public sealed class NiriTests
{
    private const string Workspaces = """
        {"WorkspacesChanged":{"workspaces":[
          {"id":3,"idx":1,"name":null,"output":"HDMI-A-1","is_urgent":false,"is_active":true,"is_focused":true,"active_window_id":10},
          {"id":4,"idx":2,"name":null,"output":"HDMI-A-1","is_urgent":false,"is_active":false,"is_focused":false,"active_window_id":null},
          {"id":2,"idx":1,"name":null,"output":"DP-1","is_urgent":false,"is_active":true,"is_focused":false,"active_window_id":11},
          {"id":5,"idx":2,"name":"notes","output":"DP-1","is_urgent":false,"is_active":false,"is_focused":false,"active_window_id":12}]}}
        """;
    private const string Windows = """
        {"WindowsChanged":{"windows":[
          {"id":10,"title":"Secret bank tab — Zen","app_id":"zen","pid":100,"workspace_id":3,"is_focused":true,"is_floating":false,"is_urgent":false},
          {"id":13,"title":"~/notes","app_id":"org.gnome.Nautilus","pid":101,"workspace_id":3,"is_focused":false,"is_floating":false,"is_urgent":false},
          {"id":11,"title":"nvim","app_id":"Alacritty","pid":102,"workspace_id":2,"is_focused":false,"is_floating":false,"is_urgent":false},
          {"id":12,"title":"Vault","app_id":"obsidian","pid":103,"workspace_id":5,"is_focused":false,"is_floating":false,"is_urgent":false}]}}
        """;

    private static NiriState Loaded()
    {
        var state = new NiriState();
        state.Apply("""{"Ok":"Handled"}""");
        state.Apply(Workspaces.ReplaceLineEndings(""));
        state.Apply(Windows.ReplaceLineEndings(""));
        return state;
    }

    [Fact]
    public void TheStateIsReadyOnlyOnceBothFullListsArrived()
    {
        var state = new NiriState();
        state.Apply(Workspaces.ReplaceLineEndings(""));
        Assert.False(state.WaitLoaded(TimeSpan.Zero));
        state.Apply(Windows.ReplaceLineEndings(""));
        Assert.True(state.WaitLoaded(TimeSpan.Zero));
        state.Reset();
        Assert.False(state.WaitLoaded(TimeSpan.Zero));
        Assert.Empty(state.Desktops());
        Assert.Null(state.FrontApp);
    }

    [Fact]
    public void WorkspacesComeByOutputThenNumberWithTheirAppsButNoTitles()
    {
        var desks = Loaded().Desktops();
        Assert.Equal([2L, 5L, 3L, 4L], desks.Select(d => d.Id));
        Assert.Equal(["Alacritty"], desks[0].Apps);
        Assert.Equal("notes", desks[1].Name);
        Assert.Equal(["obsidian"], desks[1].Apps);
        Assert.Equal(["zen", "Nautilus"], desks[2].Apps);
        Assert.Empty(desks[3].Apps);
        Assert.True(desks[2].Focused);
        Assert.True(desks[0].Active);
        Assert.False(desks[0].Focused);
        var json = System.Text.Json.JsonSerializer.Serialize(desks);
        Assert.DoesNotContain("Secret", json);
        Assert.DoesNotContain("nvim", json);
    }

    [Fact]
    public void TheFrontAppFollowsFocusOpeningAndClosing()
    {
        var state = Loaded();
        Assert.Equal("zen", state.FrontApp);
        state.Apply("""{"WindowFocusChanged":{"id":11}}""");
        Assert.Equal("Alacritty", state.FrontApp);
        state.Apply("""{"WindowOpenedOrChanged":{"window":{"id":20,"title":"x","app_id":"org.kde.dolphin","workspace_id":4,"is_focused":true}}}""");
        Assert.Equal("org.kde.dolphin", state.FrontApp);  // rules match the full app id
        Assert.Equal(["dolphin"], state.Desktops().Single(d => d.Id == 4).Apps);
        state.Apply("""{"WindowClosed":{"id":20}}""");
        Assert.Null(state.FrontApp);
        state.Apply("""{"WindowFocusChanged":{"id":null}}""");
        Assert.Null(state.FrontApp);
    }

    [Fact]
    public void ActivatingAWorkspaceMovesOnlyItsOutputAndTheFocus()
    {
        var state = Loaded();
        state.Apply("""{"WorkspaceActivated":{"id":4,"focused":true}}""");
        var desks = state.Desktops().ToDictionary(d => d.Id);
        Assert.True(desks[4].Active && desks[4].Focused);
        Assert.False(desks[3].Active || desks[3].Focused);
        Assert.True(desks[2].Active);                     // the other screen keeps its workspace
        // activated without focus (another output's): the focus stays where it was
        state.Apply("""{"WorkspaceActivated":{"id":5,"focused":false}}""");
        desks = state.Desktops().ToDictionary(d => d.Id);
        Assert.True(desks[5].Active && !desks[5].Focused);
        Assert.False(desks[2].Active);
        Assert.True(desks[4].Focused && desks[4].Active);
        state.Apply("""{"WorkspaceUrgencyChanged":{"id":5,"urgent":true}}""");
        Assert.True(state.Desktops().Single(d => d.Id == 5).Urgent);
        Assert.True(state.HasWorkspace(5));
        Assert.False(state.HasWorkspace(99));
    }

    [Fact]
    public void LinesItCannotUseChangeNothing()
    {
        var state = Loaded();
        foreach (var line in new[] { "", "not json", "[]", """{"Err":"error parsing request"}""", """{"KeyboardLayoutsChanged":{"keyboard_layouts":{"names":["us"],"current_idx":0}}}""",
                     """{"WorkspaceActivated":{"id":"3","focused":true}}""", """{"WindowClosed":{}}""", """{"A":{},"B":{}}""" })
            state.Apply(line);
        Assert.Equal("zen", state.FrontApp);
        Assert.Equal(4, state.Desktops().Count);
    }

    [Theory]
    [InlineData("zen", "zen")]
    [InlineData("Alacritty", "Alacritty")]
    [InlineData("org.gnome.Nautilus", "Nautilus")]
    [InlineData("com.mitchellh.ghostty", "ghostty")]
    [InlineData("md.obsidian", "md.obsidian")]
    [InlineData("trailing.dot.", "trailing.dot.")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ReverseDomainAppIdsAreShortened(string? appId, string? shown) => Assert.Equal(shown, NiriState.ShortApp(appId));

    [Fact]
    public void OnlyHandledRepliesCount()
    {
        Assert.True(Niri.Handled("""{"Ok":"Handled"}"""));
        Assert.False(Niri.Handled("""{"Err":"error parsing request"}"""));
        Assert.False(Niri.Handled("""{"Ok":{"FocusedWindow":null}}"""));
        Assert.False(Niri.Handled(null));
        Assert.False(Niri.Handled("garbage"));
    }

    [Fact]
    public void TheSocketIsTheNamedOneElseTheNewestInTheRuntimeFolder()
    {
        var dir = Directory.CreateTempSubdirectory("phonebox-niri-");
        try
        {
            var older = Path.Combine(dir.FullName, "niri.wayland-1.100.sock");
            var newer = Path.Combine(dir.FullName, "niri.wayland-1.200.sock");
            File.WriteAllText(older, ""); File.SetLastWriteTimeUtc(older, DateTime.UtcNow.AddHours(-1));
            File.WriteAllText(newer, "");
            var env = new Dictionary<string, string?> { ["XDG_RUNTIME_DIR"] = dir.FullName };
            Assert.Equal(newer, Niri.SocketPath(k => env.GetValueOrDefault(k), Directory.GetFiles));
            env["NIRI_SOCKET"] = older;
            Assert.Equal(older, Niri.SocketPath(k => env.GetValueOrDefault(k), Directory.GetFiles));
            env["NIRI_SOCKET"] = Path.Combine(dir.FullName, "gone.sock"); // niri restarted: its old socket is gone
            Assert.Equal(newer, Niri.SocketPath(k => env.GetValueOrDefault(k), Directory.GetFiles));
            File.Delete(older); File.Delete(newer);
            Assert.Null(Niri.SocketPath(k => env.GetValueOrDefault(k), Directory.GetFiles));
        }
        finally { dir.Delete(true); }
    }

    // ---- pictures ----

    private sealed class Clock { public long Now = 10_000; }

    [Fact]
    public void AScreenIsCapturedOnceItHasBeenStillAfterAChange()
    {
        var state = Loaded();
        var clock = new Clock();
        var captured = new List<string>();
        var shots = new NiriPreviews(state, o => { captured.Add(o); return [1, 2, 3]; }, () => clock.Now);

        shots.Tick();                                   // first sight: not still yet
        Assert.Empty(captured);
        clock.Now += NiriPreviews.SettleMs;
        shots.Tick();                                   // both screens, as the workspaces they show
        Assert.Equal(["HDMI-A-1", "DP-1"], captured.Order().Reverse());
        Assert.NotNull(shots.Stamp(3));
        Assert.NotNull(shots.Stamp(2));
        Assert.Null(shots.Stamp(4));                    // not shown since: no picture
        var first = shots.Stamp(3);

        clock.Now += 10_000;
        shots.Tick();                                   // nothing changed: no new capture
        Assert.Equal(2, captured.Count);

        state.Apply("""{"WorkspaceActivated":{"id":4,"focused":true}}""");
        shots.Tick();
        clock.Now += 500;
        shots.Tick();                                   // not still long enough
        Assert.Equal(2, captured.Count);
        clock.Now += NiriPreviews.SettleMs;
        shots.Tick();
        Assert.Equal(3, captured.Count);
        Assert.Equal("HDMI-A-1", captured[^1]);
        Assert.NotNull(shots.Stamp(4));                 // the picture is the newly shown workspace's
        Assert.Equal(first, shots.Stamp(3));            // and the one it left keeps its last one
        Assert.Equal([1, 2, 3], shots.Jpeg(4));
    }

    [Fact]
    public void ACaptureDuringWhichTheScreenMovedOnIsDropped()
    {
        var state = Loaded();
        var clock = new Clock();
        var shots = new NiriPreviews(state, o =>
        {
            // the user switches while grim runs
            if (o == "HDMI-A-1") state.Apply("""{"WorkspaceActivated":{"id":4,"focused":true}}""");
            return [9];
        }, () => clock.Now);
        shots.Tick();
        clock.Now += NiriPreviews.SettleMs;
        shots.Tick();
        Assert.Null(shots.Stamp(3));
        Assert.Null(shots.Stamp(4));
        Assert.NotNull(shots.Stamp(2));                 // the other screen did not move
    }

    [Fact]
    public void AScreenThatNeverStaysStillIsCapturedAtMostEveryMaxWait()
    {
        var state = Loaded();
        var clock = new Clock();
        var captured = new List<string>();
        var shots = new NiriPreviews(state, o => { captured.Add(o); return [5]; }, () => clock.Now);
        // a terminal on DP-1 whose title (a spinner) changes twice a second
        void Spin() => state.Apply("""{"WindowOpenedOrChanged":{"window":{"id":11,"title":"⠋","app_id":"Alacritty","workspace_id":2,"is_focused":false}}}""");
        int DpShots() => captured.Count(o => o == "DP-1");

        for (var ms = 0L; ms < NiriPreviews.MaxWaitMs; ms += 500) { shots.Tick(); Spin(); clock.Now += 500; }
        Assert.Equal(0, DpShots());                     // never still: no picture yet
        Assert.Contains("HDMI-A-1", captured);          // the still screen did not wait
        shots.Tick();
        Assert.Equal(1, DpShots());                     // waited long enough: taken anyway
        Assert.NotNull(shots.Stamp(2));

        for (var ms = 500L; ms <= NiriPreviews.MaxWaitMs; ms += 500) { Spin(); clock.Now += 500; shots.Tick(); }
        Assert.Equal(1, DpShots());                     // not again within a full wait
        Spin(); clock.Now += 500; shots.Tick();
        Assert.Equal(2, DpShots());

        // a switch to another workspace just as the wait runs out starts it again: no picture mid-switch
        for (var ms = 500L; ms < NiriPreviews.MaxWaitMs; ms += 500) { Spin(); clock.Now += 500; shots.Tick(); }
        state.Apply("""{"WorkspaceActivated":{"id":5,"focused":false}}""");
        clock.Now += 1000; shots.Tick();
        Assert.Equal(2, DpShots());
    }

    [Fact]
    public void WindowEventsMarkOnlyTheScreenTheyChange()
    {
        var state = Loaded();
        long Version(string output) => state.Shown().Single(x => x.Output == output).Version;
        var (dp, hdmi) = (Version("DP-1"), Version("HDMI-A-1"));
        state.Apply("""{"WindowOpenedOrChanged":{"window":{"id":30,"app_id":"foot","workspace_id":2,"is_focused":false}}}""");
        Assert.Equal((dp + 1, hdmi), (Version("DP-1"), Version("HDMI-A-1")));
        state.Apply("""{"WindowLayoutsChanged":{"changes":[[10,{"tile_size":[100.0,100.0]}]]}}""");
        Assert.Equal(hdmi + 1, Version("HDMI-A-1"));
        state.Apply("""{"WindowOpenedOrChanged":{"window":{"id":30,"app_id":"foot","workspace_id":3,"is_focused":false}}}"""); // moved across
        Assert.Equal((dp + 2, hdmi + 2), (Version("DP-1"), Version("HDMI-A-1")));
        state.Apply("""{"WindowClosed":{"id":30}}""");
        Assert.Equal(hdmi + 3, Version("HDMI-A-1"));
        state.Apply("""{"WorkspaceActiveWindowChanged":{"workspace_id":2,"active_window_id":11}}""");
        Assert.Equal(dp + 3, Version("DP-1"));
    }

    [Fact]
    public void PicturesOfGoneWorkspacesAndClearedOnesAreDropped()
    {
        var state = Loaded();
        var clock = new Clock();
        var shots = new NiriPreviews(state, _ => [7], () => clock.Now);
        shots.Tick(); clock.Now += NiriPreviews.SettleMs; shots.Tick();
        Assert.NotNull(shots.Stamp(2));
        state.Apply("""{"WorkspacesChanged":{"workspaces":[{"id":3,"idx":1,"name":null,"output":"HDMI-A-1","is_urgent":false,"is_active":true,"is_focused":true}]}}""");
        shots.Tick();
        Assert.Null(shots.Stamp(2));
        Assert.NotNull(shots.Stamp(3));
        shots.Clear();
        Assert.Null(shots.Stamp(3));
        Assert.Null(shots.Jpeg(3));
    }

    [Fact]
    public void OutputWidthsComeFromTheLogicalSizeOfEnabledOutputs()
    {
        var widths = Niri.OutputWidths("""{"Ok":{"Outputs":{"DP-1":{"name":"DP-1","logical":{"x":0,"y":0,"width":1920,"height":1080,"scale":1.0}},"eDP-1":{"name":"eDP-1","logical":null}}}}""");
        Assert.Equal(1920, widths["DP-1"]);
        Assert.False(widths.ContainsKey("eDP-1"));
        Assert.Empty(Niri.OutputWidths(null));
        Assert.Empty(Niri.OutputWidths("""{"Err":"x"}"""));
        Assert.Empty(Niri.OutputWidths("nope"));
    }

    [Fact]
    public void ThePhoneMayAskForAWorkspacePictureOverWifiAndUsb()
    {
        // the phone's transports pass the same list; the picture itself is gated by the widget's option and the screen switches
        var path = new PathString("/api/controls/desktop-preview");
        Assert.True(Lan.AllowedOverLan(path));
        Assert.True(UsbLink.Allowed("GET", path));
        Assert.True(BrowserPanel.AllowedForBrowser(path, "GET"));
        Assert.False(Lan.AllowedOverLan(new PathString("/api/controls/desktop-preview/4")));
    }
}
