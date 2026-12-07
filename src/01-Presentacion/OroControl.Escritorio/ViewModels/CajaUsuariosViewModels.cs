using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Escritorio.Infraestructura;
using OroControl.Negocio.Contratos;

namespace OroControl.Escritorio.ViewModels;

/// <summary>
/// Caja: el día (apertura → compras y gastos de tienda → cierre con arqueo), el libro de movimientos y los
/// cierres anteriores.
/// </summary>
public sealed partial class CajaViewModel(IServicioCaja caja, IServicioCajaDiaria cajaDiaria, IServicioGasto gastos,
    IServicioUsuario usuarios, IDialogos dialogos, Notificaciones n) : PaginaVM(n)
{
    public ObservableCollection<CajaMovimientoDto> Movimientos { get; } = [];
    public ObservableCollection<CajaDiaDto> Cierres { get; } = [];
    public IReadOnlyList<CategoriaGasto> CategoriasTienda { get; } = CategoriasGasto.Tienda;

    [ObservableProperty] private decimal _saldo;
    [ObservableProperty] private decimal _entradasMes;
    [ObservableProperty] private decimal _salidasMes;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HayCajaAbierta), nameof(AvisoCajaVieja), nameof(OtrosMovimientos))]
    private ResumenCajaDiaDto? _dia;
    [ObservableProperty] private bool _soloDelDia = true;

    [ObservableProperty] private CategoriaGasto _gastoCategoria = CategoriaGasto.Alimentacion;
    [ObservableProperty] private string _gastoMonto = "";
    [ObservableProperty] private string? _gastoDescripcion;

    public bool HayCajaAbierta => Dia is not null;
    public bool EsAdministrador => usuarios.Actual?.EsAdministrador == true;

    /// <summary>Aviso si quedó abierta la caja de un día anterior.</summary>
    public string? AvisoCajaVieja => Dia is { } d && d.Caja.Fecha < DateOnly.FromDateTime(DateTime.Today)
        ? $"Esta caja es del {d.Caja.Fecha:dd/MM/yyyy} y sigue abierta. Ciérrala con su arqueo para abrir la de hoy."
        : null;

    /// <summary>Ventas, aportes, retiros y anulaciones del día, neto (lo que no es compra ni gasto).</summary>
    public decimal OtrosMovimientos => Dia is { } d ? d.Ventas + d.Aportes - d.Retiros + d.Anulaciones : 0;

    public override Task AlCargarAsync(object? parametro) => Cargar();

    private Task Cargar() => Ejecutar(async () =>
    {
        Saldo = await caja.SaldoAsync();
        Dia = await cajaDiaria.ResumenAbiertaAsync();
        (EntradasMes, SalidasMes) = await caja.ResumenMesAsync();
        Cierres.Clear();
        foreach (var c in (await cajaDiaria.HistorialAsync()).Where(c => !c.Abierta)) Cierres.Add(c);
        await CargarMovimientos();
    });

    partial void OnSoloDelDiaChanged(bool value) => _ = Ejecutar(CargarMovimientos);

    private async Task CargarMovimientos()
    {
        var movs = SoloDelDia && Dia is { } d ? d.Movimientos : await caja.ListarAsync();
        Movimientos.Clear();
        foreach (var m in movs) Movimientos.Add(m);
    }

    [RelayCommand]
    private async Task AbrirCaja()
    {
        var texto = dialogos.PedirTexto("Abrir caja del día",
            $"Cuenta el efectivo con el que empiezas y escríbelo (S/).\nSegún el libro debería haber {Formato.Soles(Saldo)}: " +
            "si traes más o menos, la diferencia queda como aporte o retiro.", Formato.Numero(Saldo));
        if (texto is null) return;
        if (Formato.Decimal(texto) is not { } monto) { Notificaciones.Advertencia("Monto inválido", "Escribe un número."); return; }
        if (await Ejecutar(() => cajaDiaria.AbrirAsync(monto, null), $"Caja abierta con {Formato.Soles(monto)}"))
            await Cargar();
    }

    [RelayCommand]
    private async Task CerrarCaja()
    {
        if (Dia is not { } d) return;
        var resumen =
            $"Apertura:            {Formato.Soles(d.Apertura)}\n" +
            $"− Compras ({d.NumeroCompras}):        {Formato.Soles(d.Compras)}   ({Formato.Gramos(d.PesoComprado)} · {Formato.Gramos(d.GramosFinosComprados)} finos)\n" +
            $"− Gastos de tienda:   {Formato.Soles(d.GastosTienda)}\n" +
            (d.GastosViaje != 0 ? $"− Gastos de viaje:    {Formato.Soles(d.GastosViaje)}\n" : "") +
            (OtrosMovimientos != 0 ? $"± Ventas, aportes, retiros: {Formato.SolesConSigno(OtrosMovimientos)}\n" : "") +
            $"\nSaldo esperado:      {Formato.Soles(d.SaldoEsperado)}\n\n" +
            "Cuenta el efectivo que hay en caja y escríbelo (S/):";
        var texto = dialogos.PedirTexto($"Cerrar caja del {d.Caja.Fecha:dd/MM/yyyy}", resumen, Formato.Numero(d.SaldoEsperado));
        if (texto is null) return;
        if (Formato.Decimal(texto) is not { } contado) { Notificaciones.Advertencia("Monto inválido", "Escribe un número."); return; }

        string? nota = null;
        var diferencia = contado - d.SaldoEsperado;
        if (diferencia != 0)
        {
            nota = dialogos.PedirTexto(diferencia > 0 ? "Sobrante en caja" : "Faltante en caja",
                $"Contaste {Formato.Soles(contado)} y se esperaba {Formato.Soles(d.SaldoEsperado)}: " +
                $"{(diferencia > 0 ? "sobran" : "faltan")} {Formato.Soles(Math.Abs(diferencia))}.\nEscribe una nota que lo explique:");
            if (string.IsNullOrWhiteSpace(nota)) { Notificaciones.Advertencia("Falta la nota", "Con diferencia, el cierre necesita una explicación."); return; }
        }
        var titulo = diferencia == 0 ? "Caja cerrada: cuadra exacto"
            : $"Caja cerrada con {(diferencia > 0 ? "sobrante" : "faltante")} de {Formato.Soles(Math.Abs(diferencia))}";
        if (await Ejecutar(() => cajaDiaria.CerrarAsync(contado, nota), titulo))
            await Cargar();
    }

    [RelayCommand]
    private async Task Reabrir(CajaDiaDto? c)
    {
        if (c is null) return;
        var motivo = dialogos.PedirTexto($"Reabrir la caja del {c.Fecha:dd/MM/yyyy}",
            "Solo un administrador puede hacerlo y queda registrado. El ajuste del arqueo ya hecho se mantiene. Motivo:");
        if (string.IsNullOrWhiteSpace(motivo)) return;
        if (await Ejecutar(async () => { usuarios.ExigirAdministrador(); await cajaDiaria.ReabrirAsync(c.Id, motivo); }, "Caja reabierta"))
            await Cargar();
    }

    [RelayCommand]
    private async Task RegistrarGastoTienda()
    {
        if (Formato.Decimal(GastoMonto) is not { } monto) { Notificaciones.Advertencia("Monto inválido", "Escribe el monto del gasto."); return; }
        string? lote = null;
        if (await Ejecutar(async () => lote = (await gastos.RegistrarTiendaAsync(new NuevoGastoTiendaDto(GastoCategoria, monto, GastoDescripcion))).CodigoLote))
        {
            Notificaciones.Exito("Gasto de tienda registrado", $"Salió de la caja del día y se cargó al lote {lote}.");
            GastoMonto = ""; GastoDescripcion = null;
            await Cargar();
        }
    }

    [RelayCommand] private Task Aporte() => Movimiento(true);
    [RelayCommand] private Task Retiro() => Movimiento(false);

    private async Task Movimiento(bool aporte)
    {
        var texto = dialogos.PedirTexto(aporte ? "Registrar aporte" : "Registrar retiro", "Monto en soles (S/):");
        if (texto is null) return;
        if (Formato.Decimal(texto) is not { } monto) { Notificaciones.Advertencia("Monto inválido", "Escribe un número."); return; }
        var glosa = dialogos.PedirTexto("Descripción", "Descripción del movimiento (opcional):");
        var ok = await Ejecutar(() => aporte ? caja.RegistrarAporteAsync(monto, NullSiVacio(glosa)) : caja.RegistrarRetiroAsync(monto, NullSiVacio(glosa)),
            aporte ? "Aporte registrado" : "Retiro registrado");
        if (ok) await Cargar();
    }

    private static string? NullSiVacio(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
}

