using System.Collections.ObjectModel;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OroControl.Comun.Qr;
using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;
using OroControl.Entidades.Paquetes;
using OroControl.Escritorio.Controles;
using OroControl.Escritorio.Infraestructura;
using OroControl.Negocio.Calculo;
using OroControl.Negocio.Contratos;
using OroControl.Negocio.Excepciones;
using OroControl.Negocio.Servicios;

namespace OroControl.Escritorio.ViewModels;

public sealed partial class GastoFila : ObservableObject
{
    [ObservableProperty] private CategoriaGasto _categoria = CategoriaGasto.Pasaje;
    [ObservableProperty] private string _monto = "";
    [ObservableProperty] private string _moneda = Monedas.PEN;
    [ObservableProperty] private string? _descripcion;
}

/// <summary>§15 del brief: costo, ingreso, gastos y la UTILIDAD como dato principal.</summary>
public sealed partial class LiquidacionViewModel(IServicioLote lotes, IServicioLiquidacion liquidacion, IServicioGasto gastos,
    IServicioVenta ventas, IServicioConfiguracion config, IDialogos dialogos, INavegador nav, Notificaciones n) : PaginaVM(n)
{
    public ObservableCollection<ResumenLoteDto> Lotes { get; } = [];
    public ObservableCollection<string> Compradores { get; } = [];
    public IReadOnlyList<CategoriaGasto> Categorias { get; } = CategoriasGasto.Viaje;
    public IReadOnlyList<string> MonedasDisponibles { get; } = Monedas.Todas;

    [ObservableProperty] private ResumenLoteDto? _seleccionado;
    [ObservableProperty] private LiquidacionDto? _liquidacion;

    // Registro directo en la PC (OrigenRegistro.Escritorio)
    [ObservableProperty] private CategoriaGasto _gastoCategoria = CategoriaGasto.Pasaje;
    [ObservableProperty] private string _gastoMonto = "";
    [ObservableProperty] private string _gastoMoneda = Monedas.PEN;
    [ObservableProperty] private string? _gastoDescripcion;

    [ObservableProperty] private string _ventaComprador = "";
    [ObservableProperty] private DateTime _ventaFecha = DateTime.Today;
    [ObservableProperty] private string _ventaPeso = "";
    [ObservableProperty] private string _ventaLey = "";
    [ObservableProperty] private string _ventaPrecio = "";
    [ObservableProperty] private string _ventaMoneda = Monedas.PEN;
    [ObservableProperty] private string _ventaTc = "";
    [ObservableProperty] private string? _ventaComprobante;
    [ObservableProperty] private string _ventaOnza = "";
    [ObservableProperty] private string _ventaDescuento = "";

    // Precio sugerido igual que en compras: onza / 31,1035 × ley × (1 − desc %) × dólar. Se puede sobrescribir.
    partial void OnVentaOnzaChanged(string value) => SugerirPrecioVenta();
    partial void OnVentaDescuentoChanged(string value) => SugerirPrecioVenta();
    partial void OnVentaLeyChanged(string value) => SugerirPrecioVenta();
    partial void OnVentaTcChanged(string value) => SugerirPrecioVenta();
    partial void OnVentaMonedaChanged(string value) => SugerirPrecioVenta();
    partial void OnVentaPesoChanged(string value) => OnPropertyChanged(nameof(VentaMontoPrevio));
    partial void OnVentaPrecioChanged(string value) => OnPropertyChanged(nameof(VentaMontoPrevio));
    public decimal? VentaMontoPrevio => Formato.Decimal(VentaPeso) is { } p && Formato.Decimal(VentaPrecio) is { } pr && p > 0 && pr > 0
        ? CalculadoraOro.IngresoVenta(p, pr) : null;
    private void SugerirPrecioVenta()
    {
        if (PrecioVentaSugerido.Calcular(VentaOnza, VentaLey, VentaDescuento, VentaTc, VentaMoneda) is { } p) VentaPrecio = Formato.Numero(p, 2);
    }

    public bool EnViaje => Seleccionado?.Estado == EstadoLote.EnViaje;
    public bool Liquidado => Seleccionado?.Estado == EstadoLote.Liquidado;
    public bool PuedeConfirmar => EnViaje && Liquidacion?.Venta is not null;
    public bool SinLotes => Lotes.Count == 0;

    public override async Task AlCargarAsync(object? parametro)
    {
        var cfg = await config.ObtenerAsync();
        VentaTc = Formato.Numero(cfg.TipoCambioPorDefecto, 4);
        await Cargar(parametro as int?);
    }

    private Task Cargar(int? loteId) => Ejecutar(async () =>
    {
        var id = loteId ?? Seleccionado?.Id;
        Lotes.Clear();
        foreach (var l in await lotes.ListarAsync(EstadoLote.EnViaje, EstadoLote.Cerrado, EstadoLote.Liquidado)) Lotes.Add(l);
        Compradores.Clear();
        foreach (var c in await ventas.ListarCompradoresAsync()) Compradores.Add(c);
        Seleccionado = Lotes.FirstOrDefault(l => l.Id == id) ?? Lotes.FirstOrDefault(l => l.Estado == EstadoLote.EnViaje) ?? Lotes.FirstOrDefault();
        OnPropertyChanged(nameof(SinLotes));
    });

    async partial void OnSeleccionadoChanged(ResumenLoteDto? value)
    {
        OnPropertyChanged(nameof(EnViaje)); OnPropertyChanged(nameof(Liquidado));
        Liquidacion = value is null ? null : await liquidacion.CalcularAsync(value.Id);
    }

    partial void OnLiquidacionChanged(LiquidacionDto? value) => OnPropertyChanged(nameof(PuedeConfirmar));

    private async Task Recalcular()
    {
        if (Seleccionado is { } s) Liquidacion = await liquidacion.CalcularAsync(s.Id);
    }

    [RelayCommand]
    private async Task RegistrarGasto()
    {
        if (Seleccionado is not { } l || Formato.Decimal(GastoMonto) is not { } monto)
        { Notificaciones.Advertencia("Monto inválido", "Escribe el monto del gasto."); return; }
        var tc = GastoMoneda == Monedas.PEN ? 1m : Formato.Decimal(VentaTc) ?? 1m;
        if (await Ejecutar(() => gastos.RegistrarAsync(new NuevoGastoDto(l.Id, DateTime.Now, GastoCategoria, GastoDescripcion,
                monto, GastoMoneda, tc, OrigenRegistro.Escritorio)), "Gasto registrado"))
        {
            GastoMonto = ""; GastoDescripcion = null;
            await Recalcular();
        }
    }

    [RelayCommand]
    private async Task RegistrarVenta()
    {
        if (Seleccionado is not { } l) return;
        if (Formato.Decimal(VentaPeso) is not { } peso || Formato.Decimal(VentaLey) is not { } ley
            || Formato.Decimal(VentaPrecio) is not { } precio || Formato.Decimal(VentaTc) is not { } tc)
        { Notificaciones.Advertencia("Datos incompletos", "Peso entregado, ley real, precio por gramo y TC deben ser números."); return; }
        if (!PrecioVentaSugerido.Opcional(VentaOnza, out var onza) || !PrecioVentaSugerido.Opcional(VentaDescuento, out var desc))
        { Notificaciones.Advertencia("Datos inválidos", "Onza y descuento % deben ser números (o quedar vacíos)."); return; }
        if (await Ejecutar(() => ventas.RegistrarAsync(new NuevaVentaDto(l.Id, VentaComprador, null, VentaFecha, peso, ley, precio,
                VentaMoneda, tc, VentaComprobante, OrigenRegistro.Escritorio, onza, desc)), "Venta registrada"))
        {
            VentaPeso = ""; VentaLey = ""; VentaPrecio = ""; VentaComprobante = null;
            await Recalcular();
        }
    }

    [RelayCommand]
    private async Task Confirmar()
    {
        if (Seleccionado is not { } l || Liquidacion is not { } q) return;
        if (!dialogos.Confirmar("Confirmar liquidación",
                $"El lote {l.Codigo} pasará a LIQUIDADO con una utilidad de {Formato.Soles(q.Utilidad)} ({Formato.Porcentaje(q.MargenPorcentaje)}). "
                + "Después no admite más gastos ni ventas.", "Liquidar")) return;
        if (await Ejecutar(() => liquidacion.ConfirmarAsync(l.Id), $"Lote {l.Codigo} liquidado")) await Cargar(l.Id);
    }

    [RelayCommand] private void Importar() => nav.Ir<TransferenciaViewModel>("importar");
}

