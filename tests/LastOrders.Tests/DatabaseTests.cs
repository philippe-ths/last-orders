using Microsoft.Data.SqlClient;
using Xunit;

namespace LastOrders.Tests;

[Collection(DatabaseCollection.Name)]
public class DatabaseTests
{
    private const int DuplicateKeyError = 2627;
    private const int ConstraintError = 547;

    private readonly TestDatabase _testDatabase;
    private readonly Database _database;

    public DatabaseTests(TestDatabase testDatabase)
    {
        _testDatabase = testDatabase;
        _testDatabase.LoadSampleData();
        _database = new Database(testDatabase.ConnectionString);
    }

    private static Charge ChargeFor(int subscriptionId, int dayOfDecember, decimal amount = 24m) =>
        new(subscriptionId, new DateOnly(2026, 12, dayOfDecember), amount, 31, 31);

    [Fact]
    public void Reads_every_column_of_every_subscription_in_id_order()
    {
        _testDatabase.Empty();
        _testDatabase.Execute(
            """
            INSERT INTO Subscriptions (Id, Member, Price, BillingInterval, NextDueDate, BillingDay)
            VALUES
                (2, 'Alex Example', 12345678.91, 'yearly', '2027-03-04', NULL),
                (1, 'Zoë Example', 24.50, 'MONTHLY', '2027-02-28', 31);
            """);

        var subscriptions = _database.ReadSubscriptions();

        Assert.Equal(
            [
                new Subscription(1, "Zoë Example", 24.50m, BillingInterval.Monthly, new DateOnly(2027, 2, 28), 31),
                new Subscription(2, "Alex Example", 12345678.91m, BillingInterval.Yearly, new DateOnly(2027, 3, 4), null),
            ],
            subscriptions);
    }

    [Fact]
    public void Saves_every_column_of_every_charge()
    {
        Assert.False(_database.HasCharges());

        var saved = _database.SaveCharges([ChargeFor(2, 5, 20.90m), ChargeFor(1, 1, 12345678.91m)]);

        Assert.True(saved);
        Assert.True(_database.HasCharges());
        Assert.Equal(
            [
                new SavedCharge(1, new DateOnly(2026, 12, 1), 12345678.91m),
                new SavedCharge(2, new DateOnly(2026, 12, 5), 20.90m),
            ],
            _testDatabase.ReadCharges());
    }

    [Fact]
    public void Refuses_to_save_when_charges_are_already_recorded()
    {
        _database.SaveCharges([ChargeFor(1, 1)]);

        var saved = _database.SaveCharges([ChargeFor(1, 2)]);

        Assert.False(saved);
        Assert.Equal([new SavedCharge(1, new DateOnly(2026, 12, 1), 24m)], _testDatabase.ReadCharges());
    }

    [Fact]
    public async Task Lets_only_one_of_two_saves_at_once_succeed()
    {
        using var holder = new SqlConnection(_testDatabase.ConnectionString);
        holder.Open();
        using var heldLock = holder.BeginTransaction();
        using var lockTable = new SqlCommand(
            "SELECT COUNT(*) FROM Subscriptions WITH (TABLOCKX, HOLDLOCK)", holder, heldLock);
        lockTable.ExecuteScalar();

        var firstSave = Task.Run(
            () => _database.SaveCharges([ChargeFor(1, 1), ChargeFor(2, 1)]),
            TestContext.Current.CancellationToken);
        var secondSave = Task.Run(
            () => _database.SaveCharges([ChargeFor(1, 2), ChargeFor(2, 2)]),
            TestContext.Current.CancellationToken);
        await WaitUntilTwoRequestsAreBlocked();
        heldLock.Commit();
        var saved = await Task.WhenAll(firstSave, secondSave);

        Assert.Single(saved, true);
        var winningDay = new DateOnly(2026, 12, saved[0] ? 1 : 2);
        Assert.Equal(
            [new SavedCharge(1, winningDay, 24m), new SavedCharge(2, winningDay, 24m)],
            _testDatabase.ReadCharges());
    }

    [Fact]
    public void Saves_nothing_when_one_row_repeats_an_earlier_key()
    {
        var error = Assert.Throws<SqlException>(() => _database.SaveCharges(
            [ChargeFor(1, 1), ChargeFor(2, 5), ChargeFor(3, 14), ChargeFor(2, 5)]));

        Assert.Equal(DuplicateKeyError, error.Number);
        Assert.Empty(_testDatabase.ReadCharges());
    }

    [Theory]
    [InlineData("Subscriptions VALUES (99, 'Sam', 0, 'Monthly', '2026-12-05', 5)", "CK_Subscriptions_Price")]
    [InlineData("Subscriptions VALUES (99, 'Sam', 24, 'Weekly', '2026-12-05', NULL)", "CK_Subscriptions_BillingInterval")]
    [InlineData("Subscriptions VALUES (99, 'Sam', 24, 'Monthly', '2026-12-31', 0)", "CK_Subscriptions_BillingDay")]
    [InlineData("Subscriptions VALUES (99, 'Sam', 24, 'Monthly', '2026-12-31', 32)", "CK_Subscriptions_BillingDay")]
    [InlineData("Subscriptions VALUES (99, 'Sam', 24, 'Yearly', '2026-12-05', 5)", "CK_Subscriptions_DueDateMatchesBillingDay")]
    [InlineData("Subscriptions VALUES (99, 'Sam', 24, 'Monthly', '2026-12-05', 6)", "CK_Subscriptions_DueDateMatchesBillingDay")]
    [InlineData("Subscriptions VALUES (99, 'Sam', 24, 'Monthly', '2027-02-27', 31)", "CK_Subscriptions_DueDateMatchesBillingDay")]
    [InlineData("Subscriptions VALUES (99, 'Sam', 24, 'Monthly', '2026-12-05', NULL)", "CK_Subscriptions_DueDateMatchesBillingDay")]
    [InlineData("Charges VALUES (1, '2026-12-01', 0)", "CK_Charges_Amount")]
    [InlineData("Charges VALUES (99, '2026-12-01', 24)", "FK_Charges_Subscriptions")]
    public void The_database_refuses_a_bad_row(string row, string constraint)
    {
        var error = Assert.Throws<SqlException>(() => _testDatabase.Execute($"INSERT INTO {row}"));

        Assert.Equal(ConstraintError, error.Number);
        Assert.Contains(constraint, error.Message);
    }

    private async Task WaitUntilTwoRequestsAreBlocked()
    {
        using var connection = new SqlConnection(_testDatabase.ConnectionString);
        connection.Open();
        using var command = new SqlCommand(
            "SELECT COUNT(*) FROM sys.dm_exec_requests WHERE database_id = DB_ID() AND blocking_session_id <> 0",
            connection);

        for (var attempt = 0; attempt < 200; attempt++)
        {
            if ((int)command.ExecuteScalar() == 2)
            {
                return;
            }

            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        Assert.Fail("The two saves were never both seen waiting.");
    }
}
