using PhoneBox.Agent;
using Xunit;

/// <summary>Power on Linux: power-profiles-daemon's profiles as the power plans and logind's sleep, restart, shut down and
/// hibernate (busctl --json=short answers as systemd 262 and power-profiles-daemon 0.30 give them).</summary>
public sealed class LinuxPowerTests
{
    private const string Ppd = "org.freedesktop.UPower.PowerProfiles";
    private const string Profiles = """{"type":"aa{sv}","data":[{"Profile":{"type":"s","data":"power-saver"},"CpuDriver":{"type":"s","data":"intel_pstate"},"PlatformDriver":{"type":"s","data":"platform_profile"},"Driver":{"type":"s","data":"multiple"}},{"Profile":{"type":"s","data":"balanced"},"CpuDriver":{"type":"s","data":"intel_pstate"},"PlatformDriver":{"type":"s","data":"platform_profile"},"Driver":{"type":"s","data":"multiple"}},{"Profile":{"type":"s","data":"performance"},"CpuDriver":{"type":"s","data":"intel_pstate"},"PlatformDriver":{"type":"s","data":"platform_profile"},"Driver":{"type":"s","data":"multiple"}}]}""";

    private sealed class Fake
    {
        public readonly List<string> Calls = [];
        public readonly List<string> Ran = [];
        public string? Daemon = Ppd;
        public string Active = "balanced";
        public Dictionary<string, string> Can = new() { ["CanSuspend"] = "yes", ["CanReboot"] = "yes", ["CanPowerOff"] = "yes", ["CanHibernate"] = "na" };

        public LinuxPower Power() => new(args =>
        {
            var line = string.Join(' ', args);
            Calls.Add(line);
            if (Daemon is not null && line.StartsWith("get-property " + Daemon + " ") && line.EndsWith(" Profiles")) return Profiles;
            if (Daemon is not null && line.StartsWith("get-property " + Daemon + " ") && line.EndsWith(" ActiveProfile"))
                return "{\"type\":\"s\",\"data\":\"" + Active + "\"}";
            if (Daemon is not null && line.StartsWith("set-property " + Daemon + " ")) { Active = args[^1]; return ""; }
            if (line.StartsWith("call org.freedesktop.login1 ") && Can.TryGetValue(args[^1], out var answer))
                return "{\"type\":\"s\",\"data\":[\"" + answer + "\"]}";
            return null; // no such service: busctl fails
        }, verb => { Ran.Add(verb); return true; }, later: act => act());
    }

    [Fact]
    public void TheProfilesAreThePowerPlansWithTheActiveOneMarked()
    {
        var fake = new Fake();
        Assert.Equal(
        [
            new DeckItem("power-saver", "Power saver", "power-plan", "Available"),
            new DeckItem("balanced", "Balanced", "power-plan", "Active"),
            new DeckItem("performance", "Performance", "power-plan", "Available"),
        ], fake.Power().Plans());
    }

    [Fact]
    public void ADaemonOlderThan020AnswersOnItsOldName()
    {
        var fake = new Fake { Daemon = "net.hadess.PowerProfiles", Active = "performance" };
        Assert.Equal("performance", Assert.Single(fake.Power().Plans(), p => p.State == "Active").Id);
    }

    [Fact]
    public void WithoutPowerProfilesDaemonThereAreNoPlans()
    {
        var fake = new Fake { Daemon = null };
        Assert.Empty(fake.Power().Plans());
        Assert.False(fake.Power().SetPlan("balanced"));
    }

    [Fact]
    public void OnlyAProfileTheDaemonListsIsSet()
    {
        var fake = new Fake();
        Assert.True(fake.Power().SetPlan("performance"));
        Assert.Equal("performance", fake.Active);
        Assert.Contains($"set-property {Ppd} /org/freedesktop/UPower/PowerProfiles {Ppd} ActiveProfile s performance", fake.Calls);

        Assert.False(fake.Power().SetPlan("turbo"));
        Assert.False(fake.Power().SetPlan("balanced; reboot"));
        Assert.Equal("performance", fake.Active);
    }

    [Theory]
    [InlineData("sleep", "CanSuspend", "suspend")]
    [InlineData("restart", "CanReboot", "reboot")]
    [InlineData("shutdown", "CanPowerOff", "poweroff")]
    public void AnActionLogindAllowsRuns(string action, string check, string verb)
    {
        var fake = new Fake();
        Assert.True(fake.Power().Power(action));
        Assert.Contains($"call org.freedesktop.login1 /org/freedesktop/login1 org.freedesktop.login1.Manager {check}", fake.Calls);
        Assert.Equal([verb], fake.Ran);
    }

    [Theory]
    [InlineData("na")]        // hibernate without a swap big enough
    [InlineData("challenge")] // a password nobody is there to type
    [InlineData("no")]
    public void AnActionLogindDoesNotAllowWithoutAPasswordDoesNotRun(string answer)
    {
        var fake = new Fake();
        fake.Can["CanHibernate"] = answer;
        Assert.False(fake.Power().Power("hibernate"));
        Assert.Empty(fake.Ran);
    }

    [Theory]
    [InlineData("hybrid-sleep")]
    [InlineData("suspend")] // logind's word, not the phone's
    [InlineData("")]
    public void AnythingButTheFourActionsIsRefusedWithoutAskingLogind(string action)
    {
        var fake = new Fake();
        Assert.False(fake.Power().Power(action));
        Assert.Empty(fake.Calls);
        Assert.Empty(fake.Ran);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("""{"type":"aa{sv}","data":[{"Profile":{"type":"s","data":"bad name!"}}]}""")]
    public void AnUnexpectedAnswerListsNoProfiles(string? json) => Assert.Empty(LinuxPower.ParseProfiles(json));

    [Fact]
    public void BusctlStringsAreReadFromPropertiesAndMethodsAlike()
    {
        Assert.Equal("balanced", LinuxPower.Text("""{"type":"s","data":"balanced"}"""));
        Assert.Equal("yes", LinuxPower.Text("""{"type":"s","data":["yes"]}"""));
        Assert.Null(LinuxPower.Text("""{"type":"b","data":[true]}"""));
        Assert.Null(LinuxPower.Text(null));
    }
}
