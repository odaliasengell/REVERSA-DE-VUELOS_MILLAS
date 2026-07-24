using ApiVuelos.Data;
using ApiVuelos.Messaging;
using ApiVuelos.Models;
using ApiVuelos.Services;
using Azure.Messaging.ServiceBus;
using Microsoft.EntityFrameworkCore;
using VuelosMillasResilientes.Contracts;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

var database = builder.Configuration.GetConnectionString("vuelosdb")
    ?? throw new InvalidOperationException("Falta ConnectionStrings:vuelosdb.");
var broker = builder.Configuration.GetConnectionString("servicebus")
    ?? throw new InvalidOperationException("Falta ConnectionStrings:servicebus.");

builder.Services.AddDbContextFactory<VuelosDbContext>(options => options.UseNpgsql(database));
builder.Services.AddSingleton(_ => new ServiceBusClient(broker, new ServiceBusClientOptions
{
    RetryOptions = new ServiceBusRetryOptions
    {
        MaxRetries = 1,
        Delay = TimeSpan.FromSeconds(1),
        MaxDelay = TimeSpan.FromSeconds(2),
        TryTimeout = TimeSpan.FromSeconds(4)
    }
}));
builder.Services.AddSingleton(sp => sp.GetRequiredService<ServiceBusClient>()
    .CreateSender(BrokerConfig.ColaReservasConfirmadas));
builder.Services.AddHostedService<OutboxPublisherWorker>();

var app = builder.Build();
await InicializarBaseAsync(app);
app.MapDefaultEndpoints();

app.MapGet("/api/vuelos", async (string? origen, string? destino,
    IDbContextFactory<VuelosDbContext> factory, CancellationToken ct) =>
{
    await using var db = await factory.CreateDbContextAsync(ct);
    var query = db.Vuelos.AsNoTracking().Where(x => x.FechaSalida > DateTimeOffset.UtcNow);
    if (!string.IsNullOrWhiteSpace(origen)) query = query.Where(x => x.Origen.ToLower().Contains(origen.ToLower()));
    if (!string.IsNullOrWhiteSpace(destino)) query = query.Where(x => x.Destino.ToLower().Contains(destino.ToLower()));
    var vuelos = await query.OrderBy(x => x.FechaSalida).ToListAsync(ct);
    return Results.Ok(vuelos.Select(x => x.ToDto()));
});

app.MapGet("/api/vuelos/{id:guid}/asientos", async (Guid id,
    IDbContextFactory<VuelosDbContext> factory, CancellationToken ct) =>
{
    await using var db = await factory.CreateDbContextAsync(ct);
    var vuelo = await db.Vuelos.AsNoTracking().Include(x => x.Reservas)
        .SingleOrDefaultAsync(x => x.Id == id, ct);
    if (vuelo is null) return Results.NotFound(new { mensaje = "El vuelo no existe." });

    var ocupados = vuelo.Reservas
        .Where(x => x.Estado == EstadoReserva.Confirmada)
        .Select(x => x.Asiento);
    var mapa = ReservaRules.CrearMapa(vuelo.AsientosTotales, ocupados);
    return Results.Ok(new MapaAsientosDto(vuelo.Id, vuelo.Codigo, vuelo.AsientosTotales, mapa));
});

app.MapGet("/api/reservas", async (string? email, IDbContextFactory<VuelosDbContext> factory, CancellationToken ct) =>
{
    await using var db = await factory.CreateDbContextAsync(ct);
    var query = db.Reservas.AsNoTracking().Include(x => x.Vuelo).AsQueryable();
    if (!string.IsNullOrWhiteSpace(email)) query = query.Where(x => x.EmailCliente == email.Trim().ToLower());
    var reservas = await query.OrderByDescending(x => x.CreadaEn).ToListAsync(ct);
    return Results.Ok(reservas.Select(x => x.ToDto()));
});

