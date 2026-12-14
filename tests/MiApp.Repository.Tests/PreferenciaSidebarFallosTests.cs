using System.Data;
using MiApp.Models.Models.Account.Preferencias.Sidebar;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.Account.Preferencias.Sidebar;
using MiApp.Repository.Repositorio.DataAccess;
using Moq;
using Xunit;

namespace MiApp.Repository.Tests;

public sealed class PreferenciaSidebarFallosTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ResultadoFallidoConservaCausaPrincipalAunqueRollbackYLiberacionFallen(bool conCausa)
    {
        var entorno = new Entorno();
        var causa = conCausa ? new TimeoutException("causa privada") : null;
        entorno.Lectura.Setup(m => m.GetAllBeginTransAsync<IdentidadSidebar>(It.IsAny<QueryOptions>(), entorno.Conexion.Object, entorno.Transaccion.Object, true))
            .ReturnsAsync(CrearResultadoFallido<IdentidadSidebar>(causa));
        entorno.Transaccion.Setup(t => t.Rollback()).Throws(new Exception("rollback privado"));
        entorno.Transaccion.Setup(t => t.Dispose()).Throws(new Exception("dispose transaccion privado"));
        entorno.Conexion.Setup(c => c.Dispose()).Throws(new Exception("dispose conexion privado"));

        var error = await Assert.ThrowsAsync<DatabaseOperationDiagnosticException>(entorno.GuardarAsync);

        Assert.Equal("BloquearPropietarioSidebar", error.Diagnostic.Operation);
        var resultado = Assert.IsType<FalloResultadoSidebarException>(error.InnerException);
        Assert.Same(causa, resultado.InnerException);
        Assert.Equal(908, resultado.CodigoResultado);
        Assert.Equal(new[] { "RevertirPreferenciaSidebar", "LiberarTransaccionPreferenciaSidebar", "LiberarConexionPreferenciaSidebar" },
            error.Diagnostic.Secondary.Select(s => s.Operation));
        Assert.False(error.Diagnostic.CommitAttempted);
        entorno.Transaccion.Verify(t => t.Commit(), Times.Never);
    }

    [Fact]
    public async Task CommitInciertoNoDevuelveExitoNiSustituyeCausaPorRollbackFallido()
    {
        var entorno = new Entorno();
        entorno.ConfigurarParSinCambio();
        var causa = new TimeoutException("respuesta de commit perdida");
        entorno.Transaccion.Setup(t => t.Commit()).Throws(causa);
        entorno.Transaccion.Setup(t => t.Rollback()).Throws(new Exception("rollback sin confirmacion"));

        var error = await Assert.ThrowsAsync<DatabaseOperationDiagnosticException>(entorno.GuardarAsync);

        Assert.Same(causa, error.InnerException);
        Assert.Equal("ConfirmarPreferenciaSidebar", error.Diagnostic.Operation);
        Assert.True(error.Diagnostic.CommitAttempted);
        Assert.False(error.Diagnostic.CommitConfirmed);
        Assert.Equal("RevertirPreferenciaSidebar", Assert.Single(error.Diagnostic.Secondary).Operation);
        entorno.Transaccion.Verify(t => t.Commit(), Times.Once);
        entorno.Transaccion.Verify(t => t.Rollback(), Times.Once);
    }

    [Fact]
    public async Task FalloAlLiberarTrasCommitMantieneConfirmacionSinIntentarRollback()
    {
        var entorno = new Entorno();
        entorno.ConfigurarParSinCambio();
        entorno.Transaccion.Setup(t => t.Commit());
        var causa = new Exception("dispose posterior al commit");
        entorno.Transaccion.Setup(t => t.Dispose()).Throws(causa);

        var error = await Assert.ThrowsAsync<DatabaseOperationDiagnosticException>(entorno.GuardarAsync);

        Assert.True(error.Diagnostic.CommitConfirmed);
        Assert.Same(causa, error.InnerException);
        Assert.Equal("LiberarTransaccionPreferenciaSidebar", error.Diagnostic.Operation);
        entorno.Transaccion.Verify(t => t.Rollback(), Times.Never);
        entorno.Conexion.Verify(c => c.Dispose(), Times.Once);
    }

    [Fact]
    public async Task LecturaFallidaSinExcepcionNoEsAusenciaYConservaCodigoYCausa()
    {
        var entorno = new Entorno();
        var causa = new TimeoutException("dependencia privada");
        entorno.Lectura.Setup(m => m.GetAllAsync<PreferenciaSidebar>(It.IsAny<QueryOptions>()))
            .ReturnsAsync(CrearResultadoFallido<PreferenciaSidebar>(causa));

        var error = await Assert.ThrowsAsync<DatabaseOperationDiagnosticException>(() => entorno.Repositorio.ConsultarPreferenciaSidebarAsync(10, "fixture", default));

        Assert.Same(causa, Assert.IsType<FalloResultadoSidebarException>(error.InnerException).InnerException);
        Assert.Equal("ConsultarPreferenciaSidebar", error.Diagnostic.Operation);
        entorno.Fabrica.Verify(f => f.GetOpenConnectionAsync(It.IsAny<string>()), Times.Never);
    }

    private static QueryResult<T> CrearResultadoFallido<T>(Exception? causa)
    {
        var resultado = new QueryResult<T> { Success = false, Data = [], ErrorCode = 908 };
        // Cause es deliberadamente internal para impedir su serialización pública.
        typeof(QueryResult<T>).GetProperty("Cause", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.SetValue(resultado, causa);
        return resultado;
    }

    private sealed class Entorno
    {
        internal Mock<IDbConnection> Conexion { get; } = new(MockBehavior.Strict);
        internal Mock<IDbTransaction> Transaccion { get; } = new(MockBehavior.Strict);
        internal Mock<IDbConnectionFactory> Fabrica { get; } = new(MockBehavior.Strict);
        internal Mock<IDapperCrudEngine> Lectura { get; } = new(MockBehavior.Strict);
        internal PreferenciaSidebarRepository Repositorio { get; }

        internal Entorno()
        {
            Fabrica.Setup(f => f.GetAvailableAliases()).Returns(["fixture"]);
            Fabrica.Setup(f => f.GetOpenConnectionAsync("fixture")).ReturnsAsync(Conexion.Object);
            Conexion.Setup(c => c.BeginTransaction(IsolationLevel.ReadCommitted)).Returns(Transaccion.Object);
            Conexion.Setup(c => c.Dispose());
            Transaccion.Setup(t => t.Dispose());
            Repositorio = new(Lectura.Object, new Mock<IDapperCrudTransactionalEngine>(MockBehavior.Strict).Object, Fabrica.Object, TimeProvider.System);
        }

        internal Task<ResultadoGuardadoSidebar> GuardarAsync() =>
            Repositorio.GuardarPreferenciaSidebarAsync(10, 2, "fixture", "blue", "none", 1, default);

        internal void ConfigurarParSinCambio()
        {
            Lectura.Setup(m => m.GetAllBeginTransAsync<IdentidadSidebar>(It.IsAny<QueryOptions>(), Conexion.Object, Transaccion.Object, true))
                .ReturnsAsync(new QueryResult<IdentidadSidebar> { Success = true, Data = [new() { UsuarioGestionId = 10, EmpresaId = 2, AccesoVigente = true }] });
            Lectura.Setup(m => m.GetAllBeginTransAsync<PreferenciaSidebar>(It.IsAny<QueryOptions>(), Conexion.Object, Transaccion.Object, false))
                .ReturnsAsync(new QueryResult<PreferenciaSidebar> { Success = true, Data = [new() { UsuarioGestionId = 10, SidebarColor = "blue", SidebarPattern = "none", Revision = 1 }] });
        }
    }
}
