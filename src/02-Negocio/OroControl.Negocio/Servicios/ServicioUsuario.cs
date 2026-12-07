using System.Security.Cryptography;
using OroControl.AccesoDatos;
using OroControl.AccesoDatos.Contratos;
using OroControl.Entidades.Dtos;
using OroControl.Entidades.Enums;
using OroControl.Entidades.Modelos;
using OroControl.Negocio.Contratos;
using OroControl.Negocio.Excepciones;
using OroControl.Negocio.Validadores;

namespace OroControl.Negocio.Servicios;

/// <summary>
/// Usuarios, inicio de sesión y permisos. La sesión vive en <see cref="SesionUsuario"/>: desde que alguien
/// ingresa, cada fila que se inserta lleva su Id (InterceptorAuditoria).
/// </summary>
public sealed class ServicioUsuario(IFabricaUnidadDeTrabajo fabrica, IReloj reloj, SesionUsuario sesion) : IServicioUsuario
{
    public const int LargoMinimoClave = 4;

    public UsuarioDto? Actual { get; private set; }

    public event EventHandler? SesionCambiada;

    public async Task<bool> ExistenUsuariosAsync()
    {
        await using var uow = fabrica.Crear();
        return await uow.Usuarios.ExisteAsync(_ => true);
    }

    public async Task<UsuarioDto> CrearPrimerAdministradorAsync(string nombreUsuario, string nombreCompleto, string clave)
    {
        await using var uow = fabrica.Crear();
        var u = await uow.EjecutarEnTransaccionAsync(async () =>
        {
            if (await uow.Usuarios.ExisteAsync(_ => true))
                throw new ReglaNegocioException("USR", "Ya existen usuarios: pide a un administrador que te cree uno.");
            var nuevo = Nuevo(nombreUsuario, nombreCompleto, RolUsuario.Administrador, clave);
            await uow.Usuarios.AgregarAsync(nuevo);
            return nuevo;
        });
        return Iniciar(u);
    }

    public async Task<UsuarioDto> IniciarSesionAsync(string nombreUsuario, string clave)
    {
        const string invalido = "Usuario o contraseña incorrectos.";
        var nombre = Normalizar(nombreUsuario);
        await using var uow = fabrica.Crear();
        var u = (await uow.Usuarios.ListarAsync(x => x.NombreUsuario == nombre)).FirstOrDefault();
        if (u is null || !Clave.Verificar(clave ?? "", u.HashClave)) throw new ReglaNegocioException("USR", invalido);
        if (!u.Activo) throw new ReglaNegocioException("USR", "Este usuario está desactivado. Habla con un administrador.");
        u.UltimoIngreso = reloj.Ahora;
        await uow.GuardarCambiosAsync();
        return Iniciar(u);
    }

    /// <summary>Solo para el modo demo: ingresa con el primer administrador activo, sin contraseña.</summary>
    public async Task<UsuarioDto?> IniciarSesionDemoAsync()
    {
        await using var uow = fabrica.Crear();
        var u = (await uow.Usuarios.ListarAsync(x => x.Activo && x.Rol == RolUsuario.Administrador)).OrderBy(x => x.Id).FirstOrDefault();
        return u is null ? null : Iniciar(u);
    }

    public void CerrarSesion()
    {
        sesion.Id = null;
        Actual = null;
        SesionCambiada?.Invoke(this, EventArgs.Empty);
    }

    public async Task<IReadOnlyList<UsuarioDto>> ListarAsync()
    {
        ExigirAdministrador();
        await using var uow = fabrica.Crear();
        return (await uow.Usuarios.ListarAsync()).OrderBy(u => u.NombreUsuario).Select(ADto).ToList();
    }

    public async Task<UsuarioDto> GuardarAsync(GuardarUsuarioDto dto)
    {
        ExigirAdministrador();
        if (!Enum.IsDefined(dto.Rol)) throw new ReglaNegocioException("VAL", "Rol inválido.");
        await using var uow = fabrica.Crear();
        var u = await uow.EjecutarEnTransaccionAsync(async () =>
        {
            Validar.Requerido(dto.NombreUsuario, "El nombre de usuario");
            var nombre = Normalizar(dto.NombreUsuario);
            if (nombre.Any(char.IsWhiteSpace)) throw new ReglaNegocioException("VAL", "El nombre de usuario no puede tener espacios.");
            if (await uow.Usuarios.ExisteAsync(x => x.NombreUsuario == nombre && x.Id != dto.Id))
                throw new ReglaNegocioException("USR", $"Ya existe el usuario \"{nombre}\".");

            if (dto.Id == 0)
            {
                var nuevo = Nuevo(dto.NombreUsuario, dto.NombreCompleto, dto.Rol, dto.Clave ?? "");
                nuevo.Activo = dto.Activo;
                await uow.Usuarios.AgregarAsync(nuevo);
                return nuevo;
            }

            var u = await uow.Usuarios.ObtenerPorIdAsync(dto.Id) ?? throw new ReglaNegocioException("VAL", "El usuario no existe.");
            var dejaDeSerAdmin = u.Rol == RolUsuario.Administrador && u.Activo && (dto.Rol != RolUsuario.Administrador || !dto.Activo);
            if (dejaDeSerAdmin && !await uow.Usuarios.ExisteAsync(x => x.Id != u.Id && x.Activo && x.Rol == RolUsuario.Administrador))
                throw new ReglaNegocioException("USR", "Debe quedar al menos un administrador activo.");
            if (u.Id == Actual!.Id && !dto.Activo)
                throw new ReglaNegocioException("USR", "No puedes desactivar tu propio usuario.");

            Validar.Requerido(dto.NombreCompleto, "El nombre completo");
            u.NombreUsuario = nombre;
            u.NombreCompleto = dto.NombreCompleto.Trim();
            u.Rol = dto.Rol;
            u.Activo = dto.Activo;
            if (!string.IsNullOrEmpty(dto.Clave)) u.HashClave = HashValido(dto.Clave);
            return u;
        });
        if (u.Id == Actual?.Id) { Actual = ADto(u); SesionCambiada?.Invoke(this, EventArgs.Empty); }
        return ADto(u);
    }

