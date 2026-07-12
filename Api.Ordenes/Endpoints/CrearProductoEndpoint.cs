using FastEndpoints;
using Api.Ordenes.Data;
using Api.Ordenes.Entities;
using Azure.Messaging.ServiceBus;
using System.Text.Json;

namespace Api.Ordenes.Endpoints;

public class CrearProductoRequest
{
    public required string NombreProducto { get; set; }
    public int Cantidad { get; set; }
}

public class CrearProductoResponse
{
    public int Id { get; set; }
    public string NombreProducto { get; set; } = null!;
    public int Cantidad { get; set; }
    public string Estado { get; set; } = null!;
}

public class CrearProductoEndpoint : Endpoint<CrearProductoRequest, CrearProductoResponse>
{
    private readonly OrdersDbContext _dbContext;
    private readonly ServiceBusClient _serviceBusClient;

    public CrearProductoEndpoint(OrdersDbContext dbContext, ServiceBusClient serviceBusClient)
    {
        _dbContext = dbContext;
        _serviceBusClient = serviceBusClient;
    }

    public override void Configure()
    {
        Post("/api/productos");
        AllowAnonymous();
    }

    public override async Task HandleAsync(CrearProductoRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.NombreProducto))
        {
            AddError(r => r.NombreProducto, "El nombre del producto no puede estar vacío.");
        }

        if (req.Cantidad <= 0)
        {
            AddError(r => r.Cantidad, "La cantidad debe ser mayor que cero.");
        }

        ThrowIfAnyErrors();

        var producto = new Producto
        {
            Nombre = req.NombreProducto,
            Cantidad = req.Cantidad,
            Estado = "Pendiente"
        };

        _dbContext.Productos.Add(producto);
        await _dbContext.SaveChangesAsync(ct);

        // Enviar mensaje a la cola de Service Bus
        var sender = _serviceBusClient.CreateSender("productos-registrados");
        var messageBody = JsonSerializer.Serialize(new
        {
            Id = producto.Id,
            NombreProducto = producto.Nombre,
            Cantidad = producto.Cantidad,
            Estado = producto.Estado
        });
        
        await sender.SendMessageAsync(new ServiceBusMessage(messageBody), ct);

        var response = new CrearProductoResponse
        {
            Id = producto.Id,
            NombreProducto = producto.Nombre,
            Cantidad = producto.Cantidad,
            Estado = producto.Estado
        };

        await Send.OkAsync(response, ct);
    }
}
