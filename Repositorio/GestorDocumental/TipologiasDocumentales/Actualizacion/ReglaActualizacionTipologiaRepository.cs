using System.Data;
using System.Globalization;
using MiApp.Models.Models.GestorDocumental.TipologiasDocumentales.Actualizacion;
using MiApp.Repository.DataAccess;
using MySql.Data.MySqlClient;

namespace MiApp.Repository.Repositorio.GestorDocumental.TipologiasDocumentales.Actualizacion;

/// <summary>Resuelve únicamente reglas de lista de chequeo del trámite y dirección acreditados.</summary>
public interface IReglaActualizacionTipologiaRepository
{
    /// <summary>Acredita una regla y sus referencias sin filtrar por la clasificación previa del documento.</summary>
    /// <param name="idTramite">Trámite positivo resuelto por servidor.</param>
    /// <param name="esEntrante">Dirección acreditada que elige la columna fija del trámite.</param>
    /// <param name="idTipologia">ID público positivo del catálogo, nunca la PK de la regla.</param>
    /// <param name="conexion">Conexión abierta de la mutación.</param>
    /// <param name="transaccion">Transacción recibida, sin commit dentro de este lector.</param>
    /// <param name="cancelacion">Cancelación que conserva el recorrido de rollback del llamador.</param>
    /// <returns>Regla única con clasificación y flags verificados.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">No hay regla, existe ambigüedad, referencia inválida o fallo de lectura.</exception>
    /// <exception cref="OperationCanceledException">La operación fue cancelada.</exception>
    Task<ReglaTipologiaAcreditada> ResolverReglaTipologiaAsync(long idTramite, bool esEntrante, long idTipologia,
        IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion);
}

/// <summary>Conserva PK interna y exige las claves compuestas reales de los catálogos sin cambiar el GET.</summary>
public sealed class ReglaActualizacionTipologiaRepository : IReglaActualizacionTipologiaRepository
{
    private readonly IDapperCrudEngine _motor;
    private const string Operacion = "ResolverReglaTipologia";

    /// <summary>Recibe el motor SQL existente para mantener las lecturas dentro de la transacción propia.</summary>
    /// <param name="motor">Motor con consultas parametrizadas y bloqueo sobre transacción recibida.</param>
    public ReglaActualizacionTipologiaRepository(IDapperCrudEngine motor)
    {
        _motor = motor;
    }

