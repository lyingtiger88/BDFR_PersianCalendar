# Zurvan | زروان

Zurvan (زروان) is a native, Persian-first calendar, planner, occasions and reminder application for Windows 11, created by BDFR.

## نقشه راه جامع زروان | Project roadmap

> به‌روزرسانی: ۴ دسامبر ۲۰۲۶. فازها بر اساس سیر توسعه و مستندات مخزن مرتب شده‌اند؛ بعضی فازها هم‌زمان پیش رفته‌اند. [x] یعنی قابلیت در سورس یا زیرساخت ثبت شده است؛ [ ] یعنی ناقص، برنامه‌ریزی‌شده یا نیازمند تأیید. تیک پیاده‌سازی معادل تأیید روی دستگاه واقعی نیست. دامنه انتشار جاری Windows و Android است؛ iOS و توسعه‌های آتی جداگانه مشخص شده‌اند.

### فاز ۱ — پایه‌گذاری پروژه و معماری محلی

- [x] ایجاد راهکار .NET و تفکیک Core، Infrastructure، Desktop و Smoke.
- [x] مدل تاریخ شمسی، شبکه ماه، شروع هفته از شنبه و تبدیل تاریخ میلادی و قمری.
- [x] مدل‌های رویداد، وظیفه، یادداشت، مناسبت و یادآور و قراردادهای مستقل از رابط کاربری.
- [x] پایگاه داده SQLite محلی و معماری offline-first.
- [x] رابط WinUI 3، راست‌چین فارسی و پوسته Windows 11.
- [x] آزمون‌های پایه تبدیل تاریخ، شبکه ماه، Quick Add و نمونه HTML مناسبت‌ها.

### فاز ۲ — تقویم، برنامه روزانه و یادآوری

- [x] تقویم سه‌گانه، انتخاب روز، رفتن به تاریخ و مبدل تاریخ.
- [x] یادداشت روزانه، رویداد زمان‌دار، وظیفه با وضعیت انجام و مهلت.
- [x] Quick Add فارسی.
- [x] یادآور چندمرحله‌ای، Done/Snooze/Dismiss و زمان‌بندی اعلان ویندوز.
- [x] مناسبت‌های شخصی سالانه شمسی، قمری و میلادی و یادآورهای پیش از موعد.
- [x] ثبت فعالیت و Activity Center؛ داده‌های عمومی/خصوصی و اعلان‌های پالایش‌شده.
- [ ] تأیید مجدد اعلان‌های پس‌زمینه، راه‌اندازی خودکار و رفتار Windows 10/11 پس از رفع مشکلات پایداری.

### فاز ۳ — مناسبت‌ها و تجربه تقویم

- [x] دریافت سالانه time.ir، تشخیص تعطیل رسمی و نگهداری cache در خطای شبکه.
- [x] تصاویر مناسبت‌ها با نگاشت قابل ویرایش سه تقویم.
- [x] نمایش روز تعطیل و نوار سوگواری.
- [x] کاتالوگ آفلاین سال ۱۴۰۵ و مناسبت‌های پایه موبایل.
- [x] اولویت مستقل سه تقویم و نمایش/عدم نمایش تقویم‌های فرعی.
- [x] جابه‌جایی عمودی تقویم‌ها در تنظیمات Windows و Android با حفظ هویت انتخاب‌ها.
- [x] جداسازی تقویم مبدأ از تاریخ ذخیره‌سازی؛ ۲۲۲ مدخل طبقه‌بندی‌شده سال ۱۴۰۵.
- [x] فیلتر مستقل مناسبت‌های شمسی، قمری و میلادی در Windows و Android.
- [x] ادغام زمانی مناسبت‌های شخصی و رسمی، نمایش cache اول و سیاست به‌روزرسانی هفتگی ویندوز.
- [x] رنگ حلقه مناسبت شخصی و گرادیان طلایی/رنگین‌کمانی متحرک در ویندوز.
- [ ] اعتبارسنجی مستقل تاریخ و مبدأ تمام مناسبت‌ها، پوشش سال‌های دیگر و تطبیق کامل عنوان‌های time.ir.
- [ ] تست تعامل فیلترها، تعطیلات و جابه‌جایی تقویم روی دستگاه واقعی.

