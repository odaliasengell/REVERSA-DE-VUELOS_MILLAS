using VuelosMillasResilientes.Contracts;

namespace ApiFidelizacion.Models;

public static class MilesRules
{
    public static string? Validar(ReservaConfirmadaEvento? evento)
    {
        if (evento is null) return "El mensaje no contiene una reserva.";
        if (evento.EventoId == Guid.Empty || evento.ReservaId == Guid.Empty) return "Los identificadores son obligatorios.";
        if (string.IsNullOrWhiteSpace(evento.CodigoReserva) || string.IsNullOrWhiteSpace(evento.CodigoVuelo)) return "Los códigos son obligatorios.";
        if (string.IsNullOrWhiteSpace(evento.EmailCliente) || !evento.EmailCliente.Contains('@')) return "El correo del cliente no es válido.";
        if (evento.DistanciaMillas <= 0) return "La distancia debe ser positiva.";
        if (Multiplicador(evento.Clase) == 0) return "La clase de vuelo no es válida.";
        if (evento.TotalPagado <= 0) return "El total pagado debe ser positivo.";
        return null;
    }

    public static decimal Multiplicador(string clase) => clase switch
    {
        "Economy" => 1m, "Business" => 1.5m, "First" => 2m, _ => 0m
    };

    public static int Calcular(int distancia, string clase) =>
        (int)decimal.Round(distancia * Multiplicador(clase), 0, MidpointRounding.AwayFromZero);

    public static NivelVip Nivel(int historicas) => historicas switch
    {
        >= 30_000 => NivelVip.Platinum,
        >= 15_000 => NivelVip.Gold,
        >= 5_000 => NivelVip.Silver,
        _ => NivelVip.Bronze
    };

    public static int ParaSiguienteNivel(int historicas) => historicas switch
    {
        < 5_000 => 5_000 - historicas,
        < 15_000 => 15_000 - historicas,
        < 30_000 => 30_000 - historicas,
        _ => 0
    };
}
