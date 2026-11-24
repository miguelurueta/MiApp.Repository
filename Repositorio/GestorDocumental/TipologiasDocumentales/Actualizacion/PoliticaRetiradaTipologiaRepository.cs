using System.Data;
using System.Globalization;
using MiApp.Models.Models.GestorDocumental.TipologiasDocumentales.Actualizacion;
using MiApp.Repository.DataAccess;
using MySql.Data.MySqlClient;

namespace MiApp.Repository.Repositorio.GestorDocumental.TipologiasDocumentales.Actualizacion;

/// <summary>Consulta la política vigente dentro de la transacción propia de la actualización.</summary>
public interface IPoliticaRetiradaTipologiaRepository
{
    /// <summary>Distingue una política explícita 0/1 de ausencia, multiplicidad o fallo de consulta.</summary>
    /// <param name="idTramite">Trámite positivo acreditado por servidor.</param>
    /// <param name="esEntrante">Dirección canónica que determina la columna fija de asociación.</param>
    /// <param name="conexion">Conexión abierta de la operación, sin crear otra transacción.</param>
    /// <param name="transaccion">Transacción que conservará la lectura bloqueada hasta confirmar o revertir.</param>
    /// <param name="cancelacion">Cancelación de la operación; no se transforma en política permisiva.</param>
    /// <returns>True únicamente para configuración única con valor 1; false únicamente para valor 0 acreditado.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Configuración no acreditada o fallo de lectura con causa conservada.</exception>
    /// <exception cref="OperationCanceledException">La operación fue cancelada.</exception>
    Task<bool> ConsultarExigenciaTipologiaAsync(long idTramite, bool esEntrante,
        IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion);
}

/// <summary>No hereda el false por defecto del GET ni modifica su contrato.</summary>
public sealed class PoliticaRetiradaTipologiaRepository : IPoliticaRetiradaTipologiaRepository
{
    private readonly IDapperCrudEngine _motor;

    /// <summary>Reutiliza el motor SQL existente exclusivamente para la lectura propia de esta operación.</summary>
    /// <param name="motor">Motor con soporte de consultas sobre conexión y transacción recibidas.</param>
    public PoliticaRetiradaTipologiaRepository(IDapperCrudEngine motor)
    {
        _motor = motor;
    }

    /// <summary>Lee como máximo dos configuraciones bloqueadas y exige cardinalidad y valor conocidos.</summary>
    /// <param name="idTramite">Identificador positivo del trámite acreditado.</param>
    /// <param name="esEntrante">Selecciona la asociación entrante o saliente, sin SQL del cliente.</param>
    /// <param name="conexion">Conexión abierta del caso de uso.</param>
    /// <param name="transaccion">Transacción activa del caso de uso; este lector no la confirma.</param>
    /// <param name="cancelacion">Cancelación comprobada antes y después del motor existente.</param>
    /// <returns>Exigencia de tipología acreditada; no hay fallback por errores o configuración ausente.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">La configuración no es única 0/1 o la lectura falla.</exception>
    /// <exception cref="OperationCanceledException">La operación fue cancelada.</exception>
    public async Task<bool> ConsultarExigenciaTipologiaAsync(long idTramite, bool esEntrante,
        IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion)
    {
        const string operacion = "ConsultarExigenciaTipologia";
        try
        {
            cancelacion.ThrowIfCancellationRequested();
            if (idTramite <= 0 || conexion is null || transaccion is null)
                throw new FalloActualizacionTipologiaException("TIPDOC-UPD-CONFIGURATION-INVALID", "restrictions", operacion);
            var columnaTramite = esEntrante
                ? "tipo_doc_entrante_id_Tipo_Doc_Entrante"
                : "tipo_doc_saliente_id_Tip_Doc_Saliente";
            var resultado = await _motor.GetAllBeginTransAsync<PoliticaRetiradaTipologiaRow>(new QueryOptions
            {
                TableName = "ra_dig_config_digitalizacion",
                RawSelect = "ID_RA_CONFIG AS IdConfiguracion, OBLIGA_LISTA_CHEQUEO AS ExigeTipologia",
                Filters = new() { [columnaTramite] = idTramite },
                Limit = 2,
                LockMode = QueryLockMode.ForUpdate
            }, conexion, transaccion, true).ConfigureAwait(false);
            cancelacion.ThrowIfCancellationRequested();
            if (!resultado.Success || resultado.Data is null)
                throw new FalloActualizacionTipologiaException("TIPDOC-UPD-RESTRICTION-CHECK-FAILED", "restrictions", operacion,
                    resultado.Cause, resultado.ErrorMessage,
                    resultado.Cause is MySqlException errorMysql ? errorMysql.Number.ToString(CultureInfo.InvariantCulture) : null);
            var filas = resultado.Data?.Take(2).ToArray() ?? [];
            if (filas.Length != 1 || filas[0].IdConfiguracion is not > 0 || filas[0].ExigeTipologia is not (0 or 1))
                throw new FalloActualizacionTipologiaException("TIPDOC-UPD-CONFIGURATION-INVALID", "restrictions", operacion);
            return filas[0].ExigeTipologia == 1;
        }
        catch (OperationCanceledException) { throw; }
        catch (FalloActualizacionTipologiaException) { throw; }
        catch (Exception causa)
        {
            throw new FalloActualizacionTipologiaException("TIPDOC-UPD-RESTRICTION-CHECK-FAILED", "restrictions", operacion, causa,
                codigoTecnico: causa is MySqlException errorMysql ? errorMysql.Number.ToString(CultureInfo.InvariantCulture) : null);
        }
    }
}
