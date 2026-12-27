# انتقال مرحله‌ای ماژول انبار توتال — فاز ۳: انبارها و کاتالوگ کالا

**وضعیت:** کد فاز برای بازبینی؛ build هنوز اجرا نشده و DB schema ساخته/مهاجرت نشده است. SDK موجود است ولی دستور `dotnet` در PATH نیست.

## قابلیت‌های افزوده‌شده

- مدیریت انبارهای مستقل توتال: لیست موجودی/ارزش/تعداد اسناد، ایجاد و ویرایش مشخصات، پیش‌فرض یکتا در منطق ذخیره، اجازهٔ منفی، فعال‌بودن و حذف ایمن در حضور وابستگی.
- فرم کالای چندبخشی با تب‌های اطلاعات پایه، قیمت/مالیات، انبار/رهگیری، ویژگی‌ها و سایر مشخصات.
- فهرست کالا با جست‌وجو، گروه و انبار؛ نمایش موجودی و بازکردن ویرایش.
- ذخیرهٔ کالا روی `TotallProducts`, مشخصات کالا و مقادیر نوع‌دار ویژگی؛ اعتبارسنجی کد تکراری، نام، انبار/گروه، ضریب واحد و مقادیر ویژگی اجباری/نوع‌دار.
- حذف کالا هنگام وجود سند/دفتر/ماندهٔ غیرصفر مسدود است.
- routeهای UI: `/inv/products`, `/inv/warehouses`; endpointهای `/api/totall-inventory/products` و `/api/totall-inventory/warehouses`.
- مسیرها در منوی Admin/WarehouseKeeper زیر بخش ERP توتال اضافه شده‌اند.

## فایل‌های اصلی

- `src/AutoWorkshop.Api/TotallInventoryProductEndpoints.cs`
- `src/AutoWorkshop.Api/TotallInventoryWarehouseEndpoints.cs`
- `src/AutoWorkshop.Api/Program.cs`
- `src/AutoWorkshop.Domain/TotallInventoryModule.cs`
- `src/AutoWorkshop.Infrastructure/WorkshopDbContext.cs`
- `src/AutoWorkshop.Web/Services/WorkshopApiClient.cs`
- `src/AutoWorkshop.Web/Components/Pages/TotallInvProducts.razor`
- `src/AutoWorkshop.Web/Components/Pages/TotallInvWarehouses.razor`
- `src/AutoWorkshop.Web/Components/Layout/NavMenu.razor`

## عمداً به فاز اسناد موکول‌شده

- ساخت خودکار کد کالا از تنظیمات و کدینگ گروه.
- موجودی اولیه/افتتاحیه؛ مقدار موجودی باید از سند افتتاحیه بیاید، نه دستکاری مستقیم کاتالوگ.
- upload/delete تصویر کالا.
- قطعی‌سازی، rebuild، کاردکس و انتقال داده به Parts.

## محدودیت اجرا

- این فاز هیچ migration یا SQL را تولید/اجرا نکرده؛ جدول‌های `Totall*` هنوز در DB نیستند، بنابراین endpointهای جدید روی دیتابیس فعلی قابل استفاده نیستند.
- برای رفع compile errors: با SDK نسخهٔ 8.0.428 از مسیر کامل `/home/user/.local/dotnet/dotnet`، `dotnet build AutoWorkshop.sln --no-restore` پس از restore موفق شد (۰ warning / ۰ error). دو خطای گزارش‌شده رفع شدند؛ build یک خطای دیگر در `TotallInvCategories.razor` را هم آشکار کرد و آن نیز اصلاح شد.
- تست‌های فیلترشدهٔ Inventory: ۳۵/۳۶ موفق؛ تست `BatchSerialAndExpiryAreRequiredPersistedAndValidatedAcrossMovements` شکست خورد چون posting رسید با پیام الزام شماره بچ رد شد. این failure جداگانه نیازمند بررسی است.
- `git diff --check` موفق بود. پس از اعتبارسنجی، پوشه‌های تولیدی `bin/obj` پاک شدند تا workspace دوباره سبک بماند.
- جداول/فرم‌های انبار توتال از `Warehouse` و `Part` فعلی AutoPro جدا هستند. این جدایی مطابق تصمیم کاربر است؛ crosswalk هنوز طراحی/اجرا نشده.

## تأیید لازم

لطفاً فرم‌های انبار و کاتالوگ کالا را بازبینی کن. پس از تأیید، فاز ۴ را روی انواع سند و فرم/فهرست رسید و حواله می‌سازم. Migration و اعمال schema روی دیتابیس همچنان تأیید مستقل می‌خواهد.
