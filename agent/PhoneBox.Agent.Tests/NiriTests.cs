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
}
