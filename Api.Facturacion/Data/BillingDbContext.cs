using Microsoft.EntityFrameworkCore;
using Api.Facturacion.Entities;

namespace Api.Facturacion.Data;

public class BillingDbContext : DbContext
{
    public BillingDbContext(DbContextOptions<BillingDbContext> options) : base(options)
    {
    }

    public DbSet<ProductoProcesado> ProductosProcesados => Set<ProductoProcesado>();
}
