using ApiVuelos.Data;
using ApiVuelos.Models;
using Azure.Messaging.ServiceBus;
using Microsoft.EntityFrameworkCore;

namespace ApiVuelos.Services;

public sealed class OutboxPublisherWorker(
    IDbContextFactory<VuelosDbContext> factory,
    ServiceBusSender sender,
    ILogger<OutboxPublisherWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await PublicarLoteAsync(stoppingToken);
            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }

    private async Task PublicarLoteAsync(CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var mensajes = await db.MensajesPendientes
            .Where(x => x.Estado == EstadoMensaje.Pendiente)
            .OrderBy(x => x.CreadoEn).ThenBy(x => x.Id).Take(20).ToListAsync(ct);

        foreach (var mensaje in mensajes)
        {
            try
            {
                mensaje.Intentos++;
                var brokerMessage = new ServiceBusMessage(mensaje.Contenido)
                {
                    MessageId = mensaje.Id.ToString(),
                    Subject = mensaje.Tipo,
                    ContentType = "application/json"
                };
                await sender.SendMessageAsync(brokerMessage, ct);
                mensaje.Estado = EstadoMensaje.Enviado;
                mensaje.EnviadoEn = DateTimeOffset.UtcNow;
                mensaje.UltimoError = null;
                await db.SaveChangesAsync(ct);
                logger.LogInformation("Evento {EventoId} publicado después de {Intentos} intento(s).", mensaje.Id, mensaje.Intentos);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                mensaje.UltimoError = ex.Message.Length > 900 ? ex.Message[..900] : ex.Message;
                await db.SaveChangesAsync(ct);
                logger.LogWarning("Broker no disponible; evento {EventoId} permanece en Outbox.", mensaje.Id);
                break;
            }
        }
    }
}
