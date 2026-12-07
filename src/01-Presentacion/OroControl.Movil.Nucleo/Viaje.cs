using System.Text.Json;
using OroControl.Comun.Qr;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;
using OroControl.Entidades.Paquetes;
using OroControl.Negocio.Calculo;
using OroControl.Negocio.Excepciones;
using OroControl.Negocio.Servicios;

namespace OroControl.Movil.Nucleo;

// El celular es un recolector temporal (§1): guarda un solo lote en viaje, sus gastos y su venta.
// Todos los cálculos usan la misma CalculadoraOro que la PC (D4).

public sealed class LoteEnViaje
{
    public string Codigo { get; set; } = "";
    /// <summary>Puede ser null en la degradación extrema (§6.6): solo se tipeó el código.</summary>
    public decimal? CostoTotal { get; set; }
    public decimal? GramosFinosEstimados { get; set; }
    public decimal? PesoBruto { get; set; }
    public decimal? SpotOnzaUsd { get; set; }
    public decimal? TipoCambio { get; set; }
    public string? Hash { get; set; }
    public OrigenRegistro Origen { get; set; }
    public DateTime Recibido { get; set; }
}

public sealed class GastoViaje
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime Fecha { get; set; }
    public CategoriaGasto Categoria { get; set; }
    public decimal Monto { get; set; }
    public string Moneda { get; set; } = Monedas.PEN;
    public decimal TipoCambio { get; set; } = 1m;
    public string? Descripcion { get; set; }
}

public sealed class VentaViaje
{
    public DateTime Fecha { get; set; }
    public string CodigoComprador { get; set; } = "";
    public decimal PesoEntregado { get; set; }
    public decimal LeyReal { get; set; }
    public decimal PrecioPorGramoFino { get; set; }
    public string Moneda { get; set; } = Monedas.PEN;
    public decimal TipoCambio { get; set; }
    public string? Comprobante { get; set; }
    public decimal? OnzaUsd { get; set; }
    public decimal? DescuentoPorcentaje { get; set; }
}

public sealed class EstadoViaje
{
    public LoteEnViaje? Lote { get; set; }
    public List<GastoViaje> Gastos { get; set; } = [];
    public VentaViaje? Venta { get; set; }
}

public enum BaseEstimacion { SinDatos, PrecioSpotSalida, PrecioOfrecido, VentaRegistrada }

public sealed record ResumenViaje(
    string? CodigoLote, decimal? CostoTotal, decimal? GramosFinos, decimal TotalGastos,
    decimal? Ingreso, decimal? Utilidad, decimal? Margen, BaseEstimacion Base, string Explicacion);

public interface IAlmacenViaje
{
    EstadoViaje Cargar();
    void Guardar(EstadoViaje estado);
}

/// <summary>
/// Persistencia local en un archivo JSON con escritura atómica (temporal + reemplazo): un corte de batería a
/// mitad de guardado no deja el archivo a medias. Para un solo lote es más simple que SQLite y igual de seguro.
/// </summary>
public sealed class AlmacenArchivoJson(string ruta) : IAlmacenViaje
{
    private static readonly JsonSerializerOptions Opciones = new() { WriteIndented = true };

    public EstadoViaje Cargar()
    {
        if (!File.Exists(ruta)) return new EstadoViaje();
        try { return JsonSerializer.Deserialize<EstadoViaje>(File.ReadAllText(ruta), Opciones) ?? new EstadoViaje(); }
        catch (JsonException)
        {
            File.Copy(ruta, ruta + ".danado", overwrite: true);   // se conserva para recuperar a mano
            return new EstadoViaje();
        }
    }

    public void Guardar(EstadoViaje estado)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(ruta))!);
        var temporal = ruta + ".tmp";
        File.WriteAllText(temporal, JsonSerializer.Serialize(estado, Opciones));
        File.Move(temporal, ruta, overwrite: true);
    }
}

public sealed class AlmacenMemoria : IAlmacenViaje
{
    private string _json = JsonSerializer.Serialize(new EstadoViaje());
    public EstadoViaje Cargar() => JsonSerializer.Deserialize<EstadoViaje>(_json)!;
    public void Guardar(EstadoViaje estado) => _json = JsonSerializer.Serialize(estado);
}

/// <summary>Las cinco funciones de la app de viaje (§9 Móvil).</summary>
public sealed class ServicioViaje(IAlmacenViaje almacen, Func<DateTime>? reloj = null)
{
    private readonly Func<DateTime> _ahora = reloj ?? (() => DateTime.Now);
    private EstadoViaje _estado = almacen.Cargar();
    private readonly AcumuladorFragmentos _acumulador = new();

    public EstadoViaje Estado => _estado;
    public string ProgresoQr => _acumulador.Progreso;

    // ───── Recibir lote ─────

