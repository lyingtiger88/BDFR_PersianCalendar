# Zurvan | زروان

Zurvan (زروان) is a native, Persian-first calendar, planner, occasions and reminder application for Windows 11, created by BDFR.

## نقشه راه زروان | Development roadmap

> آخرین به‌روزرسانی: ۴ دسامبر ۲۰۲۶. تیک نشان‌دهنده پیاده‌سازی در سورس است، نه تأیید نهایی عملکرد. انتشار فقط پس از موفقیت بیلد و تست انجام می‌شود.

### مراحل اصلی | Milestones

- [x] پیاده‌سازی سیستم لایسنس و دوره آزمایشی دستگاه در سورس ویندوز، اندروید و Supabase.
- [x] دسته‌بندی مناسبت‌های شمسی، قمری و میلادی در داده‌های سال ۱۴۰۵ و اتصال فیلترهای دو نسخه.
- [ ] بازبینی نهایی سورس، کنترل امنیت و آزمون یکپارچگی سرور.
- [ ] بیلد موفق ویندوز و اندروید، تست نصب و عملکرد نهایی.

**پیشرفت مراحل اصلی: ۲ از ۴ در سطح پیاده‌سازی؛ تأیید انتشار هنوز انجام نشده است.**

### قابلیت‌های پیاده‌سازی‌شده در سورس | Implemented in source

- [x] تقویم سه‌گانه و تبدیل تاریخ، یادداشت، رویداد، وظیفه و یادآور.
- [x] مناسبت‌های شخصی و یادآوری سالانه.
- [x] اولویت‌بندی و جابه‌جایی تقویم‌ها و تنظیم نمایش تقویم‌های فرعی.
- [x] فیلتر مستقل مناسبت‌های سه تقویم.
- [x] پنج طرح ساعت آنالوگ و تنظیمات ظاهر.
- [x] رنگ‌بندی ستون‌ها و کارت‌های کانبان.
- [x] اصلاح مدیریت تصاویر زمینه ویندوز و نمایش پیشرفت دانلود.
- [x] ثبت ساعت آزمایشی ۴۵ روزه دستگاه در سرور و محدود کردن تاریخ انقضای حساب.
- [x] پیاده‌سازی پایه ارتباط Companion و ذخیره‌سازی رمزگذاری‌شده Zurvan Desk (سطح پشتیبانی هر پلتفرم متفاوت است).

### موارد باقی‌مانده | Remaining

- [ ] بررسی امنیت شناسه دستگاه، تغییر ساعت، نصب مجدد و تعویض حساب؛ کنترل حفظ اشتراک پولی و دسترسی ویژه.
- [ ] تست عملی فیلتر مناسبت‌ها، اولویت تقویم‌ها، ساعت، کانبان، تصاویر زمینه و حالت فقط‌خواندنی.
- [ ] تأیید موفقیت CI و دریافت بسته‌های Windows و Android.
- [ ] تست نصب/ارتقا و حفظ اطلاعات کاربران.
- [ ] تکمیل برابری قابلیت‌های iOS و دیگر موارد بلندمدت طبق [قرارداد قابلیت‌ها](platform/feature-parity.json)؛ خارج از بیلد فعلی ویندوز و اندروید.

### وضعیت بیلد | CI

- [x] Build #1486: Core موفق.
- [x] رفع علت شکست مشترک کنترل تقویم در Build #1486 و تطبیق ۵۰ شرط کنترل.
- [ ] Build #1487: Core موفق، Android ناموفق، Windows هنگام ثبت این گزارش در حال اجرا.
- [ ] تأیید بیلد نهایی و تست اجرایی.

