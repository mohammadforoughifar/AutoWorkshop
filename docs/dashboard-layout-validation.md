# اعتبارسنجی نمای یک‌رردیف داشبورد و مانیتورینگ

تاریخ: ۱۹ دسامبر ۲۰۲۶

## تغییرات
- `Home.razor`: برد گردش‌کار هفت مرحله‌ای با کلاس `dashboard-board` و آمارهای چهارگانه با کلاس `dashboard-stats`.
- `Monitor.razor`: نقشهٔ هفت‌ناحیه‌ای با کلاس `monitor-floor-map`.
- `app.css`: هفت ستون با `minmax(0, 1fr)`، بدون wrapping به ردیف دوم؛ فشرده‌سازی متن کارت‌ها و شکستن پلاک/برچسب در ستون‌های باریک.
- در عرض‌های خیلی باریک، ردیف حفظ می‌شود و اسکرول افقی در دسترس است؛ هیچ بخش یا ناحیه‌ای حذف نشده است.

## نتایج
- `dotnet build AutoWorkshop.sln --no-restore --nologo`: **۰ هشدار، ۰ خطا**.
- `dotnet test AutoWorkshop.sln --no-build --no-restore --verbosity minimal`: **۳۸ پاس، ۰ خطا، ۰ skipped**.
- Playwright در عرض‌های **۱۴۴۰ و ۱۲۸۰ پیکسل**:
  - داشبورد: ۷ ستون، دقیقاً ۱ ردیف، `scrollWidth == clientWidth`.
  - مانیتورینگ: ۷ ناحیه، دقیقاً ۱ ردیف، `scrollWidth == clientWidth`.
  - بررسی سرریز کارت‌ها و نواحی: بدون مورد.
- Playwright در عرض **۸۰۰ پیکسل**: هر دو نما هنوز ۱ ردیف هستند؛ اسکرول افقی مجاز است.
- `pageErrors: []` در تمام سناریوهای مرورگر.

## تصاویر
- `/home/user/AutoWorkshop-dashboard-single-row.png`
- `/home/user/AutoWorkshop-monitor-single-row.png`

این اعتبارسنجی نمای رابط است؛ اجرای SQL Server واقعی، BACKUP/RESTORE و ارسال واقعی Kavenegar انجام نشده و طبق تصمیم کاربر به تعویق افتاده است.
