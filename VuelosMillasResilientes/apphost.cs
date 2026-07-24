#:package Aspire.Hosting.Azure.ServiceBus@13.4.6
#:package Aspire.Hosting.PostgreSQL@13.4.6
#:sdk Aspire.AppHost.Sdk@13.4.6

var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres")
    .WithDataVolume("vuelos-millas-postgres-data")
    .WithPgAdmin();
var vuelosDb = postgres.AddDatabase("vuelosdb");
var fidelizacionDb = postgres.AddDatabase("fidelizaciondb");

var serviceBus = builder.AddAzureServiceBus("servicebus").RunAsEmulator();
serviceBus.AddServiceBusQueue("reservas-confirmadas");

var apiVuelos = builder.AddProject("api-vuelos", "./src/ApiVuelos/ApiVuelos.csproj")
    .WithReference(vuelosDb).WithReference(serviceBus)
    .WaitFor(vuelosDb).WaitFor(serviceBus)
    .WithHttpHealthCheck("/health").WithExternalHttpEndpoints();

var apiFidelizacion = builder.AddProject("api-fidelizacion", "./src/ApiFidelizacion/ApiFidelizacion.csproj")
    .WithReference(fidelizacionDb).WithReference(serviceBus)
    .WaitFor(fidelizacionDb).WaitFor(serviceBus)
    .WithHttpHealthCheck("/health").WithExternalHttpEndpoints();

builder.AddProject("portal-reservas", "./src/PortalReservas/PortalReservas.csproj")
    .WithReference(apiVuelos)
    .WithEnvironment("ApiVuelos__BaseUrl", apiVuelos.GetEndpoint("http"))
    .WaitFor(apiVuelos).WithExternalHttpEndpoints();

builder.AddProject("panel-millas", "./src/PanelMillas/PanelMillas.csproj")
    .WithReference(apiFidelizacion)
    .WithEnvironment("ApiFidelizacion__BaseUrl", apiFidelizacion.GetEndpoint("http"))
    .WaitFor(apiFidelizacion).WithExternalHttpEndpoints();

builder.Build().Run();
