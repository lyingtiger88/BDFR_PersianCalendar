using Windows.Graphics.Imaging;
using Windows.Storage;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace BDFR.PersianCalendar.Desktop;

public sealed record WallpaperItem(
    string Id,
    string Title,
    string Category,
    int Width,
    int Height,
    long FileSize,
    string ImageUrl,
    string PageUrl,
    string ThumbnailUrl,
    IReadOnlyList<string> Tags,
    string Provider = "Wallhaven",
    string Attribution = "",
    string LicenseUrl = "");

public sealed record WallpaperSearchResult(IReadOnlyList<WallpaperItem> Items, int CurrentPage, int TotalPages, string Source = "wallhaven");

public sealed class WallpaperProviderService
{
    private const string ApiRoot = "https://wallhaven.cc/api/v1/";
    private const long MaxDownloadBytes = 40L * 1024 * 1024;
    private static readonly HttpClient Client = CreateClient();
    // A fresh on-device reachability probe guides the next automatic search.
    // Immutable publication keeps the UI probe independent of the search task.
    private IReadOnlyDictionary<string, bool>? _latestReachability;
    private DateTimeOffset _lastReachabilityProbeUtc;


    public string GalleryRoot { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Zurvan", "WallpaperGallery");

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(35) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ZurvanWallpaperManager/1.0");
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return client;
    }

