using Microsoft.EntityFrameworkCore;
using Api.Ordenes.Entities;

namespace Api.Ordenes.Data;

public class OrdersDbContext : DbContext
{
    public OrdersDbContext(DbContextOptions<OrdersDbContext> options) : base(options)
    {
    }

    public DbSet<Producto> Productos => Set<Producto>();
}
