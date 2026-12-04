using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace BDFR.PersianCalendar.Desktop;

public sealed partial class MainWindow
{
    private const long KanbanBackupSingleFileLimit = 15_000_000;
    private const long KanbanBackupTotalLimit = 250_000_000;
    private const int KanbanBackupManifestLimit = 8_000_000;
    private const int KanbanBackupEntryLimit = 501;

    private static async Task<long> CopyLimitedAsync(Stream input, Stream output, long limit, Func<int, bool>? acceptChunk = null)
    {
        var buffer = new byte[81920];
        long total = 0;
        while (true)
        {
            var read = await input.ReadAsync(buffer.AsMemory(0, buffer.Length));
            if (read == 0) break;
            total += read;
            if (total > limit || (acceptChunk is not null && !acceptChunk(read)))
                throw new InvalidDataException("محتوای استخراج‌شده از حد مجاز عبور کرد.");
            await output.WriteAsync(buffer.AsMemory(0, read));
        }
        return total;
    }

    private async Task ExportDesktopKanbanBackupAsync(DesktopKanbanData data)
    {
        var picker = new FileSavePicker();
        picker.SuggestedFileName = "Zurvan-personal-kanban";
        picker.FileTypeChoices.Add("Zurvan Kanban backup", new List<string> { ".zip" });
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        var target = await picker.PickSaveFileAsync();
        if (target is null) return;

        var clone = JsonSerializer.Deserialize<DesktopKanbanData>(JsonSerializer.Serialize(data))
            ?? throw new InvalidDataException("ساختار کانبان قابل تهیه نسخه پشتیبان نیست.");
        var root = Path.GetFullPath(DesktopKanbanFilesDirectory);
        var attachments = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var card in clone.Cards)
        foreach (var attachment in card.Attachments)
        {
            var path = Path.GetFullPath(attachment.Path);
            if (!string.Equals(Path.GetDirectoryName(path), root, StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(path))
                throw new InvalidDataException("یکی از فایل‌های پیوست خارج از مخزن خصوصی یا مفقود است: " + attachment.Name);
            var info = new FileInfo(path);
            if (info.Length is <= 0 or > KanbanBackupSingleFileLimit)
                throw new InvalidDataException("حجم یکی از پیوست‌ها خارج از محدوده مجاز است.");
            var entry = "attachments/" + Path.GetFileName(path);
            if (attachments.TryGetValue(entry, out var previous) && !string.Equals(previous, path, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("نام داخلی دو پیوست یکسان است.");
            attachments[entry] = path;
            attachment.Path = entry;
        }
        if (attachments.Count + 1 > KanbanBackupEntryLimit ||
            attachments.Values.Sum(x => new FileInfo(x).Length) > KanbanBackupTotalLimit)
            throw new InvalidDataException("تعداد یا حجم کلی پیوست‌ها بیش از حد مجاز است.");

        var manifest = JsonSerializer.SerializeToUtf8Bytes(new
        {
            format = "zurvan-personal-kanban-v1",
            data = clone
        });
        if (manifest.Length > KanbanBackupManifestLimit)
            throw new InvalidDataException("اطلاعات کانبان برای نسخه پشتیبان بیش از حد بزرگ است.");

        var temporary = Path.Combine(Path.GetTempPath(), "zurvan-kanban-" + Guid.NewGuid().ToString("N") + ".zip");
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            using (var archive = new ZipArchive(file, ZipArchiveMode.Create))
            {
                var metadata = archive.CreateEntry("manifest.json", CompressionLevel.Optimal);
                await using (var output = metadata.Open()) await output.WriteAsync(manifest);
                foreach (var item in attachments)
                {
                    var entry = archive.CreateEntry(item.Key, CompressionLevel.Optimal);
                    await using var output = entry.Open();
                    await using var input = new FileStream(item.Value, FileMode.Open, FileAccess.Read, FileShare.Read);
                    await input.CopyToAsync(output);
                }
            }
            using var source = await target.OpenStreamForWriteAsync();
            source.SetLength(0);
            await using var inputArchive = new FileStream(temporary, FileMode.Open, FileAccess.Read, FileShare.Read);
            await inputArchive.CopyToAsync(source);
            await source.FlushAsync();
            StatusText.Text = "نسخه پشتیبان کامل کانبان با پیوست‌ها ذخیره شد.";
        }
        finally
        {
            try { File.Delete(temporary); } catch { }
        }
    }

    private async Task ImportDesktopKanbanBackupAsync()
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".zip");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        var source = await picker.PickSingleFileAsync();
        if (source is null) return;
        if (new FileInfo(source.Path).Length > KanbanBackupTotalLimit + KanbanBackupManifestLimit)
            throw new InvalidDataException("فایل پشتیبان بیش از حد بزرگ است.");

