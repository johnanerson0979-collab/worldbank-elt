using Dapper;

namespace WorldBankElt.Core.Datos;

// Resultados de lectura (DTOs) que la API devuelve al frontend
public record PaisDto(string CodigoIso3, string Nombre, string? Region, bool EsAgregado);
public class PuntoDto
{
    public int Anio { get; set; }
    public decimal? Valor { get; set; }
}
public record RankingDto(string CodigoPais, string Nombre, decimal Valor);

// Consultas de solo lectura. Todo el SQL es explícito y parametrizado.
public class ConsultasIndicadores
{
    private readonly ConexionMySql _conexion;

    public ConsultasIndicadores(ConexionMySql conexion)
    {
        _conexion = conexion;
    }

    // Lista de países; por defecto solo países reales (sin agregados)
    public async Task<IEnumerable<PaisDto>> ObtenerPaisesAsync(bool incluirAgregados)
    {
        const string sql = @"
            SELECT codigo_iso3 AS CodigoIso3, nombre AS Nombre, region AS Region, es_agregado AS EsAgregado
            FROM paises
            WHERE (@incluirAgregados = 1 OR es_agregado = 0)
            ORDER BY nombre;";

        await using var con = _conexion.Crear();
        return await con.QueryAsync<PaisDto>(sql, new { incluirAgregados = incluirAgregados ? 1 : 0 });
    }

    // Serie histórica de un indicador para un país
    public async Task<IEnumerable<PuntoDto>> ObtenerSerieAsync(string codigoPais, string codigoIndicador)
    {
        const string sql = @"
            SELECT CAST(anio AS SIGNED) AS Anio, valor AS Valor
            FROM indicadores
            WHERE codigo_pais = @codigoPais AND codigo_indicador = @codigoIndicador
            ORDER BY anio;";

        await using var con = _conexion.Crear();
        return await con.QueryAsync<PuntoDto>(sql, new { codigoPais, codigoIndicador });
    }

    // Top N países reales por indicador en un año (los agregados se excluyen para no duplicar)
    public async Task<IEnumerable<RankingDto>> ObtenerRankingAsync(string codigoIndicador, int anio, int top)
    {
        const string sql = @"
            SELECT i.codigo_pais AS CodigoPais, p.nombre AS Nombre, i.valor AS Valor
            FROM indicadores i
            INNER JOIN paises p ON p.codigo_iso3 = i.codigo_pais
            WHERE i.codigo_indicador = @codigoIndicador
              AND i.anio = @anio
              AND p.es_agregado = 0
            ORDER BY i.valor DESC
            LIMIT @top;";

        await using var con = _conexion.Crear();
        return await con.QueryAsync<RankingDto>(sql, new { codigoIndicador, anio, top });
    }
}
