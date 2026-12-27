# اتوپرو — نرم‌افزار مدیریت تعمیرگاه خودرو

.NET 8 · Blazor Web App (Interactive Server) · ASP.NET Core API · EF Core · SQL Server
رابط فارسی راست‌چین — پذیرش خودرو با ثبت سه‌بعدی آسیب بدنه، سوابق خودرو و مالکیت، گردش‌کار ایستگاهی، انبار، QC و فاکتور (مطابق ROADMAP.md).

## ساختار
```
AutoWorkshop.sln
src/AutoWorkshop.Domain          موجودیت‌ها و DTOها
src/AutoWorkshop.Infrastructure  EF Core (SQL Server / SQLite توسعه)
src/AutoWorkshop.Api             API روی پورت 5101
src/AutoWorkshop.Web             Blazor روی پورت 5102
docs/initial-sqlserver.sql       اسکریپت ساخت دیتابیس SQL Server
```


## اجرای سریع (پیشنهادی)
دو سرویس باید **هم‌زمان** در حال اجرا باشند: API روی 5101 و وب روی 5102 — وب به‌تنهایی کار نمی‌کند.
- ویندوز: در ریشه پروژه فایل `start-workshop.bat` را اجرا کنید (حالت دمو بدون SQL Server: `start-workshop.bat demo`)
- لینوکس/مک: `./start-workshop.sh` (دمو: `./start-workshop.sh --demo`)
اسکریپت اول API را اجرا می‌کند، سلامت آن را چک می‌کند و بعد وب را بالا می‌آورد.

## عیب‌یابی اجرا
| نشانه | علت و راه‌حل |
|---|---|
| `No connection could be made ... (localhost:5101)` | API اجرا نیست یا موقع شروع خطا داده و بسته شده است. فقط پروژه `AutoWorkshop.Api` را جدا اجرا کنید (`dotnet run --project src/AutoWorkshop.Api --urls http://localhost:5101`) و خطای قرمز همان پنجره را بخوانید؛ تا وقتی `Now listening on: http://localhost:5101` و «Application started» را ندیدید سراغ وب نروید. |
| Swagger: `Unable to render this definition` | همان علت بالا: صفحه Swagger باز شده ولی خود API خاموش است تا سند را بدهد. API را سالم اجرا کنید؛ بعد http://localhost:5101/swagger و http://localhost:5101/api/health باید پاسخ بدهند. (توجه: Swagger فقط در Development فعال است و در Production عمداً غیرفعال است — برای عیب‌یابی از `/api/health` و لاگ استفاده کنید. همچنین در Production اگر `Api:ApiKey` خالی یا همان کلید پیش‌فرض توسعه باشد، API عمداً بالا نمی‌آید.) |
| `Login failed for user 'DOMAIN\\USER'` هنگام ورود برنامه | خود API اجازه ورود به SQL Server ندارد (رمز برنامه نیست). در SSMS با حساب sysadmin اسکریپت `docs/fix-sql-login.sql` را اجرا کنید (دادن دسترسی به کاربر ویندوزی یا ساخت کاربر SQL اختصاصی `autoworkshop`) و همان مشخصات را در ConnectionString بگذارید. برای Windows Service راه کاربر SQL پیشنهاد می‌شود. |
| خطای اتصال SQL هنگام شروع API | سرویس SQL Server را روشن کنید؛ در `src/AutoWorkshop.Api/appsettings.json` مقدار `Server=` را با نام واقعی اینستنس خود (مثلا `.\SQLEXPRESS`) و دیتابیس و روش ورود (Trusted یا User/Password) درست کنید. |
| `There is already an object named 'Customers'` | بخش مخصوص همین خطا در ادامه README را ببینید (Baseline خودکار/دستی؛ داده پاک نمی‌شود). |
| ورود می‌گوید نام کاربری/رمز نادرست است | در محیط واقعی کاربران نمایشی ساخته نمی‌شوند؛ رمز مدیر اولیه را با `Auth:InitialAdminPassword` تنظیم و یک‌بار API را اجرا کنید تا کاربر `admin` ساخته شود، بعد از صفحه مدیریت کاربران رمز را عوض کنید. |

## اجرا در محیط واقعی (SQL Server)
1. نصب .NET 8 SDK و SQL Server.
2. در `src/AutoWorkshop.Api/appsettings.json` کانکشن‌استرینگ `Default` را تنظیم کنید (Provider روی `SqlServer` بماند).
3. ساخت دیتابیس: یا `dotnet ef database update -p src/AutoWorkshop.Infrastructure -s src/AutoWorkshop.Api` و یا با `Database:AutoMigrate=true` (پیش‌فرض فعلی) برنامه هنگام شروع Migrationها را خودکار اعمال می‌کند. توجه: این مسیر در محیط توسعه فعلی روی SQL Server واقعی تست نشده است.
4. اجرا:
   - `dotnet run --project src/AutoWorkshop.Api --urls http://localhost:5101`
   - `dotnet run --project src/AutoWorkshop.Web --urls http://localhost:5102`