### فاز ۴ — ظاهر، شخصی‌سازی و امکانات روزانه

- [x] قالب‌های رنگی، تنظیم رنگ سفارشی، گردی گوشه‌ها و چیدمان ناوبری.
- [x] زبان و منطقه، آب‌وهوا در ویندوز، شهرهای مرجع و اوقات شرعی در سورس.
- [x] ساعت دیجیتال و آنالوگ، انتقال تنظیمات ساعت به ظاهر و پنج قاب PNG با عقربه مستقل در Windows و Android.
- [x] منابع تصویری برج‌های فلکی و اجزای Zodiac.
- [x] مدیریت تصویر زمینه ویندوز، گالری محلی، بارگذاری مرحله‌ای بندانگشتی‌ها.
- [x] چند منبع دانلود تصویر زمینه، اولویت دسترسی، fallback، نمایش منبع/مجوز و پیشرفت دانلود.
- [x] پایه واردکننده تم اندروید و تعریف قالب مشترک Theme Pack.
- [ ] تأیید عملی بسته‌های تم، ورود امن ZIP در همه پلتفرم‌ها، منابع تصویر و بسته‌های بصری باقیمانده.
- [ ] تست دسترس‌پذیری، RTL، فونت، مقیاس صفحه، کارایی و پایداری رندر.

### فاز ۵ — توسعه چندپلتفرمی و Companion

- [x] کلاینت Android با Kotlin و Jetpack Compose، ذخیره محلی و اعلان‌ها.
- [x] پایه iOS با SwiftUI و تقویم ماهانه.
- [x] قرارداد برابری قابلیت‌ها برای Windows، Android و iOS.
- [x] پروتکل Companion v1، شناسه دستگاه، QR، کد جفت‌سازی و SAS.
- [x] ECDH P-256، AES-GCM، مدل revision/checkpoint، tombstone و حل تعارض.
- [x] مسیر همگام‌سازی snapshot در Windows و Android و دریافت snapshot در iOS.
- [x] پایه پل محلی LogonUI با داده‌های محدود و حریم خصوصی.
- [ ] تأیید جفت‌سازی واقعی، ابطال دستگاه، بازیابی اتصال و همگام‌سازی دوطرفه کامل.
- [ ] همگام‌سازی پس‌زمینه، مدیریت تعارض در UI و relay اختیاری.
- [ ] تکمیل یکپارچگی BDFR Lock/LogonUI و آزمون حریم خصوصی.
- [ ] تکمیل برابری iOS طبق قرارداد قابلیت‌ها.

### فاز ۶ — Zurvan Desk و زیرساخت ابری

- [x] تعریف حساب مستقل Desk، API و فضای خصوصی ذخیره فایل.
- [x] رمزگذاری سمت کاربر، کلید Vault، عبارت بازیابی ۲۴ کلمه‌ای و ذخیره امن اعتبارنامه.
- [x] کلاینت فایل و حساب Windows/Android در سورس.
- [x] زیرساخت Supabase Edge Function و قرارداد ذخیره رمزگذاری‌شده.
- [x] API جایگزین .NET، رابط S3 سازگار با ArvanCloud و فایل‌های Docker/Compose.
- [ ] تأیید عملی ثبت‌نام، بازیابی، بارگذاری/دریافت/حذف فایل، محدودیت دسترسی و بازیابی پشتیبان.
- [ ] استقرار تولیدی ArvanCloud در صورت انتخاب این مسیر، TLS، پایگاه داده تراکنشی، پایش و آزمون بازیابی.
- [ ] تکمیل کلاینت Desk و رمزگذاری iOS.

### فاز ۷ — برنامه‌ریزی تیمی و همکاری

