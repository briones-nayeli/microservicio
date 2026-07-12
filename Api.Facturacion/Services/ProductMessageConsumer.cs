using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Api.Facturacion.Data;
using Api.Facturacion.Entities;

namespace Api.Facturacion.Services;

public class ProductMessageConsumer : BackgroundService
{
    private readonly ServiceBusClient _serviceBusClient;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ProductMessageConsumer> _logger;
    private ServiceBusProcessor? _processor;

    public ProductMessageConsumer(
        ServiceBusClient serviceBusClient,
        IServiceProvider serviceProvider,
        ILogger<ProductMessageConsumer> logger)
    {
        _serviceBusClient = serviceBusClient;
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _processor = _serviceBusClient.CreateProcessor("productos-registrados", new ServiceBusProcessorOptions
        {
            AutoCompleteMessages = false,
            MaxConcurrentCalls = 1
        });

        _processor.ProcessMessageAsync += MessageHandler;
        _processor.ProcessErrorAsync += ErrorHandler;

        _logger.LogInformation("Iniciando escucha de la cola 'productos-registrados'...");
        await _processor.StartProcessingAsync(stoppingToken);

        // Keep running until token is cancelled
        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Expected when stopping
        }
    }

    private async Task MessageHandler(ProcessMessageEventArgs args)
    {
        var body = args.Message.Body.ToString();
        _logger.LogInformation("Mensaje recibido de productos-registrados: {Body}", body);

        try
        {
            var productMsg = JsonSerializer.Deserialize<ProductMessagePayload>(body);
            if (productMsg != null)
            {
                using var scope = _serviceProvider.CreateScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<BillingDbContext>();

                // Guardar en base de datos sin estado, solo con FechaProcesado
                var productoProcesado = new ProductoProcesado
                {
                    ProductoId = productMsg.Id,
                    NombreProducto = productMsg.NombreProducto,
                    Cantidad = productMsg.Cantidad,
                    FechaProcesado = DateTime.UtcNow
                };

                dbContext.ProductosProcesados.Add(productoProcesado);
                await dbContext.SaveChangesAsync(args.CancellationToken);
                _logger.LogInformation("Producto guardado en facturación: {ProductoId}", productMsg.Id);

                // Enviar mensaje de confirmación a la cola "productos-procesados"
                var sender = _serviceBusClient.CreateSender("productos-procesados");
                var replyPayload = JsonSerializer.Serialize(new
                {
                    Id = productMsg.Id
                });

                await sender.SendMessageAsync(new ServiceBusMessage(replyPayload), args.CancellationToken);
                _logger.LogInformation("Mensaje de procesamiento enviado para ID: {ProductoId}", productMsg.Id);
            }

            // Completar el mensaje
            await args.CompleteMessageAsync(args.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error procesando el mensaje de la cola.");
            // Abandon message so it can be re-delivered
            await args.AbandonMessageAsync(args.Message);
        }
    }

    private Task ErrorHandler(ProcessErrorEventArgs args)
    {
        _logger.LogError(args.Exception, "Error en el procesador de Service Bus: {ErrorSource}", args.ErrorSource);
        return Task.CompletedTask;
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Deteniendo escucha de la cola 'productos-registrados'...");
        if (_processor != null)
        {
            await _processor.StopProcessingAsync(cancellationToken);
            await _processor.DisposeAsync();
        }
        await base.StopAsync(cancellationToken);
    }
}

public class ProductMessagePayload
{
    public int Id { get; set; }
    public string NombreProducto { get; set; } = null!;
    public int Cantidad { get; set; }
}
