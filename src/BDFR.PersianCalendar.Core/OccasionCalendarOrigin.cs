using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BDFR.PersianCalendar.Core;

/// <summary>Calendar origin is independent from the Persian date used to store official events.</summary>
public static class OccasionCalendarOrigin
{
    private static readonly Lazy<Dictionary<string, CalendarSystemKind?>> Catalog = new(Load);

    private static string Key(string title)
    {
        var text = PersianQuickAddParser.NormalizeDigits(title)
            .Replace('ي', 'ی').Replace('ك', 'ک').Replace('ۀ', 'ه').Replace('ة', 'ه');
        text = Regex.Replace(text, @"\s*[·،؛]?\s*تعطیل رسمی\s*$", "");
        return Regex.Replace(text, @"[^\p{L}\p{Nd}]", "");
    }

    private static Dictionary<string, CalendarSystemKind?> Load()
    {
        var result = new Dictionary<string, CalendarSystemKind?>(StringComparer.Ordinal);
        var assembly = typeof(OccasionCalendarOrigin).Assembly;
        foreach (var name in assembly.GetManifestResourceNames().Where(x => x.StartsWith("Zurvan.Occasions.", StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(name);
            if (stream is null) continue;
            using var json = JsonDocument.Parse(stream);
            foreach (var entry in json.RootElement.GetProperty("entries").EnumerateArray())
            {
                if (!entry.TryGetProperty("sourceCalendar", out var origin)) continue;
                CalendarSystemKind? calendar = origin.GetString() switch
                {
                    "persian" => CalendarSystemKind.Persian,
                    "hijri" => CalendarSystemKind.Hijri,
                    "gregorian" => CalendarSystemKind.Gregorian,
                    _ => null
                };
                var key = Key(entry.GetProperty("title").GetString() ?? "");
                if (key.Length == 0 || calendar is null) continue;
                if (result.TryGetValue(key, out var existing) && existing != calendar)
                    result[key] = null; // Conflicting evidence: do not hide the event.
                else result[key] = calendar;
            }
        }
        return result;
    }

    public static CalendarSystemKind? Resolve(string title)
    {
        var key = Key(title);
        if (Catalog.Value.TryGetValue(key, out var calendar)) return calendar;
        return null;
    }
}