5. مرورگر: http://localhost:5102

## خطای «There is already an object named 'Customers'»؟
یعنی دیتابیس شما قبلا با نسخه‌های اولیه (EnsureCreated) ساخته شده: جدول‌ها هستند ولی تاریخچه Migration خالی است.
- **راه خودکار (نسخه فعلی):** فقط برنامه را با همین نسخه اجرا کنید؛ هنگام شروع، Migrationهای واقعا ساخته‌شده Baseline می‌شوند و بقیه اعمال می‌شوند — داده‌ای پاک نمی‌شود.
- **راه دستی:** اسکریپت `docs/baseline-existing-db.sql` را در SSMS روی همان دیتابیس اجرا و بعد برنامه را اجرا کنید.
- اگر دیتابیس آزمایشی است و داده مهمی ندارد، می‌توانید دیتابیس را کامل Drop و از نو با Migration بسازید.

## اجرا برای توسعه بدون SQL Server (فقط دموی محلی)
```powershell
$env:Database__Provider="Sqlite"; $env:ASPNETCORE_ENVIRONMENT="Development"
dotnet run --project src/AutoWorkshop.Api --urls http://localhost:5101
```
در حالت Development دیتابیس با EnsureCreated ساخته و داده نمونه (ایستگاه‌ها، قطعات، یک خودرو با سابقه مالکیت) Seed می‌شود.
> این حالت فقط برای توسعه است؛ دیتابیس اصلی محصول SQL Server است.

## نمای سه‌بعدی
کامپوننت `Components/Damage/Damage3DEditor.razor` + `wwwroot/js/car3d.js`. کتابخانه Three.js r160 به‌صورت **لوکال** در `wwwroot/lib/three` قرار دارد و با مسیر مطلق/نسبی ایمپورت می‌شود؛ نمای سه‌بعدی هیچ نیازی به اینترنت یا CDN ندارد.
خودرو فعلاً Procedural ساخته می‌شود؛ جایگزینی با مدل GLB واقعی هر خودرو در نقشه‌راه پیش‌بینی شده و فرمت ذخیره مارکرها (XYZ + نرمال + قطعه + نما) ثابت می‌ماند.


## پشتیبان‌گیری و بازیابی (فاز ۳)
بکاپ دستی ویندوز:
```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\backup-database.ps1 -Server ".\SQLEXPRESS" -KeepCount 14
```
- فایل‌ها در `C:\AutoWorkshopBackups` با نام زمان‌دار ذخیره و فقط ۱۴ نسخه آخر نگه داشته می‌شود؛ لاگ هر بار در `backup.log` می‌نشیند.
- بکاپ خودکار شبانه (اجرا با Administrator): یک‌بار `scripts\register-backup-task.ps1` را اجرا کنید تا Task با نام `AutoWorkshop-DatabaseBackup` هر شب ۲۳:۳۰ ساخته شود. لینوکس: `SQLSERVER=... ./scripts/backup-database.sh` و کرون مشابه.
- **بازیابی آزمایشی روی دیتابیس دوم** را هر ماه یک‌بار انجام دهید: بکاپ فقط وقتی ارزش دارد که Restore آن تست شده باشد. بازیابی روی دیتابیس اصلی (با تأیید تایپی YES):
```powershell
.\scripts\restore-database.ps1 -BackupFile "C:\AutoWorkshopBackups\AutoWorkshopDb-YYYYMMDD-HHMMSS.bak"
```
بعد از Restore، API را اجرا و `/api/health` و چند صفحه اصلی را چک کنید.
هشدار: خود SQL Server و sqlcmd روی سیستم شما باید نصب و سرویس SQL در حال اجرا باشد؛ این اسکریپت‌ها در محیط توسعه فعلی روی SQL Server واقعی تست نشده‌اند (منطق چرخش نسخه‌ها جداگانه تست شده است).

## ورود و نقش‌ها (فاز ۲)
بدون ورود هیچ صفحه‌ای باز نمی‌شود. حساب‌های نمایشی توسعه (بعد از اولین ورود حتما رمزها را از صفحه «مدیریت کاربران» تغییر دهید):
`admin/Admin@123` مدیر سیستم · `reception/Reception@123` پذیرش · `tech/Tech@123` تکنسین · `warehouse/Warehouse@123` انباردار · `qc/Qc@123` کارشناس QC
در محیط واقعی: کاربران نمایشی ساخته نمی‌شوند؛ رمز مدیر اولیه را با `Auth:InitialAdminPassword` بدهید تا کاربر `admin` ساخته شود.
وب برای صدا زدن API هدر `X-Api-Key` می‌فرستد (کلید پیش‌فرض توسعه در هر دو appsettings برابر است؛ در محیط واقعی عوضش کنید).

