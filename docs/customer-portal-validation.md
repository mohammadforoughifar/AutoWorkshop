# Portal مشتری — نتیجه پیاده‌سازی و اعتبارسنجی

## مسیرها

- `GET /portal` — ورود OTP و Portal کامل مشتری (فارسی، RTL و responsive).
- `GET /appointments` — مدیریت نوبت برای کاربران فعال `Admin` و `Receptionist`.
- APIهای Portal زیر middleware API key و scoping سمت سرور قرار دارند:
  - `/api/portal/otp/send`, `/api/portal/otp/verify`, `/api/portal/session`
  - `/api/portal/overview`, `/api/portal/logout`
  - `/api/portal/appointments`, `/api/portal/appointments/{id}/cancel`
  - `/api/appointments`, `/api/appointments/{id}/status`

## امکانات

- OTP شش‌رقمی به شمارهٔ مشتری ثبت‌شده در پذیرش؛ cooldown، سقف ارسال/تلاش و انقضا.
- توکن جلسه تصادفی و فقط SHA-256 hash آن در دیتابیس؛ کوکی `customer_portal_session` با `HttpOnly` و `SameSite=Lax`.
- توکن جلسه در پاسخ JSON ورود به مرورگر برگردانده نمی‌شود.
- scoped projections برای خودروها، پذیرش‌ها، کارهای ایستگاه، آسیب‌ها، QC، برآوردها و فاکتورها.
- تقویم هفت‌روزه با بازه‌های واقعی آزاد به وقت `Asia/Tehran`، ثبت نوبت، لغو و آزادشدن مجدد اسلات.
- بررسی global overlap و transaction برای جلوگیری از رزرو همزمان.
- تأیید/تکمیل/لغو نوبت توسط مدیر یا مسئول پذیرش فعال.

## نتایج اجرا

- `dotnet build AutoWorkshop.sln --no-restore`: **0 warning / 0 error**.
- `dotnet test AutoWorkshop.sln`: **44 passed / 0 failed / 0 skipped**.
- رگرسیون جدید `DviSchemaRepairTests`: حذف ستون‌های DVI از schema قدیم، رد شدن query entity قبل از تعمیر، و موفقیت materialization بعد از دو بار اجرای idempotent repair.
- Browser مشتری: ورود OTP، نمایش خودرو و پذیرش، ۴۸ اسلات آزاد، ثبت نوبت و نمایش در لیست؛ `pageErrors: []` و `consoleErrors: []`.
- رگرسیون Portal با database موقت: بعد از failure عمدی `overview` و باز کردن تب booking، پیام ایمن «اطلاعات حساب در حال بارگذاری است.» نمایش داده شد و `pageErrors` خالی بود؛ بعد از بازیابی endpoint، اسلات‌ها دوباره بارگذاری شدند.
- Responsive check در عرض‌های ۱۴۴۰، ۱۲۸۰، ۸۰۰ و ۳۹۰ پیکسل: بدون horizontal overflow.
- Browser پرسنل: مشاهده نوبت، تأیید و ثبت انجام کار با زمان صحیح تهران؛ `pageErrors: []` و `consoleErrors: []`.
- Projection برآورد با دادهٔ واقعی بررسی شد: subtotal `1,000,000`، discount `100,000`، tax `90,000`، grand total `990,000`.

## محدودیت‌های عمدی این مرحله

- اعتبارسنجی runtime با SQLite موقت و `ConsoleSmsSender` انجام شده است؛ هیچ پیامک واقعی یا Kavenegar delivery انجام نشده است.
- Migration واقعی SQL Server و BACKUP/RESTORE طبق درخواست کاربر اجرا نشده است. برای SQLite موجود، schemaهای Portal به‌صورت idempotent در startup ساخته می‌شوند. برای SQL Server نیز repair idempotent مشترک در startup و migration اصلاحی `20261220041028_AddDviSchemaAndJobLinks` اضافه شده است؛ script تولید شد و `has-pending-model-changes` برای SQL Server بدون تغییر مدل بود، اما اجرای واقعی روی SQL Server هنوز تایید نشده است.
- داده‌های نمایشی برای تست: موبایل `09123456789`؛ در Development کد آزمایشی بعد از درخواست OTP در صفحه نمایش داده می‌شود.

## Artifacts

- `/home/user/AutoWorkshop-portal-approved.png`
- `/home/user/AutoWorkshop-portal-staff-approved.png`
