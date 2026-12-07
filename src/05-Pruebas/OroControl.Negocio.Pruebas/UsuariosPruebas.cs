using Microsoft.EntityFrameworkCore;
using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Negocio.Excepciones;
using OroControl.Negocio.Servicios;

namespace OroControl.Negocio.Pruebas;

public class UsuariosPruebas
{
    [Fact]
    public async Task PrimerAdministrador_SoloCuandoNoHayUsuarios()
    {
        await using var e = new Entorno();
        Assert.False(await e.Usuarios.ExistenUsuariosAsync());
        var admin = await e.Usuarios.CrearPrimerAdministradorAsync(" Guido ", "Guido Pérez", "clave123");
        Assert.Equal("guido", admin.NombreUsuario);
        Assert.True(admin.EsAdministrador);
        Assert.Equal(admin.Id, e.Sesion.Id);
        await Assert.ThrowsAsync<ReglaNegocioException>(() => e.Usuarios.CrearPrimerAdministradorAsync("otro", "Otro", "clave123"));
    }

    [Fact]
    public async Task IniciarSesion_ValidaClave_Mayusculas_YActivo()
    {
        await using var e = new Entorno();
        await e.Usuarios.CrearPrimerAdministradorAsync("guido", "Guido", "clave123");
        var op = await e.Usuarios.GuardarAsync(new GuardarUsuarioDto(0, "rosa", "Rosa Condori", RolUsuario.Operador, true, "rosa1"));
        e.Usuarios.CerrarSesion();
        Assert.Null(e.Sesion.Id);

        await Assert.ThrowsAsync<ReglaNegocioException>(() => e.Usuarios.IniciarSesionAsync("rosa", "mala"));
        await Assert.ThrowsAsync<ReglaNegocioException>(() => e.Usuarios.IniciarSesionAsync("nadie", "rosa1"));
        var u = await e.Usuarios.IniciarSesionAsync("ROSA", "rosa1");
        Assert.Equal(op.Id, u.Id);
        Assert.Equal(e.Reloj.Ahora, (await e.Usuarios.IniciarSesionAsync("rosa", "rosa1")).UltimoIngreso);

        await e.Usuarios.IniciarSesionAsync("guido", "clave123");
        await e.Usuarios.GuardarAsync(new GuardarUsuarioDto(op.Id, "rosa", "Rosa Condori", RolUsuario.Operador, false, null));
        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(() => e.Usuarios.IniciarSesionAsync("rosa", "rosa1"));
        Assert.Contains("desactivado", ex.Message);
    }

    [Fact]
    public async Task Permisos_OperadorNoGestionaUsuarios_YQuedaUnAdministrador()
    {
        await using var e = new Entorno();
        var admin = await e.Usuarios.CrearPrimerAdministradorAsync("guido", "Guido", "clave123");
        var ex = await Assert.ThrowsAsync<ReglaNegocioException>(() =>
            e.Usuarios.GuardarAsync(new GuardarUsuarioDto(admin.Id, "guido", "Guido", RolUsuario.Operador, true, null)));
        Assert.Contains("al menos un administrador", ex.Message);

        await e.Usuarios.GuardarAsync(new GuardarUsuarioDto(0, "rosa", "Rosa", RolUsuario.Operador, true, "rosa1"));
        await e.Usuarios.IniciarSesionAsync("rosa", "rosa1");
        await Assert.ThrowsAsync<ReglaNegocioException>(() => e.Usuarios.ListarAsync());
        await Assert.ThrowsAsync<ReglaNegocioException>(() =>
            e.Usuarios.GuardarAsync(new GuardarUsuarioDto(0, "x", "X", RolUsuario.Administrador, true, "xxxx")));
    }

    [Fact]
    public async Task Clave_SeGuardaComoHashConSal()
    {
        await using var e = new Entorno();
        await e.Usuarios.CrearPrimerAdministradorAsync("guido", "Guido", "clave123");
        await using var ctx = e.Base.CreateDbContext();
        var hash = (await ctx.Usuarios.SingleAsync()).HashClave;
        Assert.DoesNotContain("clave123", hash);
        Assert.StartsWith("PBKDF2-SHA256$", hash);
        Assert.True(Clave.Verificar("clave123", hash));
        Assert.False(Clave.Verificar("clave124", hash));
        Assert.NotEqual(Clave.Hash("clave123"), Clave.Hash("clave123"));
        await Assert.ThrowsAsync<ReglaNegocioException>(() =>
            e.Usuarios.GuardarAsync(new GuardarUsuarioDto(0, "corta", "Corta", RolUsuario.Operador, true, "123")));
    }

    /// <summary>Cada registro guarda quién lo hizo, sin que los servicios lo pidan (InterceptorAuditoria).</summary>
    [Fact]
    public async Task Auditoria_CadaRegistroGuardaSuUsuario()
    {
        await using var e = new Entorno();
        var guido = await e.Usuarios.CrearPrimerAdministradorAsync("guido", "Guido Pérez", "clave123");
        var rosa = await e.Usuarios.GuardarAsync(new GuardarUsuarioDto(0, "rosa", "Rosa Condori", RolUsuario.Operador, true, "rosa1"));

        var p = await e.CrearProveedorAsync();                     // Guido
        await e.CajaDiaria.AbrirAsync(50_000m, null);              // Guido abre
        await e.Usuarios.IniciarSesionAsync("rosa", "rosa1");
        var compra = await e.ComprarAsync(p);                      // Rosa compra
        await e.Gastos.RegistrarTiendaAsync(new NuevoGastoTiendaDto(CategoriaGasto.Alimentacion, 15m, null));
        await e.Usuarios.IniciarSesionAsync("guido", "clave123");
        await e.Compras.AnularAsync(compra.CompraId, "Ley mal medida");   // Guido anula
        await e.CajaDiaria.CerrarAsync(await e.Caja.SaldoAsync(), null); // Guido cierra

        await using var ctx = e.Base.CreateDbContext();
        Assert.Equal(guido.Id, (await ctx.Proveedores.SingleAsync()).UsuarioId);
        var c = await ctx.Compras.SingleAsync();
        Assert.Equal(rosa.Id, c.UsuarioId);
        Assert.Equal(guido.Id, c.UsuarioAnulacionId);
        Assert.Equal(rosa.Id, (await ctx.Lotes.SingleAsync()).UsuarioId);
        Assert.Equal(rosa.Id, (await ctx.Gastos.SingleAsync()).UsuarioId);
        var dia = await ctx.CajasDia.SingleAsync();
        Assert.Equal(guido.Id, dia.UsuarioId);
        Assert.Equal(guido.Id, dia.UsuarioCierreId);
        Assert.All(await ctx.CajaMovimientos.ToListAsync(), m => Assert.NotNull(m.UsuarioId));

        var dto = (await e.Compras.ListarPorLoteAsync(c.LoteId)).Single();
        Assert.Equal("Rosa Condori", dto.Usuario);
        Assert.Equal("Guido Pérez", dto.UsuarioAnulacion);
        Assert.Contains(await e.Caja.ListarAsync(), m => m.Usuario == "Rosa Condori" && m.Tipo == TipoMovimientoCaja.Compra);
        Assert.Equal("Guido Pérez", (await e.CajaDiaria.HistorialAsync()).Single().UsuarioCierre);
    }

    [Fact]
    public async Task SinSesion_ElAutorQuedaVacio()
    {
        await using var e = new Entorno();
        await e.CrearProveedorAsync();
        await using var ctx = e.Base.CreateDbContext();
        Assert.Null((await ctx.Proveedores.SingleAsync()).UsuarioId);
    }
}
