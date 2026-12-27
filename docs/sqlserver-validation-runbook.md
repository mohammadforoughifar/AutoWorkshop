# ران‌بوک اعتبارسنجی SQL Server واقعی + بکاپ/ریستور (فاز ۶)

این سند مسیر اجرای «موارد باز روی سرور تعمیرگاه» در ROADMAP (فاز ۱ تا ۸ و چک‌لیست استقرار) را به یک اجرای خودکار تبدیل می‌کند.
اسکریپت‌ها همه‌ی قدم‌ها را پشت سر هم اجرا و برای هر قدم **PASS/FAIL** گزارش می‌کنند؛ خروجی کامل در `sqlserver-validation.log` و لاگ API در `api-validation.log` ذخیره می‌شود.

> وضعیت: اسکریپت‌ها آماده و از نظر منطق پارسر (MOVE clauses) با خروجی نمونه تست شده‌اند؛ **اجرای واقعی روی SQL Server تعمیرگاه هنوز انجام نشده** و تیک‌های ROADMAP فقط بعد از PASS کامل روی سرور واقعی خورده می‌شوند.

## اسکریپت‌ها

| سیستم | دستور اجرا |
|---|---|
| ویندوز | `powershell -ExecutionPolicy Bypass -File .\scripts\validate-sqlserver.ps1` |
| لینوکس | `./scripts/validate-sqlserver.sh` |

پارامترهای مهم: `-Server/-Database/-VerifyDatabase/-User/-Password` (ویژه‌ی PowerShell) یا envهای `SQLSERVER/SQLDB/VERIFYDB/SQLUSER/SQLPASSWORD` (بش).
گزینه‌های رد کردن قدم: `-SkipTests`، `-SkipPublish`، `-SkipRestore` (یا `--skip-*` در بش).
دیتابیس تأیید (`<DB>_Verify`) در انتها **حذف نمی‌شود** مگر `-DropVerify`/`DROP_VERIFY=1` — اول با چشم خودتان نگاهش کنید.

## ترتیب قدم‌هایی که اسکریپت اجرا می‌کند

1. **Preflight** — وجود `sqlcmd` و `dotnet` و اتصال به سرور (`SELECT @@VERSION`)
2. **ساخت دیتابیس** هدف اگر وجود نداشته باشد
3. **بکاپ ایمنی قبل از Migration** (با `backup-database.ps1/.sh` — اگر Migration خراب شد، برگشت از همین است)
4. **Build + Test کامل** (`dotnet build/test` روی Solution، Release)
5. **Publish API** به `publish/api`
6. **اجرای واقعی Migrationها** — API با `Database:AutoMigrate=true` روی دیتابیس هدف بالا می‌آید و منتظر `200` از `/api/health` می‌مانیم
7. **بکاپ بعد از Migration**
8. **Restore تأییدی** — بکاپ تازه داخل `<DB>_Verify` با MOVE clause (نام فایل‌های فیزیکی از `RESTORE FILELISTONLY` خوانده می‌شود تا با فایل‌های دیتابیس اصلی تداخل نکند) + شمارش جدول‌ها
9. **Health روی دیتابیس تأیید** — API روی `<DB>_Verify` بالا می‌آید
10. **بررسی `__EFMigrationsHistory`** — تعداد Migrationهای اعمال‌شده و آخرین MigrationId

خروجی موفق نمونه:

```
PASS  SQL Server reachable: Microsoft SQL Server 2022 ...
PASS  database [AutoWorkshopDb] already exists (id=5)
PASS  pre-migration safety backup
PASS  dotnet build (Release)
PASS  dotnet test (full suite)
PASS  dotnet publish API
PASS  API healthy on target DB (migrations applied)
PASS  post-migration backup
PASS  restore-verify into [AutoWorkshopDb_Verify] (with MOVE)
PASS  verify DB table count (...)
PASS  API healthy on verify DB
PASS  EF migrations applied: NN (latest: 20261227010000_...)
PASS=12 FAIL=0
```

## پیش‌نیازهای سرور تعمیرگاه (قبل از اجرا)

- [ ] نصب SQL Server (2022 یا Express کافی است) و فعال بودن سرویس؛ باز کردن پورت 1433 **فقط برای شبکه داخلی تعمیرگاه**
- [ ] نصب «Command Line Utilities for SQL Server» (`sqlcmd`) و .NET 8 SDK
- [ ] کاربر SQL اختصاصی برای برنامه بسازید (مثلاً `autoworkshop` با دسترسی `db_owner` روی دیتابیس هدف) — روی لینوکس اتصال Trusted کار نمی‌کند و باید SQL Auth بدهید؛ روی ویندوز کاربر ویندوزی سرویس هم می‌تواند
- [ ] اگر دیتابیس از قبل با نسخه‌های قدیمی (EnsureCreated) ساخته شده و خطای `There is already an object named 'Customers'` دادید: برنامه در استارت‌آپ Baseline خودکار دارد (`docs/baseline-existing-db.sql` راه دستی است) — در این حالت اول بکاپ بگیرید (قدم ۳ خودکار می‌گیرد)

