using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace BDFR.PersianCalendar.Desktop;

/// <summary>Independent, public, keyless image search APIs. No HTML scraping or proxy bypass.</summary>
internal static class WallpaperAlternateProviders
{
    private static readonly HttpClient Client = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(9) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ZurvanWallpaperManager/1.1 (desktop image discovery)");
        return client;
    }

    internal static async Task<bool> IsReachableAsync(string provider, CancellationToken cancellationToken)
    {
        var url = provider switch
        {
            "openverse" => "https://api.openverse.org/v1/images/?q=nature&page_size=1",
            "wikimedia" => "https://commons.wikimedia.org/w/api.php?action=query&format=json&formatversion=2&generator=search&gsrsearch=nature&gsrnamespace=6&gsrlimit=1",
            _ => throw new ArgumentOutOfRangeException(nameof(provider))
        };
        try
        {
            using var response = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return false; }
        catch (HttpRequestException) { return false; }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested) { return false; }
    }

    internal static async Task<WallpaperSearchResult> SearchAsync(
        string provider, string query, string category, int minWidth, int minHeight,
        int page, CancellationToken cancellationToken)
        => provider switch
        {
            "openverse" => await OpenverseAsync(query, category, minWidth, minHeight, page, cancellationToken),
            "wikimedia" => await WikimediaAsync(query, category, minWidth, minHeight, page, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(provider))
        };

    private static string CategoryQuery(string query, string category)
    {
        var hint = category switch
        {
            "anime" => "anime illustration",
            "people" => "portrait",
            _ => ""
        };
        var joined = string.Join(" ", new[] { query.Trim(), hint }.Where(s => s.Length > 0));
        return joined.Length == 0 ? "landscape nature" : joined;
    }

    private static async Task<WallpaperSearchResult> OpenverseAsync(
        string query, string category, int minWidth, int minHeight, int page,
        CancellationToken cancellationToken)
    {
        var url = "https://api.openverse.org/v1/images/?q=" +
            Uri.EscapeDataString(CategoryQuery(query, category)) +
            "&page_size=20&page=" + page + "&mature=false";
        using var response = await Client.GetAsync(url, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var items = new List<WallpaperItem>();
        if (json.RootElement.TryGetProperty("results", out var results) &&
            results.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in results.EnumerateArray())
            {
                var id = String(entry, "id");
                var source = String(entry, "url");
                var width = Number(entry, "width");
                var height = Number(entry, "height");
                if (string.IsNullOrWhiteSpace(id) || !PublicHttps(source) ||
                    width < minWidth || height < minHeight)
                    continue;
                var preview = String(entry, "thumbnail");
                if (!PublicHttps(preview)) preview = source;
                var license = String(entry, "license");
                var licenseVersion = String(entry, "license_version");
                var creator = String(entry, "creator");
                var attribution = string.Join(" · ", new[] { creator,
                    license + (licenseVersion.Length > 0 ? " " + licenseVersion : "") }
                    .Where(s => s.Length > 0));
                items.Add(new WallpaperItem(id, String(entry, "title"), category,
                    width, height, 0, source, String(entry, "foreign_landing_url"),
                    preview, Array.Empty<string>(), "Openverse", attribution,
                    String(entry, "license_url")));
            }
        }
        var count = Number(json.RootElement, "result_count");
        return new WallpaperSearchResult(items, page, count > 0 ? Math.Max(page, (int)Math.Ceiling(count / 20.0)) : page, "openverse");
    }

    private static async Task<WallpaperSearchResult> WikimediaAsync(
        string query, string category, int minWidth, int minHeight, int page,
        CancellationToken cancellationToken)
    {
        var terms = CategoryQuery(query, category);
        // Search only the File namespace; request original + small preview URLs.
        var offset = (page - 1) * 40;
        var url = "https://commons.wikimedia.org/w/api.php?action=query&format=json&formatversion=2" +
            "&generator=search&gsrnamespace=6&gsrlimit=40&gsroffset=" + offset +
            "&gsrsearch=" + Uri.EscapeDataString(terms) +
            "&prop=imageinfo&iiprop=url%7Csize%7Cmime%7Cextmetadata&iiurlwidth=450";
        using var response = await Client.GetAsync(url, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var items = new List<WallpaperItem>();
        if (json.RootElement.TryGetProperty("query", out var root) &&
            root.TryGetProperty("pages", out var pages) && pages.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in pages.EnumerateArray())
            {
                if (!entry.TryGetProperty("imageinfo", out var infos) ||
                    infos.ValueKind != JsonValueKind.Array || infos.GetArrayLength() == 0) continue;
                var info = infos[0];
                var original = String(info, "url");
                var mime = String(info, "mime");
                var width = Number(info, "width");
                var height = Number(info, "height");
                if (!original.StartsWith("https://upload.wikimedia.org/", StringComparison.OrdinalIgnoreCase)
                    || mime is not ("image/jpeg" or "image/png" or "image/webp")
                    || width < minWidth || height < minHeight) continue;
                var id = Number(entry, "pageid").ToString();
                var thumb = String(info, "thumburl");
                if (string.IsNullOrEmpty(thumb)) thumb = original;
                var license = "";
                if (info.TryGetProperty("extmetadata", out var meta) &&
                    meta.TryGetProperty("LicenseShortName", out var licenseInfo))
                    license = String(licenseInfo, "value");
                var pageUrl = String(info, "descriptionurl");
                items.Add(new WallpaperItem(id, String(entry, "title"), category,
                    width, height, 0, original, pageUrl, thumb, Array.Empty<string>(),
                    "Wikimedia Commons", license, pageUrl));
            }
        }
        var hasNext = json.RootElement.TryGetProperty("continue", out _);
        return new WallpaperSearchResult(items, page, page + (hasNext ? 1 : 0), "wikimedia");
    }

    internal static bool PublicHttps(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || string.IsNullOrWhiteSpace(uri.DnsSafeHost))
            return false;
        var host = uri.DnsSafeHost;
        return !System.Net.IPAddress.TryParse(host, out _) &&
            !host.Equals("localhost", StringComparison.OrdinalIgnoreCase) &&
            !host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase) &&
            !host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) &&
            !host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase);
    }

    private static string String(JsonElement obj, string name)
        => obj.ValueKind == JsonValueKind.Object &&
            obj.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() ?? "" : "";

    private static int Number(JsonElement obj, string name)
        => obj.ValueKind == JsonValueKind.Object &&
            obj.TryGetProperty(name, out var v) && v.TryGetInt32(out var n) ? n : 0;
}
