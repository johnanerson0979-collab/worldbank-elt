using MySqlConnector;

namespace WorldBankElt.Core.Datos;

// Fábrica de conexiones a MySQL. Lee la configuración desde variables de entorno
// (las mismas que están en .env.example), así funciona igual en local y en Render.
public class ConexionMySql
{
    // Se ejecuta una sola vez: Dapper mapea fecha_inicio -> FechaInicio
    static ConexionMySql()
    {
        Dapper.DefaultTypeMap.MatchNamesWithUnderscores = true;
    }

    private readonly string _cadenaConexion;

    public ConexionMySql()
    {
        var host = Environment.GetEnvironmentVariable("MYSQL_HOST") ?? "localhost";
        var puerto = Environment.GetEnvironmentVariable("MYSQL_PORT") ?? "3306";
        var baseDatos = Environment.GetEnvironmentVariable("MYSQL_DATABASE") ?? "worldbank_elt";
        var usuario = Environment.GetEnvironmentVariable("MYSQL_USER") ?? "elt_user";
        var clave = Environment.GetEnvironmentVariable("MYSQL_PASSWORD")
            ?? throw new InvalidOperationException("Falta la variable de entorno MYSQL_PASSWORD");

        _cadenaConexion =
            $"Server={host};Port={puerto};Database={baseDatos};User ID={usuario};Password={clave};" +
            "AllowUserVariables=true;DefaultCommandTimeout=60";
    }

    // Crea una conexión nueva; quien la use debe cerrarla con "await using"
    public MySqlConnection Crear() => new MySqlConnection(_cadenaConexion);
}