    /// <summary>Acepta un QR (o varios fragmentos, uno por llamada). Devuelve true al completar el paquete.</summary>
    public bool RecibirFragmentoQr(string textoQr)
    {
        _acumulador.Agregar(textoQr);
        if (!_acumulador.Completo) return false;
        if (_acumulador.Tipo != TiposPaquete.LoteSalida)
        {
            _acumulador.Reiniciar();
            throw new ReglaNegocioException("QR", "Este QR no es un paquete de salida (LOTE_OUT) de la PC.");
        }
        var p = CodecPaquetes.Leer<PaqueteLoteSalida>(_acumulador.Unir(), TiposPaquete.LoteSalida);
        _acumulador.Reiniciar();
        EstablecerLote(new LoteEnViaje
        {
            Codigo = p.CodigoLote, CostoTotal = p.CostoTotal, GramosFinosEstimados = p.GramosFinosEstimados,
            PesoBruto = p.PesoBruto, SpotOnzaUsd = p.SpotOnzaUsd, TipoCambio = p.TipoCambio, Hash = p.Hash,
            Origen = OrigenRegistro.Qr, Recibido = _ahora(),
        });
        return true;
    }

    /// <summary>Modo manual (§6.6): tres campos. Costo y gramos pueden faltar en la degradación extrema.</summary>
    public void RecibirManual(string codigo, decimal? costoTotal, decimal? gramosFinosEstimados, decimal? spot = null, decimal? tipoCambio = null)
    {
        if (string.IsNullOrWhiteSpace(codigo)) throw new ReglaNegocioException("VAL", "Escribe el código del lote.");
        if (costoTotal is <= 0 || gramosFinosEstimados is <= 0)
            throw new ReglaNegocioException("VAL", "Costo y gramos finos deben ser mayores que cero (o déjalos vacíos).");
        EstablecerLote(new LoteEnViaje
        {
            Codigo = codigo.Trim().ToUpperInvariant(), CostoTotal = costoTotal, GramosFinosEstimados = gramosFinosEstimados,
            SpotOnzaUsd = spot, TipoCambio = tipoCambio, Origen = OrigenRegistro.Manual, Recibido = _ahora(),
        });
    }

    private void EstablecerLote(LoteEnViaje lote)
    {
        if (_estado.Lote is { } actual && actual.Codigo != lote.Codigo && (_estado.Gastos.Count > 0 || _estado.Venta is not null))
            throw new ReglaNegocioException("VIAJE",
                $"Hay datos del lote {actual.Codigo} sin entregar. Genera su QR de retorno y finaliza el viaje antes de recibir otro.");
        _estado.Lote = lote;
        Guardar();
    }

    // ───── Gastos ─────

    public GastoViaje AgregarGasto(CategoriaGasto categoria, decimal monto, string? descripcion = null,
        string moneda = Monedas.PEN, decimal tipoCambio = 1m)
    {
        RequerirLote();
        if (monto <= 0) throw new ReglaNegocioException("VAL", "El monto debe ser mayor que cero.");
        if (moneda == Monedas.USD && tipoCambio <= 0) throw new ReglaNegocioException("VAL", "Indica el tipo de cambio.");
        var g = new GastoViaje
        {
            Fecha = _ahora(), Categoria = categoria, Monto = monto, Descripcion = descripcion,
            Moneda = moneda, TipoCambio = moneda == Monedas.PEN ? 1m : tipoCambio,
        };
        _estado.Gastos.Add(g);
        Guardar();
        return g;
    }

    public void QuitarGasto(Guid id)
    {
        _estado.Gastos.RemoveAll(g => g.Id == id);
        Guardar();
    }

    // ───── Venta ─────

    public void RegistrarVenta(VentaViaje venta)
    {
        RequerirLote();
        if (string.IsNullOrWhiteSpace(venta.CodigoComprador)) throw new ReglaNegocioException("VAL", "Indica el comprador.");
        if (venta.PesoEntregado <= 0) throw new ReglaNegocioException("VAL", "El peso entregado debe ser mayor que cero.");
        if (!CalculadoraOro.LeyValida(venta.LeyReal)) throw new ReglaNegocioException("R4", "La ley real debe estar entre 0 y 1.");
        if (venta.PrecioPorGramoFino <= 0) throw new ReglaNegocioException("VAL", "El precio por gramo debe ser mayor que cero.");
        if (venta.TipoCambio <= 0) throw new ReglaNegocioException("VAL", "El tipo de cambio debe ser mayor que cero.");
        if (venta.OnzaUsd is <= 0) throw new ReglaNegocioException("VAL", "La onza debe ser mayor que cero.");
        if (venta.DescuentoPorcentaje is < 0 or >= 100) throw new ReglaNegocioException("VAL", "El descuento % debe estar entre 0 y 100.");
        venta.CodigoComprador = venta.CodigoComprador.Trim().ToUpperInvariant();
        _estado.Venta = venta;
        Guardar();
    }

