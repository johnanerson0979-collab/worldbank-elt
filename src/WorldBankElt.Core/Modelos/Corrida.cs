namespace WorldBankElt.Core.Modelos;

// Una ejecución del Worker; alimenta el Monitor de Salud (proyecto 3)
public class Corrida
{
    public long Id { get; set; }
    public DateTime FechaInicio { get; set; }
    public DateTime? FechaFin { get; set; }
    public string Estado { get; set; } = "EN_CURSO";   // EXITOSA, FALLIDA, EN_CURSO
    public int FilasExtraidas { get; set; }
    public int FilasCargadas { get; set; }
    public int FilasConNulos { get; set; }
    public decimal? DuracionSegundos { get; set; }
    public string? MensajeError { get; set; }
}
