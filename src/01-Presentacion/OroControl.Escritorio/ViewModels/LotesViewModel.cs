using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Escritorio.Infraestructura;
using OroControl.Negocio.Contratos;

namespace OroControl.Escritorio.ViewModels;

public sealed partial class LotesViewModel(IServicioLote lotes, IServicioCompra compras, IDialogos dialogos, INavegador nav,
    Notificaciones n) : PaginaVM(n)
{
    public ObservableCollection<ResumenLoteDto> Lotes { get; } = [];
    public ObservableCollection<CompraDto> Compras { get; } = [];

    [ObservableProperty] private ResumenLoteDto? _seleccionado;

    public bool EsAbierto => Seleccionado?.Estado == EstadoLote.Abierto;
    public bool PuedeExportar => Seleccionado?.Estado is EstadoLote.Cerrado or EstadoLote.EnViaje;
    public bool PuedeLiquidar => Seleccionado?.Estado is EstadoLote.EnViaje or EstadoLote.Liquidado;
    public bool SinLotes => Lotes.Count == 0;

    public override Task AlCargarAsync(object? parametro) => Cargar(parametro as int?);

    private Task Cargar(int? loteId = null) => Ejecutar(async () =>
    {
        var id = loteId ?? Seleccionado?.Id;
        Lotes.Clear();
        foreach (var l in await lotes.ListarAsync()) Lotes.Add(l);
        Seleccionado = Lotes.FirstOrDefault(l => l.Id == id)
                       ?? Lotes.FirstOrDefault(l => l.Estado == EstadoLote.Abierto)
                       ?? Lotes.FirstOrDefault();
        OnPropertyChanged(nameof(SinLotes));
    });

    async partial void OnSeleccionadoChanged(ResumenLoteDto? value)
    {
        OnPropertyChanged(nameof(EsAbierto)); OnPropertyChanged(nameof(PuedeExportar)); OnPropertyChanged(nameof(PuedeLiquidar));
        Compras.Clear();
        if (value is null) return;
        foreach (var c in await compras.ListarPorLoteAsync(value.Id)) Compras.Add(c);
    }

    [RelayCommand] private void NuevaCompra() => nav.Ir<CompraViewModel>();

    [RelayCommand]
    private async Task CerrarLote()
    {
        if (Seleccionado is not { } l) return;
        if (!dialogos.Confirmar("Cerrar lote", $"Se cerrará {l.Codigo} con {l.NumeroCompras} compras y {Formato.Gramos(l.GramosFinos)} finos. "
                                + "Las próximas compras abrirán un lote nuevo.", "Cerrar lote")) return;
        if (await Ejecutar(() => lotes.CerrarAsync(l.Id), $"Lote {l.Codigo} cerrado")) await Cargar(l.Id);
    }

    [RelayCommand]
    private void Exportar()
    {
        if (Seleccionado is { } l) nav.Ir<TransferenciaViewModel>(l.Id);
    }

    [RelayCommand]
    private void Liquidar()
    {
        if (Seleccionado is { } l) nav.Ir<LiquidacionViewModel>(l.Id);
    }

    [RelayCommand]
    private async Task Anular(CompraDto c)
    {
        var motivo = dialogos.PedirTexto("Anular compra",
            $"La compra #{c.Id} de {c.Proveedor} ({Formato.Soles(c.MontoPagadoBase)}) no se edita: se anula y se devuelve el monto a caja. Motivo:");
        if (string.IsNullOrWhiteSpace(motivo)) return;
        if (await Ejecutar(() => compras.AnularAsync(c.Id, motivo), "Compra anulada")) await Cargar(Seleccionado?.Id);
    }

    [RelayCommand]
    private async Task AbrirLote()
    {
        ResumenLoteDto? nuevo = null;
        if (await Ejecutar(async () => nuevo = await lotes.AbrirAsync(), "Lote abierto")) await Cargar(nuevo?.Id);
    }
}