app.MapPost("/api/reservas", async (CrearReservaRequest request,
    IDbContextFactory<VuelosDbContext> factory, CancellationToken ct) =>
{
    var error = ReservaRules.Validar(request);
    if (error is not null) return Results.BadRequest(new { mensaje = error });

    await using var db = await factory.CreateDbContextAsync(ct);
    await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
    var vuelo = await db.Vuelos.Include(x => x.Reservas).SingleOrDefaultAsync(x => x.Id == request.VueloId, ct);
    if (vuelo is null) return Results.NotFound(new { mensaje = "El vuelo no existe." });
    if (vuelo.FechaSalida <= DateTimeOffset.UtcNow) return Results.Conflict(new { mensaje = "El vuelo ya salió." });
    if (vuelo.AsientosDisponibles <= 0) return Results.Conflict(new { mensaje = "El vuelo está lleno." });

    var clase = ReservaRules.NormalizarClase(request.Clase);
    string asiento;
    try
    {
        asiento = string.IsNullOrWhiteSpace(request.Asiento)
            ? ReservaRules.SiguienteAsiento(vuelo.AsientosTotales, vuelo.Reservas.Select(x => x.Asiento), clase)
            : request.Asiento.Trim().ToUpperInvariant();
    }
    catch (InvalidOperationException ex)
    {
        return Results.Conflict(new { mensaje = ex.Message });
    }
    if (!ReservaRules.AsientoValido(asiento, vuelo.AsientosTotales))
        return Results.BadRequest(new { mensaje = "El asiento solicitado no existe." });
    var claseAsiento = ReservaRules.ClaseAsiento(asiento, vuelo.AsientosTotales);
    if (claseAsiento != clase)
        return Results.BadRequest(new { mensaje = $"El asiento {asiento} pertenece a clase {claseAsiento}." });
    if (vuelo.Reservas.Any(x => x.Asiento == asiento))
        return Results.Conflict(new { mensaje = "El asiento ya está ocupado." });

    var ahora = DateTimeOffset.UtcNow;
    var reservaId = Guid.NewGuid();
    var eventoId = Guid.NewGuid();
    var total = decimal.Round(vuelo.PrecioBase * ReservaRules.MultiplicadorPrecio(clase), 2);
    var reserva = new Reserva
    {
        Id = reservaId,
        VueloId = vuelo.Id,
        CodigoReserva = ReservaRules.CrearCodigo(),
        NombreCliente = request.NombreCliente.Trim(),
        EmailCliente = request.EmailCliente.Trim().ToLowerInvariant(),
        Documento = request.Documento.Trim(),
        Clase = clase,
        Asiento = asiento,
        TotalPagado = total,
        Estado = EstadoReserva.Confirmada,
        CreadaEn = ahora,
        Vuelo = vuelo
    };
    vuelo.AsientosDisponibles--;
    db.Reservas.Add(reserva);

    var evento = new ReservaConfirmadaEvento(eventoId, reservaId, reserva.CodigoReserva,
        vuelo.Codigo, vuelo.Origen, vuelo.Destino, vuelo.FechaSalida, reserva.EmailCliente,
        reserva.NombreCliente, reserva.EmailCliente, vuelo.DistanciaMillas, clase, total, ahora);
    db.MensajesPendientes.Add(MensajePendiente.Crear(eventoId, evento, ahora));

    await db.SaveChangesAsync(ct);
    await tx.CommitAsync(ct);
    return Results.Created($"/api/reservas/{reserva.Id}", reserva.ToDto());
});

app.MapGet("/api/mensajes-pendientes", async (IDbContextFactory<VuelosDbContext> factory, CancellationToken ct) =>
{
    await using var db = await factory.CreateDbContextAsync(ct);
    var mensajes = await db.MensajesPendientes.AsNoTracking().OrderBy(x => x.CreadoEn).ThenBy(x => x.Id).ToListAsync(ct);
    return Results.Ok(mensajes.Select(x => x.ToDto()));
});

app.MapPost("/api/demo/evento-invalido", async (IDbContextFactory<VuelosDbContext> factory, CancellationToken ct) =>
{
    await using var db = await factory.CreateDbContextAsync(ct);
    var id = Guid.NewGuid();
    var evento = new ReservaConfirmadaEvento(id, Guid.NewGuid(), "INV-DLQ", "XX000",
        "Origen", "Destino", DateTimeOffset.UtcNow, "correo-invalido", "Prueba DLQ",
        "correo-invalido", -500, "ClaseDesconocida", -10, DateTimeOffset.UtcNow);
    db.MensajesPendientes.Add(MensajePendiente.Crear(id, evento, DateTimeOffset.UtcNow));
    await db.SaveChangesAsync(ct);
    return Results.Accepted(value: new { mensaje = "Evento inválido guardado en Outbox para probar la DLQ.", id });
});

app.Run();

static async Task InicializarBaseAsync(WebApplication app)
{
    await using var scope = app.Services.CreateAsyncScope();
    var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<VuelosDbContext>>();
    await using var db = await factory.CreateDbContextAsync();
    await db.Database.EnsureCreatedAsync();
    if (await db.Vuelos.AnyAsync()) return;

    var baseDate = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero).AddDays(2).AddHours(13);
    db.Vuelos.AddRange(
        Vuelo.Crear("EC201", "Quito (UIO)", "Guayaquil (GYE)", baseDate, 55, 175, 60, 85),
        Vuelo.Crear("EC305", "Guayaquil (GYE)", "Cuenca (CUE)", baseDate.AddHours(2), 50, 100, 48, 78),
        Vuelo.Crear("EC410", "Quito (UIO)", "Lima (LIM)", baseDate.AddDays(1), 120, 825, 72, 210),
        Vuelo.Crear("EC522", "Guayaquil (GYE)", "Bogotá (BOG)", baseDate.AddDays(1).AddHours(3), 110, 620, 72, 195),
        Vuelo.Crear("EC707", "Quito (UIO)", "Miami (MIA)", baseDate.AddDays(2), 245, 1800, 96, 420),
        Vuelo.Crear("EC815", "Guayaquil (GYE)", "Buenos Aires (EZE)", baseDate.AddDays(3), 290, 2700, 108, 515));
    await db.SaveChangesAsync();
}

public partial class Program;
