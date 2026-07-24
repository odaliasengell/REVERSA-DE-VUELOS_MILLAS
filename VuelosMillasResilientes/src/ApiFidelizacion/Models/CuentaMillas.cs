using VuelosMillasResilientes.Contracts;

namespace ApiFidelizacion.Models;

public enum NivelVip { Bronze, Silver, Gold, Platinum }

public sealed class CuentaMillas
{
    public Guid Id { get; set; }
    public required string ClienteId { get; set; }
    public required string Nombre { get; set; }
    public required string Email { get; set; }
    public int MillasDisponibles { get; set; }
    public int MillasHistoricas { get; set; }
    public NivelVip NivelVip { get; set; }
    public DateTimeOffset ActualizadaEn { get; set; }
    public List<MovimientoMillas> Movimientos { get; set; } = [];

    public CuentaMillasDto ToDto() => new(Id, ClienteId, Nombre, Email, MillasDisponibles,
        MillasHistoricas, NivelVip.ToString(), MilesRules.ParaSiguienteNivel(MillasHistoricas),
        ActualizadaEn, Movimientos.OrderByDescending(x => x.CreadoEn).Select(x => x.ToDto()).ToList());
}

public sealed class MovimientoMillas
{
    public Guid Id { get; set; }
    public Guid CuentaMillasId { get; set; }
    public required CuentaMillas Cuenta { get; set; }
    public Guid EventoId { get; set; }
    public Guid ReservaId { get; set; }
    public required string CodigoReserva { get; set; }
    public required string CodigoVuelo { get; set; }
    public required string Ruta { get; set; }
    public required string Clase { get; set; }
    public int MillasBase { get; set; }
    public decimal Multiplicador { get; set; }
    public int MillasOtorgadas { get; set; }
    public DateTimeOffset CreadoEn { get; set; }

    public MovimientoMillasDto ToDto() => new(Id, ReservaId, CodigoReserva, CodigoVuelo,
        Ruta, Clase, MillasBase, Multiplicador, MillasOtorgadas, CreadoEn);
}

public sealed class EventoProcesado
{
    public Guid EventoId { get; set; }
    public DateTimeOffset ProcesadoEn { get; set; }
}