- [x] پایه برنامه هفتگی، پروفایل و گروه محلی اندروید.
- [x] طراحی مدل گروه، نقش، عضویت، دعوت، برنامه مشترک، گزارش و پیام.
- [x] سورس migration و API/کلاینت همکاری Supabase و طراحی Realtime.
- [ ] تأیید استقرار واقعی همکاری، اتصال هویت Desk/Auth و کنترل RLS و مجوز نقش‌ها.
- [ ] دعوت/پذیرش واقعی، برنامه مشترک بین دستگاه‌ها، اعلان و catch-up پس از قطع اتصال.
- [ ] تکمیل مدل‌های تیمی، مدرسه و گزارش مطابق مشخصات نهایی کاربر.

### فاز ۸ — کانبان شخصی و مدیریت پروژه

- [x] تفکیک برنامه خصوصی و تیمی و انتخاب مدل کانبان.
- [x] چند برد، ستون و کارت، ایجاد/ویرایش/حذف و بایگانی.
- [x] توضیحات، برچسب، اولویت، تاریخ سررسید، چک‌لیست و نظر.
- [x] نوع کارت، فیلد سفارشی ساده، جست‌وجو و فیلتر.
- [x] پیوست فایل و بازکردن/حذف فایل؛ خروجی و بازیابی ZIP اندروید.
- [x] ذخیره محلی و بازیابی snapshot قبلی.
- [x] Drag & Drop کارت‌ها بین و داخل ستون و ترتیب ستون‌ها در Windows و Android.
- [x] تأیید کاربر (۷ دسامبر ۲۰۲۶): جابه‌جایی آیتم‌های چک‌لیست با Drag & Drop به‌درستی کار می‌کند و با زدن تیک، آیتم به حالت تکمیل‌شده تغییر می‌کند؛ این مورد بسته شد. این تأیید محدود به رفتار گزارش‌شده است و جایگزین آزمون جامع کانبان نیست.
- [x] رنگ مستقل ستون و کارت، پالت ۳۵ رنگ و انتخاب رنگ HSV سفارشی.
- [ ] تست عملی CRUD، Drag & Drop، پیوست، RTL، فیلتر، بایگانی و بازیابی پس از خرابی.
- [x] فیلدهای سفارشی نوع‌دار (متن، عدد، تاریخ و بله/خیر) در Android و Windows با سازگاری داده‌های قدیمی.
- [x] چند چک‌لیست نام‌دار مستقل برای هر کارت در Android و Windows، با حفظ سازگاری چک‌لیست‌های قدیمی.
- [ ] سلسله‌مراتب پروژه/برد و نمای جایگزین.
- [x] خروجی و بازیابی ZIP کانبان ویندوز همراه پیوست‌ها، manifest و محدودیت‌های مسیر/حجم/تعداد در سورس.
- [ ] همگام‌سازی برد خصوصی بین دستگاه‌ها و کانبان تیمی با ACL.
- [ ] مدل دوم و سوم برنامه‌ریزی پس از تعیین مشخصات.

### فاز ۹ — حساب، لایسنس، دستاورد و درآمد

- [x] قالب لایسنس آفلاین RSA-PSS، ابزار صدور و کد دستگاه.
- [x] حساب Supabase Auth و ثبت وضعیت اشتراک و استعلام entitlement.
- [x] مدل آزمایش یک‌باره ۴۵ روزه، تاریخ انقضا و حالت فقط‌خواندنی با حفظ داده.
- [x] XP، معرفی کاربر، Premium Silver و دسترسی رتبه‌های ویژه در زیرساخت لایسنس.
- [x] شش دستاورد مستقل از XP و صف ارسال آفلاین حساب‌محور Windows/Android.
- [x] کاتالوگ مناسبت ویژه با کنترل دسترسی.
- [x] ثبت دائمی ساعت آزمایشی دستگاه در Supabase و Edge Function استعلام.
- [x] اتصال Windows و Android به ساعت آزمایشی، محدود کردن انقضای حساب و انتقال اعتبار باقی‌مانده در سورس.
- [x] حفظ مسیر اعتبار اشتراک‌های پولی و ویژه مستقل از ساعت آزمایشی در منطق سرور.
- [ ] تست امنیت در برابر جعل شناسه، تغییر ساعت، نصب مجدد، تغییر حساب و درخواست هم‌زمان.
- [ ] تأیید مسیر attestation موبایل، کنترل دسترسی mutation و رفتار لایسنس پولی آفلاین.
- [ ] تأیید صدور، پرداخت، webhook، لغو/تمدید و خرید واقعی؛ صفحه پرداخت دستی جایگزین تست پرداخت نیست.
- [ ] تکمیل و تأیید لایسنس iOS.

