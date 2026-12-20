# Job View / مدیریت کار و سود هر کار — اعتبارسنجی محلی

تاریخ: ۱۹ دسامبر ۲۰۲۶  
دامنه: Job View، گروه‌بندی اجرت/قطعه، سود برنامه‌ای و واقعی هر کار، کارهای موکول‌شده و انتقال snapshot.

## پیاده‌سازی

- موجودیت `WorkshopJob` و `WorkshopJobLine` با پیوند اختیاری به پذیرش، کار ایستگاه و برآورد؛ هر ردیف قیمت فروش/هزینهٔ برنامه‌ای و واقعی عددی و مستقل دارد.
- ساخت کار از ردیف‌های برآورد، خدمات کار ایستگاه، درخواست‌های قطعه و ردیف دستی؛ گروه‌بندی در DTO و صفحهٔ `/jobs` به اجرت و قطعه تفکیک شده است.
- فرمول‌ها:  
  `PlannedRevenue = Σ(Quantity × UnitPrice)`  
  `PlannedGrossProfit = PlannedRevenue − Σ(Quantity × UnitCostPrice)`  
  `ActualRevenue = Σ(ActualQuantity × ActualUnitPrice)`  
  `ActualGrossProfit = ActualRevenue − Σ(ActualQuantity × ActualUnitCostPrice)`
- برای خدمت واردشده از ایستگاه، `ServiceRecord.LaborCost` درآمد خدمت/فاکتور است؛ هزینهٔ نیروی کار باید در Job View تکمیل شود. صفحه این نکته را به کاربر نشان می‌دهد.
- همگام‌سازی واقعی فقط مقادیر ردیف‌های پیوندخورده را به‌روز می‌کند. هزینهٔ واقعی قطعه snapshot می‌ماند و تغییر قیمت خرید کاتالوگ بعداً آن را بازنویسی نمی‌کند.
- موکول‌کردن قفل ویرایش ردیف‌ها را فعال می‌کند و دلیل/زمان را ذخیره می‌کند. انتقال، یک snapshot فعال جدید با `SourceJobId` می‌سازد و کار موکول‌شده را به تاریخچه با `TransferredAt` منتقل می‌کند.
- ساخت کار، موکول‌کردن، انتقال و همگام‌سازی **موجودی، درخواست قطعه، مصرف انبار، فاکتور و برآورد تأییدشده مشتری را تغییر نمی‌دهند**.
- جمع‌های خلاصه snapshot انتقال‌یافتهٔ قدیمی را دوبار حساب نمی‌کنند؛ فهرست تاریخچه آن را با برچسب «انتقال‌یافته» نگه می‌دارد.

## API

- `GET /api/jobs`, `GET /api/jobs/{id}`, `GET /api/jobs/summary`
- `POST /api/jobs` و `POST /api/receptions/{id}/jobs`
- `PUT /api/jobs/{id}` برای قیمت‌ها، تعداد و مقادیر واقعی
- `PUT /api/jobs/{id}/defer`
- `POST /api/jobs/{id}/transfer`
- `POST /api/jobs/{id}/sync-actuals`

## دیتابیس

- Migration SQL Server اصلی: `20261219095415_AddWorkshopJobs` در `src/AutoWorkshop.Infrastructure/Migrations/`.
- migration اصلاحی DVI/Job View: `20261220041028_AddDviSchemaAndJobLinks`؛ ستون‌های `SourceDviServiceId` و `DviInspectionItemId` و جدول‌های DVI را به‌صورت افزودنی اضافه می‌کند.
- اسکریپت اصلی تولیدشده و **اجرانشده**: `docs/sqlserver-job-view-migration.sql`.
- بررسی `has-pending-model-changes` پس از migration اصلاحی: `No changes have been made to the model since the last migration.`
- SQLite توسعه شامل بررسی idempotent برای دیتابیس‌های قدیمی است؛ داده موجود پاک نمی‌شود. یک کپی از دیتابیس SQLite بدون جدول‌های Job View نیز مجدداً ساخته شد و پذیرش موجود حفظ ماند (`health=200`).
- هیچ Migration یا BACKUP/RESTORE روی SQL Server واقعی اجرا نشده است.

## نتایج خودکار

- `dotnet build AutoWorkshop.sln --no-restore`: **۰ هشدار، ۰ خطا**.
- `dotnet test`: **۴۰ پاس، ۰ failed، ۰ skipped** (۳۸ تست قبلی + ۲ تست Job View).
- تست‌های جدید شامل محاسبات عددی planned/actual، ویرایش واقعی، موکول‌شدن/انتقال، گروه‌بندی برآورد+خدمت+درخواست قطعه و عدم تغییر موجودی/درخواست قطعه هستند.

## مرورگر واقعی (Playwright، SQLite محلی)

سناریوی کامل ورود مدیر، ساخت کار با دو ردیف، ویرایش واقعی، موکول‌شدن، انتقال و بررسی صفحات موجود انجام شد. همهٔ assertionها true و `pageErrors: []` و `consoleErrors: []`.

- planned numeric: درآمد ۲٬۸۵۰٬۰۰۰ و سود ۱٬۲۵۰٬۰۰۰ تومان.
- بعد از ویرایش واقعی: درآمد ۱٬۰۰۰٬۰۰۰ و سود ۶۰۰٬۰۰۰ تومان (تعداد واقعی قطعه صفر است).
- انتقال snapshot، برچسب تاریخچه، خلاصه بدون دوبارشماری و رویدادهای Audit بررسی شد.
- صفحات `/stations`، `/warehouse` و `/receptions/1` همچنان رندر شدند.
- عرض‌های ۱۴۴۰، ۱۲۸۰ و ۸۰۰ پیکسل بدون سرریز افقی سند بررسی شد.

آرتیفکت‌ها:

- `/home/user/AutoWorkshop-job-view-approved.png`
- `/home/user/AutoWorkshop-job-view-browser-result.json`

## موارد باز مانده‌اند

اجرای واقعی Migration و سناریو روی SQL Server تعمیرگاه، BACKUP/RESTORE واقعی، ارسال واقعی کاوه‌نگار و JWT همچنان طبق تصمیم قبلی باز/متوقف هستند. Gmail استفاده نشده است.
