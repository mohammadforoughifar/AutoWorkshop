# انتقال مرحله‌ای ماژول انبار توتال — فاز ۱: مدل موازی و نقشهٔ جداول

## محدودهٔ فاز

ایجاد زیربنای داده‌ای افزایشی برای ماژول توتال در AutoPro، بدون دست‌زدن به مدل‌ها/داده‌های جاری تعمیرگاه. این فاز فقط مدل و mapping EF را اضافه می‌کند؛ UI، API، migration اجرایی و cutover در این فاز نیستند.

## تصمیم معماری تأییدشده

کاربر گزینهٔ **ماژول موازی با حفظ AutoPro** را انتخاب کرد. نام جدول‌های جدید با `Totall` پیشوند می‌گیرند تا با جدول‌های فعلی مثل `Warehouses`, `InventoryDocuments`, `InventoryStocks` تداخل نداشته باشند. موجودیت‌های جاری `Part`, `PartRequest` و جداول انبار AutoPro در این فاز تغییر نکرده‌اند.

## تغییرات این فاز

- `src/AutoWorkshop.Domain/TotallInventoryModule.cs`
  - enumهای هم‌ارز کدهای عددی توتال برای ماهیت سند، وضعیت، روش ارزش‌گذاری، نوع انبار و نوع ویژگی.
  - مدل مستقل کالا/گروه/انبار و ویژگی‌ها/گزینه‌ها/مقادیر.
  - مدل نوع سند، سربرگ و خطوط سند، دفتر کاردکس، مانده و تنظیمات انبارداری.
  - روابط درون ماژول برای کالا↔گروه/انبار/ویژگی، گروه والد، سند↔نوع/انبار/خطوط و ledger/stock↔کالا/انبار/سند.
  - `PartyId` مطابق قرارداد منبع فعلاً فقط شناسهٔ اختیاری است؛ پیوند آن به طرف حساب AutoPro تا بررسی مدل طرف‌حساب و تأیید جداگانه به FK تبدیل نمی‌شود.
- `src/AutoWorkshop.Infrastructure/WorkshopDbContext.cs`
  - DbSetها و mapping صریح به جدول‌های `Totall*`، ایندکس‌های پایه، precisionهای اصلی و delete behaviorهای محافظه‌کارانه اضافه شد.
  - جدول‌های قدیمی AutoPro دست‌نخورده‌اند.

## نقشهٔ جدول‌های پیشنهادی

| موجودیت ماژول | جدول فیزیکی در AutoPro | یادداشت |
|---|---|---|
| Product | `TotallProducts` | مستقل از `Parts`; الگوی کاتالوگ منبع |
| ProductCategory | `TotallProductCategories` | درخت گروه مستقل |
| Warehouse | `TotallWarehouses` | جدا از جدول فعلی `Warehouses` تعمیرگاه |
| Attribute definition/options/values | `TotallProductAttributes`, `TotallProductAttributeOptions`, `TotallProductAttributeValues` | مقادیر به کالای همین ماژول متصل‌اند |
| InvDocType | `TotallInvDocTypes` | نوع‌های قابل‌تعریف رسید/حواله |
| InvDoc / InvDocLine | `TotallInvDocs`, `TotallInvDocLines` | سربرگ/خط و مشخصات بچ/سریال/انقضا |
| InvLedgerEntry | `TotallInvLedger` | دفتر کاردکس مستقل |
| InvStock | `TotallInvStocks` | یکتایی کالا/انبار |
| WarehousingSettings | `TotallWarehousingSettings` | تنظیمات مربوط به این کپی ماژول |

## محدودیت‌ها و نکته‌های قابل بازبینی

1. **هنوز هیچ migrationی ساخته یا اجرا نشده است.** این فاز فقط مدل EF و mapping کد را اضافه کرده است؛ دیتابیس را تغییر نداده‌ایم.
2. کلاس Product منبع، از نظر عملیاتی از جدول legacy `Products` تغذیه می‌شود و مستقل از `InvStocks/InvDocs` نیست. این فاز مدل را self-contained و در جدول `TotallProducts` نگه می‌دارد تا جدول/دادهٔ AutoPro آسیب نبیند؛ در فاز اتصال باید تصمیم crosswalk کالا با `Part` گرفته شود.
3. FK طرف‌حساب هنوز برقرار نشده است؛ استفاده از Party/Customer موجود باید پیش از انتقال فرم سند و API بررسی شود.
4. `dotnet` در PATH نیست، اما SDK نسخهٔ 8.0.428 در `/home/user/.local/dotnet/dotnet` موجود است؛ build/test با مسیر کامل هنوز اجرا نشده. `git diff --check` موفق بود.
5. SDK در `/home/user/.local/dotnet/dotnet` موجود است (نسخهٔ 8.0.428) اما `dotnet` در PATH نیست؛ build با مسیر کامل هنوز اجرا نشده. کد فعلی فقط mapping مدل است؛ برای نمایش فرم‌ها در برنامه route، API، navigation و UI اصلی توتال در فازهای بعد اضافه می‌شوند.

## تصمیم کاربر و نتیجه

کاربر فاز ۱ را تأیید کرد و برای فاز کالا انتخاب کرد که `TotallProducts` فعلاً مستقل از `Parts` باشد؛ اتصال/همگام‌سازی در مرحلهٔ جداگانه و کنترل‌شده بررسی می‌شود. بر همین مبنا endpointها و صفحات مستقل گروه/ویژگی در فاز ۲ افزوده شدند.

هیچ migrationی روی دیتابیس اجرا نخواهد شد مگر با اجازهٔ صریح جداگانه.
