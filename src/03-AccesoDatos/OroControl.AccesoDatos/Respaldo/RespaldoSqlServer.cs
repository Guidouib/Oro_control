using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Data.SqlClient;
using OroControl.AccesoDatos.Contratos;

namespace OroControl.AccesoDatos.Respaldo;

/// <summary>
/// §5.3 con SQL Server: <c>BACKUP DATABASE … WITH COPY_ONLY</c> (no altera la cadena de respaldos que el
/// administrador haga por su cuenta). SQL Server Express no admite COMPRESSION, por eso no se usa.
/// <para>
/// Quien escribe el .bak es el servicio de SQL Server, no el usuario. Si el servidor está en esta PC, el respaldo
/// va a %LOCALAPPDATA%\OroControl\Respaldos (visible para el usuario y copiable a la nube) y, la primera vez,
/// se le da al servicio permiso de escritura solo sobre esa carpeta. Si el servidor es remoto, el .bak queda en
/// la carpeta de respaldos por defecto del servidor.
/// </para>
/// </summary>
public sealed class RespaldoSqlServer(OpcionesBaseDatos opciones) : IRespaldoBaseDatos
{
    private const string Prefijo = "orocontrol_sql_";

    public const string MensajeAzure =
        "La base está en Azure SQL, que la respalda automáticamente: se puede restaurar a cualquier momento " +
        "de los últimos 7 días desde el portal de Azure. La app no genera un .bak.";

    public string RutaBaseDatos => opciones.Descripcion;
    public string CarpetaRespaldos => Path.Combine(OpcionesBaseDatos.CarpetaApp, "Respaldos");

    public async Task<string> RespaldarAsync(string? carpetaNube = null, int conservar = 30)
    {
        var baseDatos = new SqlConnectionStringBuilder(opciones.CadenaConexion).InitialCatalog;
        await using var cn = new SqlConnection(opciones.CadenaConexion);
        await cn.OpenAsync();

        // Azure SQL Database (EngineEdition 5) no admite BACKUP TO DISK: Azure hace sus propios respaldos.
        if (await EscalarAsync(cn, "SELECT CAST(SERVERPROPERTY('EngineEdition') AS nvarchar(10))") == "5")
            return MensajeAzure;

        var maquina = await EscalarAsync(cn, "SELECT CAST(SERVERPROPERTY('MachineName') AS nvarchar(128))");
        var local = string.Equals(maquina, Environment.MachineName, StringComparison.OrdinalIgnoreCase);
        var nombre = $"{Prefijo}{DateTime.Now:yyyyMMdd_HHmmss}.bak";

        if (!local)
        {
            var carpetaServidor = await EscalarAsync(cn, "SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS nvarchar(400))");
            var enServidor = Path.Combine(carpetaServidor, nombre);
            await BackupAsync(cn, baseDatos, enServidor);
            return $"{enServidor} (en el servidor {maquina})";
        }

        Directory.CreateDirectory(CarpetaRespaldos);
        var destino = Path.Combine(CarpetaRespaldos, nombre);
        try
        {
            await BackupAsync(cn, baseDatos, destino);
        }
        catch (SqlException ex) when (ex.Errors.Cast<SqlError>().Any(e => e.Number == 3201) && OperatingSystem.IsWindows())
        {
            // "Cannot open backup device… Access is denied": el servicio aún no puede escribir en la carpeta.
            await PermitirEscrituraAlServicioAsync(cn, CarpetaRespaldos);
            await BackupAsync(cn, baseDatos, destino);
        }

        foreach (var viejo in new DirectoryInfo(CarpetaRespaldos).GetFiles($"{Prefijo}*.bak")
                     .OrderByDescending(f => f.Name).Skip(conservar))
        {
            try { viejo.Delete(); } catch (IOException) { /* se reintenta en el próximo respaldo */ }
            catch (UnauthorizedAccessException) { }
        }

        // Copia del respaldo ya cerrado a la nube (§5.3).
        if (!string.IsNullOrWhiteSpace(carpetaNube) && Directory.Exists(carpetaNube))
            File.Copy(destino, Path.Combine(carpetaNube, nombre), overwrite: true);

        return destino;
    }

    public DateTime? UltimoRespaldo()
    {
        if (!Directory.Exists(CarpetaRespaldos)) return null;
        return new DirectoryInfo(CarpetaRespaldos).GetFiles($"{Prefijo}*.bak")
            .OrderByDescending(f => f.LastWriteTime).FirstOrDefault()?.LastWriteTime;
    }

    private static async Task BackupAsync(SqlConnection cn, string baseDatos, string ruta)
    {
        await using var cmd = new SqlCommand(
            "BACKUP DATABASE @bd TO DISK = @ruta WITH COPY_ONLY, INIT, CHECKSUM, NAME = N'OroControl (respaldo de la app)';", cn)
        { CommandTimeout = 600 };
        cmd.Parameters.AddWithValue("@bd", baseDatos);
        cmd.Parameters.AddWithValue("@ruta", ruta);
        await cmd.ExecuteNonQueryAsync();
    }

    [SupportedOSPlatform("windows")]
    private static async Task PermitirEscrituraAlServicioAsync(SqlConnection cn, string carpeta)
    {
        string cuenta;
        try
        {
            cuenta = await EscalarAsync(cn,
                "SELECT TOP (1) service_account FROM sys.dm_server_services WHERE filename LIKE N'%sqlservr.exe%'");
        }
        catch (SqlException)
        {
            // Sin VIEW SERVER STATE: la cuenta virtual por defecto del servicio.
            var instancia = await EscalarAsync(cn, "SELECT CAST(ISNULL(SERVERPROPERTY('InstanceName'), 'MSSQLSERVER') AS nvarchar(128))");
            cuenta = instancia == "MSSQLSERVER" ? @"NT Service\MSSQLSERVER" : $@"NT Service\MSSQL${instancia}";
        }

        var dir = new DirectoryInfo(carpeta);
        var seguridad = dir.GetAccessControl();
        seguridad.AddAccessRule(new FileSystemAccessRule(new NTAccount(cuenta), FileSystemRights.Modify,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        dir.SetAccessControl(seguridad);
    }

    private static async Task<string> EscalarAsync(SqlConnection cn, string sql)
    {
        await using var cmd = new SqlCommand(sql, cn);
        return Convert.ToString(await cmd.ExecuteScalarAsync()) ?? "";
    }
}
