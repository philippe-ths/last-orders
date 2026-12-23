using System.Data;
using Microsoft.Data.SqlClient;

namespace LastOrders;

public class Database(string connectionString)
{
    private const string LocalConnectionString =
        "Server=127.0.0.1,14333;Database=LastOrders;User ID=sa;Password=Throwaway-local-1;TrustServerCertificate=True";

    public static string ConnectionString =>
        Environment.GetEnvironmentVariable("LAST_ORDERS_CONNECTION") ?? LocalConnectionString;

    public List<Subscription> ReadSubscriptions()
    {
        using var connection = Open();
        using var command = new SqlCommand(
            "SELECT Id, Member, Price, BillingInterval, NextDueDate, BillingDay FROM Subscriptions ORDER BY Id",
            connection);
        using var reader = command.ExecuteReader();
        var subscriptions = new List<Subscription>();

        while (reader.Read())
        {
            subscriptions.Add(new Subscription(
                Id: reader.GetInt32(0),
                Member: reader.GetString(1),
                Price: reader.GetDecimal(2),
                BillingInterval: Enum.Parse<BillingInterval>(reader.GetString(3), ignoreCase: true),
                NextDueDate: reader.GetFieldValue<DateOnly>(4),
                BillingDay: reader.IsDBNull(5) ? null : reader.GetByte(5)));
        }

        return subscriptions;
    }

    public bool HasCharges()
    {
        using var connection = Open();
        using var command = new SqlCommand("SELECT COUNT(*) FROM Charges", connection);

        return (int)command.ExecuteScalar() > 0;
    }

    public bool SaveCharges(IEnumerable<Charge> charges)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var count = new SqlCommand(
            "SELECT COUNT(*) FROM Charges WITH (TABLOCKX, HOLDLOCK)",
            connection,
            transaction);

        if ((int)count.ExecuteScalar() > 0)
        {
            transaction.Rollback();
            return false;
        }

        foreach (var charge in charges.OrderBy(charge => charge.SubscriptionId).ThenBy(charge => charge.DueDate))
        {
            using var insert = new SqlCommand(
                "INSERT INTO Charges (SubscriptionId, DueDate, Amount) VALUES (@SubscriptionId, @DueDate, @Amount)",
                connection,
                transaction);
            insert.Parameters.Add("@SubscriptionId", SqlDbType.Int).Value = charge.SubscriptionId;
            insert.Parameters.Add("@DueDate", SqlDbType.Date).Value = charge.DueDate;
            var amount = insert.Parameters.Add("@Amount", SqlDbType.Decimal);
            amount.Precision = 10;
            amount.Scale = 2;
            amount.Value = charge.Amount;
            insert.ExecuteNonQuery();
        }

        transaction.Commit();
        return true;
    }

    private SqlConnection Open()
    {
        var connection = new SqlConnection(connectionString);
        connection.Open();
        return connection;
    }
}