    public decimal? IngresoVenta => _estado.Venta is { } v
        ? CalculadoraOro.AMonedaBase(CalculadoraOro.IngresoVenta(v.PesoEntregado, v.PrecioPorGramoFino), v.Moneda, v.TipoCambio)
        : null;

    // ───── Resumen: la pantalla que se mira al negociar ─────

    /// <param name="precioOfrecidoGf">Precio por gramo entregado (S/) que ofrece el comprador, para estimar antes de cerrar.</param>
    public ResumenViaje Resumen(decimal? precioOfrecidoGf = null)
    {
        var l = _estado.Lote;
        var gastos = _estado.Gastos.Sum(g => CalculadoraOro.AMonedaBase(g.Monto, g.Moneda, g.TipoCambio));
        if (l is null) return new ResumenViaje(null, null, null, gastos, null, null, null, BaseEstimacion.SinDatos, "Recibe un lote para empezar.");

        decimal? ingreso = null;
        BaseEstimacion base_;
        string explicacion;
        if (IngresoVenta is { } real)
        {
            ingreso = real; base_ = BaseEstimacion.VentaRegistrada; explicacion = "Con la venta registrada.";
        }
        else if (precioOfrecidoGf is > 0 && l.PesoBruto is { } pb)
        {
            ingreso = CalculadoraOro.IngresoVenta(pb, precioOfrecidoGf.Value); base_ = BaseEstimacion.PrecioOfrecido;
            explicacion = "Estimada con el precio ofrecido y el peso bruto del lote. El peso entregado puede cambiarla.";
        }
        else if (l.SpotOnzaUsd is { } sp && l.TipoCambio is { } tc && l.GramosFinosEstimados is { } gfs)
        {
            ingreso = Math.Round(gfs * CalculadoraOro.PrecioGramoFinoLocal(sp, tc), 2); base_ = BaseEstimacion.PrecioSpotSalida;
            explicacion = "Techo teórico al spot del día de salida. El comprador paga por debajo del spot.";
        }
        else { base_ = BaseEstimacion.SinDatos; explicacion = "Falta costo o gramos finos del lote para estimar."; }

        decimal? utilidad = ingreso is { } i && l.CostoTotal is { } c ? CalculadoraOro.Utilidad(i, gastos, c) : null;
        decimal? margen = utilidad is { } u && l.CostoTotal is { } c2 ? CalculadoraOro.MargenPorcentaje(u, c2) : null;
        if (utilidad is null && base_ != BaseEstimacion.SinDatos) explicacion = "Falta el costo del lote para calcular la utilidad.";
        return new ResumenViaje(l.Codigo, l.CostoTotal, l.GramosFinosEstimados, gastos, ingreso, utilidad, margen, base_, explicacion);
    }

    // ───── Retorno ─────

    public PaqueteLiquidacion ArmarRetorno()
    {
        var l = RequerirLote();
        var p = new PaqueteLiquidacion
        {
            CodigoLote = l.Codigo,
            Venta = _estado.Venta is { } v ? new VentaPaquete
            {
                Fecha = DateOnly.FromDateTime(v.Fecha), CodigoComprador = v.CodigoComprador, PesoEntregado = v.PesoEntregado,
                LeyReal = v.LeyReal, PrecioPorGramoFino = v.PrecioPorGramoFino, Moneda = v.Moneda, TipoCambio = v.TipoCambio,
                Comprobante = v.Comprobante, OnzaUsd = v.OnzaUsd, DescuentoPorcentaje = v.DescuentoPorcentaje,
            } : null,
            Gastos = _estado.Gastos.OrderBy(g => g.Fecha).Select(g => new GastoPaquete
            {
                Categoria = (int)g.Categoria, Monto = g.Monto, Descripcion = g.Descripcion,
                Fecha = DateOnly.FromDateTime(g.Fecha),
                Moneda = g.Moneda == Monedas.PEN ? null : g.Moneda,       // claves omitidas = PEN (formato §6.3)
                TipoCambio = g.Moneda == Monedas.PEN ? null : g.TipoCambio,
            }).ToList(),
        };
        CodecPaquetes.Firmar(p);
        return p;
    }

    public (PaqueteLiquidacion Paquete, IReadOnlyList<string> Fragmentos, string TextoLegible) GenerarRetorno()
    {
        var p = ArmarRetorno();
        var json = CodecPaquetes.Firmar(p);
        return (p, CodecPaquetes.AFragmentos(TiposPaquete.Liquidacion, p.CodigoLote, json), CodecPaquetes.TextoLegible(p));
    }

    /// <summary>Tras confirmar que la PC importó el retorno: el celular queda listo para el próximo viaje.</summary>
    public void FinalizarViaje()
    {
        _estado = new EstadoViaje();
        Guardar();
    }

    private LoteEnViaje RequerirLote()
        => _estado.Lote ?? throw new ReglaNegocioException("VIAJE", "Primero recibe un lote (QR o código manual).");

    private void Guardar() => almacen.Guardar(_estado);
}
