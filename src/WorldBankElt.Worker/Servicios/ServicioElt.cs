using WorldBankElt.Core.Datos;
using WorldBankElt.Core.Modelos;

namespace WorldBankElt.Worker.Servicios;

// Orquesta una corrida completa: Extract -> Load (staging) -> Transform (indicadores)
// y deja todo registrado en corridas_auditoria.
public class ServicioElt
{
    // Indicadores a descargar: PIB, población, PIB per cápita, esperanza de vida
    private static readonly string[] Indicadores =
    {
        "NY.GDP.MKTP.CD", "SP.POP.TOTL", "NY.GDP.PCAP.CD", "SP.DYN.LE00.IN"
    };

    private const int AnioInicio = 2000;

    private readonly BancoMundialClient _cliente;
    private readonly RepositorioCorridas _corridas;
    private readonly RepositorioIndicadores _indicadores;
    private readonly ILogger<ServicioElt> _logger;

    public ServicioElt(BancoMundialClient cliente, RepositorioCorridas corridas,
        RepositorioIndicadores indicadores, ILogger<ServicioElt> logger)
    {
        _cliente = cliente;
        _corridas = corridas;
        _indicadores = indicadores;
        _logger = logger;
    }

    public async Task EjecutarAsync(CancellationToken ct)
    {
        var corridaId = await _corridas.IniciarAsync();
        _logger.LogInformation("Corrida {Id} iniciada", corridaId);

        int extraidas = 0, cargadas = 0, nulos = 0;

        try
        {
            // 1. EXTRACT: países y luego cada indicador
            var paisesCrudos = await _cliente.ObtenerPaisesAsync(ct);
            await _indicadores.UpsertPaisesAsync(
                paisesCrudos.Select(p => new Pais(p.Iso3, p.Nombre, p.Region, p.EsAgregado)));

            var anioFin = DateTime.UtcNow.Year - 1;
            var todas = new List<IndicadorFila>();

            foreach (var codigo in Indicadores)
            {
                var filas = await _cliente.ObtenerIndicadorAsync(codigo, AnioInicio, anioFin, ct);
                todas.AddRange(filas.Select(f => new IndicadorFila(f.CodigoPais, f.CodigoIndicador, f.Anio, f.Valor)));
            }
            extraidas = todas.Count;

            // 2. LOAD: todo lo crudo a staging
            await _indicadores.CargarStagingAsync(corridaId, todas);
            nulos = await _indicadores.ContarNulosStagingAsync(corridaId);

            // 3. TRANSFORM: staging -> indicadores (sin nulos, solo países conocidos)
            cargadas = await _indicadores.PromoverAIndicadoresAsync(corridaId);
            await _indicadores.LimpiarStagingAnteriorAsync(corridaId);

            await _corridas.FinalizarAsync(corridaId, "EXITOSA", extraidas, cargadas, nulos);
            _logger.LogInformation(
                "Corrida {Id} EXITOSA: {Extraidas} extraídas, {Cargadas} cargadas, {Nulos} nulos",
                corridaId, extraidas, cargadas, nulos);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Corrida {Id} FALLIDA", corridaId);
            // Se registra el fallo aunque la corrida haya sido cancelada
            await _corridas.FinalizarAsync(corridaId, "FALLIDA", extraidas, cargadas, nulos, ex.Message);
        }
    }
}
