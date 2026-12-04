using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using System.Diagnostics;
using Windows.Storage.Pickers;

namespace BDFR.PersianCalendar.Desktop;

/// <summary>Independent personal Kanban workspace; does not reuse PLANKA source.</summary>
public sealed partial class MainWindow
{
    private sealed class DesktopKanbanData
    {
        public List<DesktopKanbanBoard> Boards { get; set; } = new();
        public List<DesktopKanbanLane> Lanes { get; set; } = new();
        public List<DesktopKanbanCard> Cards { get; set; } = new();
    }
    private sealed class DesktopKanbanBoard { public string Id { get; set; } = ""; public string Name { get; set; } = ""; }
    private sealed class DesktopKanbanLane
    {
        public string Id { get; set; } = "";
        public string BoardId { get; set; } = "";
        public string Name { get; set; } = "";
        public int Order { get; set; }
    }
    private sealed class DesktopKanbanCard
    {
        public string Id { get; set; } = "";
        public string LaneId { get; set; } = "";
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public string Labels { get; set; } = "";
        public string DueDate { get; set; } = "";
        public string StartDate { get; set; } = "";
        public string CoverAttachmentId { get; set; } = "";
        public string CardColor { get; set; } = "";
        public DateTime? CompletedAt { get; set; }
        public string Priority { get; set; } = "normal";
        public string CardType { get; set; } = "task";
        public Dictionary<string, string> CustomFields { get; set; } = new();
        public bool Archived { get; set; }
        public int Order { get; set; }
        public List<DesktopKanbanTask> Checklist { get; set; } = new();
        public List<string> Comments { get; set; } = new();
        public List<DesktopKanbanActivity> Activity { get; set; } = new();
        public List<DesktopKanbanAttachment> Attachments { get; set; } = new();
    }
    private sealed class DesktopKanbanAttachment
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Path { get; set; } = "";
        public long Bytes { get; set; }
    }
    private sealed class DesktopKanbanActivity
    {
        public DateTime At { get; set; }
        public string Action { get; set; } = "";
        public string Detail { get; set; } = "";
    }
    private sealed class DesktopKanbanTask { public string Name { get; set; } = ""; public bool Done { get; set; } }
    private DesktopKanbanData? _personalKanbanData;
    private string? _activeKanbanBoard;
    private bool _kanbanShowArchive;
    private string _kanbanSearch = "";
    private string _kanbanPriorityFilter = "all";
    private int _kanbanSortMode;
    private string _kanbanLoadError = "";

    private string DesktopKanbanPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Zurvan", "personal-kanban.json");

    private DesktopKanbanData LoadDesktopKanban()
    {
        if (_personalKanbanData is not null) return _personalKanbanData;
        var path = DesktopKanbanPath;
        try
        {
            if (!File.Exists(path)) return _personalKanbanData = new DesktopKanbanData();
            return _personalKanbanData = JsonSerializer.Deserialize<DesktopKanbanData>(
                File.ReadAllText(path)) ?? new DesktopKanbanData();
        }
        catch (Exception ex)
        {
            try
            {
                var backup = path + ".bak";
                if (File.Exists(backup))
                {
                    var restored = JsonSerializer.Deserialize<DesktopKanbanData>(File.ReadAllText(backup));
                    if (restored is not null)
                    {
                        File.Copy(backup, path, overwrite: true);
                        StatusText.Text = "داده‌های کانبان از نسخه سالم قبلی بازیابی شدند.";
                        return _personalKanbanData = restored;
                    }
                }
            }
            catch { /* Preserve the damaged file so it can be recovered manually. */ }
            _kanbanLoadError = "فایل کانبان قابل خواندن نیست. اطلاعات موجود حذف نشده‌اند: " + ex.Message;
            return _personalKanbanData = new DesktopKanbanData();
        }
    }

    private bool SaveDesktopKanban()
    {
        if (!_licenseCanWrite)
        {
            StatusText.Text = "مجوز ویرایش فعال نیست؛ کانبان در حالت فقط‌خواندنی است.";
            return false;
        }
        if (!string.IsNullOrEmpty(_kanbanLoadError))
        {
            StatusText.Text = _kanbanLoadError;
            return false;
        }
        try
        {
            var path = DesktopKanbanPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var tmp = path + ".tmp";
            var data = JsonSerializer.Serialize(LoadDesktopKanban(),
                new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(tmp, data);
            if (File.Exists(path)) File.Copy(path, path + ".bak", overwrite: true);
            File.Move(tmp, path, overwrite: true);
            return true;
        }
        catch (Exception ex)
        {
            StatusText.Text = "ذخیره کانبان ناموفق بود؛ تغییرات فعلی هنوز روی دیسک ثبت نشده‌اند: " + ex.Message;
            return false;
        }
    }

    private async Task<string?> AskKanbanTextAsync(string title, string label, string initial = "", bool multiline = false)
    {
        var input = new TextBox
        {
            Header = label, Text = initial, MinWidth = 310,
            AcceptsReturn = multiline, TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
            MinHeight = multiline ? 100 : 36
        };
        var dialog = new ContentDialog
        {
            Title = title, Content = input,
            PrimaryButtonText = "ذخیره", CloseButtonText = "انصراف",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = (Content as FrameworkElement)?.XamlRoot
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(input.Text)
            ? input.Text.Trim() : null;
    }


    private static string KanbanLaneColor(string name, int index)
    {
        if (name.Contains("انجام‌شده") || name.Contains("Done", StringComparison.OrdinalIgnoreCase)) return "#FFBCE6C5";
        if (name.Contains("بررسی") || name.Contains("Testing", StringComparison.OrdinalIgnoreCase)) return "#FFF8DF9F";
        if (name.Contains("در حال") || name.Contains("Doing", StringComparison.OrdinalIgnoreCase)) return "#FFAED5FF";
        return new[] { "#FFDCE3FA", "#FFAED5FF", "#FFF8DF9F", "#FFBCE6C5" }[index % 4];
    }

    private static bool IsKanbanImage(DesktopKanbanAttachment file) =>
        new[] { ".png", ".jpg", ".jpeg", ".webp", ".bmp" }.Contains(Path.GetExtension(file.Path).ToLowerInvariant());

    private Image? KanbanCardCover(DesktopKanbanCard card)
    {
        var attachment = card.Attachments.FirstOrDefault(x => x.Id == card.CoverAttachmentId && IsKanbanImage(x))
            ?? card.Attachments.FirstOrDefault(IsKanbanImage);
        if (attachment is null) return null;
        try
        {
            var root = Path.GetFullPath(DesktopKanbanFilesDirectory);
            var path = Path.GetFullPath(attachment.Path);
            if (!string.Equals(Path.GetDirectoryName(path), root, StringComparison.OrdinalIgnoreCase)
                || !File.Exists(path)) return null;
            return new Image { Source = new BitmapImage(new Uri(path, UriKind.Absolute)),
                Height = 128, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Stretch };
        }
        catch { return null; }
    }

    private static string KanbanTagColor(string label)
    {
        // Stable per-label palette; same label keeps its color on every card.
        var colors = new[] { "#FFE2ECFF", "#FFF9E3DC", "#FFE4F3E8", "#FFF7ECBF", "#FFECE3FC" };
        uint hash = 2166136261;
        foreach (var ch in label)
            hash = (hash ^ ch) * 16777619;
        return colors[(int)(hash % (uint)colors.Length)];
    }

    private static bool IsKanbanDoneLane(DesktopKanbanLane lane) =>
        lane.Name.Contains("انجام‌شده") ||
        lane.Name.Contains("Done", StringComparison.OrdinalIgnoreCase);

    private static string KanbanPriorityColor(string priority) => priority switch
    {
        "urgent" => "#FFFCE1E1", "high" => "#FFFFE4BE",
        "low" => "#FFE1F4E7", _ => "#FFE0E9FD"
    };

    private FrameworkElement BuildPersonalKanbanPage()
    {
        var data = LoadDesktopKanban();
        var root = new StackPanel { Spacing = 14, FlowDirection = FlowDirection.RightToLeft };
        void Refresh() => Render();

        void Render()
        {
            root.Children.Clear();
            if (!string.IsNullOrEmpty(_kanbanLoadError))
            {
                root.Children.Add(new TextBlock
                {
                    Text = _kanbanLoadError, TextWrapping = TextWrapping.Wrap,
                    Foreground = ThemeService.Brush("#FFD32F2F")
                });
                return;
            }
            var board = data.Boards.FirstOrDefault(x => x.Id == _activeKanbanBoard);
            if (board is null)
            {
                void AddArea(string header, string description, bool team)
                {
                    var section = new StackPanel { Spacing = 9, Padding = new Thickness(18) };
                    section.Children.Add(new TextBlock { Text = header,
                        FontSize = 21, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
                    section.Children.Add(new TextBlock { Text = description, Opacity = 0.75 });
                    var add = MakeButton("＋ افزودن");
                    add.Click += async (_, _) =>
                    {
                        var choice = new ComboBox
                        {
                            MinWidth = 280, Header = "مدل برنامه",
                            Items = { "۱. کانبان (Kanban)", "۲. مدل دوم (بعداً)", "۳. مدل سوم (بعداً)" },
                            SelectedIndex = 0
                        };
                        var select = new ContentDialog
                        {
                            Title = "انتخاب مدل برنامه", Content = choice,
                            PrimaryButtonText = "ادامه", CloseButtonText = "انصراف",
                            XamlRoot = (Content as FrameworkElement)?.XamlRoot
                        };
                        if (await select.ShowAsync() != ContentDialogResult.Primary) return;
                        if (team)
                        {
                            StatusText.Text = "مدل مشارکتی در مرحله مستقل بعدی طراحی می‌شود.";
                            return;
                        }
                        if (choice.SelectedIndex != 0)
                        {
                            StatusText.Text = "این مدل هنوز تعریف نشده است.";
                            return;
                        }
                        var title = await AskKanbanTextAsync("پروژه کانبان", "نام پروژه");
                        if (title is null) return;
                        var created = new DesktopKanbanBoard { Id = Guid.NewGuid().ToString("N"), Name = title };
                        data.Boards.Add(created);
                        SaveDesktopKanban();
                        _activeKanbanBoard = created.Id;
                        Refresh();
                    };
                    section.Children.Add(add);
                    if (!team)
                    {
                        foreach (var item in data.Boards)
                        {
                            var open = MakeButton("▦  " + item.Name);
                            open.HorizontalAlignment = HorizontalAlignment.Stretch;
                            open.Click += (_, _) => { _activeKanbanBoard = item.Id; Refresh(); };
                            section.Children.Add(open);
                        }
                    }
                    root.Children.Add(new Border
                    {
                        CornerRadius = new CornerRadius(14), Padding = new Thickness(2),
                        Background = CreateSideSurfaceBrush(),
                        BorderBrush = BrushWithAlpha(_theme.Accent, 0x65),
                        BorderThickness = new Thickness(1), Child = section
                    });
                }
                AddArea("برنامه انفرادی و شخصی", "خصوصی؛ فقط پس از افزودن، پروژه نمایش داده می‌شود.", false);
                AddArea("برنامه مشارکتی و گروهی", "بخش مستقل برای تیم‌ها و اعضای مشترک.", true);
                return;
            }

            var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9 };
            var back = MakeButton("بازگشت");
            back.Click += (_, _) => { _activeKanbanBoard = null; Refresh(); };
            header.Children.Add(back);
            header.Children.Add(new TextBlock
            {
                Text = board.Name, FontSize = 23,
                FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            });
            var rename = MakeButton("تغییر نام");
            rename.Click += async (_, _) =>
            {
                var title = await AskKanbanTextAsync("ویرایش پروژه", "عنوان", board.Name);
                if (title is null) return;
                board.Name = title; SaveDesktopKanban(); Refresh();
            };
            header.Children.Add(rename);
            var delete = MakeButton("حذف پروژه");
            delete.Click += async (_, _) =>
            {
                if (!await ConfirmKanbanAsync("پروژه و تمام ستون‌ها و کارت‌های آن حذف شوند؟")) return;
                var laneIds = data.Lanes.Where(x => x.BoardId == board.Id).Select(x => x.Id).ToHashSet();
                var removedCards = data.Cards.Where(x => laneIds.Contains(x.LaneId)).ToList();
                data.Cards.RemoveAll(x => laneIds.Contains(x.LaneId));
                data.Lanes.RemoveAll(x => x.BoardId == board.Id);
                data.Boards.Remove(board);
                if (SaveDesktopKanban()) DeleteDesktopKanbanFiles(removedCards);
                _activeKanbanBoard = null; Refresh();
            };
            header.Children.Add(delete);
            root.Children.Add(header);

            var filter = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var search = new TextBox { Header = "جستجوی کارت", PlaceholderText = "عنوان، برچسب، توضیحات",
                Width = 270, Text = _kanbanSearch };
            filter.Children.Add(search);
            var applySearch = MakeButton("جستجو");
            applySearch.Click += (_, _) => { _kanbanSearch = search.Text.Trim(); Refresh(); };
            filter.Children.Add(applySearch);
            var resetSearch = MakeButton("پاک‌کردن");
            resetSearch.Click += (_, _) => { _kanbanSearch = ""; Refresh(); };
            filter.Children.Add(resetSearch);
            var archived = new CheckBox { Content = "کارت‌های بایگانی‌شده", IsChecked = _kanbanShowArchive,
                VerticalAlignment = VerticalAlignment.Bottom };
            archived.Checked += (_, _) => { _kanbanShowArchive = true; Refresh(); };
            archived.Unchecked += (_, _) => { _kanbanShowArchive = false; Refresh(); };
            filter.Children.Add(archived);
            var priorityFilter = new ComboBox
            {
                Header = "اولویت", Width = 142,
                Items = { "همه اولویت‌ها", "فوری", "زیاد", "عادی", "کم" },
                SelectedIndex = _kanbanPriorityFilter switch
                { "urgent" => 1, "high" => 2, "normal" => 3, "low" => 4, _ => 0 }
            };
            priorityFilter.SelectionChanged += (_, _) =>
            {
                _kanbanPriorityFilter = priorityFilter.SelectedIndex switch
                { 1 => "urgent", 2 => "high", 3 => "normal", 4 => "low", _ => "all" };
                Refresh();
            };
            filter.Children.Add(priorityFilter);
            var sort = new ComboBox
            {
                Header = "مرتب‌سازی", Width = 156,
                Items = { "ترتیب دلخواه", "نزدیک‌ترین موعد", "بالاترین اولویت" },
                SelectedIndex = _kanbanSortMode
            };
            sort.SelectionChanged += (_, _) =>
            {
                _kanbanSortMode = sort.SelectedIndex;
                Refresh();
            };
            filter.Children.Add(sort);
            root.Children.Add(filter);
            var boardLaneIds = data.Lanes.Where(x => x.BoardId == board.Id).Select(x => x.Id).ToHashSet();
            var boardCards = data.Cards.Where(x => boardLaneIds.Contains(x.LaneId) && !x.Archived).ToList();
            var doneLaneIds = data.Lanes.Where(x => x.BoardId == board.Id &&
                (x.Name.Contains("انجام‌شده") || x.Name.Contains("Done", StringComparison.OrdinalIgnoreCase)))
                .Select(x => x.Id).ToHashSet();
            root.Children.Add(new TextBlock
            {
                Text = $"▦ کل کارت‌ها: {boardCards.Count}      ◷ دارای مهلت: {boardCards.Count(x => !string.IsNullOrEmpty(x.DueDate))}      ✓ انجام‌شده: {boardCards.Count(x => doneLaneIds.Contains(x.LaneId))}",
                FontSize = 14, Opacity = .85
            });

            var boardColumns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 13,
                FlowDirection = FlowDirection.RightToLeft };
            var lanes = data.Lanes.Where(x => x.BoardId == board.Id).OrderBy(x => x.Order).ToList();
            for (var laneIndex = 0; laneIndex < lanes.Count; laneIndex++)
            {
                var lane = lanes[laneIndex];
                var column = new StackPanel { Width = 277, Spacing = 8, Padding = new Thickness(10) };
                var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
                controls.Children.Add(new TextBlock { Text = lane.Name, FontSize = 17, Width = 136,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
                var options = MakeButton("⋯");
                options.Click += async (_, _) =>
                {
                    var chosen = new ComboBox
                    {
                        Items = { "تغییر نام", "انتقال به راست", "انتقال به چپ", "حذف ستون" },
                        SelectedIndex = 0
                    };
                    var dialog = new ContentDialog
                    {
                        Title = "تنظیمات ستون", Content = chosen,
                        PrimaryButtonText = "اجرا", CloseButtonText = "انصراف",
                        XamlRoot = (Content as FrameworkElement)?.XamlRoot
                    };
                    if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
                    if (chosen.SelectedIndex == 0)
                    {
                        var text = await AskKanbanTextAsync("ویرایش ستون", "نام ستون", lane.Name);
                        if (text is not null) lane.Name = text;
                    }
                    else if (chosen.SelectedIndex is 1 or 2)
                    {
                        var position = lanes.IndexOf(lane);
                        var destination = position + (chosen.SelectedIndex == 1 ? -1 : 1);
                        if (destination >= 0 && destination < lanes.Count)
                        {
                            lanes.RemoveAt(position); lanes.Insert(destination, lane);
                            for (var i = 0; i < lanes.Count; i++) lanes[i].Order = i;
                        }
                    }
                    else if (await ConfirmKanbanAsync("ستون و کارت‌های آن حذف شوند؟"))
                    {
                        var removedCards = data.Cards.Where(x => x.LaneId == lane.Id).ToList();
                        data.Cards.RemoveAll(x => x.LaneId == lane.Id);
                        data.Lanes.Remove(lane);
                        if (SaveDesktopKanban()) DeleteDesktopKanbanFiles(removedCards);
                        Refresh();
                        return;
                    }
                    SaveDesktopKanban(); Refresh();
                };
                controls.Children.Add(options);
                controls.Children.Add(new TextBlock {
                    Text = data.Cards.Count(x => x.LaneId == lane.Id && !x.Archived).ToString(),
                    VerticalAlignment = VerticalAlignment.Center, Opacity = .7
                });
                column.Children.Add(new Border
                {
                    Background = ThemeService.Brush(KanbanLaneColor(lane.Name, laneIndex)),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(9, 6, 9, 6), Child = controls
                });
                var visible = data.Cards
                    .Where(x => x.LaneId == lane.Id && x.Archived == _kanbanShowArchive)
                    .Where(x => _kanbanSearch.Length == 0 ||
                        (x.Title + " " + x.Labels + " " + x.Description + " " + string.Join(" ", x.CustomFields.Values))
                        .Contains(_kanbanSearch, StringComparison.OrdinalIgnoreCase))
                    .Where(x => _kanbanPriorityFilter == "all" || x.Priority == _kanbanPriorityFilter)
                    .OrderBy(x => _kanbanSortMode == 1
                        ? (string.IsNullOrWhiteSpace(x.DueDate) ? "9999-12-31" : x.DueDate)
                        : _kanbanSortMode == 2
                            ? (x.Priority switch { "urgent" => "0", "high" => "1",
                                "normal" => "2", _ => "3" })
                            : x.Order.ToString("D10"))
                    .ThenBy(x => x.Order).ToList();
                foreach (var card in visible)
                {
                    var box = new StackPanel { Spacing = 7, Padding = new Thickness(10) };
                    var cover = KanbanCardCover(card);
                    if (cover is not null)
                        box.Children.Add(new Border { CornerRadius = new CornerRadius(7), Child = cover });
                    if (!string.IsNullOrWhiteSpace(card.Labels))
                    {
                        var tags = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
                        foreach (var tag in card.Labels.Split(',', '،').Select(x => x.Trim())
                            .Where(x => x.Length > 0).Take(3))
                            tags.Children.Add(new Border {
                                Background = ThemeService.Brush(KanbanTagColor(tag)),
                                CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 3, 6, 3),
                                Child = new TextBlock { Text = tag, FontSize = 11,
                                    Foreground = ThemeService.Brush("#FF234364") }
                            });
                        box.Children.Add(tags);
                    }
                    if (card.Priority != "normal")
                        box.Children.Add(new Border {
                            Background = ThemeService.Brush(KanbanPriorityColor(card.Priority)),
                            CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 3, 6, 3),
                            HorizontalAlignment = HorizontalAlignment.Right,
                            Child = new TextBlock {
                                Text = card.Priority switch { "urgent" => "⚡ فوری",
                                    "high" => "⚑ مهم", _ => "اولویت کم" }, FontSize = 11,
                                Foreground = ThemeService.Brush("#FF343A49")
                            }
                        });
                    // Inline Trello-style card controls: completion circle + edit.
                    // Both operate on the existing card and persist with the normal Kanban store.
                    var titleRow = new Grid { ColumnSpacing = 5 };
                    titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    titleRow.ColumnDefinitions.Add(new ColumnDefinition {
                        Width = new GridLength(1, GridUnitType.Star) });
                    titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    var complete = new CheckBox
                    {
                        IsChecked = card.CompletedAt.HasValue,
                        Content = "",
                        MinWidth = 34, MinHeight = 34,
                        VerticalAlignment = VerticalAlignment.Center,
                    };
                    complete.Checked += (_, _) =>
                    {
                        if (card.CompletedAt.HasValue) return;
                        var previous = card.CompletedAt;
                        card.CompletedAt = DateTime.UtcNow;
                        if (!SaveDesktopKanban())
                        {
                            card.CompletedAt = previous;
                            Refresh();
                            return;
                        }
                        card.Activity.Add(new DesktopKanbanActivity
                        {
                            At = DateTime.UtcNow, Action = "completed",
                            Detail = "وظیفه تکمیل شد"
                        });
                        SaveDesktopKanban();
                        Refresh();
                    };
                    complete.Unchecked += (_, _) =>
                    {
                        if (!card.CompletedAt.HasValue) return;
                        var previous = card.CompletedAt;
                        card.CompletedAt = null;
                        if (!SaveDesktopKanban())
                        {
                            card.CompletedAt = previous;
                            Refresh();
                            return;
                        }
                        card.Activity.Add(new DesktopKanbanActivity
                        {
                            At = DateTime.UtcNow, Action = "reopened",
                            Detail = "وظیفه به حالت انجام‌نشده برگشت"
                        });
                        SaveDesktopKanban();
                        Refresh();
                    };
                    Grid.SetColumn(complete, 0);
                    titleRow.Children.Add(complete);
                    var cardTitle = new TextBlock
                    {
                        Text = card.Title, FontSize = 15,
                        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                        TextWrapping = TextWrapping.Wrap,
                        VerticalAlignment = VerticalAlignment.Center,
                        Opacity = card.CompletedAt.HasValue ? 0.65 : 1
                    };
                    Grid.SetColumn(cardTitle, 1);
                    titleRow.Children.Add(cardTitle);
                    var editCard = MakeButton("✎");
                    editCard.MinWidth = 34;
                    editCard.MinHeight = 34;
                    editCard.Click += async (_, _) =>
                    {
                        await EditDesktopKanbanCardAsync(data, card, lanes);
                        Refresh();
                    };
                    ToolTipService.SetToolTip(editCard, "ویرایش کارت");
                    Grid.SetColumn(editCard, 2);
                    titleRow.Children.Add(editCard);
                    box.Children.Add(titleRow);
                    if (!string.IsNullOrWhiteSpace(card.Description))
                        box.Children.Add(new TextBlock {
                            Text = card.Description, FontSize = 12, Opacity = .75,
                            TextWrapping = TextWrapping.Wrap, MaxLines = 3,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        });
                    if (card.Checklist.Count > 0)
                    {
                        var completed = card.Checklist.Count(x => x.Done);
                        box.Children.Add(new ProgressBar { Minimum = 0, Maximum = 100,
                            Value = completed * 100.0 / card.Checklist.Count, Height = 7 });
                        box.Children.Add(new TextBlock {
                            Text = $"☑ {completed}/{card.Checklist.Count} · {completed * 100 / card.Checklist.Count}٪",
                            FontSize = 12, Opacity = .8
                        });
                    }
                    var metadata = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                    if (!string.IsNullOrWhiteSpace(card.DueDate))
                    {
                        var overdue = DateOnly.TryParseExact(card.DueDate, "yyyy-MM-dd",
                            System.Globalization.CultureInfo.InvariantCulture,
                            System.Globalization.DateTimeStyles.None, out var deadline)
                            && deadline < DateOnly.FromDateTime(DateTime.Today);
                        metadata.Children.Add(new TextBlock {
                            Text = (overdue ? "⚠ " : "◷ ") + card.DueDate, FontSize = 12,
                            Foreground = overdue ? ThemeService.Brush("#FFD93636") : null
                        });
                    }
                    if (!string.IsNullOrWhiteSpace(card.StartDate))
                        metadata.Children.Add(new TextBlock { Text = "شروع: " + card.StartDate, FontSize = 11 });
                    if (card.CompletedAt is DateTime completedAt)
                        metadata.Children.Add(new TextBlock {
                            Text = "✓ " + completedAt.ToLocalTime().ToString("yyyy-MM-dd"), FontSize = 11
                        });
                    if (card.Comments.Count > 0)
                        metadata.Children.Add(new TextBlock { Text = $"◉ {card.Comments.Count}", FontSize = 12 });
                    if (card.Attachments.Count > 0)
                        metadata.Children.Add(new TextBlock { Text = $"📎 {card.Attachments.Count}", FontSize = 12 });
                    box.Children.Add(metadata);

                    var draggable = new Border
                    {
                        Background = card.CardColor.Length == 9 &&
                            card.CardColor.StartsWith("#FF", StringComparison.OrdinalIgnoreCase)
                                ? ThemeService.Brush(card.CardColor) : CreateSideSurfaceBrush(),
                        CornerRadius = new CornerRadius(9),
                        BorderBrush = BrushWithAlpha(_theme.Accent, 0x50),
                        BorderThickness = new Thickness(1), Child = box,
                        CanDrag = !_kanbanShowArchive
                    };
                    draggable.DragStarting += (_, args) =>
                    {
                        args.Data.SetText(card.Id);
                        args.Data.RequestedOperation = DataPackageOperation.Move;
                    };
                    column.Children.Add(draggable);
                }
                if (!_kanbanShowArchive)
                {
                    var addCard = MakeButton("＋ افزودن کارت");
                    addCard.Click += async (_, _) =>
                    {
                        var title = await AskKanbanTextAsync("کارت جدید", "عنوان کارت");
                        if (title is null) return;
                        data.Cards.Add(new DesktopKanbanCard
                        {
                            Id = Guid.NewGuid().ToString("N"), LaneId = lane.Id, Title = title,
                            Order = data.Cards.Count(x => x.LaneId == lane.Id),
                            Activity = new List<DesktopKanbanActivity>
                            {
                                new() { At = DateTime.UtcNow, Action = "created", Detail = "کارت ایجاد شد" }
                            }
                        });
                        SaveDesktopKanban(); Refresh();
                    };
                    column.Children.Add(addCard);
                }
                var dropColumn = new Border
                {
                    Width = 290, Padding = new Thickness(4),
                    Background = BrushWithAlpha(_theme.Accent, 0x15),
                    CornerRadius = new CornerRadius(12), Child = column,
                    AllowDrop = true
                };
                dropColumn.DragOver += (_, args) =>
                {
                    if (args.DataView.Contains(StandardDataFormats.Text))
                        args.AcceptedOperation = DataPackageOperation.Move;
                };
                dropColumn.Drop += async (_, args) =>
                {
                    if (!args.DataView.Contains(StandardDataFormats.Text)) return;
                    var id = await args.DataView.GetTextAsync();
                    var dragged = data.Cards.FirstOrDefault(x => x.Id == id);
                    if (dragged is null || dragged.Archived || dragged.LaneId == lane.Id) return;
                    dragged.LaneId = lane.Id;
                    dragged.CompletedAt = IsKanbanDoneLane(lane) ? DateTime.UtcNow : null;
                    dragged.Order = data.Cards.Count(x => x.LaneId == lane.Id);
                    dragged.Activity.Add(new DesktopKanbanActivity
                    {
                        At = DateTime.UtcNow, Action = "moved", Detail = "کارت به ستون «" + lane.Name + "» منتقل شد"
                    });
                    SaveDesktopKanban();
                    Refresh();
                };
                boardColumns.Children.Add(dropColumn);
            }
            var addLane = MakeButton("＋ افزودن ستون");
            addLane.Click += async (_, _) =>
            {
                var text = await AskKanbanTextAsync("ستون جدید", "نام ستون");
                if (text is null) return;
                data.Lanes.Add(new DesktopKanbanLane
                {
                    Id = Guid.NewGuid().ToString("N"), BoardId = board.Id,
                    Name = text, Order = data.Lanes.Count(x => x.BoardId == board.Id)
                });
                SaveDesktopKanban(); Refresh();
            };
            boardColumns.Children.Add(addLane);
            root.Children.Add(new ScrollViewer
            {
                HorizontalScrollMode = ScrollMode.Enabled,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollMode = ScrollMode.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                Content = boardColumns,
                FlowDirection = FlowDirection.RightToLeft
            });
        }
        Render();
        return root;
    }

    private string DesktopKanbanFilesDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Zurvan", "KanbanFiles");

    private void DeleteDesktopKanbanFiles(IEnumerable<DesktopKanbanCard> removed)
    {
        var root = Path.GetFullPath(DesktopKanbanFilesDirectory);
        foreach (var attachment in removed.SelectMany(x => x.Attachments))
        {
            try
            {
                var path = Path.GetFullPath(attachment.Path);
                if (string.Equals(Path.GetDirectoryName(path), root, StringComparison.OrdinalIgnoreCase)
                    && File.Exists(path)) File.Delete(path);
            }
            catch { /* Metadata removal must not delete files outside Zurvan's private directory. */ }
        }
    }

    private async Task<DesktopKanbanAttachment?> PickDesktopKanbanAttachmentAsync()
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add("*");
        WinRT.Interop.InitializeWithWindow.Initialize(picker,
            WinRT.Interop.WindowNative.GetWindowHandle(this));
        var file = await picker.PickSingleFileAsync();
        if (file is null) return null;
        var info = new FileInfo(file.Path);
        if (!info.Exists || info.Length == 0 || info.Length > 15_000_000)
            throw new InvalidOperationException("فایل باید موجود و کوچک‌تر از ۱۵ مگابایت باشد.");
        Directory.CreateDirectory(DesktopKanbanFilesDirectory);
        var extension = Path.GetExtension(file.Name);
        if (extension.Length > 12 || extension.Skip(1).Any(x => !char.IsLetterOrDigit(x)))
            extension = "";
        var target = Path.Combine(DesktopKanbanFilesDirectory, Guid.NewGuid().ToString("N") + extension);
        File.Copy(file.Path, target);
        return new DesktopKanbanAttachment
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = file.Name,
            Path = target, Bytes = info.Length
        };
    }

    private async Task<bool> ConfirmKanbanAsync(string message)
    {
        var dialog = new ContentDialog
        {
            Title = "تأیید عملیات", Content = message,
            PrimaryButtonText = "تأیید", CloseButtonText = "انصراف",
            XamlRoot = (Content as FrameworkElement)?.XamlRoot
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private async Task EditDesktopKanbanCardAsync(DesktopKanbanData data,
        DesktopKanbanCard card, List<DesktopKanbanLane> lanes)
    {
        var form = new StackPanel { Spacing = 9, Width = 410 };
        var title = new TextBox { Header = "عنوان", Text = card.Title };
        var description = new TextBox { Header = "توضیحات", Text = card.Description,
            AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 90 };
        var labels = new TextBox { Header = "برچسب‌ها (ویرگول)", Text = card.Labels };
        var due = new TextBox { Header = "تاریخ پایان YYYY-MM-DD", Text = card.DueDate };
        var start = new TextBox { Header = "تاریخ شروع YYYY-MM-DD", Text = card.StartDate };
        var colors = new ComboBox { Header = "رنگ کارت", MinWidth = 190,
            Items = { "پیش‌فرض", "آبی", "سبز", "زرد", "صورتی", "بنفش" } };
        var cardPalette = new[] { "", "#FFE9F3FF", "#FFE8F7EB", "#FFFFF4D9", "#FFFFE8EF", "#FFF1EAFE" };
        colors.SelectedIndex = Math.Max(0, Array.IndexOf(cardPalette, card.CardColor));
        var cardType = new ComboBox { Header = "نوع کارت", MinWidth = 190,
            Items = { "کار", "داستان", "پروژه" },
            SelectedIndex = card.CardType switch { "story" => 1, "project" => 2, _ => 0 } };
        var custom = new TextBox { Header = "فیلدهای سفارشی (هر خط: نام=مقدار)",
            Text = string.Join(Environment.NewLine, card.CustomFields.Select(x => x.Key + "=" + x.Value)),
            AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 65 };
        var priority = new ComboBox { Header = "اولویت", MinWidth = 190,
            Items = { "کم", "عادی", "زیاد", "فوری" },
            SelectedIndex = card.Priority switch { "low" => 0, "high" => 2, "urgent" => 3, _ => 1 } };
        var lane = new ComboBox { Header = "انتقال به ستون", MinWidth = 200 };
        foreach (var column in lanes) lane.Items.Add(column.Name);
        lane.SelectedIndex = Math.Max(0, lanes.FindIndex(x => x.Id == card.LaneId));
        var checklist = new TextBox { Header = "چک‌لیست (هر خط یک مورد؛ [x] یعنی انجام‌شده)",
            Text = string.Join(Environment.NewLine, card.Checklist.Select(x => (x.Done ? "[x] " : "[ ] ") + x.Name)),
            AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 80 };
        var comments = new TextBox { Header = "نظرات (هر خط یک نظر)",
            Text = string.Join(Environment.NewLine, card.Comments),
            AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 70 };
        foreach (var control in new Control[] { title, description, labels, start, due, colors, priority, cardType, custom, lane, checklist, comments })
            form.Children.Add(control);
        form.Children.Add(new TextBlock
        {
            Text = "پیوست‌های فایل", FontSize = 16,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
        });
        var attachmentList = new StackPanel { Spacing = 5 };
        var coverPicker = new ComboBox { Header = "تصویر کاور کارت", MinWidth = 290 };
        var coverIds = new List<string>();
        void RefreshCovers()
        {
            var previouslySelected = coverIds.Count > coverPicker.SelectedIndex && coverPicker.SelectedIndex >= 0
                ? coverIds[coverPicker.SelectedIndex] : card.CoverAttachmentId;
            coverPicker.Items.Clear();
            coverIds.Clear();
            coverPicker.Items.Add("بدون تصویر کاور");
            coverIds.Add("");
            foreach (var image in card.Attachments.Where(IsKanbanImage))
            {
                coverPicker.Items.Add(image.Name);
                coverIds.Add(image.Id);
            }
            coverPicker.SelectedIndex = Math.Max(0, coverIds.IndexOf(previouslySelected));
        }
        void RenderAttachments()
        {
            attachmentList.Children.Clear();
            RefreshCovers();
            foreach (var item in card.Attachments.ToList())
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
                var open = MakeButton(item.Name);
                open.Click += (_, _) =>
                {
                    try
                    {
                        if (!File.Exists(item.Path)) throw new FileNotFoundException();
                        Process.Start(new ProcessStartInfo(item.Path) { UseShellExecute = true });
                    }
                    catch (Exception ex) { StatusText.Text = "فایل پیوست قابل باز کردن نیست: " + ex.Message; }
                };
                row.Children.Add(open);
                var remove = MakeButton("حذف");
                remove.Click += (_, _) =>
                {
                    card.Attachments.Remove(item);
                    card.Activity.Add(new DesktopKanbanActivity
                    {
                        At = DateTime.UtcNow, Action = "attachment_removed", Detail = item.Name
                    });
                    if (SaveDesktopKanban())
                    {
                        var root = Path.GetFullPath(DesktopKanbanFilesDirectory);
                        if (string.Equals(Path.GetDirectoryName(Path.GetFullPath(item.Path)), root,
                            StringComparison.OrdinalIgnoreCase) && File.Exists(item.Path))
                            File.Delete(item.Path);
                    }
                    RenderAttachments();
                };
                row.Children.Add(remove);
                attachmentList.Children.Add(row);
            }
        }
        var addAttachment = MakeButton("＋ افزودن فایل (تا ۱۵ مگابایت)");
        addAttachment.Click += async (_, _) =>
        {
            try
            {
                var attachment = await PickDesktopKanbanAttachmentAsync();
                if (attachment is null) return;
                card.Attachments.Add(attachment);
                card.Activity.Add(new DesktopKanbanActivity
                {
                    At = DateTime.UtcNow, Action = "attachment_added", Detail = attachment.Name
                });
                SaveDesktopKanban();
                RenderAttachments();
            }
            catch (Exception ex) { StatusText.Text = "افزودن فایل ناموفق بود: " + ex.Message; }
        };
        form.Children.Add(addAttachment);
        form.Children.Add(attachmentList);
        form.Children.Add(coverPicker);
        RenderAttachments();
        form.Children.Add(new TextBlock { Text = "تاریخچه فعالیت",
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontSize = 16 });
        foreach (var activity in card.Activity.TakeLast(15).Reverse())
            form.Children.Add(new TextBlock
            {
                Text = activity.At.ToLocalTime().ToString("yyyy/MM/dd HH:mm") + " · " + activity.Detail,
                FontSize = 12, Opacity = .75, TextWrapping = TextWrapping.Wrap
            });
        var archive = new CheckBox { Content = "بایگانی کارت", IsChecked = card.Archived };
        form.Children.Add(archive);
        var dialog = new ContentDialog
        {
            Title = "جزئیات کارت", Content = new ScrollViewer
            {
                MaxHeight = 530, Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            },
            PrimaryButtonText = "ذخیره", SecondaryButtonText = "حذف کارت",
            CloseButtonText = "انصراف",
            XamlRoot = (Content as FrameworkElement)?.XamlRoot
        };
        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Secondary)
        {
            if (!await ConfirmKanbanAsync("این کارت حذف شود؟")) return;
            data.Cards.Remove(card);
            if (SaveDesktopKanban()) DeleteDesktopKanbanFiles(new[] { card });
            return;
        }
        if (result != ContentDialogResult.Primary || string.IsNullOrWhiteSpace(title.Text)) return;
        if (!string.IsNullOrWhiteSpace(start.Text) &&
            !DateOnly.TryParseExact(start.Text.Trim(), "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out _))
        {
            StatusText.Text = "تاریخ شروع باید با فرمت YYYY-MM-DD وارد شود.";
            return;
        }
        if (!string.IsNullOrWhiteSpace(due.Text) &&
            !DateOnly.TryParseExact(due.Text.Trim(), "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out _))
        {
            StatusText.Text = "سررسید باید با فرمت YYYY-MM-DD وارد شود.";
            return;
        }
        card.Title = title.Text.Trim();
        card.Description = description.Text;
        card.Labels = string.Join(", ", labels.Text.Split(',', '،')
            .Select(x => x.Trim()).Where(x => x.Length > 0).Distinct().Take(12));
        if (!string.IsNullOrWhiteSpace(start.Text) && !string.IsNullOrWhiteSpace(due.Text) &&
            string.CompareOrdinal(start.Text.Trim(), due.Text.Trim()) > 0)
        {
            StatusText.Text = "تاریخ پایان نباید قبل از شروع باشد.";
            return;
        }
        card.StartDate = start.Text.Trim();
        card.DueDate = due.Text.Trim();
        card.CardColor = cardPalette[Math.Max(0, colors.SelectedIndex)];
        card.CoverAttachmentId = coverPicker.SelectedIndex >= 0 &&
            coverPicker.SelectedIndex < coverIds.Count ? coverIds[coverPicker.SelectedIndex] : "";
        card.Priority = priority.SelectedIndex switch { 0 => "low", 2 => "high", 3 => "urgent", _ => "normal" };
        card.CardType = cardType.SelectedIndex switch { 1 => "story", 2 => "project", _ => "task" };
        card.CustomFields = custom.Text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Split('=', 2)).Where(x => x.Length == 2 && !string.IsNullOrWhiteSpace(x[0]))
            .Take(30).GroupBy(x => x[0].Trim().Substring(0, Math.Min(60, x[0].Trim().Length)))
            .ToDictionary(x => x.Key, x => x.Last()[1].Trim().Substring(0, Math.Min(300, x.Last()[1].Trim().Length)));
        card.Archived = archive.IsChecked == true;
        if (lane.SelectedIndex >= 0 && lane.SelectedIndex < lanes.Count)
        {
            var newLane = lanes[lane.SelectedIndex].Id;
            if (card.LaneId != newLane)
            {
                card.LaneId = newLane;
                card.CompletedAt = IsKanbanDoneLane(lanes[lane.SelectedIndex]) ? DateTime.UtcNow : null;
                card.Order = data.Cards.Count(x => x.LaneId == newLane);
            }
        }
        card.Checklist = checklist.Text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim()).Where(x => x.Length > 0)
            .Select(x => new DesktopKanbanTask
            {
                Done = x.StartsWith("[x]", StringComparison.OrdinalIgnoreCase),
                Name = x.StartsWith("[x]", StringComparison.OrdinalIgnoreCase) || x.StartsWith("[ ]")
                    ? x.Substring(3).Trim() : x
            }).ToList();
        card.Comments = comments.Text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        card.Activity.Add(new DesktopKanbanActivity
        {
            At = DateTime.UtcNow, Action = "updated", Detail = "جزئیات کارت ویرایش شد"
        });
        if (card.Activity.Count > 250) card.Activity = card.Activity.TakeLast(250).ToList();
        SaveDesktopKanban();
    }
}
