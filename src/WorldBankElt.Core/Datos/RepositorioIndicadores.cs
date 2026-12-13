using System.Text;
using Dapper;
using WorldBankElt.Core.Modelos;

namespace WorldBankElt.Core.Datos;

// Operaciones de la capa ELT: países, staging y promoción a la tabla analítica
public class RepositorioIndicadores
{
    private readonly ConexionMySql _conexion;

    public RepositorioIndicadores(ConexionMySql conexion)
    {
        _conexion = conexion;
    }

    // Inserta o actualiza países y agregados (idempotente)
    public async Task UpsertPaisesAsync(IEnumerable<Pais> paises)
    {
        const string sql = @"
            INSERT INTO paises (codigo_iso3, nombre, region, es_agregado)
            VALUES (@CodigoIso3, @Nombre, @Region, @EsAgregado) AS nuevo
            ON DUPLICATE KEY UPDATE
                nombre = nuevo.nombre,
                region = nuevo.region,
                es_agregado = nuevo.es_agregado;";

        await using var con = _conexion.Crear();
        await con.OpenAsync();
        await using var tx = await con.BeginTransactionAsync();
        await con.ExecuteAsync(sql, paises, tx);
        await tx.CommitAsync();
    }

    // Carga cruda a staging en lotes (un INSERT por lote es mucho más rápido que fila a fila)
    public async Task CargarStagingAsync(long corridaId, IReadOnlyList<IndicadorFila> filas)
    {
        await using var con = _conexion.Crear();
        await con.OpenAsync();
        await using var tx = await con.BeginTransactionAsync();

        foreach (var lote in filas.Chunk(500))
        {
            var sb = new StringBuilder(
                "INSERT INTO stg_indicadores (corrida_id, codigo_pais, codigo_indicador, anio, valor) VALUES ");
            var p = new DynamicParameters();
            p.Add("corrida", corridaId);

            for (var i = 0; i < lote.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append($"(@corrida,@pais{i},@ind{i},@anio{i},@valor{i})");
                p.Add($"pais{i}", lote[i].CodigoPais);
                p.Add($"ind{i}", lote[i].CodigoIndicador);
                p.Add($"anio{i}", lote[i].Anio);
                p.Add($"valor{i}", lote[i].Valor);
            }

            await con.ExecuteAsync(sb.ToString(), p, tx);
        }

        await tx.CommitAsync();
    }

    // Cuántas filas de esta corrida llegaron sin valor (insumo del Monitor de Salud)
    public async Task<int> ContarNulosStagingAsync(long corridaId)
    {
        await using var con = _conexion.Crear();
        return await con.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM stg_indicadores WHERE corrida_id = @corridaId AND valor IS NULL;",
            new { corridaId });
    }

    // Pasa de staging a la tabla limpia: solo valores no nulos y países conocidos.
    // Devuelve cuántas filas se promovieron.
    public async Task<int> PromoverAIndicadoresAsync(long corridaId)
    {
        const string sqlConteo = @"
            SELECT COUNT(*)
            FROM stg_indicadores s
            INNER JOIN paises p ON p.codigo_iso3 = s.codigo_pais
            WHERE s.corrida_id = @corridaId AND s.valor IS NOT NULL;";

        const string sqlPromover = @"
            INSERT INTO indicadores (codigo_pais, codigo_indicador, anio, valor, actualizado_en)
            SELECT s.codigo_pais, s.codigo_indicador, s.anio, s.valor, UTC_TIMESTAMP()
            FROM stg_indicadores s
            INNER JOIN paises p ON p.codigo_iso3 = s.codigo_pais
            WHERE s.corrida_id = @corridaId AND s.valor IS NOT NULL
            ON DUPLICATE KEY UPDATE
                valor = s.valor,
                actualizado_en = UTC_TIMESTAMP();";

        await using var con = _conexion.Crear();
        var total = await con.ExecuteScalarAsync<int>(sqlConteo, new { corridaId });
        await con.ExecuteAsync(sqlPromover, new { corridaId });
        return total;
    }

    // Conserva solo el staging de la corrida actual (cuida el disco)
    public async Task LimpiarStagingAnteriorAsync(long corridaId)
    {
        await using var con = _conexion.Crear();
        await con.ExecuteAsync("DELETE FROM stg_indicadores WHERE corrida_id < @corridaId;", new { corridaId });
    }
}
