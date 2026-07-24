namespace VuelosMillasResilientes.Contracts;

public sealed record ReservaConfirmadaEvento(
    Guid EventoId,
    Guid ReservaId,
    string CodigoReserva,
    string CodigoVuelo,
    string Origen,
    string Destino,
    DateTimeOffset FechaVuelo,
    string ClienteId,
    string NombreCliente,
    string EmailCliente,
    int DistanciaMillas,
    string Clase,
    decimal TotalPagado,
    DateTimeOffset ConfirmadaEn);

public sealed record VueloDto(
    Guid Id,
    string Codigo,
    string Origen,
    string Destino,
    DateTimeOffset FechaSalida,
    DateTimeOffset FechaLlegada,
    decimal PrecioBase,
    int DistanciaMillas,
    int AsientosDisponibles,
    int AsientosTotales);

public sealed record AsientoVueloDto(
    string Codigo,
    string Clase,
    bool Ocupado);

public sealed record MapaAsientosDto(
    Guid VueloId,
    string CodigoVuelo,
    int AsientosTotales,
    IReadOnlyList<AsientoVueloDto> Asientos);

public sealed record CrearReservaRequest(
    Guid VueloId,
    string NombreCliente,
    string EmailCliente,
    string Documento,
    string Clase,
    string? Asiento);

public sealed record ReservaDto(
    Guid Id,
    string CodigoReserva,
    string CodigoVuelo,
    string Origen,
    string Destino,
    DateTimeOffset FechaVuelo,
    string NombreCliente,
    string EmailCliente,
    string Documento,
    string Clase,
    string Asiento,
    decimal TotalPagado,
    string Estado,
    DateTimeOffset CreadaEn);

public sealed record MensajePendienteDto(
    Guid Id,
    string Tipo,
    DateTimeOffset CreadoEn,
    DateTimeOffset? EnviadoEn,
    int Intentos,
    string Estado,
    string? UltimoError);

public sealed record CuentaMillasDto(
    Guid Id,
    string ClienteId,
    string Nombre,
    string Email,
    int MillasDisponibles,
    int MillasHistoricas,
    string NivelVip,
    int MillasParaSiguienteNivel,
    DateTimeOffset ActualizadaEn,
    IReadOnlyList<MovimientoMillasDto> Movimientos);

public sealed record MovimientoMillasDto(
    Guid Id,
    Guid ReservaId,
    string CodigoReserva,
    string CodigoVuelo,
    string Ruta,
    string Clase,
    int MillasBase,
    decimal Multiplicador,
    int MillasOtorgadas,
    DateTimeOffset CreadoEn);
