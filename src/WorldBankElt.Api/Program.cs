using Serilog;
using WorldBankElt.Core.Datos;

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft.AspNetCore", Serilog.Events.LogEventLevel.Warning)
    .WriteTo.Console()
    .CreateLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    builder.Host.UseSerilog();

    builder.Services.AddControllers();
    builder.Services.AddSingleton<ConexionMySql>();
    builder.Services.AddSingleton<RepositorioCorridas>();
    builder.Services.AddSingleton<ConsultasIndicadores>();

    // CORS: el frontend (Svelte) vive en otro origen. En producción se limita con FRONTEND_URL.
    var frontendUrl = Environment.GetEnvironmentVariable("FRONTEND_URL");
    builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    {
        if (string.IsNullOrWhiteSpace(frontendUrl))
            p.AllowAnyOrigin().AllowAnyHeader().WithMethods("GET");
        else
            p.WithOrigins(frontendUrl).AllowAnyHeader().WithMethods("GET");
    }));

    var app = builder.Build();

    app.UseCors();
    app.MapControllers();

    // Endpoint simple para que Render sepa que la API está viva
    app.MapGet("/salud", () => Results.Ok(new { estado = "ok" }));

    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "La API terminó de forma inesperada");
}
finally
{
    await Log.CloseAndFlushAsync();
}
