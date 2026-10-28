using System.Text.Json.Serialization;
using MiApp.DTOs.DTOs.Errors;

namespace MiApp.Repository.Repositorio.Email;

// Same server-only AppError pattern used by AgentContextReadDiagnostic. Never serialize the cause.
public sealed class EmailRepositoryDiagnostic : AppError
{
    [JsonIgnore, Newtonsoft.Json.JsonIgnore] public Exception? Cause { get; init; }
    [JsonIgnore, Newtonsoft.Json.JsonIgnore] public string Operation { get; init; } = "email-repository";
    [JsonIgnore, Newtonsoft.Json.JsonIgnore] public int? EngineCode { get; init; }
}
