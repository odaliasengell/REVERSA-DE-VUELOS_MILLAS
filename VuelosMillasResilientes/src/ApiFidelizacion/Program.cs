using ApiFidelizacion.Data;
using ApiFidelizacion.Messaging;
using ApiFidelizacion.Models;
using Azure.Messaging.ServiceBus;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

var database = builder.Configuration.GetConnectionString("fidelizaciondb")
    ?? throw new InvalidOperationException("Falta ConnectionStrings:fidelizaciondb.");
var broker = builder.Configuration.GetConnectionString("servicebus")
    ?? throw new InvalidOperationException("Falta ConnectionStrings:servicebus.");

builder.Services.AddDbContextFactory<FidelizacionDbContext>(options => options.UseNpgsql(database));
builder.Services.AddSingleton(_ => new ServiceBusClient(broker, new ServiceBusClientOptions
{
    RetryOptions = new ServiceBusRetryOptions
    {
        MaxRetries = 2, Delay = TimeSpan.FromSeconds(1), MaxDelay = TimeSpan.FromSeconds(5),
        TryTimeout = TimeSpan.FromSeconds(8)
    }
}));
builder.Services.AddHostedService<ReservasConsumerWorker>();

var app = builder.Build();
await InicializarBaseAsync(app);
app.MapDefaultEndpoints();

app.MapGet("/api/clientes", async (IDbContextFactory<FidelizacionDbContext> factory, CancellationToken ct) =>
{
    await using var db = await factory.CreateDbContextAsync(ct);
    var cuentas = await db.Cuentas.AsNoTracking().Include(x => x.Movimientos)
        .OrderByDescending(x => x.MillasHistoricas).ToListAsync(ct);
    return Results.Ok(cuentas.Select(x => x.ToDto()));
});

app.MapGet("/api/clientes/{email}", async (string email, IDbContextFactory<FidelizacionDbContext> factory, CancellationToken ct) =>
{
    var normalizado = email.Trim().ToLowerInvariant();
    await using var db = await factory.CreateDbContextAsync(ct);
    var cuenta = await db.Cuentas.AsNoTracking().Include(x => x.Movimientos)
        .SingleOrDefaultAsync(x => x.Email == normalizado, ct);
    return cuenta is null ? Results.NotFound(new { mensaje = "Todavía no hay millas para este cliente." }) : Results.Ok(cuenta.ToDto());
});

app.MapGet("/api/dlq", async (ServiceBusClient client, CancellationToken ct) =>
{
    await using var receiver = client.CreateReceiver(BrokerConfig.ColaReservasConfirmadas,
        new ServiceBusReceiverOptions { SubQueue = SubQueue.DeadLetter });
    var mensajes = await receiver.PeekMessagesAsync(20, cancellationToken: ct);
    return Results.Ok(mensajes.Select(x => new
    {
        id = x.MessageId, razon = x.DeadLetterReason, detalle = x.DeadLetterErrorDescription,
        encoladoEn = x.EnqueuedTime
    }));
});

app.Run();

static async Task InicializarBaseAsync(WebApplication app)
{
    await using var scope = app.Services.CreateAsyncScope();
    var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<FidelizacionDbContext>>();
    await using var db = await factory.CreateDbContextAsync();
    await db.Database.EnsureCreatedAsync();
}

public partial class Program;
