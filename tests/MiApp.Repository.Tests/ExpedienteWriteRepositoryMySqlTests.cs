using System.Data;
using Dapper;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;
using MiApp.Repository.Repositorio.GestorDocumental.Expedientes;
using MySql.Data.MySqlClient;
using Testcontainers.MySql;
using Xunit;

namespace MiApp.Repository.Tests;

public sealed class ExpedienteWriteRepositoryMySqlTests : IAsyncLifetime
{
    private static readonly DateTime InitialVersion = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Unspecified);
    private readonly MySqlContainer _mysql = new MySqlBuilder("mysql:5.7")
        .Build();

    public Task InitializeAsync() => _mysql.StartAsync();

    public Task DisposeAsync() => _mysql.DisposeAsync().AsTask();

    [Fact]
    public async Task ConcurrentUpdates_WithSameVersion_CommitExactlyOneMutationAndLog()
    {
        await ResetSchemaAsync();
        var repository = CreateRepository();
        var first = repository.UpdateAsync(Command("Primero"), "test", CancellationToken.None);
        var second = repository.UpdateAsync(Command("Segundo"), "test", CancellationToken.None);

        var results = await Task.WhenAll(first, second);

        Assert.Single(results, result => result.Updated);
        Assert.Single(results, result => !result.Updated);
        Assert.All(results.Where(result => result.Updated), result => Assert.Equal("EXP-330", result.CodigoUnico));

        await using var connection = new MySqlConnection(_mysql.GetConnectionString());
        await connection.OpenAsync();
        var persistedName = await connection.ExecuteScalarAsync<string>(
            "SELECT TEMA_EXPEDIENTE FROM expediente_archivo WHERE ID_EXPEDIENTE = 330");
        var logCount = await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM ra_log_expediente WHERE ID_UNIDAD = 330");

        Assert.Contains(persistedName, new[] { "Primero", "Segundo" });
        Assert.Equal(1, logCount);
    }

    [Fact]
    public async Task LogFailure_RollsBackUpdateAndDoesNotReportSuccess()
    {
        await ResetSchemaAsync();
        await using (var connection = new MySqlConnection(_mysql.GetConnectionString()))
        {
            await connection.OpenAsync();
            await connection.ExecuteAsync("DROP TABLE ra_log_expediente");
        }

        var repository = CreateRepository();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            repository.UpdateAsync(Command("No debe persistir"), "test", CancellationToken.None));

        await using var verification = new MySqlConnection(_mysql.GetConnectionString());
        await verification.OpenAsync();
        var row = await verification.QuerySingleAsync<(string Name, DateTime Version)>(
            "SELECT TEMA_EXPEDIENTE AS Name, fecha_registro AS Version FROM expediente_archivo WHERE ID_EXPEDIENTE = 330");

        Assert.Equal("Original", row.Name);
        Assert.Equal(InitialVersion, row.Version);
    }

    private ExpedienteWriteRepository CreateRepository()
    {
        var factory = new MySqlTestConnectionFactory(_mysql.GetConnectionString());
        var transactional = new DapperCrudEngine(factory);
        return new ExpedienteWriteRepository(new RejectReadEngine(), transactional, factory);
    }

    private static ExpedienteEditCommand Command(string name) => new(
        IdExpediente: 330,
        CodigoUnico: "EXP-330",
        UsuarioId: 77,
        EmpresaId: 1,
        Usuario: "integration-test",
        Ip: "127.0.0.1",
        NombreExpediente: name,
        AliasExpediente: "alias",
        IdTipoExpediente: 1,
        IdTipoUnidadDocumental: 1,
        IdInstrumento: 1,
        IdCiclo: 1,
        IdFondo: null,
        IdOrganigrama: 1,
        IdArea: 1,
        IdSerie: 1,
        IdSubSerie: null,
        FechaExtremaInicial: new DateTime(2026, 1, 1),
        FechaExtremaFinal: null,
        NumeroFolios: 1,
        IdResponsable: null,
        IdUnidadConservacion: null,
        FechaRetencionGestion: null,
        FechaRetencionCentral: null,
        ExpectedVersion: InitialVersion,
        ResponsibleName: "Responsable histórico",
        ResponsibleIdentification: "123456",
        Lookup: new ExpedienteCreateLookup(
            "Tipo", 0, "Unidad documental", null, "Organigrama", "Área", null,
            "Ciclo", "Serie", null, "Responsable histórico", "123456", 1,
            "ruta", "Autor", "Entidad"));

    private async Task ResetSchemaAsync()
    {
        const string sql = """
            DROP TABLE IF EXISTS ra_log_expediente;
            DROP TABLE IF EXISTS expediente_archivo;
            CREATE TABLE expediente_archivo (
                ID_EXPEDIENTE INT NOT NULL PRIMARY KEY,
                CODIGO_UNICO VARCHAR(100) NOT NULL,
                FECHA_EXTREMA_INICIAL DATE NULL,
                FECHA_EXTREMA_FINAL DATE NULL,
                TEMA_EXPEDIENTE VARCHAR(255) NULL,
                NOMBRE_AREA_TRD VARCHAR(255) NULL,
                CODIGO_AREA_TRD INT NULL,
                NOMBRE_SERIE_TRD VARCHAR(255) NULL,
                CODIGO_SERIE_TRD INT NULL,
                NOMBRE_SUBSERIE_TRD VARCHAR(255) NULL,
                CODIGO_SUB_SERIE_TRD INT NULL,
                ASUNTO_EXPEDIENTE VARCHAR(255) NULL,
                RA_TIP_EXPE_ID_TIPO_EXPEDIENTE INT NULL,
                TIPO_EXPEDIENTE INT NULL,
                NUMERO_FOLIOS_CONTENIDOS INT NULL,
                TIPO_UNIDAD_ID_TIPO INT NULL,
                TIPO_UNIDAD_CONSERVACION VARCHAR(255) NULL,
                ID_TIPO_UNIDAD_DOCUMENTAL INT NULL,
                NOMBRE_TIPO_UNIDAD_DOCUMENTAL VARCHAR(255) NULL,
                ID_FONDO INT NULL,
                NOMBRE_FONDO VARCHAR(255) NULL,
                Id_tipos_ciclo_archivo INT NULL,
                NOMBRE_CICLO_ARCHIVO VARCHAR(255) NULL,
                NOMBRE_RESPONSABLE_EXPEDIENTE VARCHAR(255) NULL,
                IDENFICACION_RESPONSABLE_EXPEDIENTE VARCHAR(100) NULL,
                ALEAS_EXPEDIENTE VARCHAR(255) NULL,
                fecha_ret_central DATE NULL,
                fecha_ret_gestion DATE NULL,
                id_instrumento INT NULL,
                fecha_registro DATETIME NOT NULL
            ) ENGINE=InnoDB;
            CREATE TABLE ra_log_expediente (
                id_log INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
                desc_op VARCHAR(100) NOT NULL,
                USER_OPER VARCHAR(100) NOT NULL,
                ID_USER INT NOT NULL,
                DATE_TRANS DATE NOT NULL,
                ID_UNIDAD INT NOT NULL,
                IP_TRANS VARCHAR(64) NOT NULL,
                HORA_REGISTRO DATETIME NOT NULL,
                MODULO_REGISTRO VARCHAR(100) NOT NULL,
                CAMPOS VARCHAR(255) NOT NULL
            ) ENGINE=InnoDB;
            INSERT INTO expediente_archivo
                (ID_EXPEDIENTE, CODIGO_UNICO, TEMA_EXPEDIENTE, fecha_registro)
            VALUES (330, 'EXP-330', 'Original', '2026-01-02 03:04:05');
            """;

        await using var connection = new MySqlConnection(_mysql.GetConnectionString());
        await connection.OpenAsync();
        await connection.ExecuteAsync(sql);
    }

    private sealed class MySqlTestConnectionFactory(string connectionString) : IDbConnectionFactory
    {
        public IDbConnection GetOpenConnection(string? dbAlias = null)
        {
            var connection = new MySqlConnection(connectionString);
            connection.Open();
            return connection;
        }

        public async Task<IDbConnection> GetOpenConnectionAsync(string? dbAlias = null)
        {
            var connection = new MySqlConnection(connectionString);
            await connection.OpenAsync();
            return connection;
        }

        public string ProviderBsd() => "mysql";
        public IEnumerable<string> GetAvailableAliases() => ["test"];
    }

    private sealed class RejectReadEngine : IDapperCrudEngine
    {
        public Task<QueryResult<int>> InsertBeginTrandAsync<T>(QueryOptions option, T entity, string usuario,
            IDbConnection connection, IDbTransaction transaction, bool returnKey = true, string keyName = "") =>
            throw new NotSupportedException();
        public Task<QueryResult<T>> GetAllAsync<T>(QueryOptions option) where T : class =>
            throw new InvalidOperationException("No read is allowed after commit.");
        public Task<QueryResult<T>> GetAllBeginTransAsync<T>(QueryOptions option, IDbConnection connection,
            IDbTransaction transaction, bool optionForUpdate) => throw new NotSupportedException();
        public Task<QueryResult<bool>> UpdateBeginTransAsync(QueryOptions option, IDbConnection connection,
            IDbTransaction transaction, string usuario) => throw new NotSupportedException();
        public Task<QueryResult<int>> InsertAsync<T>(QueryOptions option, T entity, string usuario,
            bool returnKey = true) => throw new NotSupportedException();
        public Task<QueryResult<int>> InsertDynamicWithValidationAsync(QueryOptions option, string usuario,
            bool returnKey = false, string keyName = "") => throw new NotSupportedException();
        public Task<QueryResult<bool>> UpdateAsync<T>(QueryOptions option, T entity, string usuario) =>
            throw new NotSupportedException();
        public Task<QueryResult<bool>> UpdateDynamicWithValidationAsync(QueryOptions option, string usuario) =>
            throw new NotSupportedException();
        public Task<QueryResult<bool>> DeleteBeginTransAsync<T>(QueryOptions option, IDbConnection connection,
            IDbTransaction transaction) => throw new NotSupportedException();
        public Task<QueryResult<bool>> DeleteAsync<T>(QueryOptions option) => throw new NotSupportedException();
        public QueryOptions CreateQuery() => new();
    }
}