    /// <summary>Acredita la regla, el catálogo público y su clasificación; no exige filas de tipos_doc_subseries que el catálogo operativo no utiliza.</summary>
    /// <param name="idTramite">Trámite positivo acreditado para la operación.</param>
    /// <param name="esEntrante">Selecciona la asociación entrante/saliente del trámite.</param>
    /// <param name="idTipologia">ID público seleccionado, que debe existir en la serie de la regla.</param>
    /// <param name="conexion">Conexión abierta del caso de uso.</param>
    /// <param name="transaccion">Transacción activa que mantiene los bloqueos de las lecturas.</param>
    /// <param name="cancelacion">Cancelación comprobada antes y después de cada consulta.</param>
    /// <returns>Clasificación de la regla con nombres acreditados, sin sustituir su subserie por la del catálogo público.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">La regla o sus referencias no pueden acreditarse.</exception>
    /// <exception cref="OperationCanceledException">La operación fue cancelada.</exception>
    public async Task<ReglaTipologiaAcreditada> ResolverReglaTipologiaAsync(long idTramite, bool esEntrante, long idTipologia,
        IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion)
    {
        try
        {
            cancelacion.ThrowIfCancellationRequested();
            if (idTramite <= 0 || idTipologia <= 0 || conexion is null || transaccion is null)
                throw CrearRechazoRegla("TIPDOC-UPD-CONFIGURATION-INVALID");
            var columnaTramite = esEntrante ? "tipo_doc_entrante_id_Tipo_Doc_Entrante" : "tipo_doc_saliente_id_Tip_Doc_Saliente";
            var reglas = await ConsultarFilasBloqueadasAsync<ReglaActualizacionTipologiaRow>(new QueryOptions
            {
                TableName = "ra_dig_tipos_docum_lista_chequeo",
                RawSelect = "ID_TIPO_DOCUMENTAL_CHEQUEO AS IdRegla, series_documentales_Id_Series AS IdSerie, tipo_doc_series_Id_Tipo_Doc_Series AS IdTipologia, subseries_documentales_Id_SubSeries AS IdSubSerie, tipos_doc_subseries_Id_Tipos_Doc_SubSerie AS IdReferenciaSubSerie, UNICO AS Unico, OBLIGATORIO AS Obligatorio",
                Filters = new() { [columnaTramite] = idTramite, ["tipo_doc_series_Id_Tipo_Doc_Series"] = idTipologia }
            }, conexion, transaccion, cancelacion).ConfigureAwait(false);
            if (reglas.Count == 0) throw CrearRechazoRegla("TIPDOC-UPD-TYPOLOGY-NOT-APPLICABLE");
            if (reglas.Count != 1) throw CrearRechazoRegla("TIPDOC-UPD-CONTEXT-AMBIGUOUS");
            var regla = reglas[0];
            if (regla.IdRegla is not > 0 || regla.IdSerie is not > 0 || regla.IdTipologia != idTipologia
                || regla.Unico is not (0 or 1) || regla.Obligatorio is not (0 or 1)
                || regla.IdSubSerie < 0 || regla.IdReferenciaSubSerie < 0)
                throw CrearRechazoRegla("TIPDOC-UPD-CONFIGURATION-INVALID");

            var catalogo = await ConsultarCatalogoUnicoAsync("tipo_doc_series",
                "Id_Tipo_Doc_Series AS Id, Descripcion_Documento AS Nombre",
                new() { ["Id_Tipo_Doc_Series"] = idTipologia, ["Series_Documentales_Id_Series"] = regla.IdSerie.Value },
                conexion, transaccion, cancelacion).ConfigureAwait(false);
            var serie = await ConsultarCatalogoUnicoAsync("series_documentales",
                "Id_Series AS Id, Areas_Depart_Radicacion_Codigo_Area AS IdPadre, Nombre_Serie AS Nombre",
                new() { ["Id_Series"] = regla.IdSerie.Value }, conexion, transaccion, cancelacion).ConfigureAwait(false);
            if (catalogo.Id != idTipologia || serie.Id != regla.IdSerie || serie.IdPadre is not > 0)
                throw CrearRechazoRegla("TIPDOC-UPD-RELATION-INCONSISTENT");
            var area = await ConsultarCatalogoUnicoAsync("areas_depart_radicacion", "Codigo_Area AS Id, Nombre_Area AS Nombre",
                new() { ["Codigo_Area"] = serie.IdPadre.Value }, conexion, transaccion, cancelacion).ConfigureAwait(false);
            if (area.Id != serie.IdPadre) throw CrearRechazoRegla("TIPDOC-UPD-RELATION-INCONSISTENT");

            CatalogoActualizacionTipologiaRow? subserie = null;
            if (regla.IdSubSerie is > 0)
            {
                if (regla.IdReferenciaSubSerie != idTipologia)
                    throw CrearRechazoRegla("TIPDOC-UPD-RELATION-INCONSISTENT");
                subserie = await ConsultarCatalogoUnicoAsync("subseries_documentales",
                    "Id_SubSeries AS Id, Series_Documentales_Id_Series AS IdPadre, Nombre_Subserie AS Nombre",
                    new() { ["Id_SubSeries"] = regla.IdSubSerie.Value, ["Series_Documentales_Id_Series"] = regla.IdSerie.Value },
                    conexion, transaccion, cancelacion).ConfigureAwait(false);
                if (subserie.Id != regla.IdSubSerie || subserie.IdPadre != regla.IdSerie)
                    throw CrearRechazoRegla("TIPDOC-UPD-RELATION-INCONSISTENT");
            }
            else if (regla.IdReferenciaSubSerie is > 0)
                throw CrearRechazoRegla("TIPDOC-UPD-RELATION-INCONSISTENT");

            return new()
            {
                IdRegla = regla.IdRegla.Value, Unico = regla.Unico == 1, Obligatorio = regla.Obligatorio == 1,
                Clasificacion = new()
                {
                    IdArea = area.Id, NombreArea = area.Nombre, IdSerie = serie.Id, NombreSerie = serie.Nombre,
                    IdSubSerie = subserie?.Id, NombreSubSerie = subserie?.Nombre,
                    IdTipologiaDocumental = catalogo.Id, DescripcionTipologia = catalogo.Nombre
                }
            };
        }
        catch (OperationCanceledException) { throw; }
        catch (FalloActualizacionTipologiaException) { throw; }
        catch (Exception causa)
        {
            throw new FalloActualizacionTipologiaException("TIPDOC-UPD-RESTRICTION-CHECK-FAILED", "restrictions", Operacion, causa,
                codigoTecnico: causa is MySqlException mysql ? mysql.Number.ToString(CultureInfo.InvariantCulture) : null);
        }
    }

