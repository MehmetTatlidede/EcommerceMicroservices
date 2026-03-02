using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using NotificationService.Services;
using Shared.Events;

namespace NotificationService.Consumers;

public class NotificationConsumer(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<NotificationConsumer> logger) : BackgroundService
{
    private IConnection? _connection;
    private IModel? _channel;

    private void Connect()
    {
        var retries = 0;
        while (retries < 5)
        {
            try
            {
                var factory = new ConnectionFactory
                {
                    HostName = configuration["RabbitMQ:Host"] ?? "localhost",
                    Port = int.Parse(configuration["RabbitMQ:Port"] ?? "5672"),
                    UserName = configuration["RabbitMQ:Username"] ?? "guest",
                    Password = configuration["RabbitMQ:Password"] ?? "guest",
                    AutomaticRecoveryEnabled = true
                };
                _connection = factory.CreateConnection();
                _channel = _connection.CreateModel();
                _channel.BasicQos(prefetchSize: 0, prefetchCount: 1, global: false);
                logger.LogInformation("NotificationConsumer RabbitMQ bağlantısı kuruldu.");
                return;
            }
            catch (Exception ex)
            {
                retries++;
                logger.LogWarning(ex, "NotificationConsumer bağlantı hatası. Deneme: {Retry}/5", retries);
                Thread.Sleep(TimeSpan.FromSeconds(3 * retries));
            }
        }
        throw new Exception("NotificationConsumer: RabbitMQ bağlantısı kurulamadı.");
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        Connect();

        var consumer = new EventingBasicConsumer(_channel!);
        consumer.Received += async (_, ea) =>
        {
            try
            {
                var orderEvent = JsonSerializer.Deserialize<OrderCreatedEvent>(ea.Body.ToArray());
                if (orderEvent is null)
                {
                    _channel!.BasicNack(ea.DeliveryTag, false, requeue: false);
                    return;
                }

                logger.LogInformation("Bildirim gönderimi başladı. OrderId: {OrderId}, Email: {Email}",
                    orderEvent.OrderId, orderEvent.CustomerEmail);

                using var scope = scopeFactory.CreateScope();
                var notificationService = scope.ServiceProvider.GetRequiredService<INotificationService>();
                await notificationService.SendOrderConfirmationAsync(orderEvent, stoppingToken);

                _channel!.BasicAck(ea.DeliveryTag, false);
                logger.LogInformation("Bildirim tamamlandı. OrderId: {OrderId}", orderEvent.OrderId);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Bildirim işlenirken hata. DeliveryTag: {Tag}", ea.DeliveryTag);
                _channel!.BasicNack(ea.DeliveryTag, false, requeue: false);
            }
        };

        _channel!.BasicConsume(
            queue: RabbitMQConstants.NotificationQueue,
            autoAck: false,
            consumer: consumer);

        logger.LogInformation("NotificationConsumer dinlemeye başladı. Kuyruk: {Queue}", RabbitMQConstants.NotificationQueue);
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _channel?.Dispose();
        _connection?.Dispose();
        base.Dispose();
    }
}
