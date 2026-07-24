using ApiFidelizacion.Models;
using ApiVuelos.Services;
using VuelosMillasResilientes.Contracts;

namespace VuelosMillasResilientes.Tests;

public sealed class ReglasTests
{
    [Theory]
    [InlineData("Economy", 1000)]
    [InlineData("Business", 1500)]
    [InlineData("First", 2000)]
    public void CalculaMillasSegunClase(string clase, int esperadas)
    {
        Assert.Equal(esperadas, MilesRules.Calcular(1000, clase));
    }

    [Theory]
    [InlineData(0, NivelVip.Bronze)]
    [InlineData(5000, NivelVip.Silver)]
    [InlineData(15000, NivelVip.Gold)]
    [InlineData(30000, NivelVip.Platinum)]
    public void DeterminaNivelVip(int millas, NivelVip esperado)
    {
        Assert.Equal(esperado, MilesRules.Nivel(millas));
    }

    [Fact]
    public void EventoConDistanciaNegativaEsInvalido()
    {
        var evento = EventoValido() with { DistanciaMillas = -50 };
        Assert.Equal("La distancia debe ser positiva.", MilesRules.Validar(evento));
    }

    [Fact]
    public void EventoValidoEsAceptado()
    {
        Assert.Null(MilesRules.Validar(EventoValido()));
    }

    [Fact]
    public void AsignaPrimerAsientoLibre()
    {
        Assert.Equal("1C", ReservaRules.SiguienteAsiento(12, ["1A", "1B"]));
    }

    [Theory]
    [InlineData("1A", 108, "First")]
    [InlineData("3A", 108, "Business")]
    [InlineData("7A", 108, "Economy")]
    public void SeparaAsientosPorClase(string asiento, int total, string clase)
    {
        Assert.Equal(clase, ReservaRules.ClaseAsiento(asiento, total));
    }

    [Fact]
    public void AsignaAsientoDentroDeLaClaseSolicitada()
    {
        Assert.Equal("7A", ReservaRules.SiguienteAsiento(108, [], "Economy"));
    }

    [Theory]
    [InlineData("1A", 6, true)]
    [InlineData("2A", 6, false)]
    [InlineData("0A", 60, false)]
    [InlineData("3Z", 60, false)]
    public void ValidaAsientos(string asiento, int total, bool esperado)
    {
        Assert.Equal(esperado, ReservaRules.AsientoValido(asiento, total));
    }

    private static ReservaConfirmadaEvento EventoValido() => new(Guid.NewGuid(), Guid.NewGuid(),
        "ABC1234", "EC201", "Quito", "Guayaquil", DateTimeOffset.UtcNow.AddDays(1),
        "ana@example.com", "Ana Torres", "ana@example.com", 500, "Economy", 120,
        DateTimeOffset.UtcNow);
}