## برآورد هزینه، تأیید مشتری و امضای الکترونیکی
- در جزئیات هر پذیرش، مدیر/پذیرش می‌تواند پیش‌فاکتور با ردیف‌های اجرت، قطعه و سایر، تعداد، تخفیف، مالیات و توضیحات بسازد.
- پیوند اختصاصی ۷روزه می‌تواند با پیامک کاوه‌نگار برای شمارهٔ مشتریِ ثبت‌شده ارسال شود. صفحهٔ عمومی ابتدا شماره را با OTP تأیید می‌کند، سپس مشتری می‌تواند تأیید و امضای ترسیمی روی گوشی/ماوس یا رد برآورد همراه دلیل را ثبت کند. پاسخ به OTP و مجوز کوتاه‌عمر یک‌بارمصرف نیاز دارد.
- امضا به‌صورت PNG همراه نام، شمارهٔ تأییدشده، زمان UTC، IP، مرورگر، متن رضایت و SHA-256 نگهداری می‌شود. این امضای الکترونیکی درون‌سامانه‌ای است و **گواهی امضای دیجیتالِ مرجع صدور گواهی/امضای واجد شرایط نیست**.
- پیامک‌های لینک برآورد، ثبت نتیجهٔ مشتری، مراحل تعمیر، آماده‌تحویل و تحویل خودرو پشتیبانی می‌شوند. یادآوری برآوردهای بی‌پاسخ طبق فاصلهٔ تنظیم‌شده در پنل مدیر اجرا می‌شود؛ تلاش‌ها با شمارهٔ ماسک‌شده، نتیجه، خطا و شناسهٔ کاوه‌نگار در تاریخچه ثبت می‌شوند.
- تنظیمات در «مدیریت ← تنظیمات پیامک و OTP» است. کلید کاوه‌نگار را فقط در محیط امن سرور با `Sms__Kavenegar__ApiKey` بگذارید؛ الگوی تأییدشده، شمارهٔ خط ارسال و `PublicBaseUrl` را نیز تنظیم کنید. جزئیات در `docs/kavenegar-otp-setup.md`.
- Migrationهای برآورد/OTP/SMS در SQL Server اعمال می‌شوند؛ در SQLite توسعه، schemaهای افزوده‌شده به‌صورت سازگار بررسی/ساخته می‌شوند. SQL دستی در `docs/sqlserver-estimates-migration.sql` و `docs/sqlserver-full.sql` است. نسخه‌های ردشده/منقضی‌شده قابل اصلاح‌اند؛ نسخه‌ها و پاسخ‌های قبلی از بین نمی‌روند.

## Job View و سود هر کار
- صفحهٔ `/jobs` (برای Admin/Receptionist/Technician) اجرت و قطعات هر کار را گروه‌بندی می‌کند و سود برنامه‌ای و واقعی را جدا نشان می‌دهد.
- کار را می‌توان از ردیف‌های برآورد، خدمات/درخواست‌های همان کار ایستگاه یا ردیف دستی ساخت. قیمت‌ها و تعداد/هزینهٔ واقعی در همان صفحه قابل ویرایش است.
- کار موکول‌شده با دلیل و زمان ذخیره می‌شود و انتقال آن یک snapshot فعال جدید با پیوند `SourceJobId` می‌سازد؛ سابقهٔ کار موکول‌شده حفظ می‌ماند.
- این عملیات موجودی، درخواست قطعه، مصرف انبار، فاکتور و برآورد تأییدشده مشتری را تغییر نمی‌دهد. برای خدمات ایستگاه، هزینهٔ نیروی کار باید در Job View تکمیل شود.
- Migration `AddWorkshopJobs` و اسکریپت SQL مربوط در `docs/sqlserver-job-view-migration.sql` است؛ اجرای واقعی روی SQL Server هنوز انجام نشده است.
- جزئیات و نتایج مرورگر: `docs/job-view-validation.md`.

## وضعیت تست
به ROADMAP.md مراجعه کنید — هیچ قابلیتی بدون تست «انجام‌شده» علامت نمی‌خورد.

گزارش فاز ۶ و موارد باز روی سرور واقعی: `docs/phase-6-validation.md`؛ گزارش Job View: `docs/job-view-validation.md` (در نسخهٔ فعلی **۴۰ تست خودکار سبز** است).
