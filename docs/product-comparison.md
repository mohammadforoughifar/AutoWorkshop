# مقایسهٔ برنامه‌های مدیریت تعمیرگاه و جایگاه اتوپرو

تاریخ بررسی: ۱۹ دسامبر ۲۰۲۶  
منبع: صفحات رسمی محصولات؛ این بررسی یک تست عملی یا مقایسهٔ قیمت/قرارداد نیست.

## ۱. مقایسهٔ امکانات کلیدی

| برنامه | نمای زنده و گردش‌کار | برآورد و تأیید مشتری | قطعات و انبار | نیروی کار، زمان و برنامه‌ریزی | گزارش و سودآوری |
|---|---|---|---|---|---|
| **AutoLeap** | Work Board زنده برای همهٔ تعمیرات؛ جابه‌جایی مراحل، انتساب/انتساب مجدد، فیلتر تکنسین و هشدار تأخیر | برآورد دیجیتال و تبدیل به فاکتور؛ ارسال فاکتور از برد | موجودی زنده و پیگیری قطعات سفارش‌داده‌شده در برد | نمایش بارکاری و availability تکنسین؛ برنامه‌ریزی و زمان ثبت‌شده | داشبورد زنده و گزارش‌های عملکرد؛ اتصال به حسابداری/ابزارها |
| **Mitchell 1 Manager SE** | Current Activity برای مشاهدهٔ فعالیت جاری تعمیرگاه | Revisions برای برآوردهای اصلاحی؛ Job View برای گروه‌بندی کارها | کاتالوگ‌های دیجیتال قطعات و سفارش از RO | Time Manager، کارت‌های زمان و Scheduler با drag-and-drop | بیش از ۱۸۰ گزارش؛ سود هر کار/RO در Job View |
| **Tekmetric** | Job Board و Tech Board برای دید کلی و کارهای هر تکنسین | Labor guides، Smart Jobs، canned jobs، DVI و تأیید دیجیتال از طریق متن/ایمیل | Parts & Inventory؛ سفارش از repair order و هشدار حداقل موجودی | Tech Board، زمان‌کار و گزارش بهره‌وری تکنسین | داشبوردهای real-time؛ سود هر کار و گزارش مالی |
| **Shop-Ware** | Digital Workflow و ردیابی فعالیت زندهٔ تیم | DVX با عکس/ویدیو/یادداشت و ارتباط متنی/چت برای تأیید | موجودی زنده، Native Parts Catalog و سفارش از تأمین‌کنندگان | TechApp، مدیریت نیروی کار و تحلیل عملکرد | Analytics با داشبوردهای قابل تنظیم و گزارش عملیات روزانه |
| **Shopmonkey** | Workflow با وضعیت خودرو و پیشرفت تکنسین | برآورد با parts/labor lookups، VIN scan، canned services، DVI، ای-signature و audit trail | Inventory، سفارش PO و parts/labor lookup | تکنسین‌ها و workflow در یک ابزار | گزارش‌های بصری، سودآوری و markups؛ اتصال به QuickBooks |
| **Protractor** | Workflow با technician views و color-coded status؛ انتساب drag-and-drop | DVI، برآورد و سفارش قطعات از کار | Inventory و یکپارچه‌سازی تأمین‌کنندگان | Scheduling، workload، technician views و internal messaging | گزارشات profit center، سود و عملکرد؛ امکانات امنیتی/مجوزها |

