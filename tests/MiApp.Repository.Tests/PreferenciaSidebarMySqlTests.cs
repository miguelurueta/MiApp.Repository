using System.Data;
using Dapper;
using Microsoft.Extensions.Configuration;
using MiApp.Models.Models.Account.Preferencias.Sidebar;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.Account.Preferencias.Sidebar;
using MiApp.Repository.Repositorio.DataAccess;
using MySql.Data.MySqlClient;
using Testcontainers.MySql;
using Xunit;
using Xunit.Abstractions;
using System.Text.Json;

namespace MiApp.Repository.Tests;

public sealed class PreferenciaSidebarMySqlTests : IAsyncLifetime
{
    private MySqlContainer? _mysql;
    private readonly RelojFijo _reloj = new();
    private DbConnectionFactoryImpl _fabrica = null!;
    private DapperCrudEngine _motor = null!;
    private readonly ITestOutputHelper _salida;
    private string? _esquemaPropio;
    private bool _esquemaCreado;

    public PreferenciaSidebarMySqlTests(ITestOutputHelper salida) => _salida = salida;

    public async Task InitializeAsync()
    {
        var archivoPrivado = Environment.GetEnvironmentVariable("SCRUM508_MYSQL_FIXTURE_CONFIG");
        string conexionFixture;
        if (string.IsNullOrWhiteSpace(archivoPrivado))
        {
            _mysql = new MySqlBuilder("mysql:5.7").Build();
            await _mysql.StartAsync();
            conexionFixture = _mysql.GetConnectionString();
        }
        else
        {
            using var privado = JsonDocument.Parse(await File.ReadAllTextAsync(archivoPrivado));
            var opciones = new MySqlConnectionStringBuilder(privado.RootElement.GetProperty("ConnectionStrings").GetProperty("MySqlConnection_DA").GetString());
            if (opciones.Server is not ("localhost" or "127.0.0.1") || opciones.Port != 3306)
                throw new InvalidOperationException("FIXTURE_SERVER_NOT_AUTHORIZED");
            // No se abre ni se usa la base indicada por la configuración privada de origen.
            opciones.Database = string.Empty;
            opciones.Pooling = false;
            opciones.ConnectionTimeout = 5;
            opciones.DefaultCommandTimeout = 15;
            using var administrador = new MySqlConnection(opciones.ConnectionString);
            await administrador.OpenAsync();
            var version = await administrador.ExecuteScalarAsync<string>("SELECT VERSION()");
            if (version != "5.1.37-community") throw new InvalidOperationException("FIXTURE_SERVER_VERSION_NOT_AUTHORIZED");
            _esquemaPropio = "scrum508_fixture_" + Guid.NewGuid().ToString("N");
            await administrador.ExecuteAsync($"CREATE DATABASE `{_esquemaPropio}` CHARACTER SET utf8");
            _esquemaCreado = true;
            opciones.Database = _esquemaPropio;
            conexionFixture = opciones.ConnectionString;
        }
        _fabrica = new DbConnectionFactoryImpl(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DbEngine"] = "mysql", ["ConnectionStrings:MySqlConnection_fixture"] = conexionFixture
        }).Build(), "fixture");
        _motor = new DapperCrudEngine(_fabrica);
        using var conexion = await _fabrica.GetOpenConnectionAsync("fixture");
        _salida.WriteLine("ServerVersion=" + await conexion.ExecuteScalarAsync<string>("SELECT VERSION()"));
        _salida.WriteLine("DataScope=owned-synthetic-fixture; OperationalDatabaseWrites=false");
        try
        {
            // El motor 5.1 interpreta incorrectamente varios CREATE con FK enviados como un batch.
            // Estos fixtures estáticos no tienen delimitadores dentro de literales ni procedimientos.
            foreach (var sentencia in (await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Database", "Sidebar", "schema.sql")))
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                await conexion.ExecuteAsync(sentencia);
            await conexion.ExecuteAsync(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Database", "Sidebar", "seed.sql")));
        }
        catch
        {
            try { await DisposeAsync(); }
            catch { _salida.WriteLine("FixtureCleanupFailed=true"); }
            throw;
        }
    }

    public async Task DisposeAsync()
    {
        if (_esquemaCreado)
        {
            if (_esquemaPropio is null || !System.Text.RegularExpressions.Regex.IsMatch(_esquemaPropio, "\\Ascrum508_fixture_[a-f0-9]{32}\\z"))
                throw new InvalidOperationException("FIXTURE_CLEANUP_SCOPE_INVALID");
            using var conexion = await _fabrica.GetOpenConnectionAsync("fixture");
            await conexion.ExecuteAsync($"DROP DATABASE `{_esquemaPropio}`");
            _esquemaCreado = false;
            _salida.WriteLine("OwnedSchemaDropped=true");
        }
        else
        {
            if (_mysql is not null) await _mysql.DisposeAsync();
            _salida.WriteLine("OwnedContainerDisposed=true");
        }
    }

    private PreferenciaSidebarRepository CrearRepositorio(IDapperCrudTransactionalEngine? escritura = null) =>
        new(_motor, escritura ?? _motor, _fabrica, _reloj);

    private Task<ResultadoGuardadoSidebar> Guardar(uint usuario, int revision, string color = "violet", string patron = "school",
        IPreferenciaSidebarRepository? repositorio = null) =>
        (repositorio ?? CrearRepositorio()).GuardarPreferenciaSidebarAsync(usuario, 2, "fixture", color, patron, revision, CancellationToken.None);

    [Fact]
    public async Task AusenciaNoInsertaYNuevaSesionRecuperaParYFechasUtc()
    {
        var repositorio = CrearRepositorio();
        Assert.Null(await repositorio.ConsultarPreferenciaSidebarAsync(10, "fixture", default));
        using var conexion = await _fabrica.GetOpenConnectionAsync("fixture");
        Assert.Equal(0, await conexion.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM ra_usuario_preferencia_sidebar WHERE usuario_gestion_id=10"));
        var creada = (await Guardar(10, 0)).Preferencia!;
        Assert.Equal(1, creada.Revision);
        Assert.Equal(creada.CreatedAt, creada.UpdatedAt);
        Assert.Equal(new DateTime(2026, 12, 13, 18, 30, 25), creada.UpdatedAt);
        var nuevaSesion = await CrearRepositorio().ConsultarPreferenciaSidebarAsync(10, "fixture", default);
        Assert.Equal("violet", nuevaSesion!.SidebarColor);
        Assert.Equal("school", nuevaSesion.SidebarPattern);
        Assert.Equal(creada.UpdatedAt, nuevaSesion.UpdatedAt);
        Assert.Equal(EstadoGuardadoSidebar.RevisionEnConflicto, (await Guardar(10, 0)).Estado);
        Assert.Equal(EstadoGuardadoSidebar.RevisionEnConflicto, (await Guardar(11, 3)).Estado);
    }

    [Fact]
    public async Task CambioSinCambioRevisionObsoletaYLimiteConservanContrato()
    {
        var primera = (await Guardar(20, 0)).Preferencia!;
        _reloj.Instante = _reloj.Instante.AddSeconds(4);
        var igual = (await Guardar(20, 1)).Preferencia!;
        Assert.Equal(primera.CreatedAt, igual.CreatedAt);
        Assert.Equal(primera.UpdatedAt, igual.UpdatedAt);
        Assert.Equal(1, igual.Revision);
        var cambio = (await Guardar(20, 1, "blue", "none")).Preferencia!;
        Assert.Equal(2, cambio.Revision);
        Assert.Equal(primera.CreatedAt, cambio.CreatedAt);
        Assert.Equal(primera.UpdatedAt.AddSeconds(4), cambio.UpdatedAt);
        Assert.Equal(EstadoGuardadoSidebar.RevisionEnConflicto, (await Guardar(20, 1, "blue", "none")).Estado);
        using var conexion = await _fabrica.GetOpenConnectionAsync("fixture");
        await conexion.ExecuteAsync("UPDATE ra_usuario_preferencia_sidebar SET revision=2147483647 WHERE usuario_gestion_id=20");
        Assert.Equal(EstadoGuardadoSidebar.LimiteDeRevision, (await Guardar(20, int.MaxValue)).Estado);
        Assert.Equal(int.MaxValue, (await Guardar(20, int.MaxValue, "blue", "none")).Preferencia!.Revision);
    }

    [Theory]
    [InlineData(30u, 0)]
    [InlineData(31u, 1)]
    public async Task DosConexionesCompitenConUnGanadorSinMezclarElPar(uint usuario, int revision)
    {
        if (revision == 1) await Guardar(usuario, 0);
        using var barrera = new Barrier(2);
        Task<ResultadoGuardadoSidebar> Competir(string color, string patron) => Task.Run(async () =>
        {
            Assert.True(barrera.SignalAndWait(TimeSpan.FromSeconds(15)));
            return await Guardar(usuario, revision, color, patron);
        });
        var resultados = await Task.WhenAll(Competir("gray", "nature"), Competir("sky", "technology"));
        var ganador = Assert.Single(resultados, r => r.Estado == EstadoGuardadoSidebar.Guardado).Preferencia!;
        Assert.Single(resultados, r => r.Estado == EstadoGuardadoSidebar.RevisionEnConflicto);
        var persistida = await CrearRepositorio().ConsultarPreferenciaSidebarAsync(usuario, "fixture", default);
        Assert.Equal(revision + 1, persistida!.Revision);
        Assert.Equal(ganador.SidebarColor, persistida.SidebarColor);
        Assert.Equal(ganador.SidebarPattern, persistida.SidebarPattern);
        using var conexion = await _fabrica.GetOpenConnectionAsync("fixture");
        Assert.Equal(1, await conexion.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM ra_usuario_preferencia_sidebar WHERE usuario_gestion_id=@usuario", new { usuario }));
    }

    [Fact]
    public async Task CambioEnMismoSegundoIncrementaRevisionSinInventarFecha()
    {
        var primera = (await Guardar(40, 0)).Preferencia!;
        var segunda = (await Guardar(40, 1, "white", "documents")).Preferencia!;
        Assert.Equal(2, segunda.Revision);
        Assert.Equal(primera.UpdatedAt, segunda.UpdatedAt);
    }

    [Fact]
    public async Task FkPkRestrictDesactivacionYEmpresaMantienenIntegridad()
    {
        await Guardar(50, 0);
        using var conexion = await _fabrica.GetOpenConnectionAsync("fixture");
        await Assert.ThrowsAsync<MySqlException>(() => conexion.ExecuteAsync("INSERT INTO ra_usuario_preferencia_sidebar SELECT * FROM ra_usuario_preferencia_sidebar WHERE usuario_gestion_id=50"));
        await Assert.ThrowsAsync<MySqlException>(() => conexion.ExecuteAsync("INSERT INTO ra_usuario_preferencia_sidebar VALUES(9999,'blue','none',1,UTC_TIMESTAMP(),UTC_TIMESTAMP())"));
        await Assert.ThrowsAsync<MySqlException>(() => conexion.ExecuteAsync("DELETE FROM remit_dest_interno WHERE id_Remit_Dest_Int=50"));
        await Assert.ThrowsAsync<MySqlException>(() => conexion.ExecuteAsync("UPDATE remit_dest_interno SET id_Remit_Dest_Int=500 WHERE id_Remit_Dest_Int=50"));
        await conexion.ExecuteAsync("UPDATE remit_dest_interno SET Estado_Usuario=0 WHERE id_Remit_Dest_Int=50");
        Assert.Equal(EstadoGuardadoSidebar.PropietarioNoVigente, (await Guardar(50, 1, "gray", "nature")).Estado);
        Assert.NotNull(await CrearRepositorio().ConsultarPreferenciaSidebarAsync(50, "fixture", default));
        Assert.Equal(EstadoGuardadoSidebar.PropietarioNoVigente,
            (await CrearRepositorio().GuardarPreferenciaSidebarAsync(51, 99, "fixture", "blue", "none", 0, default)).Estado);
        Assert.Equal(EstadoGuardadoSidebar.PropietarioNoVigente, (await Guardar(52, 0)).Estado);
        Assert.Equal(EstadoGuardadoSidebar.PropietarioNoVigente, (await Guardar(9999, 0)).Estado);
    }

    [Fact]
    public async Task CeroFilasNoAcreditaExitoYRollbackConservaEstado()
    {
        await Guardar(60, 0);
        var repositorio = CrearRepositorio(new EscrituraConConteoInvalido(_motor));
        var fallo = await Assert.ThrowsAsync<DatabaseOperationDiagnosticException>(() => Guardar(60, 1, "gray", "nature", repositorio));
        Assert.False(fallo.Diagnostic.CommitConfirmed);
        Assert.IsType<FalloResultadoSidebarException>(fallo.Diagnostic.Cause);
        var persistida = await CrearRepositorio().ConsultarPreferenciaSidebarAsync(60, "fixture", default);
        Assert.Equal(1, persistida!.Revision);
        Assert.Equal("violet", persistida.SidebarColor);
        Assert.Equal("school", persistida.SidebarPattern);
    }

    [Fact]
    public async Task FalloDeLecturaConservaCausaYNoDevuelveAusencia()
    {
        using var conexion = await _fabrica.GetOpenConnectionAsync("fixture");
        await conexion.ExecuteAsync("RENAME TABLE ra_usuario_preferencia_sidebar TO preferencia_fixture_no_disponible");
        var fallo = await Assert.ThrowsAsync<DatabaseOperationDiagnosticException>(() => CrearRepositorio().ConsultarPreferenciaSidebarAsync(10, "fixture", default));
        var resultado = Assert.IsType<FalloResultadoSidebarException>(fallo.InnerException);
        Assert.IsType<MySqlException>(resultado.InnerException);
    }

    [Fact]
    public async Task ProyeccionesUsanEstadoRealVinculoDirectoYAliasDeWorkflowExtendido()
    {
        var repositorio = new IdentidadSidebarRepository(_motor, _fabrica);
        var modulos = await repositorio.ConsultarModulosSidebarAsync(2, default);
        Assert.Single(modulos);
        Assert.Equal("fixture", modulos[0].Alias);
        foreach (var origen in new[] { OrigenUsuarioSidebar.Workflow, OrigenUsuarioSidebar.DocuArchi, OrigenUsuarioSidebar.Radicacion })
        {
            var identidad = await repositorio.ConsultarIdentidadSidebarAsync(origen, 71, "fixture", default);
            Assert.Equal(70u, identidad!.UsuarioGestionId);
            Assert.True(identidad.AccesoVigente);
        }
        Assert.False((await repositorio.ConsultarIdentidadSidebarAsync(OrigenUsuarioSidebar.Gestion, 52, "fixture", default))!.AccesoVigente);
        Assert.Null(await repositorio.ConsultarIdentidadSidebarAsync(OrigenUsuarioSidebar.Workflow, 9999, "fixture", default));
    }

    private sealed class RelojFijo : TimeProvider
    {
        public DateTimeOffset Instante { get; set; } = new(2026, 12, 13, 18, 30, 25, 789, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Instante;
    }

    private sealed class EscrituraConConteoInvalido(IDapperCrudTransactionalEngine real) : IDapperCrudTransactionalEngine
    {
        public Task<QueryResult<long>> InsertLongBeginTransV2Async(QueryOptions option, IDbConnection connection, IDbTransaction transaction, CancellationToken cancellationToken) =>
            real.InsertLongBeginTransV2Async(option, connection, transaction, cancellationToken);
        public Task<QueryResult<int>> InsertExactBeginTransV2Async(QueryOptions option, IDbConnection connection, IDbTransaction transaction, CancellationToken cancellationToken) =>
            real.InsertExactBeginTransV2Async(option, connection, transaction, cancellationToken);
        public async Task<QueryResult<bool>> UpdateExactBeginTransV2Async(QueryOptions option, IDbConnection connection, IDbTransaction transaction, CancellationToken cancellationToken)
        {
            var resultado = await real.UpdateExactBeginTransV2Async(option, connection, transaction, cancellationToken);
            Assert.True(resultado.Success);
            resultado.TotalRecords = 0;
            return resultado;
        }
    }
}