/// <summary>Sistema › Usuarios (solo administradores).</summary>
public sealed partial class UsuariosViewModel(IServicioUsuario usuarios, Notificaciones n) : PaginaVM(n)
{
    public ObservableCollection<UsuarioDto> Usuarios { get; } = [];
    public IReadOnlyList<RolUsuario> Roles { get; } = Enum.GetValues<RolUsuario>();

    [ObservableProperty] private UsuarioDto? _seleccionado;
    [ObservableProperty] private bool _editando;
    [ObservableProperty] private int _id;
    [ObservableProperty] private string _nombreUsuario = "";
    [ObservableProperty] private string _nombreCompleto = "";
    [ObservableProperty] private RolUsuario _rol = RolUsuario.Operador;
    [ObservableProperty] private bool _activo = true;
    /// <summary>La vista la llena desde un PasswordBox; "" la limpia.</summary>
    [ObservableProperty] private string _clave = "";

    public string TituloFormulario => Id == 0 ? "Nuevo usuario" : "Editar usuario";
    public string AyudaClave => Id == 0 ? "Contraseña (mínimo 4 caracteres)" : "Nueva contraseña (vacía = no cambiarla)";

    partial void OnIdChanged(int value)
    {
        OnPropertyChanged(nameof(TituloFormulario));
        OnPropertyChanged(nameof(AyudaClave));
    }

