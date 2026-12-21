using PhoneBox.Agent;
using Xunit;

/// <summary>
/// A Claude Code chat's own task list (TaskCreate / TaskUpdate) on the AI sessions widget: read from
/// &lt;config folder&gt;/tasks/&lt;sessionId&gt;, sent only with Settings › Claude Code › task progress on, and its words
/// only with chat titles on.
/// </summary>
public sealed class ClaudeTaskProgressTests : IDisposable
{
    private readonly string _home = Directory.CreateTempSubdirectory("phonebox-claude-tasks-").FullName;
    private const string Session = "f03a5e4b-3b86-420c-a4a5-b4abb1d2c05d";

    private string ClaudeDir => Path.Combine(_home, ".claude");

    private void WriteList(string folder)
    {
        var dir = Directory.CreateDirectory(Path.Combine(ClaudeDir, "tasks", folder)).FullName;
        // the shape Claude Code writes: no updatedAt, and a description that must never be read out
        File.WriteAllText(Path.Combine(dir, "1.json"), """
            {"id":"1","subject":"Read the reader","description":"private plan","activeForm":"Reading","status":"completed","blocks":[],"blockedBy":[]}
            """);
        File.WriteAllText(Path.Combine(dir, "2.json"), """
            {"id":"2","subject":"Wire the feed","description":"private plan","activeForm":"Wiring","status":"in_progress","blocks":[],"blockedBy":[]}
            """);
        File.WriteAllText(Path.Combine(dir, "3.json"), """
            {"id":"3","subject":"Draw the row","description":"private plan","activeForm":"Drawing","status":"pending","blocks":[],"blockedBy":[]}
            """);
        // Claude Code's own bookkeeping files sit beside the tasks and are not tasks
        File.WriteAllText(Path.Combine(dir, ".highwatermark"), "3");
        File.WriteAllText(Path.Combine(dir, ".lock"), "");
    }

    private static AgentSession Row(string id, string tool = "claude") =>
        new(id, tool, "phonebox", "phonebox", "busy", null, 0, 0);

    [Fact]
    public void ReadsTheListClaudeCodeKeepsForTheChat()
    {
        WriteList(Session);
        var p = WorkBuddyTasks.ForClaude(Session, ClaudeDir, titles: true, steps: true);
        Assert.NotNull(p);
        Assert.Equal(1, p!.Value.Done);
        Assert.Equal(3, p.Value.Total);
        Assert.Equal("Wire the feed", p.Value.Current);
        Assert.Equal(["Read the reader", "Wire the feed", "Draw the row"], p.Value.Steps.Select(s => s.Subject));
        Assert.Equal(["completed", "in_progress", "pending"], p.Value.Steps.Select(s => s.Status));
    }

    [Fact]
    public void WithoutTitlesOnlyTheCountsAndStatesGo()
    {
        WriteList(Session);
        var p = WorkBuddyTasks.ForClaude(Session, ClaudeDir, titles: false, steps: true);
        Assert.NotNull(p);
        Assert.Equal(3, p!.Value.Total);
        Assert.Null(p.Value.Current);
        Assert.All(p.Value.Steps, s => Assert.Null(s.Subject));
        Assert.Equal(["completed", "in_progress", "pending"], p.Value.Steps.Select(s => s.Status));
    }

    [Theory]
    [InlineData("../other")]
    [InlineData("..")]
    [InlineData("a/b")]
    [InlineData("")]
    public void AnIdThatIsNotOneFolderNameReadsNothing(string id)
    {
        WriteList("other");
        Assert.Null(WorkBuddyTasks.ForClaude(id, Path.Combine(ClaudeDir, "tasks", "x"), titles: true));
    }

    [Fact]
    public void AChatWithNoListHasNoEntry()
    {
        Assert.Null(WorkBuddyTasks.ForClaude(Session, ClaudeDir));
    }

    [Fact]
    public void TheFeedSendsItOnlyWithTheSwitchOn()
    {
        WriteList(Session);
        var rows = new[] { Row("claude:" + Session) };
        Assert.Empty(WorkFeed.Progress(rows, show: false, titles: false, _home,
            claude: new ClaudeConfig { ShowProgress = false, ShareSessionTitles = true }, claudeDir: _ => ClaudeDir));

        var on = WorkFeed.Progress(rows, show: false, titles: false, _home,
            claude: new ClaudeConfig { ShowProgress = true }, claudeDir: _ => ClaudeDir);
        var p = on["claude:" + Session];
        Assert.Equal((1, 3), (p.Done, p.Total));
        // Claude's own titles switch decides the words, not WorkBuddy's
        Assert.Null(p.Current);
        Assert.Equal(3, p.Steps.Count);

        var named = WorkFeed.Progress(rows, show: false, titles: false, _home,
            claude: new ClaudeConfig { ShowProgress = true, ShareSessionTitles = true }, claudeDir: _ => ClaudeDir);
        Assert.Equal("Wire the feed", named["claude:" + Session].Current);
    }

    [Fact]
    public void ARowWithNoFolderOrAnotherToolGetsNothing()
    {
        WriteList(Session);
        var rows = new[] { Row("claude:" + Session), Row("codex:" + Session, "codex") };
        var claude = new ClaudeConfig { ShowProgress = true, ShareSessionTitles = true };
        // a WSL row answers no folder: its files are only read for an opened conversation
        Assert.Empty(WorkFeed.Progress(rows, show: false, titles: false, _home, claude: claude, claudeDir: _ => null));
        var p = WorkFeed.Progress(rows, show: false, titles: false, _home, claude: claude, claudeDir: _ => ClaudeDir);
        Assert.Equal(["claude:" + Session], p.Keys);
    }

    [Fact]
    public void TheWorkFrameCarriesTheClaudeEntry()
    {
        WriteList(Session);
        var rows = new[] { Row("claude:" + Session), Row("workbuddy:abc", "workbuddy") };
        // WorkBuddy's switch off and Claude's on: only the Claude row gets an entry
        var p = WorkFeed.Progress(rows, show: false, titles: true, _home, steps: true,
            claude: new ClaudeConfig { ShowProgress = true }, claudeDir: id => id.StartsWith("claude:") ? ClaudeDir : null);
        Assert.Single(p);
        Assert.True(p.ContainsKey("claude:" + Session));
    }

    public void Dispose()
    {
        try { Directory.Delete(_home, recursive: true); } catch { /* a temp folder left behind is harmless */ }
    }
}
