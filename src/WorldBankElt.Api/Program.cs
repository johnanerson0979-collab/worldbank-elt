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

    // Health checks: Render usa /health; /salud lo dejamos para no romper el frontend local
    app.MapGet("/salud", () => Results.Ok(new { estado = "ok" }));
    app.MapGet("/health", () => Results.Ok(new { estado = "ok" }));

    // En Render el puerto llega por PORT; en local caemos a 5080
    var puerto = Environment.GetEnvironmentVariable("PORT") ?? "5080";
    app.Run($"http://0.0.0.0:{puerto}");
}
catch (Exception ex)
{
    Log.Fatal(ex, "La API terminó de forma inesperada");
}
finally
{
    await Log.CloseAndFlushAsync();
}
