using AutoWorkshop.Domain;
using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AutoWorkshop.Api.Services;

/// <summary>Sends at most one reminder for each unanswered, current estimate; failures are logged and not retried automatically.</summary>
public sealed class EstimateReminderWorker(IServiceScopeFactory scopeFactory, ILogger<EstimateReminderWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken); }
        catch (OperationCanceledException) { return; }
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await ProcessBatchAsync(stoppingToken); }
            catch (Exception ex) { logger.LogError("Estimate reminder batch failed: {ErrorType}", ex.GetType().Name); }
            try { await Task.Delay(TimeSpan.FromMinutes(30), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task ProcessBatchAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkshopDbContext>();
        var sms = scope.ServiceProvider.GetRequiredService<ISmsSender>();
        var settings = await db.SmsGatewaySettings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == 1, ct);
        if (settings?.Enabled != true) return;
        var now = DateTime.UtcNow;
        var cutoff = now.AddHours(-Math.Clamp(settings.EstimateReminderHours, 2, 168));
        var pending = await db.RepairEstimates.Include(e => e.Reception!).ThenInclude(r => r.ReceivedByCustomer)
            .Where(e => e.IsCurrent && e.Status == EstimateStatus.Sent && e.SentAt <= cutoff
                        && e.ExpiresAt > now && e.ReminderAttemptedAt == null)
            .OrderBy(e => e.SentAt).Take(100).ToListAsync(ct);

        foreach (var estimate in pending)
        {
            var phone = estimate.Reception?.ReceivedByCustomer?.Mobile ?? "";
            var log = new SmsDeliveryLog
            {
                ReceptionId = estimate.ReceptionId, EstimateId = estimate.Id,
                MessageType = "یادآوری برآورد بی‌پاسخ", AttemptedAt = now
            };
            try
            {
                var normalized = KavenegarSmsSender.NormalizeIranianMobile(phone);
                log.MaskedPhone = ConsoleSmsSender.MaskPhone(normalized);
                var text = $"اتوپرو: برآورد هزینه تعمیر خودروی شما هنوز منتظر پاسخ است. لطفاً از پیوند قبلی خود استفاده کنید یا با تعمیرگاه تماس بگیرید. شماره پذیرش {estimate.Reception?.ReceptionNumber}.";
                log.ProviderMessageId = await sms.SendTextAsync(normalized, text, ct);
                log.Success = true;
            }
            catch (Exception ex)
            {
                log.MaskedPhone = phone.Length >= 4 ? new string('•', phone.Length - 4) + phone[^4..] : "••••";
                log.Success = false;
                log.ErrorMessage = ex is InvalidOperationException
                    ? ex.Message[..Math.Min(450, ex.Message.Length)] : "ارتباط با درگاه پیامک برقرار نشد (" + ex.GetType().Name + ").";
            }
            estimate.ReminderAttemptedAt = now;
            db.SmsDeliveryLogs.Add(log);
        }
        if (pending.Count > 0) await db.SaveChangesAsync(ct);
    }
}
