using Microsoft.Data.SqlClient;
using Xunit;

namespace LastOrders.Tests;

[CollectionDefinition(Name)]
public class DatabaseCollection : ICollectionFixture<TestDatabase>
{
    public const string Name = "Database";
}

public record SavedCharge(int SubscriptionId, DateOnly DueDate, decimal Amount);

public sealed class TestDatabase : IDisposable
{
    private readonly string _name = $"LastOrdersTests_{Guid.NewGuid():N}";
    private readonly string _serverConnectionString;

    public TestDatabase()
    {
        var builder = new SqlConnectionStringBuilder(Database.ConnectionString) { InitialCatalog = "master" };
        _serverConnectionString = builder.ConnectionString;
        builder.InitialCatalog = _name;
        ConnectionString = builder.ConnectionString;

        try
        {
            Run(_serverConnectionString, $"CREATE DATABASE {_name}");
        }
        catch (SqlException error)
        {
            throw new InvalidOperationException(
                "The tests need SQL Server. Start it with: docker compose up -d --wait db. " + error.Message,
                error);
        }

        Execute(ReadScript("schema.sql"));
    }

    public string ConnectionString { get; }

    public void Execute(string sql)
    {
        Run(ConnectionString, sql);
    }

    public void Empty()
    {
        Execute("DELETE FROM Charges; DELETE FROM Subscriptions;");
    }

    public void LoadSampleData()
    {
        Empty();
        Execute(ReadScript("sample-data.sql"));
    }

    public List<SavedCharge> ReadCharges()
    {
        using var connection = new SqlConnection(ConnectionString);
        connection.Open();
        using var command = new SqlCommand(
            "SELECT SubscriptionId, DueDate, Amount FROM Charges ORDER BY SubscriptionId, DueDate",
            connection);
        using var reader = command.ExecuteReader();
        var charges = new List<SavedCharge>();

        while (reader.Read())
        {
            charges.Add(new SavedCharge(
                reader.GetInt32(0), reader.GetFieldValue<DateOnly>(1), reader.GetDecimal(2)));
        }

        return charges;
    }

    public void Dispose()
    {
        SqlConnection.ClearAllPools();
        Run(
            _serverConnectionString,
            $"ALTER DATABASE {_name} SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE {_name};");
    }

    private static string ReadScript(string fileName)
    {
        return File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "db", fileName));
    }

    private static void Run(string connectionString, string sql)
    {
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var command = new SqlCommand(sql, connection);
        command.ExecuteNonQuery();
    }
}
