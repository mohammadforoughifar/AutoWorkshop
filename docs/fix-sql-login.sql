/* =========================================================================
   رفع خطای: Login failed for user 'FOROUGHARIA\117001'

   علت: برنامه با Trusted_Connection (ورود ویندوزی) به SQL Server وصل می‌شود
   ولی این کاربر ویندوزی داخل SQL Server لاگین و دسترسی ندارد.

   این اسکریپت را در SSMS با یک حساب دارای دسترسی sysadmin اجرا کنید
   (مثلا همان حسابی که SQL Server را با آن نصب کرده‌اید یا sa).
   یکی از دو راه را انتخاب کنید — راه B برای نصب نهایی پیشنهاد می‌شود.
   ========================================================================= */

-- ================= راه A: دادن دسترسی به همان کاربر ویندوزی =================
-- ساخت لاگین ویندوزی اگر وجود ندارد
IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'FOROUGHARIA\117001')
    CREATE LOGIN [FOROUGHARIA\117001] FROM WINDOWS;
GO
-- اجازه ساخت دیتابیس (برای Migration بار اول لازم است)؛ بعد از ساخت دیتابیس می‌توانید برش دارید
ALTER SERVER ROLE [dbcreator] ADD MEMBER [FOROUGHARIA\117001];
GO
-- اگر دیتابیس از قبل ساخته شده، داخل خودش هم دسترسی کامل بدهید:
IF DB_ID(N'AutoWorkshopDb') IS NOT NULL
BEGIN
    USE [AutoWorkshopDb];
    IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'FOROUGHARIA\117001')
        CREATE USER [FOROUGHARIA\117001] FOR LOGIN [FOROUGHARIA\117001];
    ALTER ROLE [db_owner] ADD MEMBER [FOROUGHARIA\117001];
END
GO

-- ================= راه B (پیشنهادی): کاربر اختصاصی SQL برای خود برنامه =================
-- مخصوصا اگر برنامه را Windows Service می‌کنید لازم است، چون سرویس با کاربر شما اجرا نمی‌شود.
-- رمز را عوض کنید و همان را در appsettings.json بگذارید:
--   "Default": "Server=localhost;Database=AutoWorkshopDb;User Id=autoworkshop;Password=رمزقوی;TrustServerCertificate=True"
/*
IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'autoworkshop')
    CREATE LOGIN [autoworkshop] WITH PASSWORD = N'یک-رمز-قوی-اینجا', CHECK_POLICY = ON;
GO
ALTER SERVER ROLE [dbcreator] ADD MEMBER [autoworkshop];
GO
IF DB_ID(N'AutoWorkshopDb') IS NOT NULL
BEGIN
    USE [AutoWorkshopDb];
    IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'autoworkshop')
        CREATE USER [autoworkshop] FOR LOGIN [autoworkshop];
    ALTER ROLE [db_owner] ADD MEMBER [autoworkshop];
END
GO
*/
