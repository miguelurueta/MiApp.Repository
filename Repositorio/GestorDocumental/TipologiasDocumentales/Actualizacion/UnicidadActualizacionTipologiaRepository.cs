using System.Data;
using System.Globalization;
using System.Text.RegularExpressions;
using MiApp.Models.Models.GestorDocumental.TipologiasDocumentales.Actualizacion;
using MiApp.Repository.DataAccess;
using MySql.Data.MySqlClient;

namespace MiApp.Repository.Repositorio.GestorDocumental.TipologiasDocumentales.Actualizacion;

/// <summary>Comprueba UNICO en el contexto de radicado y clasificación de la regla, excluyendo el documento actual.</summary>
public interface IUnicidadActualizacionTipologiaRepository
{
    /// <summary>Bloquea/revalida la regla y comprueba asignaciones incompatibles dentro de la transacción recibida.</summary>
    /// <param name="documento">Documento/inventario y gabinete acreditados por el resolutor propio.</param>
    /// <param name="regla">Regla única acreditada del trámite/dirección y su clasificación de destino.</param>
    /// <param name="radicadoAutorizado">Radicado canónico acreditado por servidor.</param>
    /// <param name="conexion">Conexión abierta de la mutación.</param>
    /// <param name="transaccion">Transacción que debe conservar el bloqueo hasta persistir o revertir.</param>
    /// <param name="cancelacion">Cancelación comprobada antes/después de las lecturas.</param>
    /// <returns>Tarea completada si UNICO no aplica o no existe otro documento incompatible.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Regla cambiada, tipología repetida o comprobación fallida.</exception>
    /// <exception cref="OperationCanceledException">La operación fue cancelada.</exception>
    Task ComprobarUnicidadTipologiaAsync(DocumentoInventarioTipologia documento, ReglaTipologiaAcreditada regla,
        string radicadoAutorizado, IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion);
}

/// <summary>Conserva el bloqueo de la misma regla entre participantes; el coordinador mantiene la transacción al escribir.</summary>
public sealed class UnicidadActualizacionTipologiaRepository : IUnicidadActualizacionTipologiaRepository
{
    private readonly IDapperCrudEngine _motor;
    private const string Operacion = "ComprobarUnicidadTipologia";

    /// <summary>Recibe el motor existente, sin modificar los escritores de almacenamiento o legado.</summary>
    /// <param name="motor">Motor SQL con soporte de consultas bloqueadas en transacción recibida.</param>
    public UnicidadActualizacionTipologiaRepository(IDapperCrudEngine motor)
    {
        _motor = motor;
    }

