using System.Data;
using Dapper;
using Microsoft.Data.Sqlite;

namespace NewStar.Core.Data;

/// <summary>Uma unidade de trabalho: conexão + transação. Confirma ao terminar sem erro, desfaz se lançar exceção.</summary>
public sealed class Unit
{
    internal Unit(SqliteConnection connection, SqliteTransaction transaction) { C = connection; T = transaction; }
    public SqliteConnection C { get; }
    public SqliteTransaction T { get; }

    public List<R> Query<R>(string sql, object? p = null) => C.Query<R>(sql, p, T).AsList();
    public R? First<R>(string sql, object? p = null) => C.QueryFirstOrDefault<R>(sql, p, T);
    public R Scalar<R>(string sql, object? p = null) => C.ExecuteScalar<R>(sql, p, T)!;
    public int Exec(string sql, object? p = null) => C.Execute(sql, p, T);
    public long Insert(string sql, object? p = null)
    {
        C.Execute(sql, p, T);
        return C.ExecuteScalar<long>("SELECT last_insert_rowid()", null, T);
    }
}

public sealed class Database
{
    static Database()
    {
        DefaultTypeMap.MatchNamesWithUnderscores = true;
        SqlMapper.AddTypeHandler(new DateTimeHandler());
        SqlMapper.AddTypeHandler(new NullableDateTimeHandler());
    }

    public const string DateTimeFormat = "yyyy-MM-dd HH:mm:ss";

    public string FilePath { get; }
    readonly string _connectionString;
    readonly SqliteConnection? _keepAlive; // banco em memória (testes) vive enquanto esta conexão existir

    public Database(string filePath)
    {
        FilePath = filePath;
        if (filePath == ":memory:")
        {
            var name = "mem" + Guid.NewGuid().ToString("N");
            _connectionString = $"Data Source={name};Mode=Memory;Cache=Shared";
            _keepAlive = new SqliteConnection(_connectionString);
            _keepAlive.Open();
        }
        else
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);
            _connectionString = new SqliteConnectionStringBuilder { DataSource = filePath, Pooling = false }.ToString();
        }
        Migrate();
    }

    SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        connection.Execute("PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;");
        return connection;
    }

    /// <summary>Executa e confirma a transação; qualquer exceção desfaz tudo.</summary>
    public R Run<R>(Func<Unit, R> work)
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        var result = work(new Unit(connection, transaction));
        transaction.Commit();
        return result;
    }

    public void Run(Action<Unit> work) => Run<object?>(u => { work(u); return null; });

    void Migrate()
    {
        using var connection = OpenConnection();
        if (FilePath != ":memory:") connection.Execute("PRAGMA journal_mode = WAL;");
        var version = connection.ExecuteScalar<long>("PRAGMA user_version");
        if (version >= Schema.Version) return;
        using var transaction = connection.BeginTransaction();
        if (version < 1) connection.Execute(Schema.V1, transaction: transaction);
        if (version < 2) connection.Execute(Schema.V2, transaction: transaction);
        connection.Execute($"PRAGMA user_version = {Schema.Version}", transaction: transaction);
        transaction.Commit();
    }

    /// <summary>Cópia consistente do banco (VACUUM INTO) para backup.</summary>
    public void BackupTo(string destination)
    {
        if (File.Exists(destination)) File.Delete(destination);
        using var connection = OpenConnection();
        connection.Execute($"VACUUM INTO '{destination.Replace("'", "''")}'");
    }

    sealed class DateTimeHandler : SqlMapper.TypeHandler<DateTime>
    {
        public override DateTime Parse(object value) => value is DateTime d ? d : DateTime.Parse(value.ToString()!, System.Globalization.CultureInfo.InvariantCulture);
        public override void SetValue(IDbDataParameter parameter, DateTime value) => parameter.Value = value.ToString(DateTimeFormat, System.Globalization.CultureInfo.InvariantCulture);
    }

    sealed class NullableDateTimeHandler : SqlMapper.TypeHandler<DateTime?>
    {
        public override DateTime? Parse(object value) => value is null or DBNull ? null : value is DateTime d ? d : DateTime.Parse(value.ToString()!, System.Globalization.CultureInfo.InvariantCulture);
        public override void SetValue(IDbDataParameter parameter, DateTime? value) =>
            parameter.Value = value is null ? DBNull.Value : value.Value.ToString(DateTimeFormat, System.Globalization.CultureInfo.InvariantCulture);
    }
}
