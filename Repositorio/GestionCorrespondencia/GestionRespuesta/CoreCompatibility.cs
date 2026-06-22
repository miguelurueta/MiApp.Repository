using System;
using System.Data;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.GestionCorrespondencia.GestionRespuesta;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.GestionCorrespondencia;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental.AnexosRespuesta;
using MiApp.Repository.DataAccess;
using Microsoft.Extensions.Logging;
using CoreDocumentoAdjuntoRespuestaRadicadoDto = MiApp.DTOs.DTOs.GestionCorrespondencia.GestionRespuesta.Core.DocumentoAdjuntoRespuestaRadicadoDto;
using CoreRaRespuestaRadicado = MiApp.Models.Models.GestionCorrespondencia.Core.RaRespuestaRadicado;

namespace MiApp.Repository.Repositorio.GestionCorrespondencia.GestionRespuesta
{
    [Obsolete("Use MiApp.Repository.Repositorio.GestionCorrespondencia.GestionRespuesta.Core.UpdateIdTareaWfResult.")]
    public sealed class UpdateIdTareaWfResult
    {
        public bool Success { get; init; }
        public int RowsAffected { get; init; }
        public string? ErrorMessage { get; init; }
    }

    [Obsolete("Use MiApp.Repository.Repositorio.GestionCorrespondencia.GestionRespuesta.Core.ISolicitaEstructuraRespuestaIdTareaRepository.")]
    public interface ISolicitaEstructuraRespuestaIdTareaRepository
    {
        Task<AppResponses<List<RaRespuestaRadicado>>> SolicitaEstructuraRespuestaIdTareaAsync(long idTareaWf, string defaultDbAlias);
        Task<UpdateIdTareaWfResult> ActualizaIdTareaWfPorRadicadoAsync(long idTareaWf, string radicado, string defaultDbAlias);
    }

    [Obsolete("Use MiApp.Repository.Repositorio.GestionCorrespondencia.GestionRespuesta.Core.SolicitaEstructuraRespuestaIdTareaRepository.")]
    public sealed class SolicitaEstructuraRespuestaIdTareaRepository : ISolicitaEstructuraRespuestaIdTareaRepository
    {
        private readonly Core.SolicitaEstructuraRespuestaIdTareaRepository _inner;

        public SolicitaEstructuraRespuestaIdTareaRepository(
            IDapperCrudEngine dapperCrudEngine,
            ILogger<Core.SolicitaEstructuraRespuestaIdTareaRepository> logger)
        {
            _inner = new Core.SolicitaEstructuraRespuestaIdTareaRepository(dapperCrudEngine, logger);
        }

        public async Task<AppResponses<List<RaRespuestaRadicado>>> SolicitaEstructuraRespuestaIdTareaAsync(long idTareaWf, string defaultDbAlias)
        {
            var result = await _inner.SolicitaEstructuraRespuestaIdTareaAsync(idTareaWf, defaultDbAlias);
            return new AppResponses<List<RaRespuestaRadicado>>
            {
                success = result.success,
                message = result.message,
                data = (result.data ?? []).Select(MapRespuesta).ToList(),
                meta = result.meta,
                errors = result.errors
            };
        }

        public async Task<UpdateIdTareaWfResult> ActualizaIdTareaWfPorRadicadoAsync(long idTareaWf, string radicado, string defaultDbAlias)
        {
            var result = await _inner.ActualizaIdTareaWfPorRadicadoAsync(idTareaWf, radicado, defaultDbAlias);
            return new UpdateIdTareaWfResult
            {
                Success = result.Success,
                RowsAffected = result.RowsAffected,
                ErrorMessage = result.ErrorMessage
            };
        }

