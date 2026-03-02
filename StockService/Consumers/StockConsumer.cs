using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Shared.Events;
using StockService.Services;

namespace StockService.Consumers;

public class StockConsumer(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<StockConsumer> logger) : BackgroundService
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
                logger.LogInformation("StockConsumer RabbitMQ bağlantısı kuruldu.");
                return;
            }
            catch (Exception ex)
            {
                retries++;
                logger.LogWarning(ex, "StockConsumer bağlantı hatası. Deneme: {Retry}/5", retries);
                Thread.Sleep(TimeSpan.FromSeconds(3 * retries));
            }
        }
        throw new Exception("StockConsumer: RabbitMQ bağlantısı kurulamadı.");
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
                    logger.LogWarning("Geçersiz mesaj formatı alındı.");
                    _channel!.BasicNack(ea.DeliveryTag, false, requeue: false);
                    return;
                }

                logger.LogInformation("Stok güncelleme başladı. OrderId: {OrderId}", orderEvent.OrderId);

                using var scope = scopeFactory.CreateScope();
                var stockService = scope.ServiceProvider.GetRequiredService<IStockService>();

                var success = await stockService.DeductStockAsync(orderEvent.OrderId, orderEvent.Items, stoppingToken);

                if (success)
                {
                    _channel!.BasicAck(ea.DeliveryTag, false);
                    logger.LogInformation("Stok güncelleme tamamlandı. OrderId: {OrderId}", orderEvent.OrderId);
                }
                else
                {
                    // Yeterli stok yoksa DLQ'ya gönder
                    logger.LogWarning("Stok güncelleme başarısız, DLQ'ya yönlendiriliyor. OrderId: {OrderId}", orderEvent.OrderId);
                    _channel!.BasicNack(ea.DeliveryTag, false, requeue: false);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Mesaj işlenirken hata. DeliveryTag: {Tag}", ea.DeliveryTag);
                _channel!.BasicNack(ea.DeliveryTag, false, requeue: false);
            }
        };

        _channel!.BasicConsume(
            queue: RabbitMQConstants.StockQueue,
            autoAck: false,
            consumer: consumer);

        logger.LogInformation("StockConsumer dinlemeye başladı. Kuyruk: {Queue}", RabbitMQConstants.StockQueue);
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _channel?.Dispose();
        _connection?.Dispose();
        base.Dispose();
    }
}
