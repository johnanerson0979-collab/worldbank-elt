using Serilog;
using WorldBankElt.Core.Datos;
using WorldBankElt.Worker;
using WorldBankElt.Worker.Servicios;

// Logging real con Serilog: consola + archivo diario en /logs
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("System.Net.Http", Serilog.Events.LogEventLevel.Warning)
    .MinimumLevel.Override("Polly", Serilog.Events.LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.Extensions.Http", Serilog.Events.LogEventLevel.Warning)
    .WriteTo.Console()
    .WriteTo.File("logs/worker-.log", rollingInterval: RollingInterval.Day)
    .CreateLogger();

try
{
    var builder = Host.CreateApplicationBuilder(args);
    builder.Services.AddSerilog();

    var urlBase = Environment.GetEnvironmentVariable("BANCO_MUNDIAL_URL")
        ?? "https://api.worldbank.org/v2/";

    // Cliente HTTP con reintentos, timeout y circuit breaker (Polly por debajo)
    builder.Services.AddHttpClient<BancoMundialClient>(c => c.BaseAddress = new Uri(urlBase))
        .AddStandardResilienceHandler(opciones =>
        {
            opciones.Retry.MaxRetryAttempts = 4;
            opciones.Retry.Delay = TimeSpan.FromSeconds(2);
            opciones.AttemptTimeout.Timeout = TimeSpan.FromSeconds(30);
            opciones.TotalRequestTimeout.Timeout = TimeSpan.FromMinutes(2);
            // El circuit breaker exige que su ventana de muestreo sea al menos el doble del timeout por intento
            opciones.CircuitBreaker.SamplingDuration = TimeSpan.FromMinutes(1);
        });

    builder.Services.AddSingleton<ConexionMySql>();
    builder.Services.AddSingleton<RepositorioCorridas>();
    builder.Services.AddSingleton<RepositorioIndicadores>();
    builder.Services.AddTransient<ServicioElt>();
    builder.Services.AddHostedService<Worker>();

    await builder.Build().RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "El Worker terminó de forma inesperada");
}
finally
{
    await Log.CloseAndFlushAsync();
}
