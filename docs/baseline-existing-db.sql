/* =========================================================================
   رفع خطای: There is already an object named 'Customers' in the database

   این خطا وقتی رخ می‌دهد که دیتابیس قبلا با EnsureCreated (نسخه‌های اولیه)
   ساخته شده باشد: جدول‌ها هستند ولی __EFMigrationsHistory خالی/ناموجود است.

   این اسکریپت فقط Migrationهایی را «اعمال‌شده» علامت می‌زند که اثرشان واقعا
   در دیتابیس هست؛ بقیه را خود برنامه هنگام شروع با AutoMigrate اعمال می‌کند.
   اجرای چندباره‌اش بی‌خطر است (Idempotent). داده‌ای پاک نمی‌شود.
   ========================================================================= */

IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END
GO

-- ۱) جدول‌های اصلی هست؟ پس InitialCreate قبلا (با EnsureCreated) ساخته شده است
IF OBJECT_ID(N'[Customers]') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = N'20261215073931_InitialCreate')
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261215073931_InitialCreate', N'8.0.8');
GO

-- ۲) ستون قیمت تحویل قطعه هست؟ پس Migration دوم هم قبلا ساخته شده است
IF COL_LENGTH('PartRequests', 'UnitPrice') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = N'20261215080718_PartRequestPricingAndReturns')
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261215080718_PartRequestPricingAndReturns', N'8.0.8');
GO

-- ۳) جدول کاربران هست؟ پس Migration کاربران هم قبلا ساخته شده است
IF OBJECT_ID(N'[AppUsers]') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = N'20261215083550_AddAppUsers')
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261215083550_AddAppUsers', N'8.0.8');
GO

SELECT [MigrationId] FROM [__EFMigrationsHistory] ORDER BY [MigrationId];
-- بعد از اجرای این اسکریپت، برنامه را دوباره اجرا کنید؛
-- اگر Migration جاافتاده‌ای مانده باشد خودش اعمال می‌شود و برنامه بالا می‌آید.
