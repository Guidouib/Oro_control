namespace OroControl.Comun.Qr;

/// <summary>
/// Cabecera §6.4: <c>OC|n|total|TIPO|LOTE|base64</c>. Se usa siempre, incluso con un solo fragmento,
/// para que el lector distinga un QR de OroControl de cualquier otro.
/// </summary>
public static class FragmentadorQr
{
    public const string Prefijo = "OC";
    /// <summary>
    /// Un QR versión 40 admite ~2.3 KB en modo byte con ECC M, pero es muy denso para leer desde la
    /// pantalla de un celular. 900 caracteres mantiene el QR en versiones ~25, fáciles de enfocar.
    /// </summary>
    public const int MaximoPorFragmento = 900;

    public static IReadOnlyList<string> Fragmentar(string tipo, string codigoLote, string base64,
        int maximo = MaximoPorFragmento)
    {
        if (tipo.Contains('|') || codigoLote.Contains('|'))
            throw new ArgumentException("El tipo y el código de lote no pueden contener '|'.");

        var partes = new List<string>();
        for (var i = 0; i < base64.Length; i += maximo)
            partes.Add(base64.Substring(i, Math.Min(maximo, base64.Length - i)));
        if (partes.Count == 0) partes.Add("");

        return partes.Select((p, i) => $"{Prefijo}|{i + 1}|{partes.Count}|{tipo}|{codigoLote}|{p}").ToList();
    }

    public static FragmentoQr Analizar(string texto)
    {
        var campos = texto.Trim().Split('|');
        if (campos.Length != 6 || campos[0] != Prefijo)
            throw new FormatException("El QR no pertenece a OroControl.");
        if (!int.TryParse(campos[1], out var n) || !int.TryParse(campos[2], out var total) ||
            n < 1 || total < 1 || n > total)
            throw new FormatException("Cabecera de fragmento inválida.");
        return new FragmentoQr(n, total, campos[3], campos[4], campos[5]);
    }
}

public sealed record FragmentoQr(int Numero, int Total, string Tipo, string CodigoLote, string Contenido);

/// <summary>
/// Acumula fragmentos hasta completar el total, en cualquier orden, ignorando repetidos.
/// Expone el progreso ("2 de 3 leídos").
/// </summary>
public sealed class AcumuladorFragmentos
{
    private readonly SortedDictionary<int, string> _partes = [];
    public string? Tipo { get; private set; }
    public string? CodigoLote { get; private set; }
    public int Total { get; private set; }
    public int Leidos => _partes.Count;
    public bool Completo => Total > 0 && _partes.Count == Total;
    public string Progreso => Total == 0 ? "Esperando QR…" : $"{Leidos} de {Total} leídos";

    /// <returns>true si el fragmento era nuevo.</returns>
    public bool Agregar(string textoQr)
    {
        var f = FragmentadorQr.Analizar(textoQr);
        if (Total == 0)
        {
            Tipo = f.Tipo; CodigoLote = f.CodigoLote; Total = f.Total;
        }
        else if (f.Tipo != Tipo || f.CodigoLote != CodigoLote || f.Total != Total)
        {
            throw new InvalidOperationException(
                $"Este QR es de otro paquete ({f.Tipo} {f.CodigoLote}); se esperaba {Tipo} {CodigoLote}.");
        }
        return _partes.TryAdd(f.Numero, f.Contenido);
    }

    public string Unir()
    {
        if (!Completo) throw new InvalidOperationException($"Faltan fragmentos: {Progreso}.");
        return string.Concat(_partes.Values);
    }

    public void Reiniciar()
    {
        _partes.Clear(); Tipo = null; CodigoLote = null; Total = 0;
    }
}