    public async Task CambiarMiClaveAsync(string actual, string nueva)
    {
        if (Actual is null) throw new ReglaNegocioException("USR", "No hay sesión iniciada.");
        await using var uow = fabrica.Crear();
        var u = await uow.Usuarios.ObtenerPorIdAsync(Actual.Id) ?? throw new ReglaNegocioException("VAL", "El usuario no existe.");
        if (!Clave.Verificar(actual ?? "", u.HashClave)) throw new ReglaNegocioException("USR", "La contraseña actual no es correcta.");
        u.HashClave = HashValido(nueva);
        await uow.GuardarCambiosAsync();
    }

    public void ExigirAdministrador()
    {
        if (Actual is not { EsAdministrador: true })
            throw new ReglaNegocioException("PERMISO", "Solo un administrador puede hacer esto.");
    }

    // ───── Internos ─────

    private UsuarioDto Iniciar(Usuario u)
    {
        sesion.Id = u.Id;
        Actual = ADto(u);
        SesionCambiada?.Invoke(this, EventArgs.Empty);
        return Actual;
    }

    private Usuario Nuevo(string nombreUsuario, string nombreCompleto, RolUsuario rol, string clave)
    {
        Validar.Requerido(nombreUsuario, "El nombre de usuario");
        Validar.Requerido(nombreCompleto, "El nombre completo");
        var nombre = Normalizar(nombreUsuario);
        if (nombre.Any(char.IsWhiteSpace)) throw new ReglaNegocioException("VAL", "El nombre de usuario no puede tener espacios.");
        return new Usuario
        {
            NombreUsuario = nombre, NombreCompleto = nombreCompleto.Trim(), Rol = rol, Activo = true,
            HashClave = HashValido(clave), FechaCreacion = reloj.Ahora,
        };
    }

    private static string HashValido(string clave)
    {
        if (string.IsNullOrEmpty(clave) || clave.Length < LargoMinimoClave)
            throw new ReglaNegocioException("VAL", $"La contraseña debe tener al menos {LargoMinimoClave} caracteres.");
        return Clave.Hash(clave);
    }

    /// <summary>Sin espacios alrededor y en minúsculas: "Guido" y "guido " son el mismo usuario.</summary>
    private static string Normalizar(string? nombre) => (nombre ?? "").Trim().ToLowerInvariant();

    internal static UsuarioDto ADto(Usuario u)
        => new(u.Id, u.NombreUsuario, u.NombreCompleto, u.Rol, u.Activo, u.FechaCreacion, u.UltimoIngreso);

    /// <summary>Id → nombre para mostrar quién registró cada fila.</summary>
    internal static async Task<IReadOnlyDictionary<int, string>> NombresAsync(IUnidadDeTrabajo uow)
        => (await uow.Usuarios.ListarAsync()).ToDictionary(u => u.Id, u => u.NombreCompleto);
}

/// <summary>PBKDF2-SHA256 con sal aleatoria de 16 bytes y 100 000 iteraciones.</summary>
public static class Clave
{
    private const string Algoritmo = "PBKDF2-SHA256";
    private const int Iteraciones = 100_000, LargoSal = 16, LargoHash = 32;

    public static string Hash(string clave)
    {
        var sal = RandomNumberGenerator.GetBytes(LargoSal);
        var hash = Rfc2898DeriveBytes.Pbkdf2(clave, sal, Iteraciones, HashAlgorithmName.SHA256, LargoHash);
        return $"{Algoritmo}${Iteraciones}${Convert.ToBase64String(sal)}${Convert.ToBase64String(hash)}";
    }

    public static bool Verificar(string clave, string guardado)
    {
        var partes = guardado.Split('$');
        if (partes.Length != 4 || partes[0] != Algoritmo || !int.TryParse(partes[1], out var it)) return false;
        try
        {
            var sal = Convert.FromBase64String(partes[2]);
            var esperado = Convert.FromBase64String(partes[3]);
            var hash = Rfc2898DeriveBytes.Pbkdf2(clave, sal, it, HashAlgorithmName.SHA256, esperado.Length);
            return CryptographicOperations.FixedTimeEquals(hash, esperado);
        }
        catch (FormatException) { return false; }
    }
}