        private static RaRespuestaRadicado MapRespuesta(CoreRaRespuestaRadicado source)
        {
            return new RaRespuestaRadicado
            {
                IdRespuestaRadicado = source.IdRespuestaRadicado,
                IdRemitDestInt = source.IdRemitDestInt,
                IdArea = source.IdArea,
                SystemPlantillaRadicadoIdPlantilla = source.SystemPlantillaRadicadoIdPlantilla,
                Radicado = source.Radicado,
                IdRutaWf = source.IdRutaWf,
                IdTareaWf = source.IdTareaWf,
                FechaRegistro = source.FechaRegistro,
                FechaVence = source.FechaVence,
                FechaRespueta = source.FechaRespueta,
                HoraRespuesta = source.HoraRespuesta,
                TiempoRespuesta = source.TiempoRespuesta,
                RadicadoRespuesta = source.RadicadoRespuesta,
                MedioEnvio = source.MedioEnvio,
                EmpresaEnvio = source.EmpresaEnvio,
                GuiaEnvio = source.GuiaEnvio,
                FechaEnvio = source.FechaEnvio,
                HoraEnvio = source.HoraEnvio,
                IdUsuarioRadicado = source.IdUsuarioRadicado,
                IdImagen = source.IdImagen,
                Gabinete = source.Gabinete,
                NotaRespuesta = source.NotaRespuesta,
                FechaReciboFisico = source.FechaReciboFisico,
                HoraReciboFisico = source.HoraReciboFisico,
                Destinatario = source.Destinatario,
                DireccionDestinatario = source.DireccionDestinatario,
                TramiteDocumento = source.TramiteDocumento,
                EstadoEnvio = source.EstadoEnvio,
                EstadoRespuesta = source.EstadoRespuesta,
                IdUsuarioGestionPropietario = source.IdUsuarioGestionPropietario,
                CodigoDestExterno = source.CodigoDestExterno,
                Asunto = source.Asunto,
                AreaResponsable = source.AreaResponsable,
                CargoResponsable = source.CargoResponsable,
                UsuarioResponsable = source.UsuarioResponsable,
                IdImagenRespuesta = source.IdImagenRespuesta,
                GabineteRespuesta = source.GabineteRespuesta,
                IdUsuarioGestionEnvia = source.IdUsuarioGestionEnvia,
                IdUsuarioGestionArchiva = source.IdUsuarioGestionArchiva,
                NumeroGuiaInterna = source.NumeroGuiaInterna,
                EstadoEnvioCorreo = source.EstadoEnvioCorreo,
                TipoRespuestaElabUsuario = source.TipoRespuestaElabUsuario,
                EstadoAprobacion = source.EstadoAprobacion,
                TiempoRespuestaAprobacion = source.TiempoRespuestaAprobacion,
                NotaSolicitud = source.NotaSolicitud,
                DescripcionEstadoAprobacion = source.DescripcionEstadoAprobacion,
                FechaRegistroSolicitud = source.FechaRegistroSolicitud,
                FechaRegistroAprobacion = source.FechaRegistroAprobacion,
                IdSolicitudesAprobacionResp = source.IdSolicitudesAprobacionResp,
                IdTipoDocRespuesta = source.IdTipoDocRespuesta,
                FechaRegistroEvioCorreo = source.FechaRegistroEvioCorreo,
                CorreoNotificacion = source.CorreoNotificacion,
                FechaConfirmacionCorreoRecibido = source.FechaConfirmacionCorreoRecibido,
                IpConfirmacionCorreoRecibido = source.IpConfirmacionCorreoRecibido,
                HuellaCorreoRecibido = source.HuellaCorreoRecibido,
                TipoRespuesta = source.TipoRespuesta,
                TipoRadicado = source.TipoRadicado,
                IdTipoRadicado = source.IdTipoRadicado
            };
        }
    }

    [Obsolete("Use MiApp.Repository.Repositorio.GestionCorrespondencia.GestionRespuesta.Core.ISolicitaDocumentosAdjuntosRespuestaRadicadoRepository.")]
    public interface ISolicitaDocumentosAdjuntosRespuestaRadicadoRepository
    {
        Task<AppResponses<List<DocumentoAdjuntoRespuestaRadicadoDto>>> SolicitaDocumentosAdjuntosRespuestaRadicadoAsync(long idRespuestaRadicado, string defaultDbAlias);
    }

    [Obsolete("Use MiApp.Repository.Repositorio.GestionCorrespondencia.GestionRespuesta.Core.SolicitaDocumentosAdjuntosRespuestaRadicadoRepository.")]
    public sealed class SolicitaDocumentosAdjuntosRespuestaRadicadoRepository : ISolicitaDocumentosAdjuntosRespuestaRadicadoRepository
    {
        private readonly Core.SolicitaDocumentosAdjuntosRespuestaRadicadoRepository _inner;

        public SolicitaDocumentosAdjuntosRespuestaRadicadoRepository(
            IDapperCrudEngine crudEngine,
            ILogger<Core.SolicitaDocumentosAdjuntosRespuestaRadicadoRepository> logger)
        {
            _inner = new Core.SolicitaDocumentosAdjuntosRespuestaRadicadoRepository(crudEngine, logger);
        }