## بعد از PASS کامل — قدم‌هایی که اسکریپت انجام نمی‌دهد

این‌ها تنظیمات محیط واقعی‌اند و باید دستی انجام شوند (رجوع به `docs/deployment-checklist.md`):

- [ ] در خروجی Publish مقدار `Api:ApiKey` (هر دو فایل API و Web) را با یک مقدار تصادفی یکسان عوض کنید — اسکریپت اعتبارسنجی کلید تصادفی موقت خودش را استفاده می‌کند و ذخیره نمی‌کند
- [ ] `Auth:InitialAdminPassword` قوی تنظیم کنید، یک بار API را اجرا کنید تا `admin` ساخته شود، رمز را از مدیریت کاربران عوض و برای هر نفر حساب جدا بسازید (رمزهای نمایشی توسعه در محیط واقعی ممنوع‌اند)
- [ ] نصب سرویس دائمی: `scripts/install-services.ps1` (ویندوز، Administrator) یا واحدهای `scripts/systemd` (لینوکس)
- [ ] ثبت بکاپ شبانه: `scripts/register-backup-task.ps1` + مرور ماهانه‌ی Restore آزمایشی (قدم ۸ اسکریپت دقیقاً همان تست است)
- [ ] سناریوی پذیرش روز اول در `docs/deployment-checklist.md` را یک بار کامل (با هر ۵ نقش) اجرا و ارقام فاکتور را دستی چک کنید
- [ ] پیامک واقعی کاوه‌نگار (`docs/kavenegar-otp-setup.md`): کلید فقط از env (`Sms__Kavenegar__ApiKey`)، الگوی VerifyLookup تأییدشده، `PublicBaseUrl` با HTTPS

## خطاهای رایج و معنی آن‌ها

| نشانه | علت و راه‌حل |
|---|---|
| `Login failed for user ... (18456)` | خود API/اسکریپت اجازه‌ی ورود به SQL Server ندارد (مشکل، رمز کاربران برنامه نیست). اسکریپت `docs/fix-sql-login.sql` را با حساب sysadmin اجرا کنید یا کاربر SQL برنامه را با `-User/-Password` بدهید |
| `sqlcmd` روی لینوکس خطای certificate می‌دهد | `SQLCMD_EXTRA=-C` بگذارید (mssql-tools18) |
| قدم «API healthy» رد شد | `api-validation.log` را ببینید؛ شایع‌ترین علت‌ها: کانکشن‌استرینگ اشتباه، Migration معوق هنگام فعال بودن پرچم‌های Cutover انبار (عمدی است — اول جداگانه با بکاپ Migration بزنید)، یا پورت 5101 اشغال |
| `There is already an object named 'Customers'` | دیتابیس قدیمی EnsureCreated — Baseline خودکار برنامه یا `docs/baseline-existing-db.sql` (ساخته شده برای همین)؛ داده پاک نمی‌شود |
| قدم Restore-Verify رد شد | معمولاً تداخل نام فایل فیزیکی یا دسترسی نداشتن حساب SQL به پوشه‌ی دیتابیس. لاگ کامل در `sqlserver-validation.log` است؛ دیتابیس اصلی در این قدم دست نمی‌خورد |

## برگشت (Rollback)

اگر Migration روی دیتابیس عملیاتی مشکلی ساخت: سرویس API را متوقف کنید و بکاپ ایمنی قدم ۳ را با `scripts/restore-database.ps1` (ویندوز) برگردانید — این اسکریپت تایپ `YES` می‌خواهد چون همان دیتابیس را جایگزین می‌کند. برای Restore آزمایشی بدون دست‌زدن به دیتابیس اصلی، فقط قدم ۸ همین اسکریپت کافی است.

## نگاشت به چک‌لیست‌های باز

اجرای موفق این اسکریپت، قدم‌های زیر را می‌بندد (بعد از ثبت نتیجه در همین سند/ROADMAP):

- ROADMAP فاز ۶: اجرای Migration و سناریوی برآورد/امضا/OTP روی SQL Server واقعی — *به‌علاوه‌ی سناریوی دستی روز اول*
- ROADMAP فاز ۶: اجرای واقعی BACKUP و RESTORE آزمایشی روی دیتابیس دوم ← قدم‌های ۷ و ۸
- `docs/deployment-checklist.md`: تست Restore روی دیتابیس آزمایشی دوم + نصب و کانفیگ پایه‌ی سرور
