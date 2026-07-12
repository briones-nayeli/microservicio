using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Api.Ordenes.Data;

namespace Api.Ordenes.Services;

public class ProcessedProductConsumer : BackgroundService
{
    private readonly ServiceBusClient _serviceBusClient;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ProcessedProductConsumer> _logger;
    private ServiceBusProcessor? _processor;

    public ProcessedProductConsumer(
        ServiceBusClient serviceBusClient,
        IServiceProvider serviceProvider,
        ILogger<ProcessedProductConsumer> logger)
    {
        _serviceBusClient = serviceBusClient;
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _processor = _serviceBusClient.CreateProcessor("productos-procesados", new ServiceBusProcessorOptions
        {
            AutoCompleteMessages = false,
            MaxConcurrentCalls = 1
        });

        _processor.ProcessMessageAsync += MessageHandler;
        _processor.ProcessErrorAsync += ErrorHandler;

        _logger.LogInformation("Iniciando escucha de la cola 'productos-procesados'...");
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
        _logger.LogInformation("Mensaje recibido de productos-procesados: {Body}", body);

        try
        {
            var payload = JsonSerializer.Deserialize<ProcessedProductPayload>(body);
            if (payload != null)
            {
                using var scope = _serviceProvider.CreateScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();

                var producto = await dbContext.Productos.FindAsync(new object[] { payload.Id }, args.CancellationToken);
                if (producto != null)
                {
                    producto.Estado = "Procesado";
                    producto.FechaModificacion = DateTime.UtcNow;
                    await dbContext.SaveChangesAsync(args.CancellationToken);
                    _logger.LogInformation("Producto actualizado a 'Procesado'. ID: {Id}", payload.Id);
                }
                else
                {
                    _logger.LogWarning("No se encontró el producto con ID: {Id}", payload.Id);
                }
            }

            // Completar el mensaje
            await args.CompleteMessageAsync(args.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error procesando mensaje de confirmación de producto.");
            await args.AbandonMessageAsync(args.Message);
        }
    }

    private Task ErrorHandler(ProcessErrorEventArgs args)
    {
        _logger.LogError(args.Exception, "Error en el procesador de Service Bus (productos-procesados): {ErrorSource}", args.ErrorSource);
        return Task.CompletedTask;
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Deteniendo escucha de la cola 'productos-procesados'...");
        if (_processor != null)
        {
            await _processor.StopProcessingAsync(cancellationToken);
            await _processor.DisposeAsync();
        }
        await base.StopAsync(cancellationToken);
    }
}

public class ProcessedProductPayload
{
    public int Id { get; set; }
}
