using MiApp.Models.Models.Radicacion.ConsultaPrevia;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.ConsultaPrevia.Estructura;

/// <summary>Consulta el catálogo existente para una plantilla y campo explícitos, conservando la causa técnica.</summary>
public interface ICatalogoSeleccionConsultaPreviaRepository
{
    /// <summary>Lee opciones del catálogo de selección con contexto autenticado y parámetros.</summary>
    /// <param name="idPlantilla">ID positivo de la plantilla del campo.</param>
    /// <param name="nombreCampo">Nombre físico configurado y acreditado por el servicio.</param>
    /// <param name="alias">Alias autenticado del catálogo consultado.</param>
    /// <param name="cancellationToken">Cancelación antes y después del motor legado.</param>
    /// <returns>Registros del propio campo, incluidos cero registros si la lectura correcta está vacía.</returns>
    Task<IReadOnlyList<RegistroSeleccionConsultaPrevia>> ConsultarOpcionesCampoSeleccionAsync(
        long idPlantilla, string nombreCampo, string alias, CancellationToken cancellationToken);
}

/// <summary>Reutiliza la tabla y el motor existentes sin convertir un resultado fallido en catálogo vacío.</summary>
public sealed class CatalogoSeleccionConsultaPreviaRepository : ICatalogoSeleccionConsultaPreviaRepository
{
    private readonly IDapperCrudEngine _motor;

    /// <summary>Compone la lectura del catálogo con el motor parametrizado y diagnóstico disponible.</summary>
    /// <param name="motor">Motor existente cuya causa de fallo se conserva.</param>
    public CatalogoSeleccionConsultaPreviaRepository(IDapperCrudEngine motor) => _motor = motor;

    /// <summary>Obtiene las opciones del campo sin auditoría de SQL/valores y sin aplicar un límite que trunque el catálogo.</summary>
    /// <param name="idPlantilla">ID de plantilla validado dentro del rango int.</param>
    /// <param name="nombreCampo">GRUPOSOCIAL o MEDIORECEPCION acreditados por backend.</param>
    /// <param name="alias">Alias autenticado requerido para impedir cruces de contexto.</param>
    /// <param name="cancellationToken">Cancelación observable; el motor no interrumpe SQL ya enviado.</param>
    /// <returns>Opciones persistidas o diagnóstico tipado; nunca éxito vacío ante fallo.</returns>
    public async Task<IReadOnlyList<RegistroSeleccionConsultaPrevia>> ConsultarOpcionesCampoSeleccionAsync(
        long idPlantilla, string nombreCampo, string alias, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var diagnostico = new DatabaseOperationDiagnostics();
        try
        {
            if (idPlantilla is <= 0 or > int.MaxValue || string.IsNullOrWhiteSpace(alias)
                || nombreCampo is not ("GRUPOSOCIAL" or "MEDIORECEPCION"))
            {
                diagnostico.Capture("consulta-previa-documental-ContextoInvalido", null);
                throw new DatabaseOperationDiagnosticException(diagnostico);
            }
            var resultado = await _motor.GetAllAsync<RegistroSeleccionConsultaPrevia>(new QueryOptions
            {
                TableName = "ra_valores_campos_seleccion_plantilla_radicado",
                RawSelect = "id_valor_campo AS IdValor, Valor_Campo_Plantilla AS Texto",
                Filters = new Dictionary<string, object>
                {
                    ["System_Plantilla_Radicado_id_Plantilla"] = idPlantilla,
                    ["Campo_Plantilla"] = nombreCampo
                },
                OrderByFields = [new OrderByField { Column = "id_valor_campo", Direction = "ASC" }],
                DefaultAlias = alias, EnableAudit = false
            });
            cancellationToken.ThrowIfCancellationRequested();
            if (resultado is null || !resultado.Success)
            {
                diagnostico.Capture("read-consulta-previa-selection-catalog", resultado?.Cause);
                throw new DatabaseOperationDiagnosticException(diagnostico);
            }
            return resultado.Data?.ToArray() ?? [];
        }
        catch (OperationCanceledException) { throw; }
        catch (DatabaseOperationDiagnosticException) { throw; }
        catch (Exception causa)
        {
            diagnostico.Capture("read-consulta-previa-selection-catalog", causa);
            throw new DatabaseOperationDiagnosticException(diagnostico);
        }
    }
}
