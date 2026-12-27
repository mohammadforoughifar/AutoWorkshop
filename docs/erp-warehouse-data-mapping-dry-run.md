# طرح dry-run نگاشت دادهٔ انبار توتال به AutoPro

**وضعیت:** قرارداد نگاشت و کنترل‌های پیش‌نیاز مستند شد؛ اجرای dry-run روی دادهٔ واقعی ممکن/انجام نشده است. در workspace فایل پایگاه داده یا export از دیتای عملیاتی توتال پیدا نشد. هیچ اتصال یا انتقال داده اجرا نشده است.

## اصول ایمنی و هویت

1. رکوردهای موجود `Part` و شناسه‌های متصل به گردش تعمیرگاه overwrite نمی‌شوند. برای نگاشت کالا باید crosswalk پایدار `(SourceCompanyId, SourceProductId) → AutoPro.PartId` تهیه شود؛ کد کالا فقط برای پیشنهاد تطبیق است و به‌تنهایی کلید قطعی نیست.
2. دامنهٔ شرکت قبل از استخراج ثابت شود. توتال برای محصول/گروه/انبار/موجودی `CompanyId` دارد؛ مدل جاری AutoPro چندشرکتی نیست. dry-run باید شرکت و تعداد رکوردهای بیرون از scope را گزارش کند، نه اینکه آن‌ها را بی‌صدا ادغام کند.
3. اجرای migration، ساخت رکورد، قطعی‌سازی یا بازنویسی `Part.StockQuantity` ممنوع است در مرحلهٔ dry-run. خروجی فقط گزارش و فایل crosswalk موقت/قابل بازبینی است.
4. سندهای قطعی، نه snapshot مانده‌ها به‌تنهایی، مبنای انتقال دفتر باشند. ماندهٔ افتتاحیه فقط برای کالایی که تاریخچهٔ قابل انتقال ندارد و با امضای مالی/انبار تأیید شده استفاده شود؛ نباید افتتاحیه را همراه تاریخچهٔ کامل منتقل کرد چون شمارش مضاعف می‌شود.

## ماتریس نگاشت اولیه

| منبع توتال | مقصد AutoPro | قاعدهٔ dry-run / ریسک |
|---|---|---|
| `Product` | `Part` | Code/Name/Unit/Barcode/CategoryId/PurchasePrice/SalePrice/MinOrderQty/EnName/Brand/Model/PartNumber و فیلدهای رهگیری تا حد سازگاری؛ `IsService` باید از ورود به انبار کالا کنار گذاشته شود؛ `CompanyId` نیازمند scope است. رکورد موجود با کد مشابه فقط candidate است و auto-merge نمی‌شود. |
| `ProductCategory` | `PartCategory` | `SourceId → TargetId` در crosswalk؛ بازسازی ParentId topological؛ چرخه/والد مفقود، کد یا نام تکراری گزارش و مانع؛ Valuation گروهی در محاسبهٔ سورس legacy است و به‌عنوان inheritance فعال وارد نشود. |
| `ProductAttributeDef` | `InventoryProductAttribute` | نوع/واحد/اجباری‌بودن/نمایش/ترتیب و CategoryId؛ enum نوع باید map شود و مقدار ناشناخته blocker باشد. |
| `ProductAttributeOption` | گزینه‌های attribute مقصد | نگاشت به AttributeId مقصد؛ duplicate title و orphan AttributeId گزارش شود. |
| `ProductAttributeValue` | مقدار ویژگی کالا | typed columns و OptionId؛ چند مقدار برای زوج کالا/ویژگی، گزینهٔ مفقود، نوع ناسازگار و مقدار خارج از طول مقصد blocker باشد. |
| `Warehouse` | `Warehouse` | Code/Name/IsActive/AllowNegative/IsDefault؛ `CompanyId`, address/phone/kind/keeper فیلد هم‌ارز کامل ندارند. بیش از یک default در scope یا بدون default blocker. روش valuation توتال از تنظیم global می‌آید، نه از این entity. |
| `InvDocType` | `InventoryDocumentType` | `Nature` + `IsTransfer` به enum مقصد؛ انواع neutral یا type سفارشی بدون mapping صریح به‌طور خودکار تبدیل نشوند. نوع/پیش‌شماره/party/price requirements باید گزارش شوند. |
| `InvDoc` قطعی | `InventoryDocument` | Number/Date/Status/Source-Destination/Ref/Description/created/confirmed actor؛ status draft به draft map می‌شود و وارد ledger نمی‌شود. انتقال از WarehouseId/CounterWarehouseId ساخته می‌شود. |
| `InvDocLine` | `InventoryDocumentLine` | ProductId از crosswalk؛ Quantity/UnitPrice/OutCost/Description؛ `RowNo` در مقصد ستون مستقل ندارد، پس ترتیب خطوط باید با درج پایدار حفظ شود. Batch/Serial/Expiry در مقصد فعلاً روی سند نیست و باید یا جداگانه توسعه یابد یا به‌عنوان gap گزارش شود. |
| `InvLedgerEntry` | `InventoryLedgerEntry` | گزینهٔ ترجیحی: پس از انتقال اسناد، ledger در AutoPro با replay تولید شود و با ledger سورس مقایسه شود؛ import مستقیم ledger فقط در ابزار reconciliation جداگانه و پس از تصمیم precision. `RemainingQty` و `Seq` مقصد مستقیم ندارند. |
| `InvStock` و `Stock` | `InventoryStock` و `Part.StockQuantity` | `InvStock` ماندهٔ هر انبار؛ `Stock` نیز Product/Warehouse scoped است. مجموع مقدار چندانباره باید با محدودیت integer `Part.StockQuantity` تطبیق کند؛ اگر اعشاری باشد یا با stock قدیمی AutoPro اختلاف داشته باشد blocker است، نه round/overwrite خودکار. |

