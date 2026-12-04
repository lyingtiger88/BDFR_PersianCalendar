using System.Text.Json;
using System.Diagnostics;
using BDFR.PersianCalendar.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Windowing;

namespace BDFR.PersianCalendar.Desktop;

public sealed partial class MainWindow
{
    private TextBlock? _deskStatus;
    private StackPanel? _deskFiles;
    private bool _deskRegisterMode;
    private string _collaborationGroupId = "";
    private long _collaborationCursor;
    private System.Threading.Timer? _collaborationTimer;
    private TextBlock? _collaborationStatus;
    private TextBlock? _collaborationDataStatus;
    private int _collaborationPollBusy;


    private static void DetachDesktopElement(FrameworkElement element)
    {
        var parent = VisualTreeHelper.GetParent(element);
        if (parent is Panel panel) panel.Children.Remove(element);
        else if (parent is Border border) border.Child = null;
        else if (parent is ContentControl content) content.Content = null;
    }

    private void AddModuleControl(Panel host, FrameworkElement element)
    {
        DetachDesktopElement(element);
        host.Children.Add(element);
    }

    private void StartCollaborationPolling()
    {
        _collaborationTimer?.Dispose();
        if (!_deskClient.IsAuthenticated || string.IsNullOrWhiteSpace(_collaborationGroupId)) return;
        _collaborationTimer = new System.Threading.Timer(async _ =>
        {
            if (System.Threading.Interlocked.Exchange(ref _collaborationPollBusy, 1) != 0) return;
            try
            {
                using var result = await _deskClient.ReadCollaborationChangesAsync(
                    _collaborationGroupId, _collaborationCursor);
                var root = result.RootElement;
                var next = root.TryGetProperty("nextCursor", out var cursor) ? cursor.GetInt64() : _collaborationCursor;
                var count = root.TryGetProperty("events", out var events) && events.ValueKind == JsonValueKind.Array
                    ? events.GetArrayLength() : 0;
                if (next > _collaborationCursor) _collaborationCursor = next;
                using var items = await _deskClient.ReadCollaborationItemsAsync(_collaborationGroupId);
                using var messages = await _deskClient.ReadCollaborationMessagesAsync(_collaborationGroupId);
                var itemCount = items.RootElement.ValueKind == JsonValueKind.Array ? items.RootElement.GetArrayLength() : 0;
                var messageCount = messages.RootElement.ValueKind == JsonValueKind.Array ? messages.RootElement.GetArrayLength() : 0;
                _desktopModulePage?.DispatcherQueue.TryEnqueue(() =>
                {
                    if (_collaborationStatus is not null)
                        _collaborationStatus.Text = count > 0
                            ? $"همگام‌سازی آنلاین فعال • {count} تغییر جدید دریافت شد."
                            : "همگام‌سازی آنلاین فعال • آخرین وضعیت به‌روز است.";
                    if (_collaborationDataStatus is not null)
                        _collaborationDataStatus.Text = $"داده مشترک: {itemCount} کار/برنامه • {messageCount} پیام";
                });
            }
            catch
            {
                _desktopModulePage?.DispatcherQueue.TryEnqueue(() =>
                {
                    if (_collaborationStatus is not null)
                        _collaborationStatus.Text = "اتصال گروه موقتاً قطع است؛ تلاش مجدد انجام می‌شود.";
                });
            }
            finally { System.Threading.Interlocked.Exchange(ref _collaborationPollBusy, 0); }
        }, null, TimeSpan.Zero, TimeSpan.FromSeconds(3));
    }

    private void StopCollaborationPolling()
    {
        _collaborationTimer?.Dispose();
        _collaborationTimer = null;
    }

    private void ShowDesktopModule(string module)
    {
        if (_desktopCalendarPage is null || _desktopModulePage is null || _desktopSelectedDayPanel is null)
        {
            StartupDiagnostics.Log($"Module navigation unavailable: '{module}', workspace not initialized.");
            return;
        }

        try
        {
            var isCalendar = module == "تقویم";
            // Build before changing the visible page: an optional module
            // failure must not leave the central workspace blank.
            var page = isCalendar ? null : BuildDesktopModulePage(module);
            _activeDesktopModule = module;
            if (isCalendar)
            {
                SetWriteControlsEnabled(_desktopCalendarPage, _licenseCanWrite);
                SetWriteControlsEnabled(_desktopSelectedDayPanel, _licenseCanWrite);
            }
            else if (page is not null && module != "تنظیمات" && !_licenseCanWrite)
            {
                DisableWriteControls(page);
                var readOnlyPage = new StackPanel { Spacing = 10, FlowDirection = FlowDirection.RightToLeft };
                readOnlyPage.Children.Add(BuildLicenseReadOnlyBanner());
                readOnlyPage.Children.Add(page);
                page = readOnlyPage;
            }
            _desktopModulePage.Child = page;
            _desktopModulePage.FlowDirection = FlowDirection.RightToLeft;
            _desktopCalendarPage.Visibility = isCalendar ? Visibility.Visible : Visibility.Collapsed;
            _desktopSelectedDayPanel.Visibility = isCalendar ? Visibility.Visible : Visibility.Collapsed;
            _desktopModulePage.Visibility = isCalendar ? Visibility.Collapsed : Visibility.Visible;

            // The selected-date sidebar belongs to Calendar only. Non-calendar
            // modules should occupy the full workspace, including the area
            // formerly reserved for the selected day.
            if (_physicalLeftSidebarColumn is not null)
                _physicalLeftSidebarColumn.Width = new GridLength(
                    isCalendar ? Math.Clamp(_settings.LeftSidebarWidth, 220, 560) : 0);
            StartupDiagnostics.Log($"Desktop module opened: '{module}' (calendar={isCalendar}).");
            ReportExploreAchievement(module);
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Log($"Desktop module '{module}' failed: {ex}");
            StatusText.Text = $"خطا در باز کردن بخش {module}: {ex.Message}";
            // Ensure the failed page does not make subsequent navigation inert.
            _desktopModulePage.Visibility = Visibility.Visible;
            _desktopCalendarPage.Visibility = Visibility.Collapsed;
            _desktopSelectedDayPanel.Visibility = Visibility.Collapsed;
            if (_physicalLeftSidebarColumn is not null)
                _physicalLeftSidebarColumn.Width = new GridLength(0);
            _desktopModulePage.Child = new StackPanel
            {
                Padding = new Thickness(22),
                Spacing = 12,
                Children =
                {
                    new TextBlock
                    {
                        Text = $"باز کردن بخش «{module}» با خطا مواجه شد.",
                        FontSize = 20,
                        TextWrapping = TextWrapping.Wrap
                    },
                    new TextBlock { Text = ex.Message, TextWrapping = TextWrapping.Wrap }
                }
            };
        }
    }

