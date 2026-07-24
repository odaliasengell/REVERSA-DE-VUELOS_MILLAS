using ApiVuelos.Models;
using Microsoft.EntityFrameworkCore;

namespace ApiVuelos.Data;

public sealed class VuelosDbContext(DbContextOptions<VuelosDbContext> options) : DbContext(options)
{
    public DbSet<Vuelo> Vuelos => Set<Vuelo>();
    public DbSet<Reserva> Reservas => Set<Reserva>();
    public DbSet<MensajePendiente> MensajesPendientes => Set<MensajePendiente>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Vuelo>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.Codigo).IsUnique();
            entity.Property(x => x.Codigo).HasMaxLength(12);
            entity.Property(x => x.Origen).HasMaxLength(100);
            entity.Property(x => x.Destino).HasMaxLength(100);
            entity.Property(x => x.PrecioBase).HasPrecision(18, 2);
        });
        modelBuilder.Entity<Reserva>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.CodigoReserva).IsUnique();
            entity.HasIndex(x => new { x.VueloId, x.Asiento }).IsUnique();
            entity.Property(x => x.CodigoReserva).HasMaxLength(10);
            entity.Property(x => x.EmailCliente).HasMaxLength(200);
            entity.Property(x => x.TotalPagado).HasPrecision(18, 2);
            entity.Property(x => x.Estado).HasConversion<string>().HasMaxLength(30);
            entity.HasOne(x => x.Vuelo).WithMany(x => x.Reservas).HasForeignKey(x => x.VueloId);
        });
        modelBuilder.Entity<MensajePendiente>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.Estado, x.CreadoEn });
            entity.Property(x => x.Estado).HasConversion<string>().HasMaxLength(30);
            entity.Property(x => x.Contenido).HasColumnType("text");
        });
    }
}