    /// <summary>Exige exactamente una referencia de catálogo identificable y con nombre utilizable.</summary>
    /// <param name="tabla">Nombre fijo de catálogo definido por este repositorio.</param>
    /// <param name="seleccion">Proyección fija de identidad/nombre/padre.</param>
    /// <param name="filtros">Claves acreditadas que se parametrizan por el motor.</param>
    /// <param name="conexion">Conexión abierta de la mutación.</param>
    /// <param name="transaccion">Transacción que conserva el bloqueo de lectura.</param>
    /// <param name="cancelacion">Cancelación de la operación.</param>
    /// <returns>Referencia única con identidad positiva y nombre no vacío.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Referencia inexistente, múltiple o ilegible.</exception>
    private async Task<CatalogoActualizacionTipologiaRow> ConsultarCatalogoUnicoAsync(string tabla, string seleccion,
        Dictionary<string, object> filtros, IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion)
    {
        var filas = await ConsultarFilasBloqueadasAsync<CatalogoActualizacionTipologiaRow>(new QueryOptions
        { TableName = tabla, RawSelect = seleccion, Filters = filtros }, conexion, transaccion, cancelacion).ConfigureAwait(false);
        if (filas.Count != 1 || filas[0].Id is not > 0 || string.IsNullOrWhiteSpace(filas[0].Nombre))
            throw CrearRechazoRegla(filas.Count > 1 ? "TIPDOC-UPD-CONTEXT-AMBIGUOUS" : "TIPDOC-UPD-RELATION-INCONSISTENT");
        return filas[0];
    }

    /// <summary>Detecta cardinalidad hasta dos sin abrir otra conexión ni perder causas del resultado fallido.</summary>
    /// <typeparam name="TFila">Proyección acotada de la consulta.</typeparam>
    /// <param name="consulta">Consulta de nombres fijos y valores parametrizados.</param>
    /// <param name="conexion">Conexión abierta del caso de uso.</param>
    /// <param name="transaccion">Transacción activa recibida.</param>
    /// <param name="cancelacion">Cancelación antes y después del motor existente.</param>
    /// <returns>Cero, una o dos filas para comprobar cardinalidad, nunca una selección First silenciosa.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">El motor no pudo leer la referencia.</exception>
    private async Task<IReadOnlyList<TFila>> ConsultarFilasBloqueadasAsync<TFila>(QueryOptions consulta,
        IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion) where TFila : class
    {
        cancelacion.ThrowIfCancellationRequested();
        consulta.Limit = 2;
        consulta.LockMode = QueryLockMode.ForUpdate;
        var resultado = await _motor.GetAllBeginTransAsync<TFila>(consulta, conexion, transaccion, true).ConfigureAwait(false);
        cancelacion.ThrowIfCancellationRequested();
        if (!resultado.Success || resultado.Data is null)
            throw new FalloActualizacionTipologiaException("TIPDOC-UPD-RESTRICTION-CHECK-FAILED", "restrictions", Operacion,
                resultado.Cause, resultado.ErrorMessage,
                resultado.Cause is MySqlException mysql ? mysql.Number.ToString(CultureInfo.InvariantCulture) : null);
        return resultado.Data?.Take(2).ToArray() ?? [];
    }

    /// <summary>Identifica un rechazo de regla sin incluir identidades documentales ni SQL en su mensaje.</summary>
    /// <param name="codigo">Código funcional controlado por este repositorio.</param>
    /// <returns>Fallo con etapa/operación controladas y sin causa inventada.</returns>
    private static FalloActualizacionTipologiaException CrearRechazoRegla(string codigo)
        => new(codigo, "restrictions", Operacion);
}
