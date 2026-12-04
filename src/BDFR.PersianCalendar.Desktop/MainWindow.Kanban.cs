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
        public string Color { get; set; } = "";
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
        public Dictionary<string, string> CustomFieldTypes { get; set; } = new();
        public bool Archived { get; set; }
        public int Order { get; set; }
        public List<DesktopKanbanTask> Checklist { get; set; } = new();
        public List<DesktopKanbanChecklist> Checklists { get; set; } = new();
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
    private sealed class DesktopKanbanChecklist
    {
        public string Name { get; set; } = "چک‌لیست";
        public List<DesktopKanbanTask> Items { get; set; } = new();
    }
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


    private static bool IsKanbanLaneColor(string? color) =>
        color is { Length: 9 } && color.StartsWith("#FF", StringComparison.OrdinalIgnoreCase) &&
        uint.TryParse(color.AsSpan(1), System.Globalization.NumberStyles.HexNumber,
            System.Globalization.CultureInfo.InvariantCulture, out _);

    private static string KanbanContrast(string color)
    {
        var rgb = ThemeService.ParseColor(color);
        double Linear(byte channel)
        {
            var v = channel / 255d;
            return v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4);
        }
        var luminance = .2126 * Linear(rgb.R) + .7152 * Linear(rgb.G) + .0722 * Linear(rgb.B);
        return luminance > .179 ? "#FF17212E" : "#FFFFFFFF";
    }

    private (StackPanel View, Func<string?> Read) CreateKanbanColorEditor(
        string label, string current, string defaultColor)
    {
        // Custom XAML wheel; avoid native ColorPicker (known compositor issues).
        var palette = new (string Color, string Name)[]
        {
            ("", "خودکار / پیش‌فرض"),
            ("#FFAED5FF", "آبی آسمانی"), ("#FFE9F3FF", "آبی روشن"), ("#FF2563EB", "آبی سلطنتی"),
            ("#FF1E3A8A", "سرمه‌ای"), ("#FF9EDFD9", "فیروزه‌ای"), ("#FF0891B2", "آبی فیروزه‌ای"),
            ("#FFBCE6C5", "سبز پاستلی"), ("#FFE8F7EB", "سبز روشن"), ("#FF16A34A", "سبز چمنی"),
            ("#FF047857", "زمردی"), ("#FF365314", "زیتونی"), ("#FFF8DF9F", "زرد ملایم"),
            ("#FFFFF4D9", "کرم"), ("#FFFACC15", "زرد"), ("#FFE6C66F", "طلایی"),
            ("#FFF7C39F", "هلویی"), ("#FFF97316", "نارنجی"), ("#FF92400E", "کهربایی تیره"),
            ("#FFF5B2B2", "قرمز روشن"), ("#FFDC2626", "قرمز"), ("#FF881337", "زرشکی"),
            ("#FFF5B9CB", "صورتی"), ("#FFFFE8EF", "صورتی روشن"), ("#FFDB2777", "سرخابی"),
            ("#FFD5BDF5", "یاسی"), ("#FFF1EAFE", "بنفش روشن"), ("#FF7C3AED", "بنفش"),
            ("#FF4C1D95", "بنفش تیره"), ("#FFBCAAA4", "قهوه‌ای روشن"), ("#FF78350F", "قهوه‌ای"),
            ("#FFD4D9E1", "خاکستری روشن"), ("#FF64748B", "خاکستری"), ("#FF334155", "دودی"),
            ("#FFFFFFFF", "سفید"), ("#FF111827", "مشکی")
        };
        var selected = IsKanbanLaneColor(current) ? current : "";
        var (hue, saturation, value) = ColorToHsv(ThemeService.ParseColor(selected.Length == 0 ? defaultColor : selected));
        var updating = false;
        var root = new StackPanel { Spacing = 7 };
        root.Children.Add(new TextBlock { Text = label, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        var previewText = new TextBlock { Text = "پیش‌نمایش رنگ", HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center };
        var preview = new Border { Height = 40, CornerRadius = new CornerRadius(8), Child = previewText };
        var swatches = new Grid { ColumnSpacing = 4, RowSpacing = 4 };
        const int columns = 7;
        for (var i = 0; i < columns; i++) swatches.ColumnDefinitions.Add(new ColumnDefinition());
        for (var i = 0; i < (palette.Length + columns - 1) / columns; i++)
            swatches.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var customPanel = new StackPanel { Spacing = 6, Visibility = Visibility.Collapsed };
        const double diameter = 190, center = 95, outer = 91, inner = 57;
        var wheel = new Canvas { Width = diameter, Height = diameter, HorizontalAlignment = HorizontalAlignment.Center,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), FlowDirection = FlowDirection.LeftToRight };
        Windows.Foundation.Point PointAt(double angle, double radius)
        {
            var rad = angle * Math.PI / 180;
            return new Windows.Foundation.Point(center + Math.Cos(rad) * radius, center + Math.Sin(rad) * radius);
        }
        for (var step = 0; step < 72; step++)
        {
            var a = step * 5d; var b = a + 5.4;
            var segment = new Microsoft.UI.Xaml.Shapes.Polygon
            {
                Fill = new SolidColorBrush(HsvToColor(a, 1, 1, 255)), IsHitTestVisible = false
            };
            segment.Points.Add(PointAt(a, inner));
            segment.Points.Add(PointAt(a, outer));
            segment.Points.Add(PointAt(b, outer));
            segment.Points.Add(PointAt(b, inner));
            wheel.Children.Add(segment);
        }
        var marker = new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 14, Height = 14,
            Fill = new SolidColorBrush(Microsoft.UI.Colors.White),
            Stroke = new SolidColorBrush(Microsoft.UI.Colors.Black), StrokeThickness = 2,
            IsHitTestVisible = false };
        wheel.Children.Add(marker);
        var sat = new Slider { Header = "اشباع رنگ", Minimum = 0, Maximum = 100, StepFrequency = 1 };
        var light = new Slider { Header = "روشنایی", Minimum = 0, Maximum = 100, StepFrequency = 1 };
        var hex = new TextBox { Header = "کد رنگ HEX", PlaceholderText = "#RRGGBB", FlowDirection = FlowDirection.LeftToRight };
        var error = new TextBlock { Foreground = ThemeService.Brush("#FFD32F2F"), TextWrapping = TextWrapping.Wrap };
        void UpdateVisuals()
        {
            updating = true;
            try
            {
                var effective = selected.Length == 0 ? defaultColor : selected;
                preview.Background = ThemeService.Brush(effective);
                previewText.Foreground = ThemeService.Brush(KanbanContrast(effective));
                hex.Text = selected.Length == 0 ? "" : "#" + selected.Substring(3);
                sat.Value = saturation * 100;
                light.Value = value * 100;
                var point = PointAt(hue, (inner + outer) / 2);
                Canvas.SetLeft(marker, point.X - 7);
                Canvas.SetTop(marker, point.Y - 7);
                error.Text = "";
            }
            finally { updating = false; }
        }
        void Select(string color)
        {
            selected = color;
            (hue, saturation, value) = ColorToHsv(ThemeService.ParseColor(color.Length == 0 ? defaultColor : color));
            UpdateVisuals();
        }
        void UpdateFromHsv()
        {
            selected = ThemeService.ColorToHex(HsvToColor(hue, saturation, value, 255));
            UpdateVisuals();
        }
        for (var i = 0; i < palette.Length; i++)
        {
            var entry = palette[i];
            var swatchColor = entry.Color.Length == 0 ? defaultColor : entry.Color;
            var button = new Button { MinWidth = 0, Padding = new Thickness(2),
                HorizontalAlignment = HorizontalAlignment.Stretch, Height = 32,
                Background = ThemeService.Brush(swatchColor),
                Foreground = ThemeService.Brush(KanbanContrast(swatchColor)),
                Content = entry.Color.Length == 0 ? "↺" : "" };
            ToolTipService.SetToolTip(button, entry.Name);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, entry.Name);
            button.Click += (_, _) => Select(entry.Color);
            Grid.SetRow(button, i / columns); Grid.SetColumn(button, i % columns);
            swatches.Children.Add(button);
        }
        bool dragging = false;
        void PickHue(Windows.Foundation.Point point)
        {
            hue = (Math.Atan2(point.Y - center, point.X - center) * 180 / Math.PI + 360) % 360;
            if (saturation < .01) saturation = 1;
            if (value < .01) value = 1;
            UpdateFromHsv();
        }
        wheel.PointerPressed += (_, e) =>
        {
            dragging = true; wheel.CapturePointer(e.Pointer);
            PickHue(e.GetCurrentPoint(wheel).Position); e.Handled = true;
        };
        wheel.PointerMoved += (_, e) => { if (dragging) PickHue(e.GetCurrentPoint(wheel).Position); };
        wheel.PointerReleased += (_, e) =>
        {
            if (dragging) PickHue(e.GetCurrentPoint(wheel).Position);
            dragging = false; wheel.ReleasePointerCapture(e.Pointer);
        };
        wheel.PointerCanceled += (_, e) => { dragging = false; wheel.ReleasePointerCapture(e.Pointer); };
        wheel.PointerCaptureLost += (_, _) => dragging = false;
        sat.ValueChanged += (_, _) => { if (!updating) { saturation = sat.Value / 100; UpdateFromHsv(); } };
        light.ValueChanged += (_, _) => { if (!updating) { value = light.Value / 100; UpdateFromHsv(); } };
        string? Read()
        {
            var raw = hex.Text.Trim();
            if (raw.Length == 0) return "";
            return raw.Length == 7 && raw.StartsWith("#") && IsKanbanLaneColor("#FF" + raw.Substring(1))
                ? "#FF" + raw.Substring(1).ToUpperInvariant() : null;
        }
        hex.TextChanged += (_, _) =>
        {
            if (updating) return;
            var color = Read();
            if (color is null) { error.Text = "کد معتبر وارد کنید؛ نمونه #AABBCC"; return; }
            Select(color);
        };
        var custom = MakeButton("رنگ سفارشی · دایره رنگ");
        custom.Click += (_, _) => customPanel.Visibility = customPanel.Visibility == Visibility.Visible
            ? Visibility.Collapsed : Visibility.Visible;
        customPanel.Children.Add(wheel); customPanel.Children.Add(sat); customPanel.Children.Add(light);
        customPanel.Children.Add(hex); customPanel.Children.Add(error);
        root.Children.Add(swatches); root.Children.Add(preview); root.Children.Add(custom); root.Children.Add(customPanel);
        UpdateVisuals();
        return (root, Read);
    }

    private async Task<string?> AskKanbanLaneColorAsync(string current, string defaultColor)
    {
        var editor = CreateKanbanColorEditor("رنگ ستون", current, defaultColor);
        var dialog = new ContentDialog { Title = "تغییر رنگ ستون",
            Content = new ScrollViewer { Content = editor.View, MaxHeight = 530 },
            PrimaryButtonText = "ذخیره", CloseButtonText = "انصراف",
            XamlRoot = (Content as FrameworkElement)?.XamlRoot };
        dialog.PrimaryButtonClick += (_, args) => args.Cancel = editor.Read() is null;
        return await dialog.ShowAsync() == ContentDialogResult.Primary ? editor.Read() : null;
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

        // Drag transactions are saved exactly once; disk errors restore card positions.
        bool MoveCardTo(string cardId, string laneId, string? beforeId = null)
        {
            if (!_licenseCanWrite || _kanbanShowArchive || _kanbanSortMode != 0 ||
                _kanbanSearch.Length > 0 || _kanbanPriorityFilter != "all") return false;
            var card = data.Cards.FirstOrDefault(x => x.Id == cardId && !x.Archived);
            var lane = data.Lanes.FirstOrDefault(x => x.Id == laneId);
            if (card is null || lane is null || beforeId == cardId ||
                data.Lanes.FirstOrDefault(x => x.Id == card.LaneId)?.BoardId != lane.BoardId)
                return false;
            var previous = data.Cards.ToDictionary(x => x.Id, x => (x.LaneId, x.Order, x.CompletedAt));
            var oldActivityCount = card.Activity.Count;
            var previousLane = card.LaneId;
            var destination = data.Cards.Where(x => x.LaneId == laneId &&
                x.Id != card.Id && !x.Archived).OrderBy(x => x.Order).ToList();
            var index = beforeId is null ? destination.Count : destination.FindIndex(x => x.Id == beforeId);
            if (index < 0) index = destination.Count;
            destination.Insert(index, card);
            card.LaneId = laneId;
            if (previousLane != laneId)
            {
                card.CompletedAt = IsKanbanDoneLane(lane) ? DateTime.UtcNow : null;
                card.Activity.Add(new DesktopKanbanActivity {
                    At = DateTime.UtcNow, Action = "moved",
                    Detail = "کارت به ستون «" + lane.Name + "» منتقل شد"
                });
            }
            for (var i = 0; i < destination.Count; i++) destination[i].Order = i;
            if (previousLane != laneId)
            {
                var source = data.Cards.Where(x => x.LaneId == previousLane &&
                    !x.Archived).OrderBy(x => x.Order).ToList();
                for (var i = 0; i < source.Count; i++) source[i].Order = i;
            }
            if (SaveDesktopKanban()) { Refresh(); return true; }
            foreach (var row in data.Cards)
                if (previous.TryGetValue(row.Id, out var old))
                { row.LaneId = old.LaneId; row.Order = old.Order; row.CompletedAt = old.CompletedAt; }
            if (card.Activity.Count > oldActivityCount)
                card.Activity.RemoveRange(oldActivityCount, card.Activity.Count - oldActivityCount);
            Refresh();
            return false;
        }

        bool MoveLaneBefore(string draggedId, string targetId)
        {
            if (!_licenseCanWrite || draggedId == targetId) return false;
            var ordered = data.Lanes.Where(x => x.BoardId == _activeKanbanBoard)
                .OrderBy(x => x.Order).ToList();
            var dragged = ordered.FirstOrDefault(x => x.Id == draggedId);
            var target = ordered.FirstOrDefault(x => x.Id == targetId);
            if (dragged is null || target is null) return false;
            var previous = ordered.ToDictionary(x => x.Id, x => x.Order);
            ordered.Remove(dragged);
            ordered.Insert(ordered.IndexOf(target), dragged);
            for (var i = 0; i < ordered.Count; i++) ordered[i].Order = i;
            if (SaveDesktopKanban()) { Refresh(); return true; }
            foreach (var item in ordered) item.Order = previous[item.Id];
            Refresh();
            return false;
        }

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
            var exportBackup = MakeButton("پشتیبان‌گیری ZIP");
            exportBackup.Click += async (_, _) =>
            {
                try { await ExportDesktopKanbanBackupAsync(data); }
                catch (Exception ex) { StatusText.Text = "تهیه نسخه پشتیبان ناموفق بود: " + ex.Message; }
            };
            header.Children.Add(exportBackup);
            var importBackup = MakeButton("بازیابی ZIP");
            importBackup.IsEnabled = _licenseCanWrite;
            importBackup.Click += async (_, _) =>
            {
                if (!await ConfirmKanbanAsync("بازیابی، اطلاعات فعلی کانبان را با نسخه پشتیبان جایگزین می‌کند. ادامه می‌دهید؟")) return;
                try { await ImportDesktopKanbanBackupAsync(); Refresh(); }
                catch (Exception ex) { StatusText.Text = "بازیابی نسخه پشتیبان ناموفق بود: " + ex.Message; }
            };
            header.Children.Add(importBackup);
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

            root.Children.Add(new TextBlock
            {
                Text = _kanbanSortMode == 0 && _kanbanSearch.Length == 0 &&
                    _kanbanPriorityFilter == "all"
                    ? "کارت‌ها را برای جابه‌جایی بکشید؛ روی کارت دیگر برای درج قبل از آن، یا فضای خالی ستون برای انتقال به انتها رها کنید. ستون‌ها با دستگیره ⠿ جابه‌جا می‌شوند."
                    : "برای جابه‌جایی کارت‌ها، جستجو و فیلتر اولویت را پاک کنید و حالت «ترتیب دلخواه» را انتخاب کنید.",
                TextWrapping = TextWrapping.Wrap, FontSize = 12,
                Foreground = ThemeService.Brush(_theme.SecondaryText)
            });
            var boardColumns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 13,
                FlowDirection = FlowDirection.RightToLeft };
            var lanes = data.Lanes.Where(x => x.BoardId == board.Id).OrderBy(x => x.Order).ToList();
            for (var laneIndex = 0; laneIndex < lanes.Count; laneIndex++)
            {
                var lane = lanes[laneIndex];
                var defaultLaneColor = KanbanLaneColor(lane.Name, laneIndex);
                var laneColor = IsKanbanLaneColor(lane.Color) ? lane.Color : defaultLaneColor;
                var column = new StackPanel { Width = 277, Spacing = 8, Padding = new Thickness(10) };
                var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
                controls.Children.Add(new TextBlock { Text = lane.Name, FontSize = 17, Width = 136,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    Foreground = ThemeService.Brush(KanbanContrast(laneColor)) });
                var options = MakeButton("⋯");
                options.Click += async (_, _) =>
                {
                    var chosen = new ComboBox
                    {
                        Items = { "تغییر نام", "انتقال به راست", "انتقال به چپ", "حذف ستون", "تغییر رنگ ستون" },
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
                    else if (chosen.SelectedIndex == 4)
                    {
                        if (!_licenseCanWrite) return;
                        var color = await AskKanbanLaneColorAsync(lane.Color, defaultLaneColor);
                        if (color is null) return;
                        var previous = lane.Color;
                        lane.Color = color;
                        if (!SaveDesktopKanban()) lane.Color = previous;
                        Refresh();
                        return;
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
                var laneDragHandle = MakeButton("⠿");
                laneDragHandle.CanDrag = true;
                ToolTipService.SetToolTip(laneDragHandle, "جابجایی ستون با کشیدن این دستگیره");
                laneDragHandle.DragStarting += (_, args) =>
                {
                    args.Data.SetText("lane:" + lane.Id);
                    args.Data.RequestedOperation = DataPackageOperation.Move;
                };
                controls.Children.Insert(0, laneDragHandle);
                controls.Children.Add(options);
                controls.Children.Add(new TextBlock {
                    Text = data.Cards.Count(x => x.LaneId == lane.Id && !x.Archived).ToString(),
                    VerticalAlignment = VerticalAlignment.Center, Opacity = .7
                });
                column.Children.Add(new Border
                {
                    Background = ThemeService.Brush(laneColor),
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
                    // Circular completion control, unlike a square checkbox.
                    var complete = MakeButton(card.CompletedAt.HasValue ? "●" : "○");
                    complete.MinWidth = 34;
                    complete.MinHeight = 34;
                    complete.Padding = new Thickness(4);
                    complete.CornerRadius = new CornerRadius(17);
                    complete.VerticalAlignment = VerticalAlignment.Center;
                    ToolTipService.SetToolTip(complete,
                        card.CompletedAt.HasValue ? "بازگشت به انجام‌نشده" : "تکمیل وظیفه");
                    void SetCompletion(bool done)
                    {
                        if (card.CompletedAt.HasValue == done) return;
                        var previous = card.CompletedAt;
                        var eventEntry = new DesktopKanbanActivity
                        {
                            At = DateTime.UtcNow,
                            Action = done ? "completed" : "reopened",
                            Detail = done ? "وظیفه تکمیل شد" : "وظیفه به حالت انجام‌نشده برگشت"
                        };
                        card.CompletedAt = done ? DateTime.UtcNow : null;
                        card.Activity.Add(eventEntry);
                        if (!SaveDesktopKanban())
                        {
                            card.CompletedAt = previous;
                            card.Activity.Remove(eventEntry);
                        }
                        Refresh();
                    }
                    complete.Click += (_, _) => SetCompletion(!card.CompletedAt.HasValue);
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

                    if (IsKanbanLaneColor(card.CardColor))
                    {
                        var ink = ThemeService.Brush(KanbanContrast(card.CardColor));
                        cardTitle.Foreground = ink;
                        foreach (var child in box.Children.OfType<TextBlock>()) child.Foreground = ink;
                        foreach (var child in metadata.Children.OfType<TextBlock>())
                            if (child.Foreground is null || !child.Text.StartsWith("⚠", StringComparison.Ordinal)) child.Foreground = ink;
                    }
                    var draggable = new Border
                    {
                        Background = IsKanbanLaneColor(card.CardColor)
                                ? ThemeService.Brush(card.CardColor) : CreateSideSurfaceBrush(),
                        CornerRadius = new CornerRadius(9),
                        BorderBrush = BrushWithAlpha(_theme.Accent, 0x50),
                        BorderThickness = new Thickness(1), Child = box,
                        CanDrag = !_kanbanShowArchive && _licenseCanWrite &&
                            _kanbanSortMode == 0 && _kanbanSearch.Length == 0 &&
                            _kanbanPriorityFilter == "all"
                    };
                    draggable.DragStarting += (_, args) =>
                    {
                        args.Data.SetText("card:" + card.Id);
                        args.Data.RequestedOperation = DataPackageOperation.Move;
                    };
                    draggable.AllowDrop = _kanbanSortMode == 0 && !_kanbanShowArchive &&
                        _kanbanSearch.Length == 0 && _kanbanPriorityFilter == "all";
                    draggable.DragOver += (_, args) =>
                    {
                        if (args.DataView.Contains(StandardDataFormats.Text))
                            args.AcceptedOperation = DataPackageOperation.Move;
                    };
                    draggable.Drop += async (_, args) =>
                    {
                        if (!args.DataView.Contains(StandardDataFormats.Text)) return;
                        var payload = await args.DataView.GetTextAsync();
                        if (!payload.StartsWith("card:", StringComparison.Ordinal)) return;
                        args.Handled = true;
                        MoveCardTo(payload.Substring(5), lane.Id, card.Id);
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
                    Background = BrushWithAlpha(laneColor, 0x28),
                    BorderBrush = BrushWithAlpha(laneColor, 0xA0), BorderThickness = new Thickness(1),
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
                    var payload = await args.DataView.GetTextAsync();
                    args.Handled = true;
                    if (payload.StartsWith("lane:", StringComparison.Ordinal))
                        MoveLaneBefore(payload.Substring(5), lane.Id);
                    else if (payload.StartsWith("card:", StringComparison.Ordinal))
                        MoveCardTo(payload.Substring(5), lane.Id);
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
        var colorEditor = CreateKanbanColorEditor("رنگ کارت", card.CardColor, _theme.CardBackground);
        var cardType = new ComboBox { Header = "نوع کارت", MinWidth = 190,
            Items = { "کار", "داستان", "پروژه" },
            SelectedIndex = card.CardType switch { "story" => 1, "project" => 2, _ => 0 } };
        var custom = new TextBox { Header = "فیلدهای سفارشی (هر خط: نام|نوع=مقدار؛ نوع: text/number/date/boolean)",
            Text = string.Join(Environment.NewLine, card.CustomFields.Select(x => x.Key + "|" +
                (card.CustomFieldTypes.TryGetValue(x.Key, out var fieldType) ? fieldType : "text") + "=" + x.Value)),
            AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 65 };
        var priority = new ComboBox { Header = "اولویت", MinWidth = 190,
            Items = { "کم", "عادی", "زیاد", "فوری" },
            SelectedIndex = card.Priority switch { "low" => 0, "high" => 2, "urgent" => 3, _ => 1 } };
        var lane = new ComboBox { Header = "انتقال به ستون", MinWidth = 200 };
        foreach (var column in lanes) lane.Items.Add(column.Name);
        lane.SelectedIndex = Math.Max(0, lanes.FindIndex(x => x.Id == card.LaneId));
        var existingChecklists = card.Checklists.Count > 0 ? card.Checklists :
            new List<DesktopKanbanChecklist> { new() { Name = "چک‌لیست", Items = card.Checklist } };
        var checklist = new TextBox { Header = "چند چک‌لیست: عنوان هر گروه با ## نام؛ [x] یعنی انجام‌شده",
            Text = string.Join(Environment.NewLine, existingChecklists.SelectMany(group =>
                new[] { "## " + group.Name }.Concat(group.Items.Select(item => (item.Done ? "[x] " : "[ ] ") + item.Name)))),
            AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 80 };
        var comments = new TextBox { Header = "نظرات (هر خط یک نظر)",
            Text = string.Join(Environment.NewLine, card.Comments),
            AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 70 };
        foreach (var control in new FrameworkElement[] { title, description, labels, start, due, colorEditor.View, priority, cardType, custom, lane, checklist, comments })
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
        dialog.PrimaryButtonClick += (_, args) => args.Cancel = colorEditor.Read() is null;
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
        List<(string Key, string Type, string Value)> parsedCustomFields;
        try
        {
            var parsedCustomFields = custom.Text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Split('=', 2))
                .Where(parts => parts.Length == 2 && !string.IsNullOrWhiteSpace(parts[0]))
                .Take(30).Select(parts =>
                {
                    var definition = parts[0].Split('|', 2);
                    var key = definition[0].Trim();
                    var type = definition.Length == 2 ? definition[1].Trim().ToLowerInvariant() : "text";
                    var value = parts[1].Trim();
                    if (key.Length == 0 || key.Length > 60 || value.Length > 300 ||
                        !new[] { "text", "number", "date", "boolean" }.Contains(type))
                        throw new InvalidOperationException("تعریف فیلد سفارشی معتبر نیست.");
                    if (type == "number" && !decimal.TryParse(value,
                        System.Globalization.NumberStyles.Number,
                        System.Globalization.CultureInfo.InvariantCulture, out _))
                        throw new InvalidOperationException("مقدار فیلد عددی معتبر نیست: " + key);
                    if (type == "date" && !DateOnly.TryParseExact(value, "yyyy-MM-dd",
                        System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.None, out _))
                        throw new InvalidOperationException("تاریخ فیلد باید YYYY-MM-DD باشد: " + key);
                    if (type == "boolean" && value.ToLowerInvariant() is not ("true" or "false" or "1" or "0"))
                        throw new InvalidOperationException("مقدار فیلد بله/خیر باید true یا false باشد: " + key);
                    return (Key: key, Type: type, Value: value);
                }).GroupBy(x => x.Key).Select(x => x.Last()).ToList();
        }
        catch (Exception ex)
        {
            StatusText.Text = "فیلد سفارشی معتبر نیست: " + ex.Message;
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
        card.CardColor = colorEditor.Read() ?? card.CardColor;
        card.CoverAttachmentId = coverPicker.SelectedIndex >= 0 &&
            coverPicker.SelectedIndex < coverIds.Count ? coverIds[coverPicker.SelectedIndex] : "";
        card.Priority = priority.SelectedIndex switch { 0 => "low", 2 => "high", 3 => "urgent", _ => "normal" };
        card.CardType = cardType.SelectedIndex switch { 1 => "story", 2 => "project", _ => "task" };
        card.CustomFields = parsedCustomFields.ToDictionary(x => x.Key, x => x.Value);
        card.CustomFieldTypes = parsedCustomFields.ToDictionary(x => x.Key, x => x.Type);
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
        var parsedChecklists = new List<DesktopKanbanChecklist>();
        var currentChecklist = new DesktopKanbanChecklist { Name = "چک‌لیست" };
        var hasChecklistHeading = false;
        foreach (var rawLine in checklist.Text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
        {
            var line = rawLine.Trim();
            if (line.StartsWith("## ", StringComparison.Ordinal) && line.Length > 3)
            {
                if (currentChecklist.Items.Count > 0 || hasChecklistHeading)
                    parsedChecklists.Add(currentChecklist);
                var groupName = line.Substring(3).Trim();
                currentChecklist = new DesktopKanbanChecklist
                {
                    Name = groupName.Substring(0, Math.Min(80, groupName.Length))
                };
                hasChecklistHeading = true;
                continue;
            }
            if (line.Length == 0) continue;
            var done = line.StartsWith("[x]", StringComparison.OrdinalIgnoreCase);
            var itemName = line.StartsWith("[x]", StringComparison.OrdinalIgnoreCase) || line.StartsWith("[ ]")
                ? line.Substring(3).Trim() : line;
            if (itemName.Length > 0) currentChecklist.Items.Add(new DesktopKanbanTask { Name = itemName, Done = done });
        }
        if (currentChecklist.Items.Count > 0 || parsedChecklists.Count == 0)
            parsedChecklists.Add(currentChecklist);
        if (parsedChecklists.Count > 20 || parsedChecklists.Any(x => x.Items.Count > 200))
            throw new InvalidOperationException("تعداد چک‌لیست‌ها یا موارد هر چک‌لیست بیش از حد مجاز است.");
        card.Checklists = parsedChecklists;
        card.Checklist = parsedChecklists.FirstOrDefault()?.Items ?? new List<DesktopKanbanTask>();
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
