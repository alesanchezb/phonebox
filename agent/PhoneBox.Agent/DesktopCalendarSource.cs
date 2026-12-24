namespace PhoneBox.Agent;

/// <summary>A calendar of this Linux desktop: of an account in GNOME Online Accounts or Evolution (Google, Nextcloud, Exchange…), or a local one.</summary>
public sealed record DesktopCalendarInfo(string Id, string Title, string Account, string? Color);

/// <summary>What the settings page shows when it lists this desktop's calendars.</summary>
public sealed record DesktopCalendarList(string State, string? Why, IReadOnlyList<DesktopCalendarInfo> Calendars);

/// <summary>One calendar as it was read: the iCalendar text of its events, or why there is none.</summary>
public sealed record DesktopCalendarText(string? Text, string? Error);

/// <summary>The calendars of this Linux desktop (<see cref="DesktopCalendars"/> on Linux; not registered elsewhere).</summary>
public interface IDesktopCalendars
{
    /// <summary>The calendars, for the settings page; never throws for a desktop that has none.</summary>
    Task<DesktopCalendarList> ListAsync(CancellationToken ct);

    /// <summary>
    /// The events of these calendars that may fall between the two times, as iCalendar text for <see cref="Ics"/>: one
    /// answer for each id, so a calendar that fails does not take the others with it.
    /// </summary>
    Task<IReadOnlyDictionary<string, DesktopCalendarText>> ReadAsync(IReadOnlyCollection<string> ids, DateTime fromUtc, DateTime toUtc, CancellationToken ct);
}

/// <summary>The "desktop-calendar:" calendar source addresses, and the states the settings page shows, on every platform.</summary>
public static class DesktopCalendarSource
{
    /// <summary>A calendar source's address is "desktop-calendar:" and the calendar's identifier.</summary>
    public const string Scheme = "desktop-calendar:";

    public const string Allowed = "allowed", Unavailable = "unavailable";

    public static bool IsDesktopSource(string? url) => url?.Trim().StartsWith(Scheme, StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>The calendar identifier of a "desktop-calendar:" address, or null.</summary>
    public static string? IdOf(string? url) =>
        IsDesktopSource(url) && url!.Trim()[Scheme.Length..].Trim() is { Length: > 0 and <= 200 } id && !id.Any(char.IsControl) ? id : null;

    /// <summary>What the settings page shows on a computer that is not a Linux desktop.</summary>
    public static DesktopCalendarList NotHere { get; } = new(Unavailable, "only on Linux", []);
}
