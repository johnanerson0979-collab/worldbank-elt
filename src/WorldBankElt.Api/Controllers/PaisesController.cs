using Microsoft.AspNetCore.Mvc;
using WorldBankElt.Core.Datos;

namespace WorldBankElt.Api.Controllers;

[ApiController]
[Route("api/paises")]
public class PaisesController : ControllerBase
{
    private readonly ConsultasIndicadores _consultas;

    public PaisesController(ConsultasIndicadores consultas)
    {
        _consultas = consultas;
    }

    // GET /api/paises?incluirAgregados=false
    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] bool incluirAgregados = false)
        => Ok(await _consultas.ObtenerPaisesAsync(incluirAgregados));
}