    public async Task<IReadOnlyDictionary<string, bool>> CheckSourceAccessAsync(
        CancellationToken cancellationToken = default)
    {
        async Task<bool> CheckAsync(string name)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(6));
            try
            {
                if (name != "wallhaven")
                    return await WallpaperAlternateProviders.IsReachableAsync(name, timeout.Token);
                using var response = await Client.GetAsync(
                    "https://wallhaven.cc/api/v1/search?q=nature&page=1",
                    HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                return response.IsSuccessStatusCode;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return false; }
            catch (HttpRequestException) { return false; }
        }
        var names = new[] { "wallhaven", "openverse", "wikimedia" };
        var results = await Task.WhenAll(names.Select(CheckAsync));
        var availability = names.Zip(results, (name, success) => new { name, success })
            .ToDictionary(item => item.name, item => item.success);
        _latestReachability = availability;
        _lastReachabilityProbeUtc = DateTimeOffset.UtcNow;
        return availability;
    }

    public async Task<WallpaperSearchResult> SearchPageAsync(
        string query,
        string category,
        int minimumWidth,
        int minimumHeight,
        int page = 1,
        CancellationToken cancellationToken = default,
        string provider = "auto")
    {
        page = Math.Clamp(page, 1, 100);
        if (provider is "openverse" or "wikimedia")
            return await WallpaperAlternateProviders.SearchAsync(
                provider, query, category, minimumWidth, minimumHeight, page, cancellationToken);
        if (provider is not ("auto" or "wallhaven"))
            throw new ArgumentException("Unknown wallpaper source", nameof(provider));
        if (provider == "auto")
        {
            // Probe by performing the actual search. Successful HTTP with zero
            // matching images is not considered a usable result for auto mode.
            var candidates = new[] { "wallhaven", "openverse", "wikimedia" };
            var lastProbe = _latestReachability;
            if (lastProbe is not null &&
                DateTimeOffset.UtcNow - _lastReachabilityProbeUtc < TimeSpan.FromMinutes(2))
            {
                // Available sources first; retain stable default order for ties.
                candidates = candidates.OrderByDescending(name =>
                    lastProbe.TryGetValue(name, out var reachable) && reachable).ToArray();
            }
            foreach (var candidate in candidates)
            {
                try
                {
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    timeout.CancelAfter(TimeSpan.FromSeconds(7));
                    var results = await SearchPageAsync(query, category, minimumWidth,
                        minimumHeight, page, timeout.Token, candidate);
                    if (results.Items.Count > 0) return results;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex) when (ex is HttpRequestException or
                    TaskCanceledException or JsonException or InvalidOperationException)
                {
                    // Move on when DNS, TLS, connectivity, throttling or API parsing fails.
                }
            }
            return new WallpaperSearchResult(Array.Empty<WallpaperItem>(), page, page, "unavailable");
        }
        minimumWidth = Math.Clamp(minimumWidth, 800, 16384);
        minimumHeight = Math.Clamp(minimumHeight, 600, 16384);
        // Wallhaven's "atleast" filter expects one of its supported resolution
        // presets. Results are additionally filtered against the actual monitor.
        var apiMinimum = minimumWidth >= 3840 && minimumHeight >= 2160
            ? (Width: 3840, Height: 2160)
            : minimumWidth >= 2560 && minimumHeight >= 1440
                ? (Width: 2560, Height: 1440)
                : minimumWidth >= 1920 && minimumHeight >= 1200
                    ? (Width: 1920, Height: 1200)
                    : (Width: 1920, Height: 1080);
        var categoryFlags = category switch
        {
            "anime" => "010",
            "people" => "001",
            "all" => "111",
            _ => "100"
        };
        var terms = new List<string>
        {
            "categories=" + categoryFlags,
            "purity=100",
            "sorting=relevance",
            "order=desc",
            $"atleast={apiMinimum.Width}x{apiMinimum.Height}",
            $"page={page}"
        };
        if (!string.IsNullOrWhiteSpace(query))
            terms.Add("q=" + Uri.EscapeDataString(query.Trim()));

        var url = ApiRoot + "search?" + string.Join("&", terms);
        using var response = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        if (!json.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
            return new WallpaperSearchResult([], page, page);

        var items = new List<WallpaperItem>();
        foreach (var entry in data.EnumerateArray())
        {
            var id = ReadString(entry, "id");
            var path = ReadString(entry, "path");
            if (string.IsNullOrWhiteSpace(id) || !Uri.TryCreate(path, UriKind.Absolute, out var imageUri) ||
                imageUri.Scheme != Uri.UriSchemeHttps)
                continue;

            var width = ReadInt(entry, "dimension_x");
            var height = ReadInt(entry, "dimension_y");
            var size = ReadLong(entry, "file_size");
            if (width < minimumWidth || height < minimumHeight || size <= 0 || size > MaxDownloadBytes)
                continue;

            var categoryName = ReadString(entry, "category");
            var pageUrl = ReadString(entry, "url");
            var thumbnail = "";
            if (entry.TryGetProperty("thumbs", out var thumbs))
                thumbnail = ReadString(thumbs, "small");
            if (string.IsNullOrWhiteSpace(thumbnail) && entry.TryGetProperty("thumbs", out thumbs))
                thumbnail = ReadString(thumbs, "medium");
            var tags = new List<string>();
            if (entry.TryGetProperty("tags", out var tagArray) && tagArray.ValueKind == JsonValueKind.Array)
                foreach (var tag in tagArray.EnumerateArray())
                    if (!string.IsNullOrWhiteSpace(ReadString(tag, "name")))
                        tags.Add(ReadString(tag, "name"));

            items.Add(new WallpaperItem(
                id, tags.FirstOrDefault() ?? "Wallpaper",
                string.IsNullOrWhiteSpace(categoryName) ? "general" : categoryName,
                width, height, size, imageUri.ToString(),
                Uri.TryCreate(pageUrl, UriKind.Absolute, out var pageUri) ? pageUri.ToString() : $"https://wallhaven.cc/w/{id}",
                thumbnail, tags));
        }
        var currentPage = page;
        var totalPages = page;
        if (json.RootElement.TryGetProperty("meta", out var meta))
        {
            if (meta.TryGetProperty("current_page", out var current) && current.TryGetInt32(out var parsedCurrent)) currentPage = parsedCurrent;
            if (meta.TryGetProperty("last_page", out var last) && last.TryGetInt32(out var parsedLast)) totalPages = parsedLast;
        }
        return new WallpaperSearchResult(items, currentPage, totalPages);
    }

    private static async Task ValidateDownloadedImageAsync(string path, CancellationToken cancellationToken)
    {
        var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(path));
        using var stream = await file.OpenAsync(FileAccessMode.Read);
        cancellationToken.ThrowIfCancellationRequested();
        var decoder = await BitmapDecoder.CreateAsync(stream);
        var width = decoder.PixelWidth;
        var height = decoder.PixelHeight;
        if (width == 0 || height == 0 || width > 30000 || height > 30000 ||
            (long)width * height > 180_000_000)
            throw new InvalidDataException("ابعاد تصویر دانلودشده معتبر یا ایمن نیست.");
        if (decoder.FrameCount == 0)
            throw new InvalidDataException("فایل دریافتی فریم تصویری معتبری ندارد.");
    }

    public async Task<string> DownloadAsync(
        WallpaperItem item,
        CancellationToken cancellationToken = default,
        IProgress<(long Received, long? Total)>? progress = null)
    {
        if (!Uri.TryCreate(item.ImageUrl, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            !WallpaperAlternateProviders.PublicHttps(item.ImageUrl))
            throw new InvalidOperationException("نشانی تصویر معتبر نیست.");

        // External providers may host originals on a different CDN. For Wikimedia
        // use the official upload host; for Openverse only allow public HTTPS.
        if (item.Provider == "Wallhaven" &&
            !uri.Host.Equals("wallhaven.cc", StringComparison.OrdinalIgnoreCase) &&
            !uri.Host.EndsWith(".wallhaven.cc", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("میزبان تصویر Wallhaven معتبر نیست.");
        if (item.Provider == "Wikimedia Commons" &&
            !uri.Host.Equals("upload.wikimedia.org", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("میزبان فایل Wikimedia معتبر نیست.");
        if (item.Provider is not ("Wallhaven" or "Wikimedia Commons" or "Openverse"))
            throw new InvalidOperationException("منبع تصویر پشتیبانی نمی‌شود.");

        var extension = Path.GetExtension(uri.AbsolutePath).ToLowerInvariant();
        if (extension is not (".jpg" or ".jpeg" or ".png" or ".webp"))
            extension = ""; // Some Openverse URLs use extension-less CDN assets.

        // Keep source categories stable and avoid filename collisions across sites.
        var category = NormalizeSiteCategory(item.Category);
        var folder = Path.Combine(GalleryRoot, category);
        Directory.CreateDirectory(folder);
        var filePrefix = item.Provider switch
        {
            "Wikimedia Commons" => "wikimedia-",
            "Openverse" => "openverse-",
            _ => ""
        };
        var safeId = new string(item.Id.Where(ch => char.IsLetterOrDigit(ch) || ch == '-').Take(80).ToArray());
        if (safeId.Length == 0) throw new InvalidOperationException("شناسه تصویر معتبر نیست.");
        var targetPrefix = Path.Combine(folder, filePrefix + safeId);
        foreach (var type in new[] { ".jpg", ".jpeg", ".png", ".webp" })
            if (File.Exists(targetPrefix + type) && new FileInfo(targetPrefix + type).Length >= 1024)
            {
                try
                {
                    await ValidateDownloadedImageAsync(targetPrefix + type, cancellationToken);
                    var existingLength = new FileInfo(targetPrefix + type).Length;
                    progress?.Report((existingLength, existingLength));
                    return targetPrefix + type;
                }
                catch (Exception ex) when (ex is InvalidDataException or IOException or
                    UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
                {
                    StartupDiagnostics.Log("Cached wallpaper is invalid; downloading a fresh copy: " + ex);
                    try { File.Delete(targetPrefix + type); } catch (Exception deleteEx) { StartupDiagnostics.Log("Invalid cached wallpaper cleanup failed: " + deleteEx); }
                }
            }

        using var response = await Client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        var mediaType = response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant();
        var contentExtension = mediaType switch
        {
            "image/jpeg" => ".jpg",
            "image/png" => ".png",
            "image/webp" => ".webp",
            _ => ""
        };
        if (contentExtension.Length == 0)
            throw new InvalidDataException("فرمت دریافتی تصویر پشتیبانی نمی‌شود.");
        extension = contentExtension;
        var target = targetPrefix + extension;
        if (response.Content.Headers.ContentLength is long length && (length <= 0 || length > MaxDownloadBytes))
            throw new InvalidOperationException("حجم تصویر خارج از محدوده مجاز است.");

        var expectedLength = response.Content.Headers.ContentLength;
        progress?.Report((0, expectedLength));
        var temporary = target + "." + Guid.NewGuid().ToString("N") + ".download";
        try
        {
            await using (var input = await response.Content.ReadAsStreamAsync(cancellationToken))
            await using (var output = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
            {
                var buffer = new byte[81920];
                long total = 0;
                var lastProgress = System.Diagnostics.Stopwatch.StartNew();
                int read;
                while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    total += read;
                    if (total > MaxDownloadBytes)
                        throw new InvalidOperationException("حجم تصویر از سقف ۴۰ مگابایت بیشتر است.");
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    if (lastProgress.ElapsedMilliseconds >= 80)
                    {
                        progress?.Report((total, expectedLength));
                        lastProgress.Restart();
                    }
                }
            }

            var info = new FileInfo(temporary);
            if (!info.Exists || info.Length < 1024 ||
                (expectedLength is long expected && info.Length != expected))
                throw new InvalidDataException("فایل دریافت‌شده معتبر نیست.");

            await ValidateDownloadedImageAsync(temporary, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporary, target, true);
            var metadata = new
            {
                item.Id, item.Title, item.Category, GalleryCategory = category, item.Width, item.Height,
                item.PageUrl, item.ImageUrl, item.Tags,
                item.Provider, item.Attribution, item.LicenseUrl, DownloadedAtUtc = DateTimeOffset.UtcNow
            };
            try
            {
                await File.WriteAllTextAsync(Path.ChangeExtension(target, ".json"),
                    JsonSerializer.Serialize(metadata, new JsonSerializerOptions { WriteIndented = true }),
                    cancellationToken);
            }
            catch (IOException ex) { StartupDiagnostics.Log("Wallpaper metadata write failed: " + ex); }
            catch (UnauthorizedAccessException ex) { StartupDiagnostics.Log("Wallpaper metadata write failed: " + ex); }
            progress?.Report((info.Length, info.Length));
            return target;
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    // These are Wallhaven's actual source categories. Keep them stable even
    // when no local image has been downloaded into a category yet.
    public IReadOnlyList<string> GetGalleryCategories() => ["general", "anime", "people"];

    public IReadOnlyList<string> GetGalleryFiles(string? category = null)
    {
        if (!Directory.Exists(GalleryRoot)) return [];
        // Scan both new source-category folders and older tag-named folders.
        // Never delete or silently hide the user's existing downloads.
        var files = Directory.EnumerateFiles(GalleryRoot, "*.*", SearchOption.AllDirectories)
            .Where(x => Path.GetExtension(x).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".webp");
        var requested = category?.Trim().ToLowerInvariant();
        if (requested is "general" or "anime" or "people")
            files = files.Where(path => GetStoredSiteCategory(path) == requested);
        else if (requested == "legacy")
            files = files.Where(path => GetStoredSiteCategory(path) == "legacy");
        return files.OrderByDescending(File.GetLastWriteTimeUtc).ToArray();
    }

    private static string NormalizeSiteCategory(string? category)
        => category?.Trim().ToLowerInvariant() switch
        {
            "general" => "general",
            "anime" => "anime",
            "people" => "people",
            _ => "general"
        };

    private static string GetStoredSiteCategory(string imagePath)
    {
        // New and existing Wallhaven downloads include Category in the sidecar.
        // Read this first, rather than guessing from an unrelated tag-folder name.
        var metadataPath = Path.ChangeExtension(imagePath, ".json");
        if (File.Exists(metadataPath))
        {
            try
            {
                using var json = JsonDocument.Parse(File.ReadAllText(metadataPath));
                var category = ReadString(json.RootElement, "GalleryCategory").Trim().ToLowerInvariant();
                if (category is not ("general" or "anime" or "people"))
                    category = ReadString(json.RootElement, "Category").Trim().ToLowerInvariant();
                if (category is "general" or "anime" or "people")
                    return category;
            }
            catch
            {
                // Damaged metadata must not prevent opening the gallery.
            }
        }

        var parent = Path.GetFileName(Path.GetDirectoryName(imagePath))?.ToLowerInvariant();
        return parent is "general" or "anime" or "people" ? parent : "legacy";
    }

    private static string SanitizeCategory(string? value)
    {
        var safe = new string((value ?? "general")
            .Trim().ToLowerInvariant()
            .Where(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_')
            .Take(48)
            .ToArray());
        return string.IsNullOrWhiteSpace(safe) ? "general" : safe;
    }

    private static string ReadString(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? "" : "";

    private static int ReadInt(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.TryGetInt32(out var result) ? result : 0;

    private static long ReadLong(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.TryGetInt64(out var result) ? result : 0;
}