### فاز ۱۰ — بسته‌بندی، هویت انتشار و کنترل کیفیت

- [x] GitHub Actions برای Core، Windows، Android، iOS و ابزارهای جانبی.
- [x] هویت ثابت package اندروید، قرارداد امضای release و افزایش versionCode.
- [x] هویت ثابت Inno Setup ویندوز و نگهداری داده خارج از مسیر نصب.
- [x] workflow امضای اندروید و workflow انتشار ویندوز؛ تعیین مرزهای نگهداری کلید خصوصی.
- [x] آزمون‌های پایه و guardهای تقویم، کانبان و تصویر زمینه.
- [x] بیلد Core موفق در #1486 و #1487؛ اصلاح guard قدیمی تقویم پس از #1486.
- [x] رفع خطای شناخته‌شده رنگ برچسب کانبان اندروید و سخت‌سازی واردکننده ZIP تم در سورس.
- [x] بازبینی اولیه سورس و تطبیق خواندنی وضعیت RLS، مجوزها و Security Advisor با Supabase؛ گزارش در `docs/SECURITY_REVIEW_2026-12-04.md`.
- [ ] بازبینی استاتیک جامع همه تغییرات، تست‌های رفت‌وبرگشت ZIP و تطبیق کامل تمام Edge Functionها و migrations.
- [ ] بررسی خطای بیلد جاری #1487 و دریافت بیلد موفق Windows/Android.
- [ ] نصب تازه، ارتقای درجا، حفظ پایگاه داده، پشتیبان و امضای بسته واقعی.
- [ ] تأیید آیکون‌های نهایی، اعتماد امضای ویندوز، تست دستگاه واقعی و انتشار پایدار.
- [ ] انتشار iOS پس از تکمیل قابلیت‌ها و الزامات امضا/توزیع.

### وضعیت انتشار جاری

- [x] پیاده‌سازی عمده اصلاحات اخیر در سورس Windows و Android.
- [x] بازبینی خواندنی Supabase و ثبت یافته‌ها و ریسک‌های امنیتی در `docs/SECURITY_REVIEW_2026-12-04.md`؛ اصلاح منبع endpoint ساعت آزمایشی برای جلوگیری از ثبت fingerprint دلخواه و کوتاه‌کردن انقضا.
- [ ] رفع و تأیید هشدارهای امنیتی در محیط تولید، استقرار اصلاح endpoint و تست ضدجعل/تغییر ساعت/نصب مجدد/هم‌زمانی.
- [ ] CI سبز و بسته قابل نصب تأییدشده.
- [ ] پذیرش نهایی روی دستگاه واقعی.

منابع و جزئیات: [قرارداد قابلیت‌ها](platform/feature-parity.json) · [Companion](docs/COMPANION_SYNC.md) · [Desk](docs/ZURVAN_DESK.md) · [همکاری](docs/collaboration-supabase-deployment.md) · [کانبان](docs/KANBAN-REDESIGN.md) · [لایسنس](docs/ZURVAN_LICENSING.md) · [دستاوردها](docs/ZURVAN_ACHIEVEMENTS_V2.md) · [هویت انتشار](docs/PERMANENT_RELEASE_IDENTITY.md) · [بیلدها](https://github.com/lyingtiger88/BDFR_PersianCalendar/actions)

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
