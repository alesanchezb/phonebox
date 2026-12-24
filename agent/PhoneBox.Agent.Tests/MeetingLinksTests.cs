using PhoneBox.Agent;
using Xunit;

/// <summary>The link that joins an online meeting, found in what an invitation says: only known services, only on paths that join.</summary>
public sealed class MeetingLinksTests
{
    [Theory]
    [InlineData("https://meet.google.com/abc-defg-hij", "Google Meet")]
    [InlineData("https://meet.google.com/lookup/a1b2c3?authuser=0", "Google Meet")]
    [InlineData("https://us02web.zoom.us/j/85012345678?pwd=aBc.1", "Zoom")]
    [InlineData("https://zoom.us/my/ada.lovelace", "Zoom")]
    [InlineData("https://acme.zoomgov.com/w/160123", "Zoom")]
    [InlineData("https://teams.microsoft.com/l/meetup-join/19%3ameeting_x%40thread.v2/0?context=%7b%7d", "Microsoft Teams")]
    [InlineData("https://teams.microsoft.com/meet/2345678901234?p=abc", "Microsoft Teams")]
    [InlineData("https://teams.live.com/meet/9412345678", "Microsoft Teams")]
    [InlineData("https://acme.webex.com/acme/j.php?MTID=m123", "Webex")]
    [InlineData("https://acme.webex.com/meet/ada", "Webex")]
    [InlineData("https://meet.goto.com/123456789", "GoTo Meeting")]
    [InlineData("https://global.gotomeeting.com/join/123456789", "GoTo Meeting")]
    [InlineData("https://acme.whereby.com/standup", "Whereby")]
    [InlineData("https://meet.jit.si/DailyStandup", "Jitsi Meet")]
    [InlineData("https://app.slack.com/huddle/T01/C02", "Slack")]
    [InlineData("https://facetime.apple.com/join#v=1&p=abc", "FaceTime")]
    public void KnownServicesAreFound(string address, string service)
    {
        var link = MeetingLinks.Find([address]);
        Assert.Equal((service, address), (link!.Service, link.Address.OriginalString));
    }

    [Theory]
    [InlineData("https://example.test/j/123")]                              // not a meeting service
    [InlineData("https://meet.google.com.example.test/abc-defg-hij")]       // looks like one
    [InlineData("https://example.test/https://meet.google.com/abc-defg-hij")]
    [InlineData("https://evilzoom.us/j/123")]
    [InlineData("http://us02web.zoom.us/j/123")]                            // not encrypted
    [InlineData("https://user@us02web.zoom.us/j/123")]
    [InlineData("https://us02web.zoom.us:8443/j/123")]
    [InlineData("https://zoom.us/download")]                                // pages invitations link to as well
    [InlineData("https://meet.google.com/")]
    [InlineData("https://teams.microsoft.com/meetingOptions/?organizerId=1")]
    [InlineData("https://support.google.com/a/users/answer/9282720")]
    [InlineData("zoommtg://zoom.us/join?confno=123")]                       // never another program's scheme
    [InlineData("https://www.google.com/url?q=https://example.test/&sa=D")]
    [InlineData("https://www.google.com/url?q=file:///etc/passwd")]
    [InlineData("https://nam12.safelinks.protection.outlook.com/?url=not%20an%20address")]
    [InlineData("Room 4")]
    [InlineData("")]
    [InlineData(null)]
    public void AnythingElseIsNot(string? text) => Assert.Null(MeetingLinks.Find([text]));

    [Fact]
    public void ItIsFoundInsideADescriptionAndCleaned()
    {
        // a sentence's end, Google Calendar's own text with a help page behind it, HTML with an escaped "&"
        Assert.Equal("https://meet.google.com/abc-defg-hij", MeetingLinks.Find(["Join with Google Meet: https://meet.google.com/abc-defg-hij. Learn more at: https://support.google.com/a/users/answer/9282720"])!.Address.OriginalString);
        Assert.Equal("https://us02web.zoom.us/j/123?pwd=a&from=addon", MeetingLinks.Find(["<p>Notes</p><a href=\"https://us02web.zoom.us/j/123?pwd=a&amp;from=addon\">Join</a>"])!.Address.OriginalString);
        Assert.Equal("https://zoom.us/j/9", MeetingLinks.Find(["First https://zoom.us/download, then (https://zoom.us/j/9)"])!.Address.OriginalString);
    }

    [Theory]
    [InlineData("https://nam12.safelinks.protection.outlook.com/?url=https%3A%2F%2Fteams.microsoft.com%2Fl%2Fmeetup-join%2F19%253ameeting_x%2F0&data=05%7C02&reserved=0", "https://teams.microsoft.com/l/meetup-join/19%3ameeting_x/0")]
    [InlineData("https://www.google.com/url?q=https%3A%2F%2Fus02web.zoom.us%2Fj%2F123%3Fpwd%3Da&amp;sa=D&amp;source=calendar", "https://us02web.zoom.us/j/123?pwd=a")]
    public void AMailFiltersOrCalendarsRedirectIsLookedThrough(string text, string expected) =>
        Assert.Equal(expected, MeetingLinks.Find([text])!.Address.OriginalString);

    [Fact]
    public void TheFieldsAreTriedInOrderAndAVeryLongTextOnlyAtItsStart()
    {
        Assert.Equal("Zoom", MeetingLinks.Find([null, "Room 4", "https://zoom.us/j/1", "https://meet.google.com/abc-defg-hij"])!.Service);
        Assert.Null(MeetingLinks.Find([new string('x', MeetingLinks.MaxText) + " https://zoom.us/j/1"]));
    }
}
