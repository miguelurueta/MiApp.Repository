using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.Expedientes;

/// <summary>Internal principal cause/context. Never serialize or log this exception verbatim.</summary>
public sealed class ExpedienteDetailReadException : InvalidOperationException
{
    public string Operation { get; }
    public string? Stage => Operation switch
    {
        "read-expediente" => "read",
        "resolve-organization" => "relation",
        "map-detail" => "mapping",
        _ => null
    };
    public string TechnicalCode => Operation switch
    {
        "read-expediente" => "EXPEDIENTE_DETAIL_QUERY_FAILED",
        "resolve-organization" => "EXPEDIENTE_DETAIL_ORGANIZATION_FAILED",
        "map-detail" => "EXPEDIENTE_DETAIL_MAPPING_FAILED",
        _ => "EXPEDIENTE_DETAIL_TECHNICAL_FAILURE"
    };

    public ExpedienteDetailReadException(string operation, Exception? cause = null)
        : base("EXPEDIENTE_DETAIL_READ_FAILED", cause) => Operation = operation;

    internal static ExpedienteDetailReadException FromResult<T>(string operation, QueryResult<T> result) =>
        new(operation, result.Cause ?? (string.IsNullOrWhiteSpace(result.ErrorMessage)
            ? null : new InvalidOperationException(result.ErrorMessage)));
}
