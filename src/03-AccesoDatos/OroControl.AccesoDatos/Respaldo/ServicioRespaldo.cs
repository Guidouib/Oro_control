using Microsoft.Data.Sqlite;
using OroControl.AccesoDatos.Contratos;

namespace OroControl.AccesoDatos.Respaldo;

/// <summary>
/// §5.3. Usa la API de backup en línea de SQLite en lugar de File.Copy: copiar el archivo mientras la
/// app tiene conexiones abiertas puede producir un respaldo inconsistente (mismo problema que la nube).
/// </summary>
public sealed class ServicioRespaldo(OpcionesBaseDatos opciones) : IRespaldoBaseDatos
{
    public string RutaBaseDatos => opciones.RutaArchivo;
    public string CarpetaRespaldos => Path.Combine(Path.GetDirectoryName(opciones.RutaArchivo)!, "Respaldos");

    public async Task<string> RespaldarAsync(string? carpetaNube = null, int conservar = 30)
    {
        Directory.CreateDirectory(CarpetaRespaldos);
        var nombre = $"orocontrol_{DateTime.Now:yyyyMMdd_HHmmss}.db";
        var destino = Path.Combine(CarpetaRespaldos, nombre);

        await Task.Run(() =>
        {
            using var origen = new SqliteConnection($"Data Source={RutaBaseDatos};Pooling=False");
            using var copia = new SqliteConnection($"Data Source={destino};Pooling=False");
            origen.Open();
            copia.Open();
            origen.BackupDatabase(copia);
        });

        // Conservar solo los últimos N.
        foreach (var viejo in new DirectoryInfo(CarpetaRespaldos).GetFiles("orocontrol_*.db")
                     .OrderByDescending(f => f.Name).Skip(conservar))
        {
            try { viejo.Delete(); } catch (IOException) { /* se reintenta en el próximo respaldo */ }
        }

        // Copia del respaldo CERRADO a la nube; nunca la base activa (§5.3).
        if (!string.IsNullOrWhiteSpace(carpetaNube) && Directory.Exists(carpetaNube))
            File.Copy(destino, Path.Combine(carpetaNube, nombre), overwrite: true);

        return destino;
    }

    public DateTime? UltimoRespaldo()
    {
        if (!Directory.Exists(CarpetaRespaldos)) return null;
        var ultimo = new DirectoryInfo(CarpetaRespaldos).GetFiles("orocontrol_*.db")
            .OrderByDescending(f => f.LastWriteTime).FirstOrDefault();
        return ultimo?.LastWriteTime;
    }
}
