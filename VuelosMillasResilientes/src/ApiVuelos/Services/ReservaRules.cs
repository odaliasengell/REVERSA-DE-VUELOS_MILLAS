using System.Security.Cryptography;
using VuelosMillasResilientes.Contracts;

namespace ApiVuelos.Services;

public static class ReservaRules
{
    public static string? Validar(CrearReservaRequest request)
    {
        if (request.VueloId == Guid.Empty) return "El vuelo es obligatorio.";
        if (string.IsNullOrWhiteSpace(request.NombreCliente)) return "El nombre es obligatorio.";
        if (string.IsNullOrWhiteSpace(request.EmailCliente) || !request.EmailCliente.Contains('@')) return "El correo no es válido.";
        if (string.IsNullOrWhiteSpace(request.Documento)) return "El documento es obligatorio.";
        if (NormalizarClase(request.Clase) == "Invalida") return "La clase debe ser Economy, Business o First.";
        return null;
    }

    public static string NormalizarClase(string clase) => clase.Trim().ToLowerInvariant() switch
    {
        "economy" or "económica" or "economica" => "Economy",
        "business" or "ejecutiva" => "Business",
        "first" or "primera" => "First",
        _ => "Invalida"
    };

    public static decimal MultiplicadorPrecio(string clase) => clase switch
    {
        "Business" => 1.65m, "First" => 2.35m, _ => 1m
    };

    public static bool AsientoValido(string asiento, int total)
    {
        if (asiento.Length is < 2 or > 4) return false;
        var letra = asiento[^1];
        if (letra is < 'A' or > 'F') return false;
        return int.TryParse(asiento[..^1], out var fila) && fila >= 1 && ((fila - 1) * 6 + (letra - 'A') + 1) <= total;
    }

    public static string ClaseAsiento(string asiento, int total)
    {
        if (!AsientoValido(asiento, total)) return "Invalida";
        var filas = (total + 5) / 6;
        var fila = int.Parse(asiento[..^1]);
        var filasFirst = Math.Max(1, filas / 8);
        var filasBusiness = Math.Min(Math.Max(1, filas / 4), Math.Max(0, filas - filasFirst - 1));

        if (fila <= filasFirst) return "First";
        if (fila <= filasFirst + filasBusiness) return "Business";
        return "Economy";
    }

    public static IReadOnlyList<AsientoVueloDto> CrearMapa(int total, IEnumerable<string> ocupados)
    {
        var usados = ocupados.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Enumerable.Range(0, total)
            .Select(i => $"{i / 6 + 1}{(char)('A' + i % 6)}")
            .Select(codigo => new AsientoVueloDto(codigo, ClaseAsiento(codigo, total), usados.Contains(codigo)))
            .ToList();
    }

    public static string SiguienteAsiento(int total, IEnumerable<string> ocupados, string? clase = null)
    {
        var usados = ocupados.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var claseNormalizada = clase is null ? null : NormalizarClase(clase);
        for (var i = 0; i < total; i++)
        {
            var asiento = $"{i / 6 + 1}{(char)('A' + i % 6)}";
            if (claseNormalizada is not null && ClaseAsiento(asiento, total) != claseNormalizada) continue;
            if (!usados.Contains(asiento)) return asiento;
        }
        throw new InvalidOperationException(claseNormalizada is null
            ? "No quedan asientos."
            : $"No quedan asientos disponibles en clase {claseNormalizada}.");
    }

    public static string CrearCodigo()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        return new string(RandomNumberGenerator.GetBytes(7).Select(x => chars[x % chars.Length]).ToArray());
    }
}
