var builder = DistributedApplication.CreateBuilder(args);

var postges = builder
    .AddPostgres("postgres")
    .WithLifetime(ContainerLifetime.Persistent)
    .WithPgAdmin(o => o.WithHostPort(5555).WithLifetime(ContainerLifetime.Persistent));

var bsOrdenes = postges.AddDatabase("bdodenes");
var bsFacturaciones = postges.AddDatabase("bdfacturaciones");


builder
    .AddProject<Projects.Api_Facturacion>("api-facturacion")
    .WithReference(bsFacturaciones)
    .WaitFor(bsFacturaciones)
    .WithExternalHttpEndpoints();

builder
    .AddProject<Projects.Api_Ordenes>("api-ordenes")
    .WithReference(bsOrdenes)
    .WaitFor(bsOrdenes)
    .WithExternalHttpEndpoints();

    
builder.Build().Run();
