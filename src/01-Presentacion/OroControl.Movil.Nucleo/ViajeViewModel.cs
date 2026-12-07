using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;
using OroControl.Negocio.Calculo;
using OroControl.Negocio.Contratos;
using OroControl.Negocio.Excepciones;
using OroControl.Negocio.Servicios;

namespace OroControl.Movil.Nucleo;

/// <summary>Acceso rápido del brief §24: cinco categorías visibles, el resto bajo "Otros".</summary>
public sealed record CategoriaRapida(CategoriaGasto Categoria, string Nombre, string Icono);

/// <summary>
/// Un solo ViewModel para las cinco pantallas del celular. Sin dependencias de MAUI, así se prueba en .NET puro.
/// </summary>
public sealed partial class ViajeViewModel : ObservableObject
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-PE");
    private readonly ServicioViaje _viaje;
    private readonly IServicioQr _qr;

    public static IReadOnlyList<CategoriaRapida> CategoriasRapidas { get; } =
    [
        new(CategoriaGasto.Pasaje, "Transporte", "bus"),
        new(CategoriaGasto.Viatico, "Alimentación", "comida"),
        new(CategoriaGasto.Hospedaje, "Hospedaje", "cama"),
        new(CategoriaGasto.Ensaye, "Ensaye", "matraz"),
        new(CategoriaGasto.Otro, "Otros", "mas"),
    ];

    public ObservableCollection<GastoViaje> Gastos { get; } = [];

    [ObservableProperty] private ResumenViaje _resumen;
    [ObservableProperty] private string? _mensaje;
    [ObservableProperty] private bool _esError;
    [ObservableProperty] private string _progresoQr = "Apunta al QR de la PC";

    // Recibir manual
    [ObservableProperty] private string _codigoManual = "";
    [ObservableProperty] private string _costoManual = "";
    [ObservableProperty] private string _gramosManual = "";

    // Gasto (dos toques: categoría + monto)
    [ObservableProperty] private CategoriaRapida? _categoriaElegida;
    [ObservableProperty] private string _montoGasto = "";
    [ObservableProperty] private string? _descripcionGasto;

    // Venta
    [ObservableProperty] private string _comprador = "";
    [ObservableProperty] private DateTime _fechaVenta = DateTime.Today;
    [ObservableProperty] private string _pesoEntregado = "";
    [ObservableProperty] private string _leyReal = "";
    [ObservableProperty] private string _precioGf = "";
    [ObservableProperty] private string _monedaVenta = Monedas.PEN;
    [ObservableProperty] private string _tipoCambio = "";
    [ObservableProperty] private string? _comprobante;
    [ObservableProperty] private string _onzaVenta = "";
    [ObservableProperty] private string _descuentoVenta = "";

    // Precio sugerido como en la PC: onza / 31,1035 × ley × (1 − desc %) × dólar. Se puede sobrescribir.
    partial void OnOnzaVentaChanged(string value) => SugerirPrecio();
    partial void OnDescuentoVentaChanged(string value) => SugerirPrecio();
    partial void OnLeyRealChanged(string value) => SugerirPrecio();
    partial void OnTipoCambioChanged(string value) => SugerirPrecio();
    partial void OnMonedaVentaChanged(string value) => SugerirPrecio();
    private void SugerirPrecio()
    {
        if (Decimal(OnzaVenta) is not { } o || o <= 0 || Decimal(LeyReal) is not { } l || Decimal(DescuentoVenta) is not { } d
            || d is < 0 or >= 100) return;
        l = CalculadoraOro.LeyDesdeEntrada(l);
        var dolar = MonedaVenta == Monedas.USD ? 1m : Decimal(TipoCambio) ?? 0;
        if (!CalculadoraOro.LeyValida(l) || dolar <= 0) return;
        PrecioGf = CalculadoraOro.PrecioGramoConDescuento(o, l, d, dolar).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
    }
    [ObservableProperty] private bool _ventaConfirmada;

    // Negociación en vivo
    [ObservableProperty] private string _precioOfrecido = "";

    // Retorno
    [ObservableProperty] private IReadOnlyList<byte[]> _qrRetorno = [];
    [ObservableProperty] private int _indiceQr;
    [ObservableProperty] private string? _textoRetorno;
    [ObservableProperty] private bool _mostrarTextoRetorno;

    public ViajeViewModel(ServicioViaje viaje, IServicioQr qr)
    {
        _viaje = viaje; _qr = qr;
        _resumen = viaje.Resumen();
        Refrescar();
    }

    public bool HayLote => _viaje.Estado.Lote is not null;
    public string EstadoViaje => _viaje.Estado.Lote is null ? "Sin lote" : _viaje.Estado.Venta is null ? "En viaje" : "Venta registrada";
    public byte[]? QrActual => IndiceQr < QrRetorno.Count ? QrRetorno[IndiceQr] : null;
    public string TextoIndiceQr => QrRetorno.Count > 1 ? $"QR {IndiceQr + 1} de {QrRetorno.Count} · desliza para el siguiente" : "";

    public string UtilidadTexto => Resumen.Utilidad is { } u ? Soles(u) : "—";
    public string MargenTexto => Resumen.Margen is { } m ? $"{m.ToString("N2", Es)} %" : "";
    public string GastosTexto => Soles(Resumen.TotalGastos);
    public string CostoTexto => Resumen.CostoTotal is { } c ? Soles(c) : "—";
    public string IngresoVentaTexto => _viaje.IngresoVenta is { } i ? Soles(i) : "—";

    public static string Soles(decimal v) => "S/ " + v.ToString("N2", Es);

    partial void OnPrecioOfrecidoChanged(string value) => Refrescar();
    partial void OnIndiceQrChanged(int value) { OnPropertyChanged(nameof(QrActual)); OnPropertyChanged(nameof(TextoIndiceQr)); }
    partial void OnQrRetornoChanged(IReadOnlyList<byte[]> value) { OnPropertyChanged(nameof(QrActual)); OnPropertyChanged(nameof(TextoIndiceQr)); }
    partial void OnResumenChanged(ResumenViaje value)
    {
        OnPropertyChanged(nameof(UtilidadTexto)); OnPropertyChanged(nameof(MargenTexto));
        OnPropertyChanged(nameof(GastosTexto)); OnPropertyChanged(nameof(CostoTexto)); OnPropertyChanged(nameof(IngresoVentaTexto));
    }

    private void Refrescar()
    {
        Resumen = _viaje.Resumen(Decimal(PrecioOfrecido));
        Gastos.Clear();
        foreach (var g in _viaje.Estado.Gastos.OrderByDescending(g => g.Fecha)) Gastos.Add(g);
        OnPropertyChanged(nameof(HayLote)); OnPropertyChanged(nameof(EstadoViaje));
        if (string.IsNullOrEmpty(TipoCambio) && _viaje.Estado.Lote?.TipoCambio is { } tc) TipoCambio = tc.ToString("0.0000", CultureInfo.InvariantCulture);
    }

    private bool Intentar(Action accion, string? exito = null)
    {
        try
        {
            accion();
            Mensaje = exito; EsError = false;
            Refrescar();
            return true;
        }
        catch (Exception e) when (e is ReglaNegocioException or FormatException or InvalidOperationException)
        {
            Mensaje = e.Message; EsError = true;
            return false;
        }
    }

    // ───── Recibir lote ─────

    /// <summary>Lo llama la vista de cámara con cada QR detectado.</summary>
    public bool ProcesarQr(string texto)
    {
        var completo = false;
        Intentar(() => completo = _viaje.RecibirFragmentoQr(texto));
        ProgresoQr = completo ? "Lote recibido" : _viaje.ProgresoQr;
        if (completo) { Mensaje = $"Lote {_viaje.Estado.Lote!.Codigo} recibido"; EsError = false; }
        return completo;
    }

    [RelayCommand]
    private void RecibirManual()
        => Intentar(() => _viaje.RecibirManual(CodigoManual, Decimal(CostoManual), Decimal(GramosManual)),
            "Lote registrado a mano");

    // ───── Gastos ─────

    [RelayCommand] private void ElegirCategoria(CategoriaRapida c) => CategoriaElegida = c;

    [RelayCommand]
    private void AgregarGasto()
    {
        if (CategoriaElegida is null) { Mensaje = "Elige una categoría."; EsError = true; return; }
        if (Decimal(MontoGasto) is not { } monto) { Mensaje = "Escribe el monto."; EsError = true; return; }
        if (Intentar(() => _viaje.AgregarGasto(CategoriaElegida.Categoria, monto, DescripcionGasto), $"Gasto de {Soles(monto)} registrado"))
        {
            MontoGasto = ""; DescripcionGasto = null; CategoriaElegida = null;
        }
    }

    [RelayCommand] private void QuitarGasto(GastoViaje g) => Intentar(() => _viaje.QuitarGasto(g.Id), "Gasto eliminado");

    // ───── Venta ─────

    [RelayCommand]
    private void RegistrarVenta()
    {
        if (Decimal(PesoEntregado) is not { } peso || Decimal(LeyReal) is not { } ley || Decimal(PrecioGf) is not { } precio
            || Decimal(TipoCambio) is not { } tc)
        { Mensaje = "Peso, ley real, precio por gramo y tipo de cambio deben ser números."; EsError = true; return; }
        decimal? onza = string.IsNullOrWhiteSpace(OnzaVenta) ? null : Decimal(OnzaVenta);
        decimal? desc = string.IsNullOrWhiteSpace(DescuentoVenta) ? null : Decimal(DescuentoVenta);
        if ((!string.IsNullOrWhiteSpace(OnzaVenta) && onza is null) || (!string.IsNullOrWhiteSpace(DescuentoVenta) && desc is null))
        { Mensaje = "Onza y descuento % deben ser números (o quedar vacíos)."; EsError = true; return; }
        VentaConfirmada = Intentar(() => _viaje.RegistrarVenta(new VentaViaje
        {
            Fecha = FechaVenta, CodigoComprador = Comprador, PesoEntregado = peso, LeyReal = ley,
            PrecioPorGramoFino = precio, Moneda = MonedaVenta, TipoCambio = tc, Comprobante = Comprobante,
            OnzaUsd = onza, DescuentoPorcentaje = desc,
        }), "✓ Venta registrada");
    }

    // ───── Retorno ─────

    [RelayCommand]
    private void GenerarRetorno()
    {
        Intentar(() =>
        {
            var (_, fragmentos, texto) = _viaje.GenerarRetorno();
            QrRetorno = fragmentos.Select(f => _qr.GenerarPng(f, 12)).ToList();
            IndiceQr = 0;
            TextoRetorno = texto;
        }, "Listo para enviar");
    }

    [RelayCommand] private void SiguienteQr() { if (QrRetorno.Count > 0) IndiceQr = (IndiceQr + 1) % QrRetorno.Count; }
    [RelayCommand] private void AlternarTextoRetorno() => MostrarTextoRetorno = !MostrarTextoRetorno;

    [RelayCommand]
    private void FinalizarViaje()
    {
        if (Intentar(_viaje.FinalizarViaje, "Viaje finalizado. Listo para el próximo lote."))
        {
            QrRetorno = []; TextoRetorno = null; VentaConfirmada = false; PrecioOfrecido = "";
        }
    }

    public static decimal? Decimal(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var t = s.Trim().Replace(" ", "").Replace(',', '.');
        if (t.Count(c => c == '.') > 1) return null;
        return decimal.TryParse(t, NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : null;
    }
}
