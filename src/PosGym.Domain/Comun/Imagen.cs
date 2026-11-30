namespace PosGym.Domain.Comun;

// Imágenes chicas guardadas como data URL (las achica el navegador antes de subirlas): fotos de productos, logo.
public static class Imagen
{
    private static readonly string[] Prefijos = ["data:image/webp;base64,", "data:image/jpeg;base64,", "data:image/png;base64,"];

    public static string? Validar(string? dataUrl, string que, int maximoBytes)
    {
        if (string.IsNullOrEmpty(dataUrl)) return null;
        if (!Prefijos.Any(p => dataUrl.StartsWith(p, StringComparison.Ordinal)))
            throw new ExcepcionDeNegocio($"{que} debe ser una imagen (webp, jpeg o png).");
        // base64 ocupa 4/3 del tamaño real.
        if (dataUrl.Length > maximoBytes * 4 / 3 + 30) throw new ExcepcionDeNegocio($"{que} es demasiado grande.");
        return dataUrl;
    }
}
