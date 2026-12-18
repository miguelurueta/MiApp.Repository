using System.Data;
using Dapper;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.DataAccess;

/// <summary>Eliminacion exacta necesaria para sustituir referencias dentro de la transaccion existente.</summary>
public interface IDapperCrudContextoTransactionEngine
{
    /// <summary>Elimina exclusivamente referencias de una asociacion; conserva causas y respeta cancelacion.</summary>
    /// <param name="opciones">Tabla fija de fragmentos y filtro unico document_context_id positivo.</param>
    /// <param name="conexion">Conexion abierta prestada por el repositorio.</param>
    /// <param name="transaccion">Transaccion propietaria de la sustitucion de referencias.</param>
    /// <param name="cancelacion">Cancelacion que se propaga sin convertirse en resultado exitoso.</param>
    /// <returns>Numero real de filas eliminadas, o resultado fallido con causa interna.</returns>
    Task<QueryResult<int>> EliminarReferenciasContextoAsync(QueryOptions opciones, IDbConnection conexion,
        IDbTransaction transaccion, CancellationToken cancelacion);
}

public partial class DapperCrudEngine : IDapperCrudContextoTransactionEngine
{
    /// <summary>Ejecuta borrado parametrizado de referencias sin perder la causa del proveedor.</summary>
    /// <param name="opciones">Tabla fija ra_contex_solic_document_fragment y solo su document_context_id.</param>
    /// <param name="conexion">Conexion abierta perteneciente a la transaccion.</param>
    /// <param name="transaccion">Transaccion existente; este metodo nunca confirma ni revierte.</param>
    /// <param name="cancelacion">Token transmitido al comando Dapper.</param>
    /// <returns>Filas eliminadas, incluso cero, o fallo con causa privada y clasificacion del motor.</returns>
    public async Task<QueryResult<int>> EliminarReferenciasContextoAsync(QueryOptions opciones, IDbConnection conexion,
        IDbTransaction transaccion, CancellationToken cancelacion)
    {
        var resultado = new QueryResult<int>();
        try
        {
            ValidateTransaction(conexion, transaccion);
            if (opciones.TableName != "ra_contex_solic_document_fragment" || opciones.Filters.Count != 1 ||
                !opciones.Filters.TryGetValue("document_context_id", out var valor) || valor is not long id || id <= 0)
                throw new ArgumentException("SOLICITUD_CONTEXTO_FILTRO_INVALIDO");
            var proveedor = ResolveProvider(conexion);
            var sql = $"DELETE FROM {QuoteStrict(opciones.TableName, proveedor)} WHERE {QuoteStrict("document_context_id", proveedor)}=@document_context_id";
            var filas = await conexion.ExecuteAsync(new CommandDefinition(sql, new { document_context_id = id }, transaccion,
                cancellationToken: cancelacion)).ConfigureAwait(false);
            SetSuccess(resultado, filas, new[] { filas });
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception causa) { SetFailure(resultado, causa); }
        return resultado;
    }
}