    /// <summary>Revalida UNICO y busca otro documento del mismo radicado, tipología, serie y subserie cuando corresponde.</summary>
    /// <param name="documento">Identidad existente y gabinete acreditados.</param>
    /// <param name="regla">PK interna, clasificación y flag de la regla acreditada.</param>
    /// <param name="radicadoAutorizado">Radicado canónico del contexto de escritura.</param>
    /// <param name="conexion">Conexión abierta del coordinador.</param>
    /// <param name="transaccion">Transacción mantenida hasta el commit o rollback de la mutación.</param>
    /// <param name="cancelacion">Cancelación de la operación.</param>
    /// <returns>Tarea completada con restricción acreditada; no realiza actualizaciones.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Restricción incumplida, regla cambiada o lectura fallida.</exception>
    /// <exception cref="OperationCanceledException">La operación fue cancelada.</exception>
    public async Task ComprobarUnicidadTipologiaAsync(DocumentoInventarioTipologia documento, ReglaTipologiaAcreditada regla,
        string radicadoAutorizado, IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion)
    {
        try
        {
            cancelacion.ThrowIfCancellationRequested();
            if (documento is null || regla is null || documento.Documento.IdDocumento <= 0
                || documento.Inventario.IdRegistroProduccionDocumental <= 0 || regla.IdRegla <= 0
                || regla.Clasificacion.IdTipologiaDocumental is not > 0 || regla.Clasificacion.IdSerie is not > 0
                || string.IsNullOrWhiteSpace(radicadoAutorizado) || string.IsNullOrWhiteSpace(documento.NombreGabinete)
                || !Regex.IsMatch(documento.NombreGabinete, @"\A[A-Za-z_][A-Za-z0-9_]{0,63}\z", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)))
                throw CrearRechazoUnicidad("TIPDOC-UPD-CONFIGURATION-INVALID");
            var reglas = await ConsultarUnicidadBloqueadaAsync<ReglaActualizacionTipologiaRow>(new QueryOptions
            {
                TableName = "ra_dig_tipos_docum_lista_chequeo",
                RawSelect = "ID_TIPO_DOCUMENTAL_CHEQUEO AS IdRegla, tipo_doc_series_Id_Tipo_Doc_Series AS IdTipologia, series_documentales_Id_Series AS IdSerie, subseries_documentales_Id_SubSeries AS IdSubSerie, UNICO AS Unico",
                Filters = new() { ["ID_TIPO_DOCUMENTAL_CHEQUEO"] = regla.IdRegla }, Limit = 2
            }, conexion, transaccion, cancelacion).ConfigureAwait(false);
            if (reglas.Count != 1 || reglas[0].IdRegla != regla.IdRegla
                || reglas[0].IdTipologia != regla.Clasificacion.IdTipologiaDocumental || reglas[0].IdSerie != regla.Clasificacion.IdSerie
                || (reglas[0].IdSubSerie is > 0 ? reglas[0].IdSubSerie : null) != regla.Clasificacion.IdSubSerie
                || reglas[0].Unico != (regla.Unico ? 1 : 0))
                throw CrearRechazoUnicidad("TIPDOC-UPD-CONCURRENT-CHANGE");
            if (!regla.Unico) return;
            var filtros = new Dictionary<string, object>
            {
                ["ENLASE"] = radicadoAutorizado,
                ["ID_TIPODOCUMENTO"] = regla.Clasificacion.IdTipologiaDocumental.Value,
                ["ID_SERIE"] = regla.Clasificacion.IdSerie.Value
            };
            if (regla.Clasificacion.IdSubSerie is > 0) filtros["ID_SUB_SERIE"] = regla.Clasificacion.IdSubSerie.Value;
            var otros = await ConsultarUnicidadBloqueadaAsync<DocumentoGabineteTipologiaRow>(new QueryOptions
            {
                TableName = documento.NombreGabinete, RawSelect = "ID AS IdDocumento", Filters = filtros,
                RawConditions = ["AND ID <> @documentoActual"],
                RawParameters = new() { ["documentoActual"] = documento.Documento.IdDocumento }, Limit = 1
            }, conexion, transaccion, cancelacion).ConfigureAwait(false);
            if (otros.Any(x => x.IdDocumento <= 0 || x.IdDocumento == documento.Documento.IdDocumento))
                throw CrearRechazoUnicidad("TIPDOC-UPD-RELATION-INCONSISTENT");
            if (otros.Count > 0) throw CrearRechazoUnicidad("TIPDOC-UPD-TYPOLOGY-NOT-UNIQUE");
        }
        catch (OperationCanceledException) { throw; }
        catch (FalloActualizacionTipologiaException) { throw; }
        catch (Exception causa)
        {
            throw new FalloActualizacionTipologiaException("TIPDOC-UPD-RESTRICTION-CHECK-FAILED", "restrictions", Operacion, causa,
                codigoTecnico: causa is MySqlException mysql ? mysql.Number.ToString(CultureInfo.InvariantCulture) : null);
        }
    }

    /// <summary>Mantiene las lecturas en la misma transacción y conserva la causa del proveedor si falla.</summary>
    /// <typeparam name="TFila">Proyección de regla o identidad del documento incompatible.</typeparam>
    /// <param name="consulta">Consulta fija o de gabinete acreditado con valores parametrizados.</param>
    /// <param name="conexion">Conexión abierta recibida.</param>
    /// <param name="transaccion">Transacción que conserva el bloqueo de regla y las filas/rangos leídos.</param>
    /// <param name="cancelacion">Cancelación de la operación.</param>
    /// <returns>Filas que permiten revalidar la regla o detectar otra asignación.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">La consulta no pudo comprobar la restricción.</exception>
    private async Task<IReadOnlyList<TFila>> ConsultarUnicidadBloqueadaAsync<TFila>(QueryOptions consulta,
        IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion) where TFila : class
    {
        cancelacion.ThrowIfCancellationRequested();
        consulta.LockMode = QueryLockMode.ForUpdate;
        var resultado = await _motor.GetAllBeginTransAsync<TFila>(consulta, conexion, transaccion, true).ConfigureAwait(false);
        cancelacion.ThrowIfCancellationRequested();
        if (!resultado.Success || resultado.Data is null)
            throw new FalloActualizacionTipologiaException("TIPDOC-UPD-RESTRICTION-CHECK-FAILED", "restrictions", Operacion,
                resultado.Cause, resultado.ErrorMessage,
                resultado.Cause is MySqlException mysql ? mysql.Number.ToString(CultureInfo.InvariantCulture) : null);
        return resultado.Data?.ToArray() ?? [];
    }

    /// <summary>Identifica el rechazo de unicidad sin publicar radicado, gabinete ni SQL.</summary>
    /// <param name="codigo">Código funcional controlado del rechazo.</param>
    /// <returns>Fallo con etapa/operación conocidas y causa desconocida sin inventar.</returns>
    private static FalloActualizacionTipologiaException CrearRechazoUnicidad(string codigo)
        => new(codigo, "restrictions", Operacion);
}