منابع رسمی: [AutoLeap Work Board](https://autoleap.com/features/work-board/) · [Mitchell 1 Manager SE](https://mitchell1.com/manager-se/business-management/) · [Tekmetric Estimate Building](https://www.tekmetric.com/feature/estimate-building) · [Tekmetric Real-Time Reporting](https://www.tekmetric.com/feature/real-time-reporting) · [Shop-Ware Features](https://shop-ware.com/features/) · [Shop-Ware Analytics](https://shop-ware.com/features/analytics/) · [Shopmonkey Estimates](https://www.shopmonkey.io/product/estimates) · [Shopmonkey Auto Repair Software](https://www.shopmonkey.io/auto-repair-software) · [Protractor Shop Management](https://protractorsoftware.com/shop-management/)

## ۲. اتوپرو الآن چه دارد و چه ندارد

### موجود و نباید از بین برود
- پذیرش خودرو، پرونده و سابقه، آسیب سه‌بعدی و عکس‌های آسیب.
- ایستگاه‌های کاری، کار، خدمت، تکنسین و کنترل کیفیت.
- کاتالوگ قطعات، موجودی، درخواست/تأیید/تحویل/مصرف و فرآیند کسری قطعه.
- برآورد، فاکتور، پرداخت ثبت‌شده، چاپ، امضای حضوری و تأیید آنلاین با OTP.
- گزارش‌های مدیریتی، Audit Log و مانیتورینگ زنده با SignalR.

### فاصلهٔ مشخص نسبت به برنامه‌های بالا
1. **سود هر کار و کارهای موکول‌شده:** در فاز Job View، صفحه و API برای گروه‌بندی اجرت/قطعه، سود برنامه‌ای و واقعی هر کار و deferred work پیاده‌سازی و محلی تست شده است؛ گزارش‌های تجمیعی قبلی و Time Clock/ظرفیت تکنسین همچنان جداگانه باقی می‌مانند.
2. **زمان‌کار تکنسین و ظرفیت:** انتساب تکنسین وجود دارد، ولی Time Clock/Shift Clock و تقویم ظرفیت/نوبت‌گیری مانند Mitchell، AutoLeap و Protractor نیست.
3. **DVI استاندارد متصل به برآورد:** آسیب و عکس وجود دارد، اما چک‌لیست DVI، تبدیل یافته‌ها به ردیف برآورد و پیگیری خدمات ردشده/موکول‌شده یکپارچه نیست.
4. **سفارش از تأمین‌کننده:** انبار داخلی و درخواست قطعه وجود دارد، اما parts catalog و ordering live از تأمین‌کننده مانند Shop-Ware/Tekmetric/Shopmonkey وجود ندارد.
5. **ارتباط دوطرفه و CRM:** OTP و پیامک وضعیت وجود دارد، ولی inbox دوطرفه، کمپین یادآوری و online booking وجود ندارد.

## ۳. پیشنهادهای مرحلهٔ بعدی بر اساس فاصله، نه فهرست کلی

| اولویت پیشنهادی | مرحلهٔ مشخص | چرا برای اتوپرو مفید است |
|---|---|---|
| ۱ (تکمیل محلی) | **Job View + سود هر کار + کارهای موکول‌شده** | در نسخهٔ فعلی پیاده‌سازی و محلی تست شد؛ اعتبارسنجی SQL Server واقعی همچنان باز است. |
| ۲ | **Job Clock + تقویم ظرفیت و نوبت‌گیری** | کمبود عملیاتی مشخص در کار با تکنسین و ایستگاه را برطرف می‌کند و با AutoLeap/Mitchell/Protractor هم‌راستا است. |
| ۳ | **DVI متصل به برآورد + سفارش از تأمین‌کننده** | نمای سه‌بعدی و عکس موجود را به یک جریان استاندارد بازرسی و خرید متصل می‌کند. |
| ۴ | **پیام‌رسانی دوطرفه، یادآوری و آنلاین بوکینگ** | پس از کامل‌شدن جریان عملیاتی؛ فعلاً OTP و اعلان وضعیت حفظ می‌شود و تحویل واقعی SMS همچنان تست‌نشده است. |

هیچ یک از این‌ها به‌عنوان فاز بعدی انتخاب‌نشده ثبت نشده است؛ انتخاب باید بر اساس اولویت تعمیرگاه انجام شود. فاز ۶ واقعی (SQL Server، BACKUP/RESTORE و Kavenegar) طبق درخواست کاربر متوقف/به تعویق افتاده و در این مقایسه اجرا نشده است.
