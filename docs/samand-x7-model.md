# مدل سه‌بعدی مرجع Samand X7

## فایل و منبع

- فایل محلی: `src/AutoWorkshop.Web/wwwroot/models/cars/samand-x7.glb`
- نام اثر: **IKCO SAMAND X7 (FREE IRANIAN CAR)**
- سازنده: **Mpgs.studio3DModels (MPGS.STUDIOS)**
- صفحهٔ اصلی مدل: https://sketchfab.com/3d-models/ikco-samand-x7-free-iranian-car-ab580f4bc3c9404d8634bed918d40831
- مخزن دانلودشده: https://github.com/ahmad-talkhabi/samand-3d (شاخهٔ `master`)
- تاریخ دانلود: 2026-12-19
- حجم: 33,128,740 بایت (حدود ۳۲ مگابایت)
- SHA-256: `038d572091f4cc903268caa0412b1ab175bba63a49bdfee0c6cf82e928722093`
- ساختار فایل بررسی شد: GLB 2.0، 121 mesh، 125 node و 43 material.

اطلاعیهٔ بالادستی همراه فایل در این مسیر نگهداری می‌شود:
`src/AutoWorkshop.Web/wwwroot/models/cars/samand-x7-THIRD-PARTY-NOTICES.md`.

## مجوز و attribution

در صفحهٔ Sketchfab و README مخزن، مجوز **Creative Commons Attribution 4.0 International (CC BY 4.0)** اعلام شده است:
https://creativecommons.org/licenses/by/4.0/

متن attribution برای استفاده در برنامه:

> "IKCO SAMAND X7 (FREE IRANIAN CAR)" by Mpgs.studio3DModels (MPGS.STUDIOS), https://sketchfab.com/mpgs.studio — licensed under CC BY 4.0, https://creativecommons.org/licenses/by/4.0/.

تغییرات انجام‌شده در AutoWorkshop صرفاً برای نمایش در Three.js است: چرخش ۹۰ درجه برای هم‌راستایی نماها، مقیاس‌بندی طول افقی به حدود ۴٫۴۵ متر، مرکز‌بندی روی X/Z و قرار دادن کمترین نقطهٔ مدل روی زمین. **باینری GLB اصلی تغییر داده نشده است** و texture یا رنگ بدنه در این integration جایگزین نشده است. اطلاعیهٔ بالادستی نیز همراه فایل نگهداری می‌شود.

صفحهٔ مدل برچسب **NoAI** دارد و استفاده از آن در dataset، توسعهٔ مدل‌های generative AI یا به‌عنوان ورودی آن‌ها را مجاز نمی‌داند. استفادهٔ فعلی در این پروژه صرفاً نمایش تعاملی Three.js است و برای آموزش dataset یا ورودی generative AI نیست؛ اگر هدف استفاده تغییر کند، باید مجوز سازنده بازبینی شود.

حقوق برند و نشان تجاری منتقل نشده است. «Samand» و «IKCO» متعلق به Iran Khodro هستند و این پروژه وابسته یا مورد تأیید ایران‌خودرو نیست. مدل X7 است و نباید به‌عنوان سمند پایه یا مدرک شکل خودروی ثبت‌شده معرفی شود.

## عکس‌های مرجع بصری

دو عکس جداگانه با attribution در پنل مرجع نمایش داده می‌شوند:

- `images/cars/samand-reference-front.jpg` — Meysam، Wikimedia Commons، [CC BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0/).
- `images/cars/samand-reference-rear.jpg` — Kamyar Adl، Wikimedia Commons، [CC BY 2.0](https://creativecommons.org/licenses/by/2.0/).

جزئیات و لینک‌های منبع در `docs/car-image-sources.md` ثبت شده است. این عکس‌ها نیز فقط برای مقایسهٔ بصری‌اند.

## بررسی انجام‌شده

- دانلود و اعتبارسنجی هدر GLB و SHA-256 انجام شد.
- `node --check` روی `car3d.js` موفق بود.
- بیلد کامل solution با 0 warning و 0 error موفق بود.
- تست‌های خودکار روی همین بیلد: **43 passed، 0 failed، 0 skipped** (SQLite در-memory؛ بدون SQL Server runtime).
- در مرورگر، بارگذاری واقعی GLB، نمایش پنل مرجع و بازگشت به procedural بررسی شد.
- تست Blazor پس از یکپارچه‌سازی عکس‌های جدید، برای انتخاب سریع سمند و سپس مدل واقعی، شامل رفع race condition کلید مدل و بارگذاری هر دو عکس، موفق بود (`SAMAND_EDITOR_REAL_OK`).
- تست بصری صفحهٔ Samand با رندر معمولی و حلقهٔ انیمیشن فعال: `SAMAND_REAL_VIEWER_OK`؛ بدون page error یا console error.
