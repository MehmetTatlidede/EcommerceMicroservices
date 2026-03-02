using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using Shared.Events;

namespace OrderService.Messaging;


public class RabbitMQSettings
{
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string Username { get; set; } = "guest";
    public string Password { get; set; } = "guest";
}


public interface IRabbitMQConnection : IDisposable
{
    IConnection GetConnection();
    IModel CreateChannel();
}

public class RabbitMQConnection : IRabbitMQConnection
{
    private readonly IConnection _connection;
    private readonly ILogger<RabbitMQConnection> _logger;

    public RabbitMQConnection(RabbitMQSettings settings, ILogger<RabbitMQConnection> logger)
    {
        _logger = logger;
        var factory = new ConnectionFactory
        {
            HostName = settings.Host,
            Port = settings.Port,
            UserName = settings.Username,
            Password = settings.Password,
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(10),
            RequestedHeartbeat = TimeSpan.FromSeconds(60)
        };

        // Retry bağlantı açılana kadar bekle
        var retries = 0;
        while (retries < 5)
        {
            try
            {
                _connection = factory.CreateConnection();
                _logger.LogInformation("RabbitMQ bağlantısı kuruldu: {Host}:{Port}", settings.Host, settings.Port);
                return;
            }
            catch (Exception ex)
            {
                retries++;
                _logger.LogWarning(ex, "RabbitMQ bağlantısı başarısız. Deneme: {Retry}/5", retries);
                Thread.Sleep(TimeSpan.FromSeconds(3 * retries));
            }
        }
        throw new Exception("RabbitMQ bağlantısı kurulamadı.");
    }

    public IConnection GetConnection() => _connection;
    public IModel CreateChannel() => _connection.CreateModel();

    public void Dispose() => _connection?.Dispose();
}


public interface IOrderEventPublisher
{
    void PublishOrderCreated(OrderCreatedEvent orderEvent);
}

public class OrderEventPublisher : IOrderEventPublisher, IDisposable
{
    private readonly IModel _channel;
    private readonly ILogger<OrderEventPublisher> _logger;

    public OrderEventPublisher(IRabbitMQConnection connection, ILogger<OrderEventPublisher> logger)
    {
        _logger = logger;
        _channel = connection.CreateChannel();
        SetupExchangesAndQueues();
    }

    private void SetupExchangesAndQueues()
    {
        // Dead Letter Exchange
        _channel.ExchangeDeclare(RabbitMQConstants.DeadLetterExchange, ExchangeType.Direct, durable: true);
        _channel.QueueDeclare(RabbitMQConstants.StockDlq, durable: true, exclusive: false, autoDelete: false);
        _channel.QueueDeclare(RabbitMQConstants.NotificationDlq, durable: true, exclusive: false, autoDelete: false);
        _channel.QueueBind(RabbitMQConstants.StockDlq, RabbitMQConstants.DeadLetterExchange, RabbitMQConstants.StockDlq);
        _channel.QueueBind(RabbitMQConstants.NotificationDlq, RabbitMQConstants.DeadLetterExchange, RabbitMQConstants.NotificationDlq);

        // Ana Exchange
        _channel.ExchangeDeclare(RabbitMQConstants.OrderExchange, ExchangeType.Direct, durable: true);

        // Stock Queue
        var stockArgs = new Dictionary<string, object>
        {
            { "x-dead-letter-exchange", RabbitMQConstants.DeadLetterExchange },
            { "x-dead-letter-routing-key", RabbitMQConstants.StockDlq },
            { "x-message-ttl", 86_400_000 }
        };
        _channel.QueueDeclare(RabbitMQConstants.StockQueue, durable: true, exclusive: false, autoDelete: false, arguments: stockArgs);
        _channel.QueueBind(RabbitMQConstants.StockQueue, RabbitMQConstants.OrderExchange, RabbitMQConstants.StockRoutingKey);

        // Notification Queue
        var notifyArgs = new Dictionary<string, object>
        {
            { "x-dead-letter-exchange", RabbitMQConstants.DeadLetterExchange },
            { "x-dead-letter-routing-key", RabbitMQConstants.NotificationDlq },
            { "x-message-ttl", 86_400_000 }
        };
        _channel.QueueDeclare(RabbitMQConstants.NotificationQueue, durable: true, exclusive: false, autoDelete: false, arguments: notifyArgs);
        _channel.QueueBind(RabbitMQConstants.NotificationQueue, RabbitMQConstants.OrderExchange, RabbitMQConstants.NotificationRoutingKey);
    }

    public void PublishOrderCreated(OrderCreatedEvent orderEvent)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(orderEvent);
        var props = _channel.CreateBasicProperties();
        props.Persistent = true;
        props.MessageId = Guid.NewGuid().ToString();
        props.Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds());

        _channel.BasicPublish(RabbitMQConstants.OrderExchange, RabbitMQConstants.StockRoutingKey, props, body);
        _channel.BasicPublish(RabbitMQConstants.OrderExchange, RabbitMQConstants.NotificationRoutingKey, props, body);

        _logger.LogInformation("OrderCreatedEvent yayınlandı. OrderId: {OrderId}", orderEvent.OrderId);
    }

    public void Dispose() => _channel?.Dispose();
}
