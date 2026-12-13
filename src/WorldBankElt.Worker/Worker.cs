using WorldBankElt.Worker.Servicios;

namespace WorldBankElt.Worker;

// Ejecuta el ELT al arrancar y luego cada N horas.
// EJECUTAR_UNA_VEZ=true: corre una sola vez y cierra (útil en local y para cron).
public class Worker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<Worker> _logger;

    public Worker(IServiceScopeFactory scopeFactory, IHostApplicationLifetime lifetime, ILogger<Worker> logger)
    {
        _scopeFactory = scopeFactory;
        _lifetime = lifetime;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var unaVez = Environment.GetEnvironmentVariable("EJECUTAR_UNA_VEZ") == "true";
        var horas = int.TryParse(Environment.GetEnvironmentVariable("INTERVALO_HORAS"), out var h) ? h : 24;

        while (!ct.IsCancellationRequested)
        {
            // Un scope nuevo por corrida para que el cliente HTTP se renueve
            using var scope = _scopeFactory.CreateScope();
            var servicio = scope.ServiceProvider.GetRequiredService<ServicioElt>();
            await servicio.EjecutarAsync(ct);

            if (unaVez)
            {
                _lifetime.StopApplication();
                break;
            }

            _logger.LogInformation("Próxima corrida en {Horas} horas", horas);
            try { await Task.Delay(TimeSpan.FromHours(horas), ct); }
            catch (OperationCanceledException) { break; }
        }
    }
}