[مشاهده وضعیت زنده بیلدها در GitHub Actions](https://github.com/lyingtiger88/BDFR_PersianCalendar/actions)


## Current development build

The current `main` branch contains a working WinUI 3 foundation with:

- Native Persian (Jalali) month calendar, Saturday-first layout and RTL UI
- Gregorian date conversion
- Offline-first SQLite database
- Daily notes
- Timed events
- Tasks with completion state and optional due time
- Multi-stage reminder model
- Native Windows app notifications with Done / Snooze / Dismiss actions
- Windows scheduled reminders for future delivery
- Personal annual occasions such as birthdays and anniversaries in Persian, Gregorian and Hijri calendars
- Multiple advance reminders for personal occasions (for example 30, 7, 1 and 0 days)
- Persian Quick Add input, e.g. `فردا ساعت 16:30 جلسه تیم`
- time.ir occasions provider with holiday detection
- Local activity log and in-app Activity Center
- Automatic time.ir refresh when the annual cache is older than seven days
- Mica / WinUI 3 Windows 11 desktop shell
- Reusable Core and Infrastructure layers for future BDFR Lock integration

## Architecture

```text
BDFR.PersianCalendar.Core
  Persian date model
  Calendar grid
  Planner domain models
  Reminder engine
  Persian Quick Add parser
  Platform-independent contracts

BDFR.PersianCalendar.Infrastructure
  SQLite repository
  time.ir occasion provider
  Planner service
  Special occasion service
  Reminder fallback service

BDFR.PersianCalendar.Desktop
  WinUI 3 UI
  Windows App SDK notifications
  Windows scheduled reminder adapter

BDFR.PersianCalendar.Smoke
  Date conversion checks
  Quick Add checks
  Month grid checks
  Offline time.ir HTML parser fixture
```

## Local data

Application data is stored under:

```text
%LOCALAPPDATA%\BDFR\PersianCalendar\calendar.db
```

The calendar remains usable offline. A failed occasions synchronization does not delete the last locally stored data.

## Build

Requirements:

- Windows 11
- .NET 10 SDK for local development

Build the desktop app:

```powershell
dotnet build src/BDFR.PersianCalendar.Desktop/BDFR.PersianCalendar.Desktop.csproj -c Release -p:Platform=x64
```

Run smoke checks:

```powershell
dotnet run --project tools/BDFR.PersianCalendar.Smoke/BDFR.PersianCalendar.Smoke.csproj
```

Every push to `main` runs GitHub Actions checks for the Core/Infrastructure and the Windows desktop application. The Windows job also publishes an x64 test build as the `Zurvan-win-x64` workflow artifact.

## Cross-platform parity and Companion

`platform/feature-parity.json` is the product parity contract. Every feature must explicitly track Windows, Android and iOS; the smoke suite fails if one platform is omitted.

The shared Core now contains Companion protocol v1:

- persistent device identity;
- short-lived pairing sessions;
- QR/base64 pairing payloads and six-digit fallback codes;
- ECDH P-256 session-key derivation;
- six-digit short authentication string (SAS);
- AES-256-GCM authenticated sync frames;
- revision/checkpoint-based sync batches;
- tombstone deletes;
- deterministic conflict resolution.

The Android and iOS shells already expose a Companion destination and mirror the protocol data models. The **encrypted LAN transport and persistent device registry are the next implementation layer**; the current repository does not yet claim live PC↔phone synchronization is complete. See `docs/COMPANION_SYNC.md`.

## Occasion picture mappings

Occasion images are editable without changing application code. The packaged folders are:

```text
picture/occasion/persian/
picture/occasion/hijri/
picture/occasion/gregorian/
```

Each folder contains an `occasions.txt` mapping file. Every non-comment line uses:

```text
title phrase|image filename
```

For example:

```text
عید فطر|religious.svg
شب یلدا|yalda.svg
```

Zurvan normalizes Persian/Arabic digits, Arabic/Persian ی/ک, and common zero-width characters before matching. Longer phrases take priority over shorter phrases. Matching images are shown both in the selected-day occasion card and as small thumbnails inside calendar day cards when occasion pictures are enabled.

## time.ir data

`TimeIrOccasionSource` is isolated behind `IOccasionSource`. This intentionally keeps the application independent from the site's HTML structure. Parser failures preserve the local cache instead of corrupting calendar data.

## BDFR Lock

The Core/Infrastructure projects do not depend on the WinUI shell. This allows BDFR Lock to consume the same date, occasion, task and reminder data without duplicating calendar logic.

## Status

**Development / validation milestone.** The latest Windows and Android changes are in source; final build and functional acceptance remain pending. See the roadmap above for the current checklist.


> Startup stability quarantine: automatic notification registration, reminder polling, and automatic time.ir refresh are temporarily disabled at launch while a native Windows 10 termination is being isolated. Manual sync and local cached calendar data remain available.