        public async Task<AppResponses<List<DocumentoAdjuntoRespuestaRadicadoDto>>> SolicitaDocumentosAdjuntosRespuestaRadicadoAsync(long idRespuestaRadicado, string defaultDbAlias)
        {
            var result = await _inner.SolicitaDocumentosAdjuntosRespuestaRadicadoAsync(idRespuestaRadicado, defaultDbAlias);
            return new AppResponses<List<DocumentoAdjuntoRespuestaRadicadoDto>>
            {
                success = result.success,
                message = result.message,
                data = (result.data ?? []).Select(MapDocumento).ToList(),
                meta = result.meta,
                errors = result.errors
            };
        }

        private static DocumentoAdjuntoRespuestaRadicadoDto MapDocumento(CoreDocumentoAdjuntoRespuestaRadicadoDto source)
        {
            return new DocumentoAdjuntoRespuestaRadicadoDto
            {
                IdAnexoRespuesta = source.IdAnexoRespuesta,
                IdRespuestaRadicado = source.IdRespuestaRadicado,
                Radicado = source.Radicado,
                Asunto = source.Asunto,
                TipoAdjunto = source.TipoAdjunto,
                IdImagen = source.IdImagen,
                Gabinete = source.Gabinete,
                NombreArchivo = source.NombreArchivo
            };
        }
    }

    [Obsolete("Use MiApp.Repository.Repositorio.GestionCorrespondencia.GestionRespuesta.Core.IRespuestaRadicadoAnexoWriteRepository.")]
    public interface IRespuestaRadicadoAnexoWriteRepository
    {
        Task<StorageAnexoRespuestaParentValidationRow?> ValidateRespuestaRadicadoAsync(long idRespuestaRadicado, IDbConnection connection, IDbTransaction transaction);
        Task<StorageAnexoRespuestaExistingRow?> ExistsAnexoRespuestaAsync(long idRespuestaRadicado, long idAlmacen, string nombreGabinete, IDbConnection connection, IDbTransaction transaction);
        Task<int> InsertAnexoRespuestaAsync(long idRespuestaRadicado, long idAlmacen, string nombreGabinete, string nombreArchivo, IDbConnection connection, IDbTransaction transaction, string usuario);
        Task<IReadOnlyList<StorageAnexoRespuestaSchemaColumnRow>> ValidateSourceOfTruthAsync(IDbConnection connection, IDbTransaction transaction);
    }

    [Obsolete("Use MiApp.Repository.Repositorio.GestionCorrespondencia.GestionRespuesta.Core.RespuestaRadicadoAnexoWriteRepository.")]
    public sealed class RespuestaRadicadoAnexoWriteRepository : IRespuestaRadicadoAnexoWriteRepository
    {
        private readonly Core.RespuestaRadicadoAnexoWriteRepository _inner;

        public RespuestaRadicadoAnexoWriteRepository(IDapperCrudEngine engine)
        {
            _inner = new Core.RespuestaRadicadoAnexoWriteRepository(engine);
        }

        public Task<StorageAnexoRespuestaParentValidationRow?> ValidateRespuestaRadicadoAsync(long idRespuestaRadicado, IDbConnection connection, IDbTransaction transaction)
        {
            return _inner.ValidateRespuestaRadicadoAsync(idRespuestaRadicado, connection, transaction);
        }

        public Task<StorageAnexoRespuestaExistingRow?> ExistsAnexoRespuestaAsync(long idRespuestaRadicado, long idAlmacen, string nombreGabinete, IDbConnection connection, IDbTransaction transaction)
        {
            return _inner.ExistsAnexoRespuestaAsync(idRespuestaRadicado, idAlmacen, nombreGabinete, connection, transaction);
        }

        public Task<int> InsertAnexoRespuestaAsync(long idRespuestaRadicado, long idAlmacen, string nombreGabinete, string nombreArchivo, IDbConnection connection, IDbTransaction transaction, string usuario)
        {
            return _inner.InsertAnexoRespuestaAsync(idRespuestaRadicado, idAlmacen, nombreGabinete, nombreArchivo, connection, transaction, usuario);
        }

        public Task<IReadOnlyList<StorageAnexoRespuestaSchemaColumnRow>> ValidateSourceOfTruthAsync(IDbConnection connection, IDbTransaction transaction)
        {
            return _inner.ValidateSourceOfTruthAsync(connection, transaction);
        }
    }
}
