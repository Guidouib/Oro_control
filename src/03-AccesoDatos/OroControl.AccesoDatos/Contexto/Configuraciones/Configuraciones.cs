using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OroControl.Entidades.Modelos;

namespace OroControl.AccesoDatos.Contexto.Configuraciones;

// Fluent API por entidad (§3). Nombres de tabla en singular, como el DDL de §8.

internal static class Autor
{
    /// <summary>FK opcional al usuario que registró la fila (IConUsuario.UsuarioId), sin propiedad de navegación.</summary>
    public static void Configurar<T>(EntityTypeBuilder<T> b) where T : class, IConUsuario
        => b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
}

internal sealed class UsuarioConfig : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> b)
    {
        b.ToTable("Usuario");
        b.Property(x => x.NombreUsuario).IsRequired().HasMaxLength(50);
        b.HasIndex(x => x.NombreUsuario).IsUnique().HasDatabaseName("UQ_Usuario_NombreUsuario");
        b.Property(x => x.NombreCompleto).IsRequired().HasMaxLength(150);
        b.Property(x => x.HashClave).IsRequired().HasMaxLength(200);
    }
}

internal sealed class CajaDiaConfig : IEntityTypeConfiguration<CajaDia>
{
    public void Configure(EntityTypeBuilder<CajaDia> b)
    {
        b.ToTable("CajaDia");
        b.HasIndex(x => x.Fecha).IsUnique().HasDatabaseName("UQ_CajaDia_Fecha");
        // Solo una caja abierta a la vez.
        b.HasIndex(x => x.Estado).IsUnique().HasFilter("Estado = 1").HasDatabaseName("UX_CajaDia_UnaAbierta");
        b.Property(x => x.Observacion).HasMaxLength(500);
        Autor.Configurar(b);
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioCierreId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ProveedorConfig : IEntityTypeConfiguration<Proveedor>
{
    public void Configure(EntityTypeBuilder<Proveedor> b)
    {
        b.ToTable("Proveedor");
        Autor.Configurar(b);
        b.Property(x => x.Nombre).IsRequired().HasMaxLength(150);
        b.HasIndex(x => x.Documento);
    }
}

internal sealed class CompradorConfig : IEntityTypeConfiguration<Comprador>
{
    public void Configure(EntityTypeBuilder<Comprador> b)
    {
        b.ToTable("Comprador");
        Autor.Configurar(b);
        b.Property(x => x.Codigo).IsRequired().HasMaxLength(40);
        b.HasIndex(x => x.Codigo).IsUnique();
        b.Property(x => x.Nombre).IsRequired().HasMaxLength(150);
    }
}

internal sealed class LoteConfig : IEntityTypeConfiguration<Lote>
{
    public void Configure(EntityTypeBuilder<Lote> b)
    {
        b.ToTable("Lote");
        Autor.Configurar(b);
        b.Property(x => x.Codigo).IsRequired().HasMaxLength(30);
        b.HasIndex(x => x.Codigo).IsUnique();
        b.HasIndex(x => x.Estado);
    }
}

internal sealed class CompraConfig : IEntityTypeConfiguration<Compra>
{
    public void Configure(EntityTypeBuilder<Compra> b)
    {
        b.ToTable("Compra");
        Autor.Configurar(b);
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioAnulacionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Lote).WithMany(l => l.Compras).HasForeignKey(x => x.LoteId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Proveedor).WithMany(p => p.Compras).HasForeignKey(x => x.ProveedorId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.Moneda).IsRequired().HasMaxLength(3);
        b.HasIndex(x => x.Fecha);
    }
}

internal sealed class VentaConfig : IEntityTypeConfiguration<Venta>
{
    public void Configure(EntityTypeBuilder<Venta> b)
    {
        b.ToTable("Venta");
        Autor.Configurar(b);
        b.HasOne(x => x.Lote).WithMany(l => l.Ventas).HasForeignKey(x => x.LoteId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Comprador).WithMany().HasForeignKey(x => x.CompradorId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.Moneda).IsRequired().HasMaxLength(3);
    }
}

internal sealed class GastoConfig : IEntityTypeConfiguration<Gasto>
{
    public void Configure(EntityTypeBuilder<Gasto> b)
    {
        b.ToTable("Gasto");
        Autor.Configurar(b);
        b.HasOne(x => x.Lote).WithMany(l => l.Gastos).HasForeignKey(x => x.LoteId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.Moneda).IsRequired().HasMaxLength(3);
    }
}

internal sealed class CajaMovimientoConfig : IEntityTypeConfiguration<CajaMovimiento>
{
    public void Configure(EntityTypeBuilder<CajaMovimiento> b)
    {
        b.ToTable("CajaMovimiento");
        Autor.Configurar(b);
        b.HasOne<CajaDia>().WithMany().HasForeignKey(x => x.CajaDiaId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.Fecha);
    }
}

internal sealed class PaqueteImportadoConfig : IEntityTypeConfiguration<PaqueteImportado>
{
    public void Configure(EntityTypeBuilder<PaqueteImportado> b)
    {
        b.ToTable("PaqueteImportado");
        Autor.Configurar(b);
        b.Property(x => x.Hash).IsRequired();
        b.HasIndex(x => x.Hash).IsUnique();
        b.Property(x => x.Tipo).IsRequired();
        b.Property(x => x.CodigoLote).IsRequired();
    }
}

internal sealed class CotizacionTickConfig : IEntityTypeConfiguration<CotizacionTick>
{
    public void Configure(EntityTypeBuilder<CotizacionTick> b)
    {
        b.ToTable("CotizacionTick");
        b.HasIndex(x => x.FechaHora).HasDatabaseName("IX_Tick_Fecha");
        b.Property(x => x.Fuente).IsRequired();
    }
}

internal sealed class CotizacionAgregadaConfig : IEntityTypeConfiguration<CotizacionAgregada>
{
    public void Configure(EntityTypeBuilder<CotizacionAgregada> b)
    {
        b.ToTable("CotizacionAgregada");
        b.HasIndex(x => new { x.Resolucion, x.FechaHora }).IsUnique().HasDatabaseName("IX_Agr_ResFecha");
    }
}

internal sealed class CotizacionDiariaConfig : IEntityTypeConfiguration<CotizacionDiaria>
{
    public void Configure(EntityTypeBuilder<CotizacionDiaria> b)
    {
        b.ToTable("CotizacionDiaria");
        b.HasKey(x => x.Fecha);
    }
}

internal sealed class ParametroConfig : IEntityTypeConfiguration<Parametro>
{
    public void Configure(EntityTypeBuilder<Parametro> b)
    {
        b.ToTable("Parametro");
        b.HasKey(x => x.Clave);
    }
}