## کنترل‌های dry-run

گزارش dry-run باید برای هر جدول این موارد را بدهد: شمار کل/داخل scope/خارج scope، crosswalk مفقود یا چندمعنا، duplicate key، FK orphan، enum ناشناخته، precision/overflow، دادهٔ ردشده، تعداد کاندیدهای merge، و مقدار/ارزش جمع‌شده قبل/بعد از mapping. بخش ledger باید حداقل این کنترل‌ها را داشته باشد:

- جمع QtyIn−QtyOut به تفکیک `(Product, Warehouse)` با `InvStock.Quantity` برابر باشد.
- جمع Qty/value مقصد بعد از replay با snapshot و کاردکس منبع در حدود precision تصمیم‌گرفته‌شده برابر باشد.
- مجموع stock هر کالا با `Part.StockQuantity` سازگار باشد یا exceptionهای تعمیرگاهی جداگانه فهرست شوند.
- موجودی منفی، ارزش افتتاحیهٔ تأییدنشده، receipt صفرقیمت، خروجی بدون لایه، transfer با warehouse نامعتبر و برگشت مرتبط با PartRequest علامت‌گذاری شوند.
- شمارهٔ اسناد/رفرنس و شناسه‌های منبع در crosswalk قابل ردیابی بمانند؛ انتقال idempotent باشد و اجرای دوم ردیف تکراری نسازد.

## توالی اجرای مجاز در آینده

1. اتصال read-only یا export ناشناس‌شده از یک شرکت/محیط آزمایشی توتال؛ manifest شامل زمان extract، شرکت، hash فایل‌ها و شمار رکوردها.
2. اجرای فقط‌خواندنی crosswalk و گزارش blocker؛ تا صفرنشدن blockerهای مالی/هویتی هیچ write انجام نشود.
3. تأیید دستی map کالای مشابه، روش برخورد با محصولی که قبلاً در AutoPro وجود دارد، zero-cost، precision ارزش و روش مؤثر.
4. import آزمایشی در دیتابیس جدا و replay مقصد؛ تطبیق گزارش/ledger و آزمون گردش تعمیرگاه.
5. فقط در پروژهٔ جدا و پس از backup/مجوز صریح می‌توان دربارهٔ cutover عملیاتی تصمیم گرفت.

## تصمیم‌های باز

- receipt با `UnitPrice=0`: توتال آن را missing-price تلقی و fallback می‌کند؛ AutoPro فعلاً صفر صریح نگه می‌دارد. هنوز تصمیم کاربر ثبت نشده است.
- دقت ارزش: توتال valueها را دو رقم ذخیره می‌کند؛ AutoPro چهار رقم نگه می‌دارد. هنوز تصمیم کاربر ثبت نشده است.
- سیاست merge کالاهای مشترک و scope شرکت؛ mapping سندهای دارای `PartRequestId`؛ Batch/Serial/Expiry؛ وضعیت تأییدشده و شماره‌گذاری سند.
