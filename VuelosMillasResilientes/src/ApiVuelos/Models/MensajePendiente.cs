using System.Text.Json;
using VuelosMillasResilientes.Contracts;

namespace ApiVuelos.Models;

public enum EstadoMensaje { Pendiente, Enviado }

public sealed class MensajePendiente
{
    public Guid Id { get; set; }
    public required string Tipo { get; set; }
    public required string Contenido { get; set; }
    public DateTimeOffset CreadoEn { get; set; }
    public DateTimeOffset? EnviadoEn { get; set; }
    public int Intentos { get; set; }
    public EstadoMensaje Estado { get; set; }
    public string? UltimoError { get; set; }

    public static MensajePendiente Crear(Guid id, ReservaConfirmadaEvento evento, DateTimeOffset fecha) => new()
    {
        Id = id, Tipo = nameof(ReservaConfirmadaEvento), Contenido = JsonSerializer.Serialize(evento),
        CreadoEn = fecha, Estado = EstadoMensaje.Pendiente
    };

    public MensajePendienteDto ToDto() => new(Id, Tipo, CreadoEn, EnviadoEn, Intentos,
        Estado.ToString(), UltimoError);
}