        var staging = Path.Combine(Path.GetTempPath(), "zurvan-kanban-restore-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        var staged = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            DesktopKanbanData? imported = null;
            long total = 0;
            using (var file = new FileStream(source.Path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var archive = new ZipArchive(file, ZipArchiveMode.Read))
            {
                if (archive.Entries.Count is < 1 or > KanbanBackupEntryLimit)
                    throw new InvalidDataException("تعداد فایل‌های نسخه پشتیبان معتبر نیست.");
                foreach (var entry in archive.Entries)
                {
                    if (entry.FullName == "manifest.json")
                    {
                        if (imported is not null || entry.Length > KanbanBackupManifestLimit)
                            throw new InvalidDataException("فایل اطلاعات تکراری یا بیش از حد بزرگ است.");
                        await using var input = entry.Open();
                        using var memory = new MemoryStream();
                        await CopyLimitedAsync(input, memory, KanbanBackupManifestLimit);
                        if (memory.Length > KanbanBackupManifestLimit) throw new InvalidDataException("Manifest بیش از حد بزرگ است.");
                        using var json = JsonDocument.Parse(memory.ToArray());
                        if (json.RootElement.GetProperty("format").GetString() != "zurvan-personal-kanban-v1")
                            throw new InvalidDataException("نسخه فایل پشتیبان پشتیبانی نمی‌شود.");
                        imported = JsonSerializer.Deserialize<DesktopKanbanData>(
                            json.RootElement.GetProperty("data").GetRawText())
                            ?? throw new InvalidDataException("اطلاعات کانبان خالی است.");
                    }
                    else
                    {
                        if (!entry.FullName.StartsWith("attachments/", StringComparison.Ordinal) ||
                            entry.FullName.Length <= "attachments/".Length ||
                            entry.FullName.Contains('/') && entry.FullName.Count(x => x == '/') != 1 ||
                            entry.FullName.Split('/').Last() != Path.GetFileName(entry.FullName) ||
                            staged.ContainsKey(entry.FullName) || entry.Length is <= 0 or > KanbanBackupSingleFileLimit)
                            throw new InvalidDataException("مسیر یا اندازه پیوست در نسخه پشتیبان معتبر نیست.");
                        total += entry.Length;
                        if (total > KanbanBackupTotalLimit) throw new InvalidDataException("حجم کلی پیوست‌ها بیش از حد مجاز است.");
                        var temp = Path.Combine(staging, Guid.NewGuid().ToString("N"));
                        await using var input = entry.Open();
                        await using var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                        await CopyLimitedAsync(input, output, KanbanBackupSingleFileLimit, read =>
                        {
                            total += read;
                            return total <= KanbanBackupTotalLimit;
                        });
                        if (output.Length != entry.Length || output.Length > KanbanBackupSingleFileLimit)
                            throw new InvalidDataException("اندازه واقعی پیوست با اطلاعات ZIP مطابقت ندارد.");
                        staged.Add(entry.FullName, temp);
                    }
                }
            }
            if (imported is null) throw new InvalidDataException("فایل manifest.json وجود ندارد.");
            if (imported.Boards.Select(x => x.Id).Distinct().Count() != imported.Boards.Count ||
                imported.Lanes.Select(x => x.Id).Distinct().Count() != imported.Lanes.Count ||
                imported.Cards.Select(x => x.Id).Distinct().Count() != imported.Cards.Count)
                throw new InvalidDataException("شناسه‌های تکراری در داده‌های کانبان وجود دارد.");
            var boardIds = imported.Boards.Select(x => x.Id).ToHashSet();
            var laneIds = imported.Lanes.Select(x => x.Id).ToHashSet();
            if (imported.Lanes.Any(x => !boardIds.Contains(x.BoardId)) ||
                imported.Cards.Any(x => !laneIds.Contains(x.LaneId)))
                throw new InvalidDataException("ارتباط پروژه، ستون و کارت در نسخه پشتیبان معتبر نیست.");

            var references = imported.Cards.SelectMany(x => x.Attachments).Select(x => x.Path).ToList();
            if (references.Count != references.Distinct(StringComparer.Ordinal).Count() ||
                !references.ToHashSet(StringComparer.Ordinal).SetEquals(staged.Keys))
                throw new InvalidDataException("فهرست پیوست‌ها با فایل‌های داخل ZIP مطابقت ندارد.");

            Directory.CreateDirectory(DesktopKanbanFilesDirectory);
            var destinationRoot = Path.GetFullPath(DesktopKanbanFilesDirectory);
            var created = new List<string>();
            try
            {
                foreach (var card in imported.Cards)
                foreach (var attachment in card.Attachments)
                {
                    var oldEntry = attachment.Path;
                    var extension = Path.GetExtension(oldEntry);
                    if (extension.Length > 12 || extension.Skip(1).Any(x => !char.IsLetterOrDigit(x))) extension = "";
                    var destination = Path.Combine(destinationRoot, Guid.NewGuid().ToString("N") + extension);
                    File.Copy(staged[oldEntry], destination, overwrite: false);
                    created.Add(destination);
                    attachment.Path = destination;
                    attachment.Bytes = new FileInfo(destination).Length;
                }
                var previous = _personalKanbanData;
                _personalKanbanData = imported;
                _activeKanbanBoard = null;
                if (!SaveDesktopKanban())
                {
                    _personalKanbanData = previous;
                    throw new IOException("ذخیره اطلاعات بازیابی‌شده ناموفق بود؛ داده‌های قبلی حفظ شدند.");
                }
                StatusText.Text = "بازیابی کامل کانبان و پیوست‌ها با موفقیت انجام شد.";
            }
            catch
            {
                foreach (var path in created) try { File.Delete(path); } catch { }
                throw;
            }
        }
        finally
        {
            try { Directory.Delete(staging, recursive: true); } catch { }
        }
    }
}