    public override Task AlCargarAsync(object? parametro) => Cargar();

    private Task Cargar(int? id = null) => Ejecutar(async () =>
    {
        Usuarios.Clear();
        foreach (var u in await usuarios.ListarAsync()) Usuarios.Add(u);
        Seleccionado = Usuarios.FirstOrDefault(u => u.Id == id) ?? Usuarios.FirstOrDefault();
    });

    partial void OnSeleccionadoChanged(UsuarioDto? value) => Editando = false;

    [RelayCommand]
    private void Nuevo()
    {
        Seleccionado = null;
        Id = 0; NombreUsuario = ""; NombreCompleto = ""; Rol = RolUsuario.Operador; Activo = true; Clave = "";
        Editando = true;
    }

    [RelayCommand]
    private void Editar()
    {
        if (Seleccionado is not { } u) return;
        Id = u.Id; NombreUsuario = u.NombreUsuario; NombreCompleto = u.NombreCompleto; Rol = u.Rol; Activo = u.Activo; Clave = "";
        Editando = true;
    }

    [RelayCommand] private void Cancelar() { Editando = false; Clave = ""; }

    [RelayCommand]
    private async Task Guardar()
    {
        UsuarioDto? guardado = null;
        if (await Ejecutar(async () => guardado = await usuarios.GuardarAsync(
                new GuardarUsuarioDto(Id, NombreUsuario, NombreCompleto, Rol, Activo, string.IsNullOrEmpty(Clave) ? null : Clave)),
                Id == 0 ? "Usuario creado" : "Usuario guardado"))
        {
            Clave = "";
            await Cargar(guardado?.Id);
        }
    }
}
