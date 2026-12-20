using Microsoft.AspNetCore.SignalR;

namespace AutoWorkshop.Api.Hubs;

/// <summary>
/// هاب لحظه‌ای مانیتورینگ: هر عملیات تغییردهنده در API از طریق Middleware
/// رویداد WorkshopChanged را برای همه مانیتورهای وصل‌شده می‌فرستد.
/// </summary>
public class WorkshopHub : Hub
{
}
