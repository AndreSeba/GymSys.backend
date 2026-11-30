using System.Globalization;
using System.Text;
using ExcelDataReader;
using PosGym.Application.Importacion;
using PosGym.Domain.Comun;

namespace PosGym.Infrastructure.Servicios;

// Lee .xlsx, .xls (Excel viejo) y .csv con ExcelDataReader y devuelve cada hoja como texto plano.
// Las fechas salen como yyyy-MM-dd y los números sin decimales de más (un CI 7845123 no sale "7845123.0").
public sealed class LectorPlanillas : ILectorPlanillas
{
    public const int MaximoFilas = 3000;
    public const int MaximoColumnas = 40;

    static LectorPlanillas()
    {
        // Los .xls y .csv viejos suelen venir en Windows-1252.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public PlanillaDto Leer(Stream contenido, string nombreArchivo)
    {
        var extension = Path.GetExtension(nombreArchivo).ToLowerInvariant();
        try
        {
            using var lector = extension switch
            {
                ".csv" or ".txt" => ExcelReaderFactory.CreateCsvReader(contenido, new ExcelReaderConfiguration { FallbackEncoding = Encoding.GetEncoding(1252) }),
                ".xls" or ".xlsx" or ".xlsm" => ExcelReaderFactory.CreateReader(contenido),
                _ => throw new ExcepcionDeNegocio("Sube un archivo de Excel (.xlsx o .xls) o un .csv."),
            };

            var hojas = new List<HojaDto>();
            do
            {
                var filas = new List<IReadOnlyList<string>>();
                while (lector.Read() && filas.Count < MaximoFilas)
                {
                    var columnas = Math.Min(lector.FieldCount, MaximoColumnas);
                    var fila = new string[columnas];
                    for (var i = 0; i < columnas; i++) fila[i] = Texto(lector.GetValue(i));
                    filas.Add(fila);
                }
                // Se quitan las filas vacías del final (Excel suele traer muchas).
                while (filas.Count > 0 && filas[^1].All(string.IsNullOrWhiteSpace)) filas.RemoveAt(filas.Count - 1);
                hojas.Add(new HojaDto(string.IsNullOrWhiteSpace(lector.Name) ? $"Hoja {hojas.Count + 1}" : lector.Name, filas));
            } while (lector.NextResult());

            return new PlanillaDto(nombreArchivo, hojas.Where(h => h.Filas.Count > 0).ToList());
        }
        catch (ExcepcionDeNegocio)
        {
            throw;
        }
        catch (Exception)
        {
            throw new ExcepcionDeNegocio("No se pudo leer el archivo. Ábrelo en Excel, guárdalo como .xlsx y vuelve a intentarlo.");
        }
    }

    private static string Texto(object? valor) => valor switch
    {
        null => string.Empty,
        DateTime d => d.TimeOfDay == TimeSpan.Zero ? d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : d.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        double n => n.ToString("0.##########", CultureInfo.InvariantCulture),
        bool b => b ? "Sí" : "No",
        _ => valor.ToString()?.Trim() ?? string.Empty,
    };
}
