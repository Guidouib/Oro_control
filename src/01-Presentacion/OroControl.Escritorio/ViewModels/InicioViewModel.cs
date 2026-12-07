using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OroControl.Entidades.Dtos;
using OroControl.Escritorio.Infraestructura;
using OroControl.Negocio.Calculo;
using OroControl.Negocio.Contratos;

namespace OroControl.Escritorio.ViewModels;

/// <summary>Panel de Control (§7–9 del brief): situación actual de un vistazo.</summary>
public sealed partial class InicioViewModel(IServicioReportes reportes, IServicioCotizacion cotizacion, INavegador nav,
    Notificaciones n) : PaginaVM(n)
{
    [ObservableProperty] private PanelInicioDto? _panel;
    [ObservableProperty] private CotizacionVigenteDto? _cotizacion;

    public decimal? PrecioGramoLocal => Cotizacion is { Disponible: true } c ? CalculadoraOro.PrecioGramoFinoLocal(c.OnzaUsd, c.TipoCambio) : null;
    public decimal? OnzaLocal => Cotizacion is { Disponible: true } c ? CalculadoraOro.PrecioOnzaLocal(c.OnzaUsd, c.TipoCambio) : null;
    public decimal? PesoLoteKg => Panel?.LoteAbierto is { } l ? Math.Round(l.PesoBruto / 1000m, 3) : null;
    public string Antiguedad => Cotizacion is { Disponible: true } c
        ? $"{c.Fuente} · actualizada {c.FechaHora.ToLocalTime():HH:mm} ({Formato.Antiguedad(c.FechaHora)})" : "Sin cotización: ingrésala a mano";

    partial void OnCotizacionChanged(CotizacionVigenteDto? value)
    {
        OnPropertyChanged(nameof(PrecioGramoLocal)); OnPropertyChanged(nameof(OnzaLocal)); OnPropertyChanged(nameof(Antiguedad));
    }
    public decimal? UltimoMes => Panel?.EvolucionUtilidad.LastOrDefault()?.Valor;

    partial void OnPanelChanged(PanelInicioDto? value) { OnPropertyChanged(nameof(PesoLoteKg)); OnPropertyChanged(nameof(UltimoMes)); }

    public override Task AlCargarAsync(object? parametro) => Cargar();

    [RelayCommand]
    private Task Cargar() => Ejecutar(async () =>
    {
        Cotizacion = await cotizacion.ObtenerVigenteAsync();
        Panel = await reportes.PanelInicioAsync();
    });

    [RelayCommand]
    private Task Refrescar() => Ejecutar(async () =>
    {
        Cotizacion = await cotizacion.RefrescarAsync();
        Panel = await reportes.PanelInicioAsync();
    });

    [RelayCommand] private void IngresarManual() => nav.Ir<CotizacionViewModel>("manual");
    [RelayCommand] private void NuevaCompra() => nav.Ir<CompraViewModel>();
    [RelayCommand] private void VerLote() => nav.Ir<LotesViewModel>();
}
