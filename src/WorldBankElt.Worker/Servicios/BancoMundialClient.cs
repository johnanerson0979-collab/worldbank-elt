using System.Text.Json;

namespace WorldBankElt.Worker.Servicios;

// Datos tal como llegan de la API (todavía sin limpiar)
public record IndicadorCrudo(string CodigoPais, string CodigoIndicador, int Anio, decimal? Valor);
public record PaisCrudo(string Iso3, string Nombre, string? Region, bool EsAgregado);

// Consume la API pública del Banco Mundial.
// Los reintentos y el timeout los aplica el handler de resiliencia (ver Program.cs).
public class BancoMundialClient
{
    private readonly HttpClient _http;
    private readonly ILogger<BancoMundialClient> _logger;

    public BancoMundialClient(HttpClient http, ILogger<BancoMundialClient> logger)
    {
        _http = http;
        _logger = logger;
    }

    // Lista de países y agregados. Los agregados (regiones, grupos de ingreso)
    // vienen con región "Aggregates" y se marcan para no duplicar métricas.
    public async Task<List<PaisCrudo>> ObtenerPaisesAsync(CancellationToken ct)
    {
        var paises = new List<PaisCrudo>();
        var pagina = 1;
        var totalPaginas = 1;

        while (pagina <= totalPaginas)
        {
            using var doc = await DescargarAsync($"country?format=json&per_page=400&page={pagina}", ct);
            var raiz = doc.RootElement;
            totalPaginas = raiz[0].GetProperty("pages").GetInt32();

            foreach (var item in raiz[1].EnumerateArray())
            {
                var region = item.GetProperty("region").GetProperty("value").GetString();
                paises.Add(new PaisCrudo(
                    Iso3: item.GetProperty("id").GetString()!,
                    Nombre: item.GetProperty("name").GetString()!,
                    Region: region,
                    EsAgregado: region == "Aggregates"));
            }
            pagina++;
        }

        _logger.LogInformation("Se descargaron {Total} países y agregados", paises.Count);
        return paises;
    }

    // Descarga un indicador para todos los países en un rango de años (con paginación)
    public async Task<List<IndicadorCrudo>> ObtenerIndicadorAsync(
        string codigoIndicador, int anioInicio, int anioFin, CancellationToken ct)
    {
        var filas = new List<IndicadorCrudo>();
        var pagina = 1;
        var totalPaginas = 1;

        while (pagina <= totalPaginas)
        {
            var ruta = $"country/all/indicator/{codigoIndicador}" +
                       $"?format=json&per_page=1000&date={anioInicio}:{anioFin}&page={pagina}";

            using var doc = await DescargarAsync(ruta, ct);
            var raiz = doc.RootElement;
            totalPaginas = raiz[0].GetProperty("pages").GetInt32();

            foreach (var item in raiz[1].EnumerateArray())
            {
                var iso3 = item.GetProperty("countryiso3code").GetString();
                if (string.IsNullOrWhiteSpace(iso3)) continue;   // sin código no se puede relacionar

                var valorJson = item.GetProperty("value");
                decimal? valor = valorJson.ValueKind == JsonValueKind.Number
                    ? valorJson.GetDecimal()
                    : null;                                      // la API manda null cuando no hay dato

                filas.Add(new IndicadorCrudo(
                    iso3,
                    codigoIndicador,
                    int.Parse(item.GetProperty("date").GetString()!),
                    valor));
            }
            pagina++;
        }

        _logger.LogInformation("Indicador {Indicador}: {Total} filas extraídas", codigoIndicador, filas.Count);
        return filas;
    }

    // Hace el GET y valida que la respuesta tenga la forma [metadatos, datos]
    private async Task<JsonDocument> DescargarAsync(string ruta, CancellationToken ct)
    {
        try
        {
            using var respuesta = await _http.GetAsync(ruta, ct);
            respuesta.EnsureSuccessStatusCode();

            var doc = await JsonDocument.ParseAsync(await respuesta.Content.ReadAsStreamAsync(ct), cancellationToken: ct);

            // Si la API falla devuelve un solo elemento con un mensaje de error
            if (doc.RootElement.ValueKind != JsonValueKind.Array || doc.RootElement.GetArrayLength() < 2)
                throw new InvalidOperationException($"Respuesta inesperada de la API en: {ruta}");

            return doc;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Falló la descarga desde {Ruta}", ruta);
            throw;
        }
    }
}
