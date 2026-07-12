using System;

namespace Api.Facturacion.Entities;

public class ProductoProcesado
{
    public int Id { get; set; }
    public int ProductoId { get; set; }
    public required string NombreProducto { get; set; }
    public int Cantidad { get; set; }
    public DateTime FechaProcesado { get; set; }
}
