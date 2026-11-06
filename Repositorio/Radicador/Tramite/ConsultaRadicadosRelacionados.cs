using System.Data;
using System.Text.RegularExpressions;
using Dapper;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Radicacion.Tramite;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.Tramite;

public interface IConsultaRadicadosRelacionados
{
    /// <summary>Resuelve la identidad documental de un consecutivo existente en el alias de Radicación autenticado.</summary>
    /// <param name="consecutivo">Consecutivo completo seleccionado como referencia, hasta120 caracteres.</param>
    /// <param name="aliasDa">Alias DA autenticado en el que debe existir el documento.</param>
    /// <param name="diagnostico">Causa interna disponible y fallos secundarios; no se serializan directamente.</param>
    /// <returns>Identidad canónica, ausencia o motivo controlado de ambigüedad/incoherencia; los fallos conservan causa.</returns>
    Task<AppResponses<RadicadoRelacionadoDto?>> ConsultarIdentidadRadicadoRelacionadoAsync(
        string consecutivo,string aliasDa,DatabaseOperationDiagnostics diagnostico);
}

public sealed partial class RegistrarRadicacionEntranteRepository : IConsultaRadicadosRelacionados
{
    /// <summary>Lee registro general y documento real sin asumir una tabla fija; distingue ausencia y fallo de consulta.</summary>
    /// <param name="consecutivo">Consecutivo completo de la referencia que se consulta.</param>
    /// <param name="aliasDa">Alias DA del contexto autenticado.</param>
    /// <param name="diagnostico">Acumula causa principal y limpieza secundaria sin exponer texto del proveedor.</param>
    /// <returns>Referencia canónica única o resultado fallido con motivo controlado.</returns>
    public async Task<AppResponses<RadicadoRelacionadoDto?>> ConsultarIdentidadRadicadoRelacionadoAsync(
        string consecutivo,string aliasDa,DatabaseOperationDiagnostics diagnostico)
    {
        IDbConnection? conexion=null;
        try
        {
            if(string.IsNullOrWhiteSpace(aliasDa))throw new InvalidOperationException("Alias de lectura requerido.");
            conexion=await _dbConnectionFactory.GetOpenConnectionAsync(aliasDa);
            return await ConsultarIdentidadRelacionadaEnConexionAsync(conexion,null,consecutivo);
        }
        catch(Exception causa)
        {
            diagnostico.Capture("consultar-radicado-relacionado",causa);
            return new(){success=false,data=null,errors=[]};
        }
        finally
        {
            try{conexion?.Dispose();}catch(Exception secundaria){diagnostico.CaptureSecondary("liberar-lectura-radicado-relacionado",secundaria);}
        }
    }

    /// <summary>Contrasta índice general y fila documental; en Q04 bloquea la referencia para conservar su identidad durante la escritura.</summary>
    /// <param name="conexion">Conexión DA de la lectura o del alta.</param>
    /// <param name="transaccion">Transacción de Q04 cuando corresponde; nula en prevalidación.</param>
    /// <param name="consecutivo">Consecutivo completo parametrizado que debe identificar un único documento.</param>
    /// <returns>Identidad real o motivo controlado; propaga fallos SQL hacia el diagnóstico del llamador.</returns>
    private static async Task<AppResponses<RadicadoRelacionadoDto?>> ConsultarIdentidadRelacionadaEnConexionAsync(
        IDbConnection conexion,IDbTransaction? transaccion,string consecutivo)
    {
        if(string.IsNullOrWhiteSpace(consecutivo)||consecutivo.Length>120)return RechazarIdentidadRelacionada("INVALID");
        var columnas=await CargarColumnasTablaAsync(conexion,transaccion!,"ra_registro_general_radicacion");
        var plantilla=ResolverColumnaRelacionada(columnas,"System_Plantilla_Radicado_id_Plantilla","id_plantilla");
        var documento=ResolverColumnaRelacionada(columnas,"id_Radicado_plantilla","id_radicado");
        var nombre=ResolverColumnaRelacionada(columnas,"Nombre_plantilla_radicado","nombre_plantilla");
        var numero=ResolverColumnaRelacionada(columnas,"Consecutivo_Rad","consecutivo");
        var bloqueo=transaccion==null?"":" FOR UPDATE";
        var generales=(await conexion.QueryAsync<IdentidadGeneralRelacionada>($"SELECT `{plantilla}` Plantilla,`{documento}` Documento,`{nombre}` Tabla,`{numero}` Consecutivo FROM ra_registro_general_radicacion WHERE `{numero}`=@consecutivo LIMIT 2"+bloqueo,new{consecutivo},transaccion)).AsList();
        if(generales.Count==0)return new(){success=true,data=null,errors=[]};
        if(generales.Count!=1)return RechazarIdentidadRelacionada("AMBIGUOUS");
        var identidad=generales[0];
        if(identidad.Plantilla<=0||identidad.Documento<=0||!Regex.IsMatch(identidad.Tabla??"","^[A-Za-z_][A-Za-z0-9_]{0,99}$"))return RechazarIdentidadRelacionada("INCONSISTENT");
        var documentos=(await conexion.QueryAsync<int>($"SELECT id_Radicado FROM `{identidad.Tabla}` WHERE id_Radicado=@Documento AND System_Plantilla_Radicado_id_Plantilla=@Plantilla AND Consecutivo_Rad=@Consecutivo LIMIT 2"+bloqueo,identidad,transaccion)).AsList();
        if(documentos.Count!=1)return RechazarIdentidadRelacionada("INCONSISTENT");
        return new(){success=true,data=new(){consecutivoRelacionadohijo=identidad.Consecutivo,idregistroradicadohijo=identidad.Documento,idplantillahijo=identidad.Plantilla},errors=[]};
    }

    /// <summary>Selecciona una columna conocida del esquema general y falla si no existe una alternativa compatible.</summary>
    /// <param name="columnas">Columnas reales consultadas del registro general.</param>
    /// <param name="candidatas">Nombres constantes permitidos para el mismo dato lógico.</param>
    /// <returns>Nombre conocido encontrado; propaga incompatibilidad del esquema sin omitir el dato.</returns>
    private static string ResolverColumnaRelacionada(HashSet<string> columnas,params string[] candidatas)
        =>candidatas.FirstOrDefault(columnas.Contains)??throw new InvalidOperationException("Falta una columna del registro general.");

    /// <summary>Representa un rechazo interno por referencia inválida sin fabricar una excepción de base de datos.</summary>
    /// <param name="motivo">Motivo controlado INVALID, AMBIGUOUS o INCONSISTENT.</param>
    /// <returns>Resultado interno fallido cuyo código interpreta el servicio del alta.</returns>
    private static AppResponses<RadicadoRelacionadoDto?> RechazarIdentidadRelacionada(string motivo)
        =>new(){success=false,data=null,errors=[new AppError{Code=motivo}]};

    private sealed class IdentidadGeneralRelacionada
    {
        public int Plantilla{get;set;}
        public int Documento{get;set;}
        public string Tabla{get;set;}="";
        public string Consecutivo{get;set;}="";
    }
}
