using Microsoft.AspNetCore.Mvc;
using WorldBankElt.Core.Datos;

namespace WorldBankElt.Api.Controllers;

[ApiController]
[Route("api/corridas")]
public class CorridasController : ControllerBase
{
    private readonly RepositorioCorridas _corridas;

    public CorridasController(RepositorioCorridas corridas)
    {
        _corridas = corridas;
    }

    // GET /api/corridas?cantidad=20 (base del Monitor de Salud, proyecto 3)
    [HttpGet]
    public async Task<IActionResult> Ultimas([FromQuery] int cantidad = 20)
        => Ok(await _corridas.ObtenerUltimasAsync(Math.Clamp(cantidad, 1, 100)));
}
