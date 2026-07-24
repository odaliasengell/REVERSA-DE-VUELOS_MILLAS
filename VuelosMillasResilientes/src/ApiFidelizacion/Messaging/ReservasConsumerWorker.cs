using System.Text.Json;
using ApiFidelizacion.Data;
using ApiFidelizacion.Models;
using Azure.Messaging.ServiceBus;
using Microsoft.EntityFrameworkCore;
using VuelosMillasResilientes.Contracts;

namespace ApiFidelizacion.Messaging;

public sealed class ReservasConsumerWorker(
    ServiceBusClient client,
    IDbContextFactory<FidelizacionDbContext> factory,
    ILogger<ReservasConsumerWorker> logger) : BackgroundService
{
    private ServiceBusProcessor? _processor;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _processor = client.CreateProcessor(BrokerConfig.ColaReservasConfirmadas, new ServiceBusProcessorOptions
        {
            AutoCompleteMessages = false, MaxConcurrentCalls = 1, PrefetchCount = 0,
            MaxAutoLockRenewalDuration = TimeSpan.FromMinutes(2)
        });
        _processor.ProcessMessageAsync += ProcesarAsync;
        _processor.ProcessErrorAsync += ErrorAsync;
        await _processor.StartProcessingAsync(stoppingToken);
        try { await Task.Delay(Timeout.Infinite, stoppingToken); }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    private async Task ProcesarAsync(ProcessMessageEventArgs args)
    {
        ReservaConfirmadaEvento? evento;
        try { evento = args.Message.Body.ToObjectFromJson<ReservaConfirmadaEvento>(); }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            await args.DeadLetterMessageAsync(args.Message, "JSON_CORRUPTO", ex.Message);
            return;
        }

        var error = MilesRules.Validar(evento);
        if (error is not null)
        {
            await args.DeadLetterMessageAsync(args.Message, "DATOS_INVALIDOS", error);
            logger.LogWarning("Evento {MessageId} enviado a DLQ: {Error}", args.Message.MessageId, error);
            return;
        }

        await using var db = await factory.CreateDbContextAsync(args.CancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, args.CancellationToken);
        if (await db.EventosProcesados.AnyAsync(x => x.EventoId == evento!.EventoId, args.CancellationToken))
        {
            await tx.CommitAsync(args.CancellationToken);
            await args.CompleteMessageAsync(args.Message);
            return;
        }

        var clienteId = evento!.ClienteId.Trim().ToLowerInvariant();
        var cuenta = await db.Cuentas
            .SingleOrDefaultAsync(x => x.ClienteId == clienteId, args.CancellationToken);
        if (cuenta is null)
        {
            cuenta = new CuentaMillas
            {
                Id = Guid.NewGuid(), ClienteId = clienteId, Nombre = evento.NombreCliente.Trim(),
                Email = evento.EmailCliente.Trim().ToLowerInvariant(), NivelVip = NivelVip.Bronze,
                ActualizadaEn = DateTimeOffset.UtcNow
            };
            db.Cuentas.Add(cuenta);
        }

        var multiplicador = MilesRules.Multiplicador(evento.Clase);
        var otorgadas = MilesRules.Calcular(evento.DistanciaMillas, evento.Clase);
        cuenta.Nombre = evento.NombreCliente.Trim();
        cuenta.MillasDisponibles += otorgadas;
        cuenta.MillasHistoricas += otorgadas;
        cuenta.NivelVip = MilesRules.Nivel(cuenta.MillasHistoricas);
        cuenta.ActualizadaEn = DateTimeOffset.UtcNow;
        db.Movimientos.Add(new MovimientoMillas
        {
            Id = Guid.NewGuid(), Cuenta = cuenta, CuentaMillasId = cuenta.Id,
            EventoId = evento.EventoId, ReservaId = evento.ReservaId,
            CodigoReserva = evento.CodigoReserva, CodigoVuelo = evento.CodigoVuelo,
            Ruta = $"{evento.Origen} → {evento.Destino}", Clase = evento.Clase,
            MillasBase = evento.DistanciaMillas, Multiplicador = multiplicador,
            MillasOtorgadas = otorgadas, CreadoEn = DateTimeOffset.UtcNow
        });
        db.EventosProcesados.Add(new EventoProcesado { EventoId = evento.EventoId, ProcesadoEn = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync(args.CancellationToken);
        await tx.CommitAsync(args.CancellationToken);
        await args.CompleteMessageAsync(args.Message);
        logger.LogInformation("Se otorgaron {Millas} millas a {Cliente}.", otorgadas, cuenta.Email);
    }

    private Task ErrorAsync(ProcessErrorEventArgs args)
    {
        logger.LogError(args.Exception, "Error del consumidor en {EntityPath}.", args.EntityPath);
        return Task.CompletedTask;
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_processor is not null)
        {
            await _processor.StopProcessingAsync(cancellationToken);
            await _processor.DisposeAsync();
        }
        await base.StopAsync(cancellationToken);
    }
}
