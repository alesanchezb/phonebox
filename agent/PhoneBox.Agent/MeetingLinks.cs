using System.Net;
using System.Text.RegularExpressions;

namespace PhoneBox.Agent;

/// <summary>An online meeting's address and the service it belongs to ("Zoom").</summary>
public sealed record MeetingLink(Uri Address, string Service);

/// <summary>
/// Finds the link that joins an online meeting in what a calendar event says. Whoever sends an invitation writes that text,
/// and a tap on the phone opens the link on this computer, so only an https address of a service known here counts, and
/// only on a path that joins a meeting there: never another site, nor the help, download or options pages that
/// invitations link to as well.
/// </summary>
public static partial class MeetingLinks
{
    /// <summary>A longer description is searched up to here: services put the link in the first lines or in a field of its own.</summary>
    internal const int MaxText = 20_000;

    private sealed record Service(string Name, Regex Host, Regex Path);

    private static readonly Service[] Services =
    [
        new("Google Meet", Rule(@"meet\.google\.com"), Rule(@"/([a-z]{3}-[a-z]{4}-[a-z]{3}|lookup/[\w-]+)/?")),
        new("Zoom", Rule(@"([\w-]+\.)*zoom(gov)?\.(us|com)"), Rule(@"/(j|s|w|my|wc|ejl)/.+")),
        new("Microsoft Teams", Rule(@"(gov\.)?teams\.(microsoft\.(com|us)|live\.com|cloud\.microsoft)"), Rule(@"/(l/meetup-join|meet)/.+")),
        new("Webex", Rule(@"([\w-]+\.)+webex\.com"), Rule(@"/((.+/)?j\.php|(meet|join)/.+|wbxmjs/joinservice/.+|webappng/sites/.+)")),
        new("GoTo Meeting", Rule(@"(meet\.goto\.com|([\w-]+\.)*gotomeeting\.com)"), Rule(@"/(join/)?[\w-]*\d[\w-]*/?")),
        new("Whereby", Rule(@"([\w-]+\.)*whereby\.com"), Rule(@"/[\w-]+/?")),
        new("Jitsi Meet", Rule(@"meet\.jit\.si"), Rule(@"/[^/]+/?")),
        new("Proton Meet", Rule(@"meet\.proton\.me"), Rule(@"/.+")),
        new("Slack", Rule(@"app\.slack\.com"), Rule(@"/huddle/.+")),
        new("FaceTime", Rule(@"facetime\.apple\.com"), Rule(@"/join.*")),
    ];

    /// <summary>The whole text must match: "meet.google.com.example.test" is another site.</summary>
    private static Regex Rule(string pattern) => new($"^(?:{pattern})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>The first meeting link in these texts (an event's fields, those made for it first), or null.</summary>
    public static MeetingLink? Find(IEnumerable<string?> texts)
    {
        foreach (var text in texts)
        {
            if (string.IsNullOrEmpty(text) || !text.Contains("https://", StringComparison.OrdinalIgnoreCase)) continue;
            foreach (Match m in Addresses().Matches(text.Length > MaxText ? text[..MaxText] : text))
                if (Of(m.Value) is { } link) return link;
        }
        return null;
    }

    /// <summary>This address as a meeting link, or null when it is not one.</summary>
    internal static MeetingLink? Of(string address)
    {
        // descriptions are often HTML, and a sentence may end right after the address
        var text = WebUtility.HtmlDecode(address).TrimEnd('.', ',', ';', ':', '!', '?', '*', '_', '\'');
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)) return null;
        // the address inside a mail filter's or Google Calendar's redirect, held to the same rules
        if (Unwrapped(uri) is { } inner && !Uri.TryCreate(inner, UriKind.Absolute, out uri)) return null;
        if (uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || uri.UserInfo.Length > 0) return null;
        return Services.FirstOrDefault(s => s.Host.IsMatch(uri.IdnHost) && s.Path.IsMatch(uri.AbsolutePath)) is { } service ? new(uri, service.Name) : null;
    }

    private static string? Unwrapped(Uri uri)
    {
        var host = uri.IdnHost.ToLowerInvariant();
        var parameter = host.EndsWith(".safelinks.protection.outlook.com", StringComparison.Ordinal) ? "url"
            : host == "www.google.com" && uri.AbsolutePath == "/url" ? "q" : null;
        return parameter is null ? null
            : uri.Query.TrimStart('?').Split('&').Select(p => p.Split('=', 2)).FirstOrDefault(p => p.Length == 2 && p[0] == parameter) is { } found
                ? Uri.UnescapeDataString(found[1]) : null;
    }

    /// <summary>An https address up to a space, a quote, a bracket or a backslash.</summary>
    [GeneratedRegex(@"https://[^\s<>""()\[\]{}|\\^`]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Addresses();
}