    private FrameworkElement BuildWallpaperManagerPage()
    {
        Border Card(string title, string description, FrameworkElement content)
        {
            var body = new StackPanel { Spacing = 10, Padding = new Thickness(16) };
            if (!string.IsNullOrWhiteSpace(title))
                body.Children.Add(new TextBlock
                {
                    Text = title, FontSize = 17,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    Foreground = ThemeService.Brush(_theme.PrimaryText)
                });
            if (!string.IsNullOrWhiteSpace(description))
                body.Children.Add(new TextBlock
                {
                    Text = description, TextWrapping = TextWrapping.Wrap,
                    Foreground = ThemeService.Brush(_theme.SecondaryText)
                });
            body.Children.Add(content);
            return new Border
            {
                Background = CreateSideSurfaceBrush(),
                BorderBrush = BrushWithAlpha(_theme.Accent, 0x80),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Child = body,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
        }

        var root = new StackPanel { Spacing = 12, Padding = new Thickness(14, 18, 14, 22), FlowDirection = FlowDirection.RightToLeft };
        var (screenWidth, screenHeight) = GetPrimaryDisplayResolution();

        // Genre selector is intentionally placed at the top of the page, before
        // any results are requested. Search only downloads thumbnail previews.
        var genre = new ComboBox { Header = "ژانر تصاویر", HorizontalAlignment = HorizontalAlignment.Stretch, MinWidth = 145 };
        var genres = new (string Label, string Query)[]
        {
            ("همه ژانرها", ""),
            ("طبیعت", "nature"),
            ("منظره", "landscape"),
            ("فضا و کیهان", "space OR galaxy OR nebula"),
            ("معماری", "architecture"),
            ("مینیمال", "minimalism"),
            ("هنر انتزاعی", "abstract"),
            ("خودرو", "cars OR automotive"),
            ("انیمه", "anime"),
            ("حیوانات", "animals OR wildlife"),
            ("افراد", "people OR portrait"),
            ("فانتزی", "fantasy"),
            ("بازی", "video games"),
            ("دریا و اقیانوس", "ocean OR sea"),
            ("شهر و شب", "cityscape OR night")
        };
        foreach (var item in genres) genre.Items.Add(new ComboBoxItem { Content = item.Label, Tag = item.Query });
        genre.SelectedIndex = 0;

        var contentCategory = new ComboBox { Header = "نوع محتوای منبع", HorizontalAlignment = HorizontalAlignment.Stretch, MinWidth = 145 };
        contentCategory.Items.Add(new ComboBoxItem { Content = "عمومی", Tag = "general" });
        contentCategory.Items.Add(new ComboBoxItem { Content = "انیمه", Tag = "anime" });
        contentCategory.Items.Add(new ComboBoxItem { Content = "افراد", Tag = "people" });
        contentCategory.Items.Add(new ComboBoxItem { Content = "همه دسته‌ها", Tag = "all" });
        contentCategory.SelectedIndex = 0;

        // Source selection is deliberately separate from Wallhaven's category filter.
        // Auto prefers a usable source and falls back to public, keyless APIs.
        var sourcePicker = new ComboBox
        {
            Header = "منبع کاغذدیواری",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            MinWidth = 150
        };
        sourcePicker.Items.Add(new ComboBoxItem { Content = "خودکار (پیشنهادی)", Tag = "auto" });
        sourcePicker.Items.Add(new ComboBoxItem { Content = "Wallhaven", Tag = "wallhaven" });
        sourcePicker.Items.Add(new ComboBoxItem { Content = "Openverse", Tag = "openverse" });
        sourcePicker.Items.Add(new ComboBoxItem { Content = "Wikimedia Commons", Tag = "wikimedia" });
        sourcePicker.SelectedIndex = 0;
        var sourceAvailability = new TextBlock
        {
            Text = "در حال بررسی دسترسی به منابع…",
            Foreground = ThemeService.Brush(_theme.SecondaryText),
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12
        };
        var query = new TextBox { Header = "عبارت تکمیلی جست‌وجو (اختیاری)", PlaceholderText = "مثلاً forest, purple, cinematic", HorizontalAlignment = HorizontalAlignment.Stretch, MinWidth = 180 };
        var resolution = new TextBlock
        {
            Text = $"وضوح نمایشگر: {screenWidth} × {screenHeight} پیکسل · دریافت اولیه فقط تصویر بندانگشتی",
            Foreground = ThemeService.Brush(_theme.SecondaryText),
            TextWrapping = TextWrapping.Wrap
        };
        var searchButton = MakeButton("جست‌وجوی کاغذدیواری");
        searchButton.HorizontalAlignment = HorizontalAlignment.Stretch;
        searchButton.HorizontalContentAlignment = HorizontalAlignment.Center;
        searchButton.Background = ThemeService.Brush("#FFC9C2FF");
        searchButton.Foreground = ThemeService.Brush("#FF302B4B");
        searchButton.BorderThickness = new Thickness(0);
        searchButton.MinHeight = 38;
        var resultSummary = new TextBlock { Text = "ابتدا ژانر تصویر را انتخاب و جست‌وجو کنید.", Foreground = ThemeService.Brush(_theme.SecondaryText) };
        var resultGrid = new Grid { ColumnSpacing = 12, RowSpacing = 12, Padding = new Thickness(1, 2, 1, 10) };
        for (var i = 0; i < 4; i++)
            resultGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var resultScroll = new ScrollViewer
        {
            Content = resultGrid,
            Height = 590,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };

        var currentPage = 0;
        var totalPages = 1;
        var loadingPage = false;
        var searchGeneration = 0;
        string? autoSelectedProvider = null;
        var gallery = new Grid { ColumnSpacing = 8, RowSpacing = 8 };
        for (var column = 0; column < 4; column++)
            gallery.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var gallerySummary = new TextBlock { Foreground = ThemeService.Brush(_theme.SecondaryText) };
        string? selectedGalleryPath = null;
        var selectedPreview = new Image { Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
        var selectedFileLabel = new TextBlock { Text = "برای پیش‌نمایش، تصویری از گالری انتخاب کنید.", TextWrapping = TextWrapping.Wrap, Foreground = ThemeService.Brush(_theme.SecondaryText) };
        var applySelected = MakeButton("اعمال تصویر انتخاب‌شده");
        applySelected.HorizontalAlignment = HorizontalAlignment.Stretch;
        applySelected.MinHeight = 40;
        applySelected.IsEnabled = false;
        var applyMenu = new MenuFlyout();
        applySelected.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(selectedGalleryPath) || !File.Exists(selectedGalleryPath))
            {
                StatusText.Text = "ابتدا یک تصویر معتبر از گالری انتخاب کنید.";
                return;
            }

            applyMenu.Items.Clear();
            var calendarItem = new MenuFlyoutItem { Text = "اعمال روی زمینه تقویم زروان" };
            calendarItem.Click += async (_, _) =>
            {
                applySelected.IsEnabled = false;
                try
                {
                    _settings.CustomBackgroundPath = selectedGalleryPath;
                    _settings.BackgroundMode = "custom";
                    _settings.WallpaperMode = "manual";
                    _settings.AppearanceMode = "theme";
                    _settings.UseSeasonalBackground = false;
                    _settingsService.Save(_settings);
                    await ApplyBackgroundAsync();
                    if (_backgroundImage.Source is null)
                        throw new InvalidOperationException("تصویر برای زمینه تقویم بارگذاری نشد؛ مسیر یا قالب فایل را بررسی کنید.");
                    StatusText.Text = $"تصویر روی زمینه تقویم زروان اعمال شد · {Path.GetFileName(selectedGalleryPath)}";
                }
                catch (Exception ex)
                {
                    StatusText.Text = "اعمال روی زمینه تقویم انجام نشد: " + ex.Message;
                    StartupDiagnostics.Log("Wallpaper calendar background apply failed: " + ex);
                }
                finally { applySelected.IsEnabled = !string.IsNullOrWhiteSpace(selectedGalleryPath) && File.Exists(selectedGalleryPath); }
            };
            applyMenu.Items.Add(calendarItem);
            applyMenu.Items.Add(new MenuFlyoutSeparator());

            try
            {
                var displays = WallpaperDisplayService.GetDisplays();
                if (displays.Count == 0)
                {
                    applyMenu.Items.Add(new MenuFlyoutItem { Text = "نمایشگری شناسایی نشد", IsEnabled = false });
                }
                else
                {
                    var allDisplays = new MenuFlyoutItem { Text = $"اعمال روی همه نمایشگرها ({displays.Count})" };
                    allDisplays.Click += (_, _) =>
                    {
                        try
                        {
                            foreach (var display in displays)
                                WallpaperDisplayService.SetWallpaper(display.DevicePath, selectedGalleryPath);
                            StatusText.Text = $"تصویر روی هر {displays.Count} نمایشگر اعمال شد.";
                        }
                        catch (Exception ex)
                        {
                            StatusText.Text = "اعمال روی همه نمایشگرها کامل نشد: " + ex.Message;
                            StartupDiagnostics.Log("Apply wallpaper to all displays failed: " + ex);
                        }
                    };
                    applyMenu.Items.Add(allDisplays);
                    foreach (var display in displays)
                    {
                        var displayItem = new MenuFlyoutItem { Text = display.Label };
                        displayItem.Click += (_, _) =>
                        {
                            try
                            {
                                WallpaperDisplayService.SetWallpaper(display.DevicePath, selectedGalleryPath);
                                StatusText.Text = $"تصویر روی {display.Label} اعمال شد.";
                            }
                            catch (Exception ex)
                            {
                                StatusText.Text = $"اعمال تصویر روی {display.Label} انجام نشد: " + ex.Message;
                                StartupDiagnostics.Log($"Apply wallpaper to display {display.Index} failed: {ex}");
                            }
                        };
                        applyMenu.Items.Add(displayItem);
                    }
                }
            }
            catch (Exception ex)
            {
                applyMenu.Items.Add(new MenuFlyoutItem { Text = "خواندن فهرست نمایشگرها ناموفق بود", IsEnabled = false });
                StatusText.Text = "شناسایی نمایشگرها انجام نشد: " + ex.Message;
                StartupDiagnostics.Log("Enumerate wallpaper displays failed: " + ex);
            }
            applyMenu.ShowAt(applySelected);
        };
        var galleryLayout = new Grid { ColumnSpacing = 16, FlowDirection = FlowDirection.LeftToRight };
        galleryLayout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.05, GridUnitType.Star) });
        galleryLayout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.5, GridUnitType.Star) });
        var previewPanel = new StackPanel { Spacing = 9, VerticalAlignment = VerticalAlignment.Top };
        var previewFrame = new Border
        {
            Height = 310, MinWidth = 260, CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1), BorderBrush = BrushWithAlpha(_theme.Accent, 0x88),
            Background = ThemeService.Brush("#FFF1EFF6"), Child = selectedPreview
        };
        previewPanel.Children.Add(previewFrame);
        previewPanel.Children.Add(selectedFileLabel);
        previewPanel.Children.Add(applySelected);
        Grid.SetColumn(previewPanel, 0);
        galleryLayout.Children.Add(previewPanel);
        var galleryList = new StackPanel { Spacing = 8 };
        galleryList.Children.Add(gallerySummary);
        galleryList.Children.Add(gallery);
        var galleryListScroll = new ScrollViewer
        {
            Content = galleryList, Height = 420,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        // A ScrollViewer hosted in a StackPanel can measure its content with an
        // effectively unbounded width. Give the gallery grid the actual viewport
        // width so its four star-sized columns are laid out side-by-side instead
        // of collapsing into a narrow vertical strip.
        galleryListScroll.SizeChanged += (_, e) =>
        {
            var availableWidth = Math.Max(1, e.NewSize.Width - 18);
            galleryList.Width = availableWidth;
            gallery.Width = availableWidth;
        };
        galleryList.HorizontalAlignment = HorizontalAlignment.Stretch;
        gallery.HorizontalAlignment = HorizontalAlignment.Stretch;
        Grid.SetColumn(galleryListScroll, 1);
        galleryLayout.Children.Add(galleryListScroll);
        var galleryCategoryPicker = new ComboBox { Header = "دسته‌بندی گالری", HorizontalAlignment = HorizontalAlignment.Stretch };
        galleryCategoryPicker.Items.Add(new ComboBoxItem { Content = "همه دسته‌ها", Tag = "" });
        // Use exactly the source site's content taxonomy, not tag-folder names.
        foreach (var category in _wallpaperService.GetGalleryCategories())
            galleryCategoryPicker.Items.Add(new ComboBoxItem
            {
                Content = category switch
                {
                    "general" => "عمومی (General)",
                    "anime" => "انیمه (Anime)",
                    "people" => "افراد (People)",
                    _ => category
                },
                Tag = category
            });
        galleryCategoryPicker.Items.Add(new ComboBoxItem
        {
            Content = "تصاویر قدیمی بدون دسته‌بندی مشخص",
            Tag = "legacy"
        });
        galleryCategoryPicker.SelectedIndex = 0;
        var galleryRefresh = MakeButton("تازه‌سازی گالری");
        var galleryMore = MakeButton("نمایش تصاویر بیشتر");
        galleryMore.Visibility = Visibility.Collapsed;
        galleryList.Children.Add(galleryMore);
        const int galleryPageSize = 40;
        IReadOnlyList<string> galleryFiles = Array.Empty<string>();
        var galleryRendered = 0;
        var galleryGeneration = 0;
        var previewGeneration = 0;
        var galleryLoading = false;
        var galleryActive = true;
        string? newestGalleryPath = null;
        var suppressGallerySelection = false;
        root.Loaded += async (_, _) =>
        {
            galleryActive = true;
            await LoadGalleryAsync();
        };
        root.Unloaded += (_, _) =>
        {
            galleryActive = false;
            galleryGeneration++;
            previewGeneration++;
        };
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var currentQuery = "";
        var currentCategory = "general";

        async Task DownloadItemAsync(WallpaperItem item, bool apply, Button button, Button otherButton)
        {
            if (!galleryActive || !button.IsEnabled || !otherButton.IsEnabled) return;

            var originalContent = button.Content;
            var originalPadding = button.Padding;
            var originalAlignment = button.HorizontalContentAlignment;
            TextBlock? label = null;
            ProgressBar? bar = null;
            var receiving = true;
            var saved = false;
            var uiPrepared = false;

            try
            {
                label = new TextBlock
                {
                    Text = "در حال اتصال...", HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center, Foreground = ThemeService.Brush("#FF302B4B")
                };
                bar = new ProgressBar
                {
                    Minimum = 0, Maximum = 100, IsIndeterminate = true,
                    Height = 30, VerticalAlignment = VerticalAlignment.Stretch,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Foreground = ThemeService.Brush("#FF79D3AB"),
                    Background = ThemeService.Brush("#FFC9C2FF"),
                    FlowDirection = FlowDirection.LeftToRight
                };
                var progressContent = new Grid { MinHeight = 30 };
                progressContent.Children.Add(bar);
                progressContent.Children.Add(label);
                button.Content = progressContent;
                button.Padding = new Thickness(0);
                button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                button.IsEnabled = false;
                otherButton.IsEnabled = false;
                uiPrepared = true;

                var progress = new Progress<(long Received, long? Total)>(value =>
                {
                    if (!receiving || !galleryActive || bar is null || label is null) return;
                    try
                    {
                        if (value.Total is long total && total > 0)
                        {
                            bar.IsIndeterminate = false;
                            bar.Value = Math.Clamp(100d * value.Received / total, 0, 99);
                            label.Text = $"دانلود {bar.Value:0}%";
                        }
                        else
                        {
                            bar.IsIndeterminate = true;
                            label.Text = $"دانلود {value.Received / 1048576d:0.0} MB";
                        }
                    }
                    catch (Exception ex) { StartupDiagnostics.Log("Wallpaper progress UI update failed: " + ex); }
                });

                var path = await _wallpaperService.DownloadAsync(item, progress: progress);
                receiving = false;
                saved = true;

                if (galleryActive)
                {
                    if (bar is not null) { bar.IsIndeterminate = false; bar.Value = 100; }
                    if (label is not null) label.Text = "ذخیره شد ✓";
                    newestGalleryPath = path;
                    suppressGallerySelection = true;
                    try { galleryCategoryPicker.SelectedIndex = 0; }
                    finally { suppressGallerySelection = false; }
                    await LoadGalleryAsync();
                }

                if (apply)
                {
                    _settings.CustomBackgroundPath = path;
                    _settings.BackgroundMode = "custom";
                    _settings.WallpaperMode = "manual";
                    _settings.AppearanceMode = "theme";
                    _settings.UseSeasonalBackground = false;
                    _settingsService.Save(_settings);
                    await ApplyBackgroundAsync();
                    if (galleryActive) StatusText.Text = $"کاغذدیواری دانلود و اعمال شد · {item.Width}×{item.Height}";
                }
                else if (galleryActive)
                    StatusText.Text = $"تصویر در گالری ذخیره شد · {item.Width}×{item.Height}";
            }
            catch (Exception ex)
            {
                receiving = false;
                StartupDiagnostics.Log("Wallpaper download failed: " + ex);
                if (galleryActive)
                {
                    try
                    {
                        if (bar is not null) bar.IsIndeterminate = false;
                        if (label is not null) label.Text = saved ? "ذخیره شد؛ اعمال ناموفق" : "دانلود ناموفق";
                        StatusText.Text = (saved ? "تصویر ذخیره شد؛ عملیات بعدی ناموفق بود: " : "دریافت تصویر انجام نشد: ") + ex.Message;
                    }
                    catch (Exception uiEx) { StartupDiagnostics.Log("Wallpaper error UI update failed: " + uiEx); }
                }
            }
            finally
            {
                receiving = false;
                if (uiPrepared && galleryActive)
                {
                    try
                    {
                        button.Content = saved ? (apply ? "اعمال دوباره" : "دانلود شد ✓") : originalContent;
                        button.Padding = originalPadding;
                        button.HorizontalContentAlignment = originalAlignment;
                        button.IsEnabled = true;
                        otherButton.IsEnabled = true;
                    }
                    catch (Exception uiEx) { StartupDiagnostics.Log("Wallpaper button restore failed: " + uiEx); }
                }
            }
        }

        void AddWallpaperCard(WallpaperItem item, int index)
        {
            // Each result card owns its preview height. The image must not be
            // squeezed by the grid's auto-sized rows when the page is scrolled.
            var cardBody = new StackPanel { Spacing = 7, Padding = new Thickness(7, 7, 7, 8) };
            var preview = new Image
            {
                Height = 164,
                Stretch = Stretch.UniformToFill,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (Uri.TryCreate(item.ThumbnailUrl, UriKind.Absolute, out var thumbUri))
                preview.Source = new BitmapImage { UriSource = thumbUri, DecodePixelWidth = 420 };

            cardBody.Children.Add(new Border
            {
                Height = 164,
                CornerRadius = new CornerRadius(8),
                Background = ThemeService.Brush("#FFF2EFF8"),
                Child = preview
            });
            cardBody.Children.Add(new TextBlock
            {
                Text = $"{item.Provider} · {item.Width}×{item.Height} · {item.Category}",
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                FontSize = 11,
                TextAlignment = TextAlignment.Right,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = ThemeService.Brush("#FF37435C")
            });
            var download = MakeButton("دانلود");
            var apply = MakeButton("دانلود و اعمال");
            foreach (var action in new[] { download, apply })
            {
                action.HorizontalAlignment = HorizontalAlignment.Stretch;
                action.HorizontalContentAlignment = HorizontalAlignment.Center;
                action.Background = ThemeService.Brush("#FFC9C2FF");
                action.Foreground = ThemeService.Brush("#FF302B4B");
                action.BorderThickness = new Thickness(0);
                action.MinHeight = 30;
                action.Padding = new Thickness(6, 4, 6, 4);
            }
            download.Click += async (_, _) => await DownloadItemAsync(item, false, download, apply);
            apply.Click += async (_, _) => await DownloadItemAsync(item, true, apply, download);
            if (!string.IsNullOrWhiteSpace(item.Attribution))
                cardBody.Children.Add(new TextBlock
                {
                    Text = "منبع/مجوز: " + item.Attribution,
                    FontSize = 10,
                    TextWrapping = TextWrapping.Wrap,
                    MaxLines = 2,
                    Foreground = ThemeService.Brush("#FF37435C")
                });
            if (WallpaperAlternateProviders.PublicHttps(item.PageUrl))
            {
                var sourcePage = MakeButton("صفحه و شرایط استفاده از تصویر");
                sourcePage.HorizontalAlignment = HorizontalAlignment.Stretch;
                sourcePage.Click += (_, _) =>
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo(item.PageUrl) { UseShellExecute = true });
                    }
                    catch (Exception ex)
                    {
                        StatusText.Text = "بازکردن صفحه تصویر ممکن نشد: " + ex.Message;
                    }
                };
                cardBody.Children.Add(sourcePage);
            }
            cardBody.Children.Add(download);
            cardBody.Children.Add(apply);
            var card = new Border
            {
                BorderBrush = ThemeService.Brush("#FFE2DDFF"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Child = cardBody,
                Background = ThemeService.Brush("#FFFFFFFF"),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            var row = index / 4;
            var column = index % 4;
            while (resultGrid.RowDefinitions.Count <= row)
                resultGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(card, row);
            Grid.SetColumn(card, column);
            resultGrid.Children.Add(card);
        }

        async Task LoadNextPageAsync(bool reset)
        {
            if (loadingPage) return;
            if (!reset && currentPage >= totalPages) return;
            loadingPage = true;
            var generation = searchGeneration;
            searchButton.IsEnabled = false;
            try
            {
                var nextPage = reset ? 1 : currentPage + 1;
                resultSummary.Text = reset
                    ? "در حال دریافت پیش‌نمایش‌های بندانگشتی..."
                    : $"در حال بارگذاری صفحه {nextPage}...";
                var requestedProvider = (sourcePicker.SelectedItem as ComboBoxItem)?.Tag as string ?? "auto";
                // An automatic search sticks to the first usable source while
                // paginating. A fresh search re-evaluates accessibility.
                var searchProvider = requestedProvider == "auto" && !reset && autoSelectedProvider is not null
                    ? autoSelectedProvider : requestedProvider;
                var result = await _wallpaperService.SearchPageAsync(
                    currentQuery, currentCategory, screenWidth, screenHeight, nextPage,
                    provider: searchProvider);
                if (requestedProvider == "auto" && reset)
                    autoSelectedProvider = result.Source is "unavailable" ? null : result.Source;
                if (generation != searchGeneration) return;
                if (reset)
                {
                    resultGrid.Children.Clear();
                    resultGrid.RowDefinitions.Clear();
                    seenIds.Clear();
                }
                foreach (var item in result.Items)
                {
                    if (!seenIds.Add(item.Id)) continue;
                    AddWallpaperCard(item, seenIds.Count - 1);
                }
                currentPage = result.CurrentPage;
                totalPages = Math.Max(result.TotalPages, currentPage);
                var sourceName = result.Source switch
                {
                    "wallhaven" => "Wallhaven",
                    "openverse" => "Openverse",
                    "wikimedia" => "Wikimedia Commons",
                    _ => "هیچ‌کدام از منابع"
                };
                resultSummary.Text = seenIds.Count == 0
                    ? "از منابع در دسترس تصویری با وضوح کافی پیدا نشد. منبع یا عبارت جست‌وجو را تغییر دهید."
                    : $"{seenIds.Count} پیش‌نمایش از {sourceName} · صفحه {currentPage} از {totalPages} · برای دیدن موارد بیشتر به پایین بروید.";
                if (seenIds.Count == 0)
                    resultSummary.Text += " می‌توانید حداقل وضوح را در تنظیمات نمایشگر تغییر دهید.";
            }
            catch (Exception ex)
            {
                resultSummary.Text = "ارتباط با منبع تصاویر برقرار نشد: " + ex.Message;
                StartupDiagnostics.Log("Wallpaper search failed: " + ex);
            }
            finally
            {
                loadingPage = false;
                searchButton.IsEnabled = true;
            }
        }

        searchButton.Click += async (_, _) =>
        {
            searchGeneration++;
            currentPage = 0;
            totalPages = 1;
            autoSelectedProvider = null;
            var genreQuery = (genre.SelectedItem as ComboBoxItem)?.Tag as string ?? "";
            var extraQuery = query.Text?.Trim() ?? "";
            currentQuery = string.Join(" ", new[] { genreQuery, extraQuery }.Where(x => !string.IsNullOrWhiteSpace(x)));
            currentCategory = (contentCategory.SelectedItem as ComboBoxItem)?.Tag as string ?? "general";
            await LoadNextPageAsync(true);
        };

        // Infinite scrolling within the results branch. Each page appends to the
        // same 4-column grid; no giant originals are fetched during browsing.
        resultScroll.ViewChanged += async (_, _) =>
        {
            if (!loadingPage && currentPage > 0 && currentPage < totalPages &&
                resultScroll.VerticalOffset >= resultScroll.ScrollableHeight - 180)
                await LoadNextPageAsync(false);
        };

        var searchPanel = new StackPanel { Spacing = 10 };
        // Match the desktop reference: all three filters on one line, in RTL
        // order: genre (right), source category (middle), extra search (left).
        var filters = new Grid { ColumnSpacing = 12, FlowDirection = FlowDirection.RightToLeft };
        filters.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        filters.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        filters.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
        filters.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.05, GridUnitType.Star) });
        Grid.SetColumn(genre, 0);
        Grid.SetColumn(contentCategory, 1);
        Grid.SetColumn(query, 2);
        Grid.SetColumn(sourcePicker, 3);
        filters.Children.Add(genre);
        filters.Children.Add(contentCategory);
        filters.Children.Add(query);
        filters.Children.Add(sourcePicker);
        searchPanel.Children.Add(filters);
        searchPanel.Children.Add(sourceAvailability);
        searchPanel.Children.Add(new TextBlock
        {
            Text = "دسته‌های General / Anime / People متعلق به Wallhaven هستند؛ در منابع دیگر از عبارت جست‌وجوی معادل استفاده می‌شود. شرایط مجوز هر تصویر را در صفحه منبع ببینید.",
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            Foreground = ThemeService.Brush(_theme.SecondaryText)
        });
        // Async availability probes never block rendering, and do not imply
        // that every user can access the same sites.
        sourceAvailability.Loaded += async (_, _) =>
        {
            if (sourceAvailability.Tag is not null) return;
            sourceAvailability.Tag = "checking";
            try
            {
                var reachable = await _wallpaperService.CheckSourceAccessAsync();
                var preferred = reachable["wallhaven"] ? "Wallhaven" :
                    reachable["openverse"] ? "Openverse" :
                    reachable["wikimedia"] ? "Wikimedia Commons" : "هنوز مشخص نیست";
                sourceAvailability.Text = "پیشنهاد فعلی: " + preferred + " · " +
                    string.Join("  ·  ", new[]
                    {
                        "Wallhaven: " + (reachable["wallhaven"] ? "در دسترس" : "ناموفق"),
                        "Openverse: " + (reachable["openverse"] ? "در دسترس" : "ناموفق"),
                        "Wikimedia: " + (reachable["wikimedia"] ? "در دسترس" : "ناموفق")
                    }) + " · هنگام جست‌وجو، دسترسی دوباره بررسی می‌شود.";
            }
            catch
            {
                sourceAvailability.Text = "بررسی دسترسی ناموفق بود؛ جست‌وجوی خودکار همچنان قابل استفاده است.";
            }
        };
        resolution.TextAlignment = TextAlignment.Right;
        searchPanel.Children.Add(resolution);
        searchPanel.Children.Add(searchButton);
        resultSummary.TextAlignment = TextAlignment.Right;
        searchPanel.Children.Add(resultSummary);
        searchPanel.Children.Add(resultScroll);
        root.Children.Add(Card("دانلود کاغذدیواری", "ابتدا ژانر را از فهرست بالا انتخاب کنید. در مرحله مرور فقط تصاویر بندانگشتی دریافت می‌شوند؛ فایل اصلی تنها پس از انتخاب «دانلود» یا «دانلود و اعمال» دریافت خواهد شد.", searchPanel));

        galleryRefresh.Click += async (_, _) => await LoadGalleryAsync();
        galleryCategoryPicker.SelectionChanged += async (_, _) =>
        {
            if (!suppressGallerySelection) await LoadGalleryAsync();
        };
        galleryMore.Click += async (_, _) =>
        {
            if (!galleryLoading && galleryActive)
                await RenderGalleryPageAsync(galleryGeneration);
        };

        async Task LoadGalleryAsync()
        {
            if (!galleryActive) return;
            var generation = ++galleryGeneration;
            previewGeneration++;
            galleryLoading = true;
            galleryMore.Visibility = Visibility.Collapsed;
            galleryRefresh.IsEnabled = false;
            applySelected.IsEnabled = false;
            selectedGalleryPath = null;
            selectedPreview.Source = null;
            selectedFileLabel.Text = "برای پیش‌نمایش، تصویری از گالری انتخاب کنید.";
            gallerySummary.Text = "در حال خواندن گالری...";
            galleryFiles = Array.Empty<string>();
            galleryRendered = 0;
            try
            {
                gallery.Children.Clear();
                gallery.RowDefinitions.Clear();
                gallery.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                gallery.Children.Add(galleryRefresh);
                Grid.SetColumn(galleryRefresh, 0);
                Grid.SetColumnSpan(galleryRefresh, 4);
                Grid.SetRow(galleryRefresh, 0);
                var selectedCategory = (galleryCategoryPicker.SelectedItem as ComboBoxItem)?.Tag as string ?? "";
                var files = await Task.Run(() => _wallpaperService.GetGalleryFiles(selectedCategory));
                if (!galleryActive || generation != galleryGeneration) return;
                if (newestGalleryPath is string newest && files.Contains(newest, StringComparer.OrdinalIgnoreCase))
                    files = files.OrderByDescending(x => string.Equals(x, newest, StringComparison.OrdinalIgnoreCase)).ToArray();
                galleryFiles = files;
                if (files.Count == 0)
                {
                    gallerySummary.Text = "در این دسته تصویری وجود ندارد.";
                    return;
                }
                await RenderGalleryPageAsync(generation);
            }
            catch (Exception ex)
            {
                StartupDiagnostics.Log("Local gallery reload failed: " + ex);
                if (galleryActive && generation == galleryGeneration)
                    gallerySummary.Text = "خواندن گالری انجام نشد؛ دوباره تلاش کنید.";
            }
            finally
            {
                if (galleryActive && generation == galleryGeneration)
                {
                    galleryLoading = false;
                    galleryRefresh.IsEnabled = true;
                }
            }
        }

        async Task RenderGalleryPageAsync(int generation)
        {
            if (!galleryActive || generation != galleryGeneration) return;
            galleryLoading = true;
            galleryMore.IsEnabled = false;
            try
            {
                var files = galleryFiles;
                var end = Math.Min(files.Count, galleryRendered + galleryPageSize);
                for (var index = galleryRendered; index < end; index++)
                {
                    if (!galleryActive || generation != galleryGeneration) return;
                var path = files[index];
                var image = new Image { Width = 94, Height = 68, Stretch = Stretch.UniformToFill };
                var thumbnail = await PictureService.LoadImageAsync(path, 240);
                if (!galleryActive || generation != galleryGeneration) return;
                image.Source = thumbnail;
                var select = new Button
                {
                    Padding = new Thickness(5), Background = ThemeService.Brush("#FFFDFDFD"),
                    BorderBrush = BrushWithAlpha(_theme.Accent, 0x70), BorderThickness = new Thickness(1),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Content = new StackPanel
                    {
                        Spacing = 4,
                        Children =
                        {
                            new Border { Width = 94, Height = 68, CornerRadius = new CornerRadius(6), Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0,0,94,68) }, Child = image },
                            new TextBlock { Text = Path.GetFileName(path), FontSize = 9, MaxLines = 2, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, Width = 100, TextAlignment = TextAlignment.Center }
                        }
                    }
                };
                select.Click += async (_, _) =>
                {
                    var request = ++previewGeneration;
                    selectedGalleryPath = null;
                    selectedPreview.Source = null;
                    applySelected.IsEnabled = false;
                    selectedFileLabel.Text = "در حال بارگذاری پیش‌نمایش...";
                    try
                    {
                        var preview = await PictureService.LoadImageAsync(path, 1600);
                        if (!galleryActive || generation != galleryGeneration || request != previewGeneration) return;
                        selectedPreview.Source = preview;
                        selectedGalleryPath = preview is null ? null : path;
                        selectedFileLabel.Text = preview is null ? "تصویر قابل خواندن نیست." : Path.GetFileName(path);
                        applySelected.IsEnabled = preview is not null;
                    }
                    catch (Exception ex)
                    {
                        StartupDiagnostics.Log("Gallery preview failed: " + ex);
                        if (galleryActive && generation == galleryGeneration && request == previewGeneration)
                            selectedFileLabel.Text = "بارگذاری پیش‌نمایش انجام نشد.";
                    }
                };
                var tile = new Border
                {
                    BorderBrush = BrushWithAlpha(_theme.Accent, 0x55), BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(9), Padding = new Thickness(3), Child = select
                };
                var row = (index / 4) + 1;
                var column = index % 4;
                while (gallery.RowDefinitions.Count <= row)
                    gallery.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                Grid.SetRow(tile, row);
                Grid.SetColumn(tile, column);
                gallery.Children.Add(tile);

                    galleryRendered = index + 1;
                }
                gallerySummary.Text = $"{galleryRendered} از {files.Count} تصویر";
            }
            catch (Exception ex)
            {
                StartupDiagnostics.Log("Local gallery page failed: " + ex);
                if (galleryActive && generation == galleryGeneration)
                    gallerySummary.Text = "بارگذاری تصاویر ناقص ماند؛ دوباره تلاش کنید.";
            }
            finally
            {
                if (galleryActive && generation == galleryGeneration)
                {
                    galleryLoading = false;
                    galleryMore.IsEnabled = true;
                    galleryMore.Visibility = galleryRendered < galleryFiles.Count ? Visibility.Visible : Visibility.Collapsed;
                }
            }
        }

        root.Children.Add(Card("گالری محلی", "تصویر را از جدول انتخاب کنید تا پیش‌نمایش بزرگ در سمت چپ نمایش داده شود؛ سپس نمایشگر مقصد را تعیین و دکمه اعمال را زیر پیش‌نمایش انتخاب کنید.", new StackPanel
        {
            Spacing = 8,
            Children = { galleryCategoryPicker, galleryLayout }
        }));
        // First load and reattachment are handled by root.Loaded.

        var openGallery = MakeButton("بازکردن پوشه گالری در ویندوز");
        openGallery.Click += (_, _) => OpenFolderInExplorer(_wallpaperService.GalleryRoot);
        root.Children.Add(openGallery);

        return new ScrollViewer
        {
            Content = root,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            FlowDirection = FlowDirection.RightToLeft
        };
    }

    private (int Width, int Height) GetPrimaryDisplayResolution()
    {
        try
        {
            var display = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
            if (display is not null)
                return (Math.Max(800, display.WorkArea.Width), Math.Max(600, display.WorkArea.Height));
        }
        catch (Exception ex) { StartupDiagnostics.Log("Display resolution lookup failed: " + ex.Message); }
        return (Math.Max(1280, AppWindow.Size.Width), Math.Max(720, AppWindow.Size.Height));
    }

    private FrameworkElement BuildDesktopModulePage(string module)
    {
        // Desk already owns the complete page header and two-column workspace.
        // Avoid wrapping it in the legacy generic heading/card layout.
        if (module == "زروان دسک")
        {
            return new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                FlowDirection = FlowDirection.RightToLeft,
                Content = BuildDeskPage()
            };
        }
        if (module == "تنظیمات")
        {
            return BuildWindowsSettingsPage();
        }
        if (module == "Wallpaper Manager")
            return BuildWallpaperManagerPage();
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            FlowDirection = FlowDirection.RightToLeft
        };
        var page = new StackPanel
        {
            Spacing = 14,
            Padding = new Thickness(12, 8, 12, 24),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            FlowDirection = FlowDirection.RightToLeft
        };
        page.Children.Add(new TextBlock
        {
            Text = module,
            FontSize = 28,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            Foreground = ThemeService.Brush(_theme.PrimaryText)
        });

        Border Card(string title, string description, FrameworkElement content)
        {
            var body = new StackPanel { Spacing = 10, Padding = new Thickness(18) };
            body.Children.Add(new TextBlock
            {
                Text = title, FontSize = 17,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = ThemeService.Brush(_theme.PrimaryText)
            });
            if (!string.IsNullOrWhiteSpace(description))
                body.Children.Add(new TextBlock
                {
                    Text = description, TextWrapping = TextWrapping.Wrap,
                    Foreground = ThemeService.Brush(_theme.SecondaryText)
                });
            body.Children.Add(content);
            return new Border
            {
                Background = CreateSideSurfaceBrush(),
                BorderBrush = BrushWithAlpha(_theme.Accent, 0x80),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Child = body,
                MaxWidth = 1000,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
        }

        switch (module)
        {
            case "برنامه‌ها":
            {
                // Rebuilt from scratch; legacy tasks/events remain in storage but not on this page.
                page.Children.Add(BuildPersonalKanbanPage());
                break;
            }
            case "مناسبت‌ها":
            {
                var officialMonths = new StackPanel { Spacing = 12 };
                var personal = new StackPanel { Spacing = 6 };
                var refresh = MakeButton("به‌روزرسانی مناسبت‌های سال");
                var add = new StackPanel { Spacing = 8 };
                AddModuleControl(add, SpecialTitleBox);
                AddModuleControl(add, SpecialCalendarBox);
                AddModuleControl(add, SpecialMonthBox);
                AddModuleControl(add, SpecialDayBox);
                AddModuleControl(add, SpecialHourBox);
                AddModuleControl(add, SpecialMinuteBox);
                AddModuleControl(add, SpecialReminderDaysBox);
                AddModuleControl(add, SpecialRingColorBox);
                var save = MakeButton("ثبت مناسبت شخصی سالانه");
                save.Click += AddSpecialOccasion_Click;
                add.Children.Add(save);

                async Task RenderOfficialMonths()
                {
                    officialMonths.Children.Clear();
                    var selectedYear = _selected.Year;
                    var annual = await Task.Run(async () =>
                    {
                        var entries = new List<Occasion>();
                        var personalEntries = await _repository.GetSpecialOccasionsAsync();
                        var personalById = personalEntries.ToDictionary(x => x.Id, StringComparer.Ordinal);
                        var personalDates = new List<(SpecialOccasion Item, PersianDate Date)>();
                        for (var m = 1; m <= 12; m++)
                        {
                            for (var d = 1; d <= PersianDate.DaysInMonth(selectedYear, m); d++)
                            {
                                var date = new PersianDate(selectedYear, m, d);
                                var snapshot = await _repository.GetDayAsync(date);
                                entries.AddRange(snapshot.Occasions.Where(x => x.Source != "personal"));
                                foreach (var occasion in snapshot.Occasions.Where(x => x.Source == "personal"))
                                    if (personalById.TryGetValue(occasion.Id, out var item))
                                        personalDates.Add((item, date));
                            }
                        }
                        return (Entries: entries, PersonalDates: personalDates);
                    });
                    if (_activeDesktopModule != "مناسبت‌ها" || _selected.Year != selectedYear) return;
                    var entries = annual.Entries;
                    var personalDates = annual.PersonalDates;
                    var months = PersianDate.MonthNames;
                    for (var month = 1; month <= 12; month++)
                    {
                        var monthEntries = entries
                            .Where(x => x.Date.Month == month)
                            .OrderBy(x => x.Date.Day)
                            .ThenBy(x => x.Title)
                            .ToList();
                        var monthBody = new StackPanel { Spacing = 7, Padding = new Thickness(12) };
                        if (monthEntries.Count == 0 && !personalDates.Any(x => x.Date.Month == month))
                        {
                            monthBody.Children.Add(new TextBlock
                            {
                                Text = "برای این ماه مناسبتی ثبت نشده است.",
                                Opacity = 0.55,
                                Foreground = ThemeService.Brush(_theme.SecondaryText)
                            });
                        }
                        var timeline = new List<(int Day, int Kind, FrameworkElement Element)>();
                        foreach (var item in monthEntries)
                        {
                            var holiday = item.IsHoliday;
                            var row = new Grid { ColumnSpacing = 10, FlowDirection = FlowDirection.RightToLeft };
                            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                            var day = new Border
                            {
                                MinWidth = 42,
                                Padding = new Thickness(8, 5, 8, 5),
                                CornerRadius = new CornerRadius(8),
                                Background = holiday ? BrushWithAlpha("#FFE53935", 0x20) : BrushWithAlpha(_theme.Accent, 0x18),
                                Child = new TextBlock
                                {
                                    Text = ToPersianDigits(item.Date.Day.ToString()),
                                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                                    Foreground = holiday ? ThemeService.Brush("#FFD32F2F") : ThemeService.Brush(_theme.PrimaryText),
                                    HorizontalAlignment = HorizontalAlignment.Center
                                }
                            };
                            Grid.SetColumn(day, 0);
                            row.Children.Add(day);
                            var title = new TextBlock
                            {
                                Text = item.Title,
                                TextWrapping = TextWrapping.Wrap,
                                VerticalAlignment = VerticalAlignment.Center,
                                Foreground = holiday ? ThemeService.Brush("#FFD32F2F") : ThemeService.Brush(_theme.PrimaryText),
                                FontWeight = holiday ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal
                            };
                            Grid.SetColumn(title, 1);
                            row.Children.Add(title);
                            if (holiday)
                            {
                                var badge = new Border
                                {
                                    Padding = new Thickness(7, 4, 7, 4),
                                    CornerRadius = new CornerRadius(8),
                                    Background = BrushWithAlpha("#FFE53935", 0x20),
                                    VerticalAlignment = VerticalAlignment.Center,
                                    Child = new TextBlock
                                    {
                                        Text = "تعطیل رسمی",
                                        FontSize = 11,
                                        Foreground = ThemeService.Brush("#FFD32F2F")
                                    }
                                };
                                Grid.SetColumn(badge, 2);
                                row.Children.Add(badge);
                            }
                            timeline.Add((item.Date.Day, 0, row));
                        }

                        // Personal annual occasions are merged into the same month
                        // timeline, while retaining a distinct gold identity.
                        foreach (var personalItem in personalDates
                            .Where(x => x.Date.Month == month)
                            .OrderBy(x => x.Date.Day))
                        {
                            var personalRow = new Grid { ColumnSpacing = 10, FlowDirection = FlowDirection.RightToLeft };
                            personalRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                            personalRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                            personalRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                            var dayBadge = new Border
                            {
                                MinWidth = 42, Padding = new Thickness(8, 5, 8, 5),
                                CornerRadius = new CornerRadius(8),
                                Background = BrushWithAlpha("#FFFFC857", 0x30),
                                Child = new TextBlock
                                {
                                    Text = ToPersianDigits(personalItem.Date.Day.ToString()),
                                    FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                                    Foreground = ThemeService.Brush("#FF9A6700"),
                                    HorizontalAlignment = HorizontalAlignment.Center
                                }
                            };
                            Grid.SetColumn(dayBadge, 0);
                            personalRow.Children.Add(dayBadge);
                            var personalTitle = new TextBlock
                            {
                                Text = personalItem.Item.Title,
                                TextWrapping = TextWrapping.Wrap,
                                VerticalAlignment = VerticalAlignment.Center,
                                Foreground = ThemeService.Brush(_theme.PrimaryText),
                                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
                            };
                            Grid.SetColumn(personalTitle, 1);
                            personalRow.Children.Add(personalTitle);
                            var personalMarker = new Border
                            {
                                Padding = new Thickness(8, 4, 8, 4),
                                CornerRadius = new CornerRadius(10),
                                Background = BrushWithAlpha("#FFFFC857", 0x35),
                                VerticalAlignment = VerticalAlignment.Center,
                                Child = new TextBlock
                                {
                                    Text = "✦ مناسبت شخصی",
                                    FontSize = 11,
                                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                                    Foreground = ThemeService.Brush("#FF9A6700")
                                }
                            };
                            Grid.SetColumn(personalMarker, 2);
                            personalRow.Children.Add(personalMarker);
                            var personalCard = ApplyPersonalOccasionRing(new Border
                            {
                                BorderThickness = new Thickness(1.5),
                                Background = BrushWithAlpha("#FFFFD76A", 0x0C),
                                CornerRadius = new CornerRadius(10),
                                Padding = new Thickness(5),
                                Child = personalRow
                            }, personalItem.Item.Id);
                            timeline.Add((personalItem.Date.Day, 1, personalCard));
                        }

                        foreach (var entry in timeline.OrderBy(x => x.Day).ThenBy(x => x.Kind))
                            monthBody.Children.Add(entry.Element);

                        // Render the zodiac art at 200% of its former size.
                        // It is a translucent watermark behind the occasion text,
                        // not a separate row, and Uniform preserves the full artwork.
                        var monthContent = new Grid();
                        var monthArtworkSource = await ZodiacArtwork.LoadAsync(month, _settings.ZodiacThemeId);
                        if (monthArtworkSource is not null)
                        {
                            monthContent.Children.Add(new Image
                            {
                                Source = monthArtworkSource,
                                Width = 208,
                                Height = 208,
                                Opacity = 0.5,
                                Stretch = Stretch.Uniform,
                                HorizontalAlignment = HorizontalAlignment.Right,
                                VerticalAlignment = VerticalAlignment.Center,
                                IsHitTestVisible = false
                            });
                        }
                        monthContent.Children.Add(monthBody);
                        var monthCard = new Border
                        {
                            Background = CreateSideSurfaceBrush(),
                            BorderBrush = BrushWithAlpha(_theme.Accent, 0x60),
                            BorderThickness = new Thickness(1),
                            CornerRadius = new CornerRadius(13),
                            Child = monthContent
                        };
                        var monthSection = new StackPanel { Spacing = 6 };
                        var monthHeader = new StackPanel { Spacing = 7 };
                        monthHeader.Children.Add(new TextBlock
                        {
                            Text = months[month - 1],
                            FontSize = 17,
                            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                            Foreground = ThemeService.Brush(_theme.PrimaryText)
                        });
                        monthSection.Children.Add(monthHeader);
                        monthSection.Children.Add(monthCard);
                        officialMonths.Children.Add(monthSection);
                    }
                }

                refresh.Click += async (_, _) =>
                {
                    refresh.IsEnabled = false;
                    try
                    {
                        await EnsureYearOccasionsAsync(_selected.Year);
                        await LoadSelectedDayAsync();
                        await LoadCalendarCellOccasionsAsync(_year, _month);
                        await RenderOfficialMonths();
                        await LoadPersonal();
                        StatusText.Text = $"مناسبت‌های سال {ToPersianDigits(_selected.Year.ToString())} به‌روزرسانی شد.";
                    }
                    catch (Exception ex) { StatusText.Text = "به‌روزرسانی مناسبت‌ها انجام نشد: " + ex.Message; }
                    finally { refresh.IsEnabled = true; }
                };

                var zodiacOptions = new (string Id, string Title, string Glyph)[]
                {
                    ("cosmic", "کیهانی کلاسیک", "✦"), ("neon", "فانتزی نورانی", "☄"),
                    ("minimal", "مینیمال مدرن", "☾"), ("watercolor", "آبرنگی هنری", "✿"),
                    ("mythic", "اسطوره‌ای", "♜"), ("cute_1", "کیوت ۱", "☺"),
                    ("cute_2", "کیوت ۲", "♡"), ("cute_3", "کیوت ۳", "✿"),
                    ("luxury", "سه‌بعدی لوکس", "✧")
                };
                var selectedZodiac = zodiacOptions.FirstOrDefault(x => x.Id == _settings.ZodiacThemeId);
                if (string.IsNullOrWhiteSpace(selectedZodiac.Id)) selectedZodiac = zodiacOptions[0];

                var zodiacBannerBody = new Grid { ColumnSpacing = 12, Padding = new Thickness(18), FlowDirection = FlowDirection.RightToLeft };
                zodiacBannerBody.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                zodiacBannerBody.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var zodiacHeroImage = new Image
                {
                    Width = 104, Height = 104,
                    Stretch = Stretch.Uniform,
                    VerticalAlignment = VerticalAlignment.Center
                };
                _ = ZodiacArtwork.PopulateAsync(zodiacHeroImage, _selected.Month, _settings.ZodiacThemeId);
                Grid.SetColumn(zodiacHeroImage, 0);
                zodiacBannerBody.Children.Add(zodiacHeroImage);
                var zodiacText = new StackPanel { Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
                zodiacText.Children.Add(new TextBlock
                {
                    Text = "مناسبت‌ها",
                    FontSize = 23,
                    FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                    Foreground = ThemeService.Brush("#FFFFFFFF")
                });
                zodiacText.Children.Add(new TextBlock
                {
                    Text = "تقویم رسمی و رویدادهای سال",
                    Foreground = ThemeService.Brush("#FFF0E9FF")
                });
                zodiacText.Children.Add(new TextBlock
                {
                    Text = "نمادهای فلکی و حال‌وهوای کیهانی زروان",
                    FontSize = 12,
                    Foreground = ThemeService.Brush("#FFD8CCF5")
                });
                Grid.SetColumn(zodiacText, 1);
                zodiacBannerBody.Children.Add(zodiacText);
                var zodiacPalette = selectedZodiac.Id switch
                {
                    "neon" => ("#FF190B42", "#FF6525A8"),
                    "minimal" => ("#FF171A24", "#FF414655"),
                    "watercolor" => ("#FF60436E", "#FFB879A0"),
                    "mythic" => ("#FF38200D", "#FF93602C"),
                    "cute_1" or "cute_2" or "cute_3" or "cute" => ("#FF6D3157", "#FFC879A8"),
                    "luxury" => ("#FF102536", "#FF53647E"),
                    _ => ("#FF100D35", "#FF39236F")
                };
                var zodiacBanner = new Border
                {
                    CornerRadius = new CornerRadius(16),
                    BorderThickness = new Thickness(1),
                    BorderBrush = BrushWithAlpha(_theme.Accent, 0xB0),
                    Background = new LinearGradientBrush
                    {
                        StartPoint = new Windows.Foundation.Point(0, 0),
                        EndPoint = new Windows.Foundation.Point(1, 1),
                        GradientStops =
                        {
                            new GradientStop { Color = Windows.UI.Color.FromArgb(255,
                                Convert.ToByte(zodiacPalette.Item1.Substring(3, 2), 16),
                                Convert.ToByte(zodiacPalette.Item1.Substring(5, 2), 16),
                                Convert.ToByte(zodiacPalette.Item1.Substring(7, 2), 16)), Offset = 0 },
                            new GradientStop { Color = Windows.UI.Color.FromArgb(255,
                                Convert.ToByte(zodiacPalette.Item2.Substring(3, 2), 16),
                                Convert.ToByte(zodiacPalette.Item2.Substring(5, 2), 16),
                                Convert.ToByte(zodiacPalette.Item2.Substring(7, 2), 16)), Offset = 1 }
                        }
                    },
                    Child = zodiacBannerBody
                };

                var selectedDayOccasions = OccasionsPanel;
                DetachDesktopElement(selectedDayOccasions);
                page.Children.Add(zodiacBanner);
                page.Children.Add(Card("مناسبت‌های رسمی سال " + ToPersianDigits(_selected.Year.ToString()),
                    "مناسبت‌ها به تفکیک ماه مرتب شده‌اند. تعطیلات رسمی با رنگ قرمز مشخص می‌شوند.", officialMonths));
                page.Children.Add(refresh);
                page.Children.Add(Card("مناسبت‌های روز انتخاب‌شده", "مناسبت‌های مربوط به روز انتخاب‌شده در تقویم.", selectedDayOccasions));
                page.Children.Add(Card("ثبت مناسبت شخصی", "تولد، سالگرد و مناسبت‌های تکرارشونده با زمان و یادآورهای مستقل.", add));
                page.Children.Add(Card("مناسبت‌های شخصی ثبت‌شده", "فهرست مناسبت‌های سالانه کاربر.", personal));

                async Task LoadPersonal()
                {
                    personal.Children.Clear();
                    var items = await _repository.GetSpecialOccasionsAsync();
                    if (items.Count == 0) personal.Children.Add(new TextBlock { Text = "هنوز مناسبتی ثبت نشده است.", Opacity = 0.65 });
                    foreach (var item in items)
                    {
                        var line = new StackPanel { Spacing = 4 };
                        line.Children.Add(new TextBlock
                        {
                            Text = "✦  " + item.Title,
                            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                            Foreground = ThemeService.Brush("#FF9A6700")
                        });
                        line.Children.Add(new TextBlock
                        {
                            Text = $"{item.CalendarSystem} · {item.Month}/{item.Day} · یادآوری: {string.Join("، ", item.ReminderDaysBefore)} روز قبل",
                            Foreground = ThemeService.Brush(_theme.SecondaryText),
                            FontSize = 12
                        });
                        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
                        var edit = MakeButton("ویرایش");
                        edit.Click += async (_, _) => await EditSpecialOccasionAsync(item);
                        var delete = MakeButton("حذف");
                        delete.Click += async (_, _) => await DeleteSpecialOccasionAsync(item);
                        actions.Children.Add(edit); actions.Children.Add(delete);
                        line.Children.Add(actions);
                        personal.Children.Add(ApplyPersonalOccasionRing(new Border
                        {
                            BorderThickness = new Thickness(1.5),
                            Background = BrushWithAlpha("#FFFFD76A", 0x0C),
                            CornerRadius = new CornerRadius(10),
                            Padding = new Thickness(10),
                            Child = line
                        }, item.Id));
                    }
                }

                async Task LoadOfficial()
                {
                    try
                    {
                        await RenderOfficialMonths();
                        var year = _selected.Year;
                        var last = await _repository.GetLastOccasionSyncAsync(_occasionSource.Name, year);
                        if (last is null || DateTimeOffset.UtcNow - last.Value >= TimeSpan.FromDays(7))
                        {
                            await EnsureYearOccasionsAsync(year);
                            if (_activeDesktopModule == "مناسبت‌ها" && _selected.Year == year)
                                await RenderOfficialMonths();
                        }
                    }
                    catch
                    {
                        officialMonths.Children.Clear();
                        officialMonths.Children.Add(new TextBlock { Text = "برای دریافت تقویم رسمی، دکمه به‌روزرسانی را بزنید.", Opacity = 0.65 });
                    }
                }

                _ = LoadOfficial();
                _ = LoadPersonal();
                break;
            }
            case "یادآورها":
            {
                var reminders = new StackPanel { Spacing = 8 };
                var refresh = MakeButton("تازه‌سازی یادآورها");
                async Task LoadReminders()
                {
                    reminders.Children.Clear();
                    var items = await _repository.GetPendingRemindersAsync(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddYears(2));
                    var awaiting = await _repository.GetAwaitingAcknowledgementRemindersAsync();
                    var all = awaiting.Concat(items).GroupBy(x => x.Id).Select(x => x.First()).OrderBy(x => x.FireAtUtc).ToList();
                    if (all.Count == 0) reminders.Children.Add(new TextBlock { Text = "یادآور فعالی وجود ندارد.", Opacity = 0.65 });
                    foreach (var item in all)
                    {
                        var row = new StackPanel { Spacing = 5, Padding = new Thickness(10) };
                        row.Children.Add(new TextBlock { Text = item.Title, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
                        row.Children.Add(new TextBlock { Text = $"{item.FireAtUtc.ToLocalTime():yyyy/MM/dd HH:mm} · {item.State} · تلاش {item.Attempt}/{item.RepeatCount}", Opacity = 0.7 });
                        row.Children.Add(new TextBlock { Text = item.Body, TextWrapping = TextWrapping.Wrap });
                        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                        var done = MakeButton("متوجه شدم");
                        done.Click += async (_, _) => { await _repository.SetReminderStateAsync(item.Id, ReminderState.Acknowledged); await LoadReminders(); };
                        var dismiss = MakeButton("رد کردن");
                        dismiss.Click += async (_, _) => { await _repository.SetReminderStateAsync(item.Id, ReminderState.Dismissed); await LoadReminders(); };
                        actions.Children.Add(done); actions.Children.Add(dismiss); row.Children.Add(actions);
                        reminders.Children.Add(Card("", "", row));
                    }
                }
                refresh.Click += async (_, _) => await LoadReminders();
                var add = MakeButton("＋ ثبت رویداد و یادآور جدید");
                add.Click += AddEvent_Click;
                page.Children.Add(Card("مرکز یادآورها", "زمان‌بندی، تکرار هشدار و تأیید یادآورها؛ همان داده‌های مورد استفاده تقویم.", reminders));
                page.Children.Add(refresh);
                page.Children.Add(add);
                _ = LoadReminders();
                break;
            }
            case "زروان دسک":
                page.Children.Add(BuildDeskPage());
                break;
            case "همراه":
                page.Children.Add(BuildCompanionPage());
                break;
            case "فعالیت‌ها":
            {
                var actions = new StackPanel { Spacing = 8, Orientation = Orientation.Horizontal };
                var refresh = MakeButton("تازه‌سازی فعالیت‌ها");
                var clear = MakeButton("پاکسازی تاریخچه فعالیت");
                actions.Children.Add(refresh);
                actions.Children.Add(clear);

                var categoryGrid = new Grid { ColumnSpacing = 10, RowSpacing = 10 };
                categoryGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                categoryGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                for (var i = 0; i < 3; i++)
                    categoryGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var history = new StackPanel { Spacing = 8 };
                var summary = new TextBlock
                {
                    Text = "یک دسته را انتخاب کنید تا سوابق آن نمایش داده شود.",
                    Foreground = ThemeService.Brush(_theme.SecondaryText),
                    TextWrapping = TextWrapping.Wrap
                };
                var allItems = new List<ActivityLogEntry>();
                var categories = new (string Key, string Title, string Glyph, Func<ActivityLogEntry, bool> Match)[]
                {
                    ("all", "همه فعالیت‌ها", "▦", _ => true),
                    ("planning", "برنامه و کارها", "✓", x => x.Action.StartsWith("event-", StringComparison.Ordinal) || x.Action.StartsWith("task-", StringComparison.Ordinal)),
                    ("notes", "یادداشت‌ها", "▤", x => x.Action.StartsWith("note-", StringComparison.Ordinal)),
                    ("reminders", "یادآورها و اعلان‌ها", "◷", x => x.Action.StartsWith("reminder", StringComparison.Ordinal) || x.Action == "notification-fired"),
                    ("occasions", "مناسبت‌ها", "✦", x => x.Action.StartsWith("special-occasion-", StringComparison.Ordinal)),
                    ("sync", "همگام‌سازی", "⟳", x => x.Action.StartsWith("occasion-sync", StringComparison.Ordinal))
                };

                void ShowCategory(string key)
                {
                    var selected = categories.First(x => x.Key == key);
                    var filtered = allItems.Where(selected.Match).ToList();
                    summary.Text = $"{selected.Title} · {ToPersianDigits(filtered.Count.ToString())} مورد";
                    history.Children.Clear();
                    if (filtered.Count == 0)
                    {
                        history.Children.Add(new TextBlock
                        {
                            Text = "برای این دسته فعالیتی ثبت نشده است.",
                            Opacity = 0.6,
                            Padding = new Thickness(8)
                        });
                        return;
                    }
                    foreach (var item in filtered)
                    {
                        var local = item.CreatedAt.ToLocalTime();
                        var date = PersianDate.FromDateOnly(DateOnly.FromDateTime(local.DateTime));
                        var title = item.Action switch
                        {
                            "event-created" => "رویداد جدید",
                            "event-updated" => "رویداد ویرایش شد",
                            "event-deleted" => "رویداد حذف شد",
                            "task-created" => "کار جدید",
                            "task-updated" => "کار ویرایش شد",
                            "task-deleted" => "کار حذف شد",
                            "task-completed" => "کار انجام شد",
                            "task-reopened" => "کار دوباره باز شد",
                            "note-saved" => "یادداشت ذخیره شد",
                            "note-deleted" => "یادداشت حذف شد",
                            "special-occasion-created" => "مناسبت شخصی",
                            "special-occasion-recovered" => "بازیابی سابقه مناسبت شخصی",
                            "special-occasion-updated" => "مناسبت شخصی ویرایش شد",
                            "special-occasion-deleted" => "مناسبت شخصی حذف شد",
                            "notification-fired" => "اعلان نمایش داده شد",
                            "reminder-acknowledged" => "یادآور تأیید شد",
                            "reminder-completed" => "یادآور انجام شد",
                            "reminder-snoozed" => "یادآور به تعویق افتاد",
                            "reminder-dismissed" => "یادآور رد شد",
                            "occasion-sync" => "همگام‌سازی مناسبت‌ها",
                            "occasion-sync-failed" => "خطای همگام‌سازی",
                            _ => item.Action
                        };
                        var detail = new StackPanel { Spacing = 4, Padding = new Thickness(12) };
                        detail.Children.Add(new TextBlock
                        {
                            Text = title,
                            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                            Foreground = ThemeService.Brush(_theme.PrimaryText)
                        });
                        detail.Children.Add(new TextBlock
                        {
                            Text = $"{FormatPersianActivityTimestamp(date, local.TimeOfDay)} · {item.Message}",
                            TextWrapping = TextWrapping.Wrap,
                            Foreground = ThemeService.Brush(_theme.SecondaryText)
                        });
                        history.Children.Add(new Border
                        {
                            Background = CreateSideSurfaceBrush(),
                            BorderBrush = BrushWithAlpha(_theme.Accent, 0x50),
                            BorderThickness = new Thickness(1),
                            CornerRadius = new CornerRadius(12),
                            Child = detail
                        });
                    }
                }

                async Task LoadActivityTiles()
                {
                    allItems = (await _repository.GetRecentActivitiesAsync(5000))
                        .OrderByDescending(x => x.CreatedAt)
                        .ToList();

                    // Backfill legacy personal occasions created before activity
                    // logging was active. Use a stable item id check to avoid duplicates.
                    var personalItems = await _repository.GetSpecialOccasionsAsync();
                    var loggedIds = allItems
                        .Where(x => x.Action is "special-occasion-created" or "special-occasion-recovered")
                        .Select(x => x.ItemId)
                        .Where(x => !string.IsNullOrWhiteSpace(x))
                        .ToHashSet(StringComparer.Ordinal);
                    foreach (var occasion in personalItems.Where(x => !loggedIds.Contains(x.Id)))
                    {
                        await _repository.AddActivityAsync(new ActivityLogEntry(
                            "legacy-special-" + occasion.Id,
                            DateTimeOffset.UtcNow,
                            "special-occasion-recovered",
                            CalendarItemKind.SpecialOccasion,
                            occasion.Id,
                            $"{occasion.Title} — سابقه مناسبت شخصی بازیابی شد"));
                    }
                    if (personalItems.Count > 0)
                    {
                        allItems = (await _repository.GetRecentActivitiesAsync(5000))
                            .OrderByDescending(x => x.CreatedAt)
                            .ToList();
                    }
                    categoryGrid.Children.Clear();
                    for (var i = 0; i < categories.Length; i++)
                    {
                        var category = categories[i];
                        var count = allItems.Count(category.Match);
                        var tileContent = new StackPanel
                        {
                            Spacing = 6,
                            Padding = new Thickness(12),
                            HorizontalAlignment = HorizontalAlignment.Center
                        };
                        tileContent.Children.Add(new TextBlock
                        {
                            Text = category.Glyph,
                            FontSize = 23,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            Foreground = ThemeService.Brush(_theme.Accent)
                        });
                        tileContent.Children.Add(new TextBlock
                        {
                            Text = category.Title,
                            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                            TextWrapping = TextWrapping.Wrap,
                            TextAlignment = TextAlignment.Center,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            Foreground = ThemeService.Brush(_theme.PrimaryText)
                        });
                        tileContent.Children.Add(new TextBlock
                        {
                            Text = ToPersianDigits(count.ToString()) + " مورد",
                            FontSize = 11,
                            Foreground = ThemeService.Brush(_theme.SecondaryText),
                            HorizontalAlignment = HorizontalAlignment.Center
                        });
                        var tile = new Button
                        {
                            Content = new Border
                            {
                                Background = CreateSideSurfaceBrush(),
                                BorderBrush = BrushWithAlpha(_theme.Accent, 0x65),
                                BorderThickness = new Thickness(1),
                                CornerRadius = new CornerRadius(13),
                                Child = tileContent
                            },
                            HorizontalAlignment = HorizontalAlignment.Stretch,
                            HorizontalContentAlignment = HorizontalAlignment.Stretch,
                            Padding = new Thickness(0),
                            Background = BrushWithAlpha("#00FFFFFF", 0),
                            BorderThickness = new Thickness(0)
                        };
                        tile.Click += (_, _) => ShowCategory(category.Key);
                        Grid.SetColumn(tile, i % 3);
                        Grid.SetRow(tile, i / 3);
                        categoryGrid.Children.Add(tile);
                    }
                    ShowCategory("all");
                }

                refresh.Click += async (_, _) => await LoadActivityTiles();
                clear.Click += async (_, _) =>
                {
                    var dialog = new ContentDialog
                    {
                        Title = "پاکسازی مرکز فعالیت",
                        Content = "فقط تاریخچه فعالیت‌ها پاک می‌شود. یادداشت‌ها، رویدادها، کارها، مناسبت‌ها و یادآورها حذف نمی‌شوند.",
                        PrimaryButtonText = "پاکسازی",
                        CloseButtonText = "انصراف",
                        DefaultButton = ContentDialogButton.Close,
                        XamlRoot = (Content as FrameworkElement)?.XamlRoot
                    };
                    if (dialog.XamlRoot is null) return;
                    var result = await dialog.ShowAsync();
                    if (result != ContentDialogResult.Primary) return;
                    await _repository.ClearActivitiesAsync();
                    await LoadActivityTiles();
                    StatusText.Text = "تاریخچه مرکز فعالیت پاک شد.";
                };
                page.Children.Add(Card("دسته‌بندی فعالیت‌ها", "برای مشاهده تاریخچه، یکی از کاشی‌های زیر را انتخاب کنید.", categoryGrid));
                page.Children.Add(Card("سوابق فعالیت", "", new StackPanel { Spacing = 8, Children = { summary, history } }));
                page.Children.Add(actions);
                _ = LoadActivityTiles();
                break;
            }
            case "تنظیمات":
            {
                var settings = _settingsSurface ?? (Border)BuildSettingsPanelSafe();
                DetachDesktopElement(settings);
                page.Children.Add(settings);
                break;
            }
            default:
                page.Children.Add(Card("تقویم زروان", "برای مشاهده روزها و جزئیات روزانه به صفحه تقویم بازگردید.", MakeButton("بازگشت به تقویم")));
                break;
        }

        scroll.Content = page;
        return scroll;
    }

    private FrameworkElement BuildDeskPage() => BuildZurvanDeskWorkspace();

    private FrameworkElement BuildCompanionPage()
    {
        var host = new StackPanel { Spacing = 10 };
        var open = MakeButton("باز کردن مدیریت همراه و اتصال دستگاه‌ها");
        open.Click += async (_, _) => await ShowCompanionOverviewAsync();
        host.Children.Add(open);
        host.Children.Add(new TextBlock
        {
            Text = "اتصال امن Master/Secondary، QR یک‌بارمصرف و همگام‌سازی رمزگذاری‌شده دستگاه‌ها در این ماژول مدیریت می‌شود.",
            TextWrapping = TextWrapping.Wrap
        });
        return host;
    }
}

// [pc-android-only] Android-parity module navigation implementation.

// [pc-android-only] Build scope: Windows desktop and Android only.
