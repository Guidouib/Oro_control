using Microsoft.EntityFrameworkCore;
using OroControl.Entidades.Modelos;

namespace OroControl.AccesoDatos.Contexto.Configuraciones;

/// <summary>
/// Tipos exactos del esquema de <c>database/OroControl_SqlServer2022.sql</c>. Deben coincidir con el script:
/// la precisión decide cómo EF envía los parámetros (una onza con 6 decimales enviada como DECIMAL(19,4)
/// perdería 2), y los largos permiten avisar con un mensaje claro antes de que SQL Server rechace el texto.
/// </summary>
internal static class MapeoSqlServer
{
    private const int Monto = 19, MontoEsc = 4;      // DECIMAL(19,4)
    private const int Peso = 12, PesoEsc = 4;        // DECIMAL(12,4)
    private const int Precio = 14, PrecioEsc = 4;    // DECIMAL(14,4)
    private const int Onza = 14, OnzaEsc = 6;        // DECIMAL(14,6)
    private const int Tc = 12, TcEsc = 6;            // DECIMAL(12,6)

    public static void Aplicar(ModelBuilder mb)
    {
        mb.Entity<Proveedor>(b =>
        {
            b.Property(x => x.Nombre).HasMaxLength(150);
            b.Property(x => x.Documento).HasMaxLength(20);
            b.Property(x => x.Telefono).HasMaxLength(30);
            b.Property(x => x.Zona).HasMaxLength(100);
            b.Property(x => x.CodigoReinfo).HasMaxLength(30);
            b.Property(x => x.Observacion).HasMaxLength(500);
        });

        mb.Entity<Comprador>(b =>
        {
            b.Property(x => x.Codigo).HasMaxLength(40);
            b.Property(x => x.Nombre).HasMaxLength(150);
            b.Property(x => x.Observacion).HasMaxLength(500);
        });

        mb.Entity<Lote>(b =>
        {
            b.Property(x => x.Codigo).HasMaxLength(30);
            b.Property(x => x.Observacion).HasMaxLength(500);
            b.Property(x => x.SpotSalidaUsd).HasPrecision(Onza, OnzaEsc);
            b.Property(x => x.TipoCambioSalida).HasPrecision(Tc, TcEsc);
        });

        mb.Entity<Compra>(b =>
        {
            b.Property(x => x.PesoBruto).HasPrecision(Peso, PesoEsc);
            b.Property(x => x.Ley).HasPrecision(5, 4);
            b.Property(x => x.PrecioPorGramo).HasPrecision(Precio, PrecioEsc);
            Moneda(b.Property(x => x.Moneda));
            b.Property(x => x.TipoCambio).HasPrecision(Tc, TcEsc);
            b.Property(x => x.CotizacionOnzaUsd).HasPrecision(Onza, OnzaEsc);
            b.Property(x => x.DescuentoPorcentaje).HasPrecision(5, 2);
            b.Property(x => x.MontoPagado).HasPrecision(Monto, MontoEsc);
            b.Property(x => x.MontoPagadoBase).HasPrecision(Monto, MontoEsc);
            b.Property(x => x.GramosFinos).HasPrecision(Peso, PesoEsc);
            b.Property(x => x.CostoPorGramoFino).HasPrecision(Precio, PrecioEsc);
            b.Property(x => x.MotivoAnulacion).HasMaxLength(300);
            b.Property(x => x.FotoRuta).HasMaxLength(400);
            b.Property(x => x.Observacion).HasMaxLength(500);
        });

        mb.Entity<Venta>(b =>
        {
            b.Property(x => x.PesoEntregado).HasPrecision(Peso, PesoEsc);
            b.Property(x => x.LeyReal).HasPrecision(5, 4);
            b.Property(x => x.GramosFinosReales).HasPrecision(Peso, PesoEsc);
            b.Property(x => x.PrecioPorGramoFino).HasPrecision(Precio, PrecioEsc);
            b.Property(x => x.CotizacionOnzaUsd).HasPrecision(Onza, OnzaEsc);
            b.Property(x => x.DescuentoPorcentaje).HasPrecision(5, 2);
            Moneda(b.Property(x => x.Moneda));
            b.Property(x => x.TipoCambio).HasPrecision(Tc, TcEsc);
            b.Property(x => x.IngresoBruto).HasPrecision(Monto, MontoEsc);
            b.Property(x => x.IngresoBrutoBase).HasPrecision(Monto, MontoEsc);
            b.Property(x => x.NumeroComprobante).HasMaxLength(40);
        });

        mb.Entity<Gasto>(b =>
        {
            b.Property(x => x.Descripcion).HasMaxLength(300);
            b.Property(x => x.Monto).HasPrecision(Monto, MontoEsc);
            Moneda(b.Property(x => x.Moneda));
            b.Property(x => x.TipoCambio).HasPrecision(Tc, TcEsc);
            b.Property(x => x.MontoBase).HasPrecision(Monto, MontoEsc);
        });

        mb.Entity<CajaMovimiento>(b =>
        {
            b.Property(x => x.Monto).HasPrecision(Monto, MontoEsc);
            b.Property(x => x.Saldo).HasPrecision(Monto, MontoEsc);
            b.Property(x => x.Glosa).HasMaxLength(300);
        });

        mb.Entity<PaqueteImportado>(b =>
        {
            b.Property(x => x.Hash).HasMaxLength(64).IsUnicode(false);
            b.Property(x => x.Tipo).HasMaxLength(10).IsUnicode(false);
            b.Property(x => x.CodigoLote).HasMaxLength(30);
        });

        mb.Entity<CotizacionTick>(b =>
        {
            b.Property(x => x.OnzaUsd).HasPrecision(Onza, OnzaEsc);
            b.Property(x => x.Bid).HasPrecision(Onza, OnzaEsc);
            b.Property(x => x.Ask).HasPrecision(Onza, OnzaEsc);
            b.Property(x => x.TipoCambio).HasPrecision(Tc, TcEsc);
            b.Property(x => x.Fuente).HasMaxLength(60);
        });

        mb.Entity<CotizacionAgregada>(b =>
        {
            b.Property(x => x.Apertura).HasPrecision(Onza, OnzaEsc);
            b.Property(x => x.Maximo).HasPrecision(Onza, OnzaEsc);
            b.Property(x => x.Minimo).HasPrecision(Onza, OnzaEsc);
            b.Property(x => x.Cierre).HasPrecision(Onza, OnzaEsc);
        });

        mb.Entity<CotizacionDiaria>(b =>
        {
            b.Property(x => x.Fecha).HasColumnType("date");
            b.Property(x => x.OnzaUsd).HasPrecision(Onza, OnzaEsc);
            b.Property(x => x.TipoCambio).HasPrecision(Tc, TcEsc);
        });

        mb.Entity<Usuario>(b =>
        {
            b.Property(x => x.NombreUsuario).HasMaxLength(50);
            b.Property(x => x.NombreCompleto).HasMaxLength(150);
            b.Property(x => x.HashClave).HasMaxLength(200).IsUnicode(false);
        });

        mb.Entity<CajaDia>(b =>
        {
            b.Property(x => x.Fecha).HasColumnType("date");
            b.Property(x => x.SaldoAnterior).HasPrecision(Monto, MontoEsc);
            b.Property(x => x.MontoApertura).HasPrecision(Monto, MontoEsc);
            b.Property(x => x.SaldoEsperado).HasPrecision(Monto, MontoEsc);
            b.Property(x => x.MontoContado).HasPrecision(Monto, MontoEsc);
            b.Property(x => x.Diferencia).HasPrecision(Monto, MontoEsc);
            b.Property(x => x.Observacion).HasMaxLength(500);
        });

        mb.Entity<Parametro>(b =>
        {
            b.Property(x => x.Clave).HasMaxLength(100);
            b.Property(x => x.Valor).HasMaxLength(1000);
            // Parametro.Descripcion existe en la tabla solo como documentación: la app no la mapea.
        });
    }

    /// <summary>CHAR(3) con FK a CatMoneda.</summary>
    private static void Moneda(Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<string> p)
        => p.HasMaxLength(3).IsFixedLength().IsUnicode(false);
}
