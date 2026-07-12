var builder = DistributedApplication.CreateBuilder(args);

var postges = builder
    .AddPostgres("postgres")
    .WithLifetime(ContainerLifetime.Persistent)
    .WithPgAdmin(o => o.WithHostPort(5555).WithLifetime(ContainerLifetime.Persistent));

var bsOrdenes = postges.AddDatabase("bdodenes");
var bsFacturaciones = postges.AddDatabase("bdfacturaciones");

// Add Azure Service Bus running as emulator
var serviceBus = builder.AddAzureServiceBus("messaging")
    .RunAsEmulator(emulator => emulator.WithLifetime(ContainerLifetime.Persistent));

// Define the queues in the Service Bus namespace (so the emulator provisions them on startup)
serviceBus.AddServiceBusQueue("productos-registrados");
serviceBus.AddServiceBusQueue("productos-procesados");

// Add the Service Bus Web UI explorer (viewer) connected to our emulator
builder.AddAsbEmulatorUi("asb-ui", serviceBus);

builder
    .AddProject<Projects.Api_Facturacion>("api-facturacion")
    .WithReference(bsFacturaciones)
    .WaitFor(bsFacturaciones)
    .WithReference(serviceBus)
    .WaitFor(serviceBus)
    .WithExternalHttpEndpoints();

builder
    .AddProject<Projects.Api_Ordenes>("api-ordenes")
    .WithReference(bsOrdenes)
    .WaitFor(bsOrdenes)
    .WithReference(serviceBus)
    .WaitFor(serviceBus)
    .WithExternalHttpEndpoints();

    
builder.Build().Run();
