using VuelosMillasResilientes.Contracts;

namespace ApiVuelos.Models;

public sealed class Vuelo
{
    public Guid Id { get; set; }
    public required string Codigo { get; set; }
    public required string Origen { get; set; }
    public required string Destino { get; set; }
    public DateTimeOffset FechaSalida { get; set; }
    public DateTimeOffset FechaLlegada { get; set; }
    public decimal PrecioBase { get; set; }
    public int DistanciaMillas { get; set; }
    public int AsientosDisponibles { get; set; }
    public int AsientosTotales { get; set; }
    public List<Reserva> Reservas { get; set; } = [];

    public VueloDto ToDto() => new(Id, Codigo, Origen, Destino, FechaSalida, FechaLlegada,
        PrecioBase, DistanciaMillas, AsientosDisponibles, AsientosTotales);

    public static Vuelo Crear(string codigo, string origen, string destino, DateTimeOffset salida,
        int duracionMinutos, int distancia, int asientos, decimal precio) => new()
    {
        Id = Guid.NewGuid(), Codigo = codigo, Origen = origen, Destino = destino,
        FechaSalida = salida, FechaLlegada = salida.AddMinutes(duracionMinutos),
        DistanciaMillas = distancia, AsientosTotales = asientos,
        AsientosDisponibles = asientos, PrecioBase = precio
    };
}

public enum EstadoReserva { Confirmada, Cancelada }

public sealed class Reserva
{
    public Guid Id { get; set; }
    public Guid VueloId { get; set; }
    public required Vuelo Vuelo { get; set; }
    public required string CodigoReserva { get; set; }
    public required string NombreCliente { get; set; }
    public required string EmailCliente { get; set; }
    public required string Documento { get; set; }
    public required string Clase { get; set; }
    public required string Asiento { get; set; }
    public decimal TotalPagado { get; set; }
    public EstadoReserva Estado { get; set; }
    public DateTimeOffset CreadaEn { get; set; }

    public ReservaDto ToDto() => new(Id, CodigoReserva, Vuelo.Codigo, Vuelo.Origen, Vuelo.Destino,
        Vuelo.FechaSalida, NombreCliente, EmailCliente, Documento, Clase, Asiento,
        TotalPagado, Estado.ToString(), CreadaEn);
}