/// <summary>
/// §6 / §13–14 del brief. Exportar: QR grande + datos legibles + imprimir. Importar: cámara, imagen,
/// texto pegado o formulario manual. El modo manual está siempre visible (§6.1).
/// </summary>
public sealed partial class TransferenciaViewModel(IServicioLote lotes, IServicioPaquete paquetes, IServicioQr qr, IServicioVenta ventas,
    IServicioConfiguracion config, INavegador nav, Notificaciones n) : PaginaVM(n)
{
    public ObservableCollection<ResumenLoteDto> LotesExportables { get; } = [];
    public ObservableCollection<BitmapSource> ImagenesQr { get; } = [];
    public ObservableCollection<GastoFila> GastosManuales { get; } = [];
    public ObservableCollection<string> Compradores { get; } = [];
    public ObservableCollection<string> CodigosImportables { get; } = [];
    public IReadOnlyList<CategoriaGasto> Categorias { get; } = CategoriasGasto.Viaje;
    public IReadOnlyList<string> MonedasDisponibles { get; } = Monedas.Todas;

    [ObservableProperty] private string _modo = "exportar";

    // ── Exportar ──
    [ObservableProperty] private ResumenLoteDto? _loteExportar;
    [ObservableProperty] private SalidaViajeDto? _salida;
    [ObservableProperty] private int _indiceQr;
    [ObservableProperty] private bool _mostrarDatosManuales = true;
    public BitmapSource? QrActual => IndiceQr >= 0 && IndiceQr < ImagenesQr.Count ? ImagenesQr[IndiceQr] : null;
    public string TextoQr => ImagenesQr.Count <= 1 ? "" : $"QR {IndiceQr + 1} de {ImagenesQr.Count}";

    // ── Importar ──
    [ObservableProperty] private string _modoImportar = "qr";
    [ObservableProperty] private string _progreso = "Esperando QR…";
    [ObservableProperty] private string _textoPegado = "";
    [ObservableProperty] private PaqueteLiquidacion? _paqueteLeido;
    [ObservableProperty] private string? _vistaPaquete;
    [ObservableProperty] private IReadOnlyList<string> _advertencias = [];
    [ObservableProperty] private ResultadoImportacion? _resultado;
    [ObservableProperty] private string? _estadoCamara;
    private readonly AcumuladorFragmentos _acumulador = new();

    // ── Manual ──
    [ObservableProperty] private string _mCodigoLote = "";
    [ObservableProperty] private DateTime _mFecha = DateTime.Today;
    [ObservableProperty] private string _mComprador = "";
    [ObservableProperty] private string _mPeso = "";
    [ObservableProperty] private string _mLey = "";
    [ObservableProperty] private string _mPrecio = "";
    [ObservableProperty] private string _mMoneda = Monedas.PEN;
    [ObservableProperty] private string _mTc = "";
    [ObservableProperty] private string? _mComprobante;
    [ObservableProperty] private string _mOnza = "";
    [ObservableProperty] private string _mDescuento = "";

    partial void OnMOnzaChanged(string value) => SugerirPrecioManual();
    partial void OnMDescuentoChanged(string value) => SugerirPrecioManual();
    partial void OnMLeyChanged(string value) => SugerirPrecioManual();
    partial void OnMTcChanged(string value) => SugerirPrecioManual();
    partial void OnMMonedaChanged(string value) => SugerirPrecioManual();
    private void SugerirPrecioManual()
    {
        if (PrecioVentaSugerido.Calcular(MOnza, MLey, MDescuento, MTc, MMoneda) is { } p) MPrecio = Formato.Numero(p, 2);
    }

    public Func<byte[], int, int, string?> Decodificador => (p, w, h) => qr.Leer(p, w, h, bgra32: true);

    public override async Task AlCargarAsync(object? parametro)
    {
        Modo = parametro as string == "importar" ? "importar" : "exportar";
        var cfg = await config.ObtenerAsync();
        MTc = Formato.Numero(cfg.TipoCambioPorDefecto, 4);
        await Ejecutar(async () =>
        {
            LotesExportables.Clear();
            foreach (var l in await lotes.ListarAsync(EstadoLote.Cerrado, EstadoLote.EnViaje)) LotesExportables.Add(l);
            CodigosImportables.Clear();
            foreach (var l in LotesExportables) CodigosImportables.Add(l.Codigo);
            Compradores.Clear();
            foreach (var c in await ventas.ListarCompradoresAsync()) Compradores.Add(c);
        });
        LoteExportar = parametro is int id ? LotesExportables.FirstOrDefault(l => l.Id == id) : LotesExportables.FirstOrDefault();
        MCodigoLote = LotesExportables.FirstOrDefault(l => l.Estado == EstadoLote.EnViaje)?.Codigo ?? CodigosImportables.FirstOrDefault() ?? "";
        if (GastosManuales.Count == 0) GastosManuales.Add(new GastoFila());
        if (parametro is int) await Generar();
    }

    partial void OnIndiceQrChanged(int value) { OnPropertyChanged(nameof(QrActual)); OnPropertyChanged(nameof(TextoQr)); }
    partial void OnLoteExportarChanged(ResumenLoteDto? value) { Salida = null; ImagenesQr.Clear(); OnIndiceQrChanged(0); }

    [RelayCommand]
    private async Task Generar()
    {
        if (LoteExportar is not { } l) return;
        await Ejecutar(async () =>
        {
            Salida = await paquetes.GenerarSalidaAsync(l.Id);
            ImagenesQr.Clear();
            foreach (var png in Salida.ImagenesQrPng) ImagenesQr.Add(Imagenes.DesdePng(png));
            IndiceQr = 0; OnIndiceQrChanged(0);
        }, l.Estado == EstadoLote.Cerrado ? $"QR generado · {l.Codigo} marcado EN VIAJE" : "QR generado");
    }

    [RelayCommand] private void SiguienteQr() { if (ImagenesQr.Count > 0) IndiceQr = (IndiceQr + 1) % ImagenesQr.Count; }
    [RelayCommand] private void AnteriorQr() { if (ImagenesQr.Count > 0) IndiceQr = (IndiceQr - 1 + ImagenesQr.Count) % ImagenesQr.Count; }

    // ───── Importar por QR ─────

    /// <summary>Recibe el texto de un QR (cámara, imagen o pegado). Acumula fragmentos hasta completar.</summary>
    public async void ProcesarQr(string texto)
    {
        try
        {
            foreach (var linea in texto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
            {
                if (_acumulador.Agregar(linea.Trim())) System.Media.SystemSounds.Asterisk.Play();
            }
            Progreso = _acumulador.Progreso;
            if (!_acumulador.Completo) return;
            if (_acumulador.Tipo != TiposPaquete.Liquidacion)
                throw new ReglaNegocioException("QR", $"Este QR es un paquete {_acumulador.Tipo}; aquí se importa el QR de retorno (LIQ_IN) del celular.");
            PaqueteLeido = paquetes.LeerRetorno(_acumulador.Unir());
            VistaPaquete = CodecPaquetes.TextoLegible(PaqueteLeido);
            Advertencias = await paquetes.RevisarRetornoAsync(PaqueteLeido);
        }
        catch (Exception e) when (e is ReglaNegocioException or FormatException or InvalidOperationException)
        {
            Notificaciones.Advertencia("QR no válido", e.Message);
            if (e is not InvalidOperationException) Reiniciar();
        }
    }

    [RelayCommand]
    private void Reiniciar()
    {
        _acumulador.Reiniciar(); Progreso = _acumulador.Progreso; PaqueteLeido = null; VistaPaquete = null;
        Advertencias = []; Resultado = null;
    }

    [RelayCommand]
    private void ProcesarPegado()
    {
        if (string.IsNullOrWhiteSpace(TextoPegado)) return;
        ProcesarQr(TextoPegado);
        TextoPegado = "";
    }

    public void ProcesarImagen(BitmapSource imagen)
    {
        var (pixeles, w, h) = Imagenes.PixelesDe(imagen);
        var texto = qr.Leer(pixeles, w, h, bgra32: true);
        if (texto is null) Notificaciones.Advertencia("Sin QR", "No se encontró un código QR legible en la imagen.");
        else ProcesarQr(texto);
    }

    [RelayCommand]
    private async Task ConfirmarImportacion()
    {
        if (PaqueteLeido is null) return;
        await Ejecutar(async () =>
        {
            Resultado = await paquetes.ImportarRetornoAsync(PaqueteLeido);
            MostrarResultado(Resultado);
        });
    }

    // ───── Importar manual ─────

    [RelayCommand] private void AgregarGasto() => GastosManuales.Add(new GastoFila());
    [RelayCommand] private void QuitarGasto(GastoFila g) => GastosManuales.Remove(g);

    [RelayCommand]
    private async Task ImportarManual()
    {
        if (Formato.Decimal(MPeso) is not { } peso || Formato.Decimal(MLey) is not { } ley
            || Formato.Decimal(MPrecio) is not { } precio || Formato.Decimal(MTc) is not { } tc)
        { Notificaciones.Advertencia("Datos incompletos", "Peso entregado, ley real, precio por gramo y TC deben ser números."); return; }
        if (!PrecioVentaSugerido.Opcional(MOnza, out var onza) || !PrecioVentaSugerido.Opcional(MDescuento, out var desc))
        { Notificaciones.Advertencia("Datos inválidos", "Onza y descuento % deben ser números (o quedar vacíos)."); return; }

        var gastosDto = new List<GastoManualDto>();
        foreach (var g in GastosManuales.Where(g => !string.IsNullOrWhiteSpace(g.Monto)))
        {
            if (Formato.Decimal(g.Monto) is not { } m) { Notificaciones.Advertencia("Gasto inválido", $"Monto no numérico: {g.Monto}"); return; }
            gastosDto.Add(new GastoManualDto(g.Categoria, m, g.Descripcion, g.Moneda, g.Moneda == Monedas.PEN ? 1m : tc));
        }
        await Ejecutar(async () =>
        {
            Resultado = await paquetes.ImportarRetornoManualAsync(new LiquidacionManualDto(MCodigoLote, MFecha, MComprador, peso, ley, precio,
                MMoneda, tc, MComprobante, gastosDto, onza, desc));
            MostrarResultado(Resultado);
        });
    }

    private void MostrarResultado(ResultadoImportacion r)
    {
        if (r.YaImportado) Notificaciones.Advertencia("Ya importado", r.Mensaje);
        else if (r.Exito) Notificaciones.Exito("Importación completa", r.Mensaje);
        foreach (var a in r.Advertencias) Notificaciones.Advertencia("Revisar", a);
    }

    [RelayCommand]
    private void VerLiquidacion()
    {
        if (Resultado?.Liquidacion is { } l) nav.Ir<LiquidacionViewModel>(l.LoteId);
    }
}

/// <summary>Precio por gramo de la venta a partir de la liquidación del comprador (misma fórmula que en compras).</summary>
internal static class PrecioVentaSugerido
{
    public static decimal? Calcular(string onza, string ley, string descuento, string tc, string moneda)
    {
        if (Formato.Decimal(onza) is not { } o || o <= 0 || Formato.Decimal(ley) is not { } l
            || Formato.Decimal(descuento) is not { } d || d is < 0 or >= 100) return null;
        l = CalculadoraOro.LeyDesdeEntrada(l);
        if (!CalculadoraOro.LeyValida(l)) return null;
        var dolar = moneda == Monedas.USD ? 1m : Formato.Decimal(tc) ?? 0;
        return dolar > 0 ? CalculadoraOro.PrecioGramoConDescuento(o, l, d, dolar) : null;
    }

    /// <summary>Vacío → null (válido); número → valor; otra cosa → inválido.</summary>
    public static bool Opcional(string texto, out decimal? valor)
    {
        valor = null;
        if (string.IsNullOrWhiteSpace(texto)) return true;
        if (Formato.Decimal(texto) is not { } v) return false;
        valor = v; return true;
    }
}
