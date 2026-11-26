using System.Text.Json.Serialization;
using MiApp.DTOs.DTOs.GestorDocumental.Documentos.ListaDocumentosRadicados;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.Documentos.ListaDocumentosRadicados;

/// <summary>Conserva diagnóstico interno de una lectura fallida sin incorporarlo al contrato JSON.</summary>
public sealed class ResultadoLecturaListadoDocumental : AppResponses<ListaDocumentosRadicadosQueryResultDto>
{
    /// <summary>Causa y cadena originales solo para la clasificación segura del servicio; nunca serializar ni registrar.</summary>
    [JsonIgnore]
    public DatabaseOperationDiagnostics DiagnosticoInterno { get; init; } = new();

    /// <summary>Código numérico observado en el resultado del motor; no supone que sea un código MySQL.</summary>
    [JsonIgnore]
    public int CodigoResultado { get; init; }

    /// <summary>Detalle original disponible en memoria; no se utiliza como mensaje público ni como entrada de log.</summary>
    [JsonIgnore]
    public string? MensajeOrigen { get; init; }
}
