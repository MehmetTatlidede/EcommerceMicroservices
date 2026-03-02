using System.Net;
using System.Net.Mail;
using NotificationService.Models;
using NotificationService.Repositories;
using Polly;
using Polly.Retry;
using Shared.Events;

namespace NotificationService.Services;


public class EmailSettings
{
    public string SmtpHost { get; set; } = "smtp.gmail.com";
    public int SmtpPort { get; set; } = 587;
    public string FromAddress { get; set; } = string.Empty;
    public string FromName { get; set; } = string.Empty;
    public string? Username { get; set; }
    public string? Password { get; set; }
}


public interface INotificationService
{
    Task SendOrderConfirmationAsync(OrderCreatedEvent orderEvent, CancellationToken ct = default);
}


public class NotificationService(
    INotificationRepository repository,
    EmailSettings emailSettings,
    ILogger<NotificationService> logger) : INotificationService
{
    private readonly AsyncRetryPolicy _retryPolicy = Policy
        .Handle<Exception>()
        .WaitAndRetryAsync(
            retryCount: 3,
            sleepDurationProvider: attempt => TimeSpan.FromSeconds(Math.Pow(2, attempt)),
            onRetry: (ex, timespan, attempt, _) =>
                Console.WriteLine($"[RETRY] Deneme {attempt}/3, bekleme: {timespan.TotalSeconds}s. Hata: {ex.Message}"));

    public async Task SendOrderConfirmationAsync(OrderCreatedEvent orderEvent, CancellationToken ct = default)
    {
        await SendEmailAsync(orderEvent, ct);
        await LogSmsAsync(orderEvent, ct); // SMS simülasyonu (gerçek Twilio entegrasyonu için)
    }

    private async Task SendEmailAsync(OrderCreatedEvent orderEvent, CancellationToken ct)
    {
        var log = new NotificationLog
        {
            OrderId = orderEvent.OrderId,
            RecipientEmail = orderEvent.CustomerEmail,
            Type = NotificationType.OrderConfirmation,
            Channel = NotificationChannel.Email,
            Subject = $"Siparişiniz Alındı #{orderEvent.OrderId.ToString()[..8].ToUpper()}",
            Body = BuildEmailBody(orderEvent),
            Status = NotificationStatus.Pending
        };

        await repository.AddAsync(log, ct);
        await repository.SaveChangesAsync(ct);

        try
        {
            await _retryPolicy.ExecuteAsync(async () =>
            {
                await SendSmtpEmailAsync(log.RecipientEmail, log.Subject, log.Body);
                log.Status = NotificationStatus.Sent;
                log.SentAt = DateTime.UtcNow;
                await repository.SaveChangesAsync(ct);
                logger.LogInformation("E-posta gönderildi. OrderId: {OrderId}, Email: {Email}", orderEvent.OrderId, orderEvent.CustomerEmail);
            });
        }
        catch (Exception ex)
        {
            log.Status = NotificationStatus.Failed;
            log.ErrorMessage = ex.Message;
            log.RetryCount = 3;
            await repository.SaveChangesAsync(ct);
            logger.LogError(ex, "E-posta gönderilemedi. OrderId: {OrderId}", orderEvent.OrderId);
        }
    }

    private async Task SendSmtpEmailAsync(string to, string subject, string body)
    {
        if (string.IsNullOrEmpty(emailSettings.FromAddress))
        {
            logger.LogInformation("[SIMULATED EMAIL] To: {To} | Subject: {Subject}", to, subject);
            await Task.Delay(100); // Simülasyon
            return;
        }

        using var client = new SmtpClient(emailSettings.SmtpHost, emailSettings.SmtpPort)
        {
            EnableSsl = true,
            Credentials = new NetworkCredential(emailSettings.Username, emailSettings.Password)
        };

        using var message = new MailMessage
        {
            From = new MailAddress(emailSettings.FromAddress, emailSettings.FromName),
            Subject = subject,
            Body = body,
            IsBodyHtml = true
        };
        message.To.Add(to);
        await client.SendMailAsync(message);
    }

    private async Task LogSmsAsync(OrderCreatedEvent orderEvent, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(orderEvent.CustomerPhone)) return;

        var smsBody = $"Siparişiniz #{orderEvent.OrderId.ToString()[..8].ToUpper()} alındı. " +
                      $"Tutar: {orderEvent.TotalAmount:C2}. Teşekkürler!";

        var log = new NotificationLog
        {
            OrderId = orderEvent.OrderId,
            RecipientEmail = orderEvent.CustomerEmail,
            RecipientPhone = orderEvent.CustomerPhone,
            Type = NotificationType.OrderConfirmation,
            Channel = NotificationChannel.Sms,
            Subject = "Sipariş Onayı SMS",
            Body = smsBody,
            Status = NotificationStatus.Sent, // Simülasyon
            SentAt = DateTime.UtcNow
        };

        await repository.AddAsync(log, ct);
        await repository.SaveChangesAsync(ct);
        logger.LogInformation("[SIMULATED SMS] To: {Phone} | Body: {Body}", orderEvent.CustomerPhone, smsBody);
    }

    private static string BuildEmailBody(OrderCreatedEvent evt)
    {
        var itemRows = string.Join("", evt.Items.Select(i =>
            $"<tr><td style='padding:8px;border-bottom:1px solid #eee'>{i.ProductName}</td>" +
            $"<td style='padding:8px;border-bottom:1px solid #eee;text-align:center'>{i.Quantity}</td>" +
            $"<td style='padding:8px;border-bottom:1px solid #eee;text-align:right'>{i.UnitPrice:C2}</td></tr>"));

        return $"""
        <html><body style='font-family:Arial,sans-serif;max-width:600px;margin:0 auto'>
          <div style='background:#1F4E79;color:white;padding:20px;text-align:center'>
            <h1>Siparişiniz Alındı!</h1>
          </div>
          <div style='padding:20px'>
            <p>Sayın <strong>{evt.CustomerName}</strong>,</p>
            <p>Siparişiniz başarıyla alındı. Sipariş numaranız: <strong>#{evt.OrderId.ToString()[..8].ToUpper()}</strong></p>
            <table style='width:100%;border-collapse:collapse;margin:20px 0'>
              <thead>
                <tr style='background:#f5f5f5'>
                  <th style='padding:10px;text-align:left'>Ürün</th>
                  <th style='padding:10px;text-align:center'>Adet</th>
                  <th style='padding:10px;text-align:right'>Fiyat</th>
                </tr>
              </thead>
              <tbody>{itemRows}</tbody>
              <tfoot>
                <tr>
                  <td colspan='2' style='padding:10px;font-weight:bold'>Toplam</td>
                  <td style='padding:10px;font-weight:bold;text-align:right'>{evt.TotalAmount:C2}</td>
                </tr>
              </tfoot>
            </table>
            <p style='color:#888;font-size:12px'>Bu e-posta otomatik gönderilmiştir.</p>
          </div>
        </body></html>
        """;
    }
}
