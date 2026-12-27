# انتقال مرحله‌ای ماژول انبار توتال — فاز ۲: گروه‌ها و ویژگی‌ها

**وضعیت:** پیاده‌سازی کد برای بازبینی؛ هنوز migration یا عملیات پایگاه‌داده انجام نشده است.

## تغییرات این فاز

- API گروه‌های مستقل توتال: فهرست درختی با مسیر کامل، ایجاد/ویرایش، جلوگیری از والد نامعتبر/چرخه، تغییر نام legacy روی کالاهای همین ماژول، و حذف ایمن وقتی زیرگروه/کالا/ویژگی وابسته وجود دارد.
- API ویژگی‌های مستقل توتال: تعریف/ویرایش انواع متنی، عددی، بله/خیر، تاریخ و فهرستی؛ گزینه‌های فهرست؛ گروه مرتبط؛ اجباری‌بودن؛ نمایش در لیست؛ شمارش مصرف و حذف همراه مقادیر/گزینه‌های وابسته.
- کلاینت API در `WorkshopApiClient` برای endpointهای مستقل `/api/totall-inventory/...`.
- فرم درخت گروه‌ها در `/inv/categories` و فرم مدیریت ویژگی‌ها در `/inv/attributes`، با فارسی‌سازی و نقش‌های Admin/WarehouseKeeper.
- لینک این دو صفحه زیر بخش ERP توتال در منوی انبار اضافه شد؛ لینک قدیمی ویژگی‌های قطعات AutoPro به‌صورت مجزا باقی است.
- دسترسی APIهای تازه از همان gate نقش Admin/WarehouseKeeper مسیرهای انبار عبور می‌کند.

## فایل‌های اصلی

- `src/AutoWorkshop.Api/TotallInventoryCatalogEndpoints.cs`
- `src/AutoWorkshop.Api/Program.cs`
- `src/AutoWorkshop.Domain/TotallInventoryModule.cs`
- `src/AutoWorkshop.Infrastructure/WorkshopDbContext.cs`
- `src/AutoWorkshop.Web/Services/WorkshopApiClient.cs`
- `src/AutoWorkshop.Web/Components/Pages/TotallInvCategories.razor`
- `src/AutoWorkshop.Web/Components/Pages/TotallInvAttributes.razor`
- `src/AutoWorkshop.Web/Components/Layout/NavMenu.razor`

## محدودیت اجرایی و تست

- جداول `Totall*` هنوز در DB ایجاد نشده‌اند؛ بنابراین صفحه‌ها route و فرم دارند ولی خواندن/ذخیرهٔ داده تا ایجاد schema کار نمی‌کند.
- migration/script این فاز **تولید یا اجرا نشده**؛ هیچ دیتابیسی دست‌کاری نشده است.
- `git diff --check` باید پس از هر بازبینی اجرا شود؛ SDK نسخهٔ 8.0.428 در `/home/user/.local/dotnet/dotnet` هست اما build/test با مسیر کامل هنوز اجرا نشده.
- در این فاز فرم کالا و ورود مقدار ویژگی روی هر کالا نیامده؛ آن‌ها در فاز بعدی هستند.

## نتیجهٔ بازبینی

کاربر فاز ۲ را تأیید کرد و فاز ۳ (انبارها و کاتالوگ کالا) اجرا شد. حذف ویژگی در ماژول مستقل توتال مقادیر و گزینه‌های وابستهٔ همان ویژگی را هم حذف می‌کند، مطابق سرویس منبع. هیچ migrationی اجرا نشده است.
