using Dapper;
using WorldBankElt.Core.Modelos;

namespace WorldBankElt.Core.Datos;

// Registra el ciclo de vida de cada corrida del Worker.
// El Monitor de Salud (proyecto 3) leerá esta misma tabla.
public class RepositorioCorridas
{
    private readonly ConexionMySql _conexion;

    public RepositorioCorridas(ConexionMySql conexion)
    {
        _conexion = conexion;
    }

    // Abre una corrida EN_CURSO y devuelve su id
    public async Task<long> IniciarAsync()
    {
        const string sql = @"
            INSERT INTO corridas_auditoria (fecha_inicio, estado)
            VALUES (UTC_TIMESTAMP(), 'EN_CURSO');
            SELECT LAST_INSERT_ID();";

        await using var con = _conexion.Crear();
        return await con.ExecuteScalarAsync<long>(sql);
    }

    // Cierra la corrida con su resultado y calcula la duración en segundos
    public async Task FinalizarAsync(long id, string estado, int filasExtraidas,
        int filasCargadas, int filasConNulos, string? mensajeError = null)
    {
        const string sql = @"
            UPDATE corridas_auditoria
            SET fecha_fin = UTC_TIMESTAMP(),
                estado = @estado,
                filas_extraidas = @filasExtraidas,
                filas_cargadas = @filasCargadas,
                filas_con_nulos = @filasConNulos,
                duracion_segundos = TIMESTAMPDIFF(MICROSECOND, fecha_inicio, UTC_TIMESTAMP()) / 1000000,
                mensaje_error = @mensajeError
            WHERE id = @id;";

        await using var con = _conexion.Crear();
        await con.ExecuteAsync(sql, new
        {
            id, estado, filasExtraidas, filasCargadas, filasConNulos, mensajeError
        });
    }

    // Las últimas N corridas, de la más reciente a la más antigua
    public async Task<IEnumerable<Corrida>> ObtenerUltimasAsync(int cantidad = 20)
    {
        const string sql = @"
            SELECT * FROM corridas_auditoria
            ORDER BY fecha_inicio DESC
            LIMIT @cantidad;";

        await using var con = _conexion.Crear();
        return await con.QueryAsync<Corrida>(sql, new { cantidad });
    }
}
