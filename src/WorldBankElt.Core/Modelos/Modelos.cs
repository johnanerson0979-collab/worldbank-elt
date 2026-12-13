namespace WorldBankElt.Core.Modelos;

// País real o agregado (región, grupo de ingreso)
public record Pais(string CodigoIso3, string Nombre, string? Region, bool EsAgregado);

// Una fila de indicador: un valor por país, indicador y año
public record IndicadorFila(string CodigoPais, string CodigoIndicador, int Anio, decimal? Valor);
