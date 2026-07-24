using ApiFidelizacion.Models;
using Microsoft.EntityFrameworkCore;

namespace ApiFidelizacion.Data;

public sealed class FidelizacionDbContext(DbContextOptions<FidelizacionDbContext> options) : DbContext(options)
{
    public DbSet<CuentaMillas> Cuentas => Set<CuentaMillas>();
    public DbSet<MovimientoMillas> Movimientos => Set<MovimientoMillas>();
    public DbSet<EventoProcesado> EventosProcesados => Set<EventoProcesado>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CuentaMillas>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.ClienteId).IsUnique();
            entity.HasIndex(x => x.Email).IsUnique();
            entity.Property(x => x.NivelVip).HasConversion<string>().HasMaxLength(30);
        });
        modelBuilder.Entity<MovimientoMillas>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.EventoId).IsUnique();
            entity.HasIndex(x => x.ReservaId).IsUnique();
            entity.Property(x => x.Multiplicador).HasPrecision(5, 2);
            entity.HasOne(x => x.Cuenta).WithMany(x => x.Movimientos).HasForeignKey(x => x.CuentaMillasId);
        });
        modelBuilder.Entity<EventoProcesado>().HasKey(x => x.EventoId);
    }
}
