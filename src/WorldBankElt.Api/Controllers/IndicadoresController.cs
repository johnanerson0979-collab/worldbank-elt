using Microsoft.AspNetCore.Mvc;
using WorldBankElt.Core.Datos;

namespace WorldBankElt.Api.Controllers;

[ApiController]
[Route("api/indicadores")]
public class IndicadoresController : ControllerBase
{
    private readonly ConsultasIndicadores _consultas;

    public IndicadoresController(ConsultasIndicadores consultas)
    {
        _consultas = consultas;
    }

    // GET /api/indicadores/NY.GDP.MKTP.CD/serie/DOM
    [HttpGet("{codigoIndicador}/serie/{codigoPais}")]
    public async Task<IActionResult> Serie(string codigoIndicador, string codigoPais)
    {
        var datos = (await _consultas.ObtenerSerieAsync(codigoPais.ToUpperInvariant(), codigoIndicador)).ToList();
        return datos.Count == 0 ? NotFound(new { mensaje = "Sin datos para ese país e indicador" }) : Ok(datos);
    }

    // GET /api/indicadores/NY.GDP.MKTP.CD/ranking?anio=2022&top=10
    [HttpGet("{codigoIndicador}/ranking")]
    public async Task<IActionResult> Ranking(string codigoIndicador, [FromQuery] int anio, [FromQuery] int top = 10)
    {
        if (anio < 1960 || anio > DateTime.UtcNow.Year)
            return BadRequest(new { mensaje = "Año fuera de rango" });

        top = Math.Clamp(top, 1, 50);
        return Ok(await _consultas.ObtenerRankingAsync(codigoIndicador, anio, top));
    }
}
