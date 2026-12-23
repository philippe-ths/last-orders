using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace LastOrders.Tests;

public record CommandResult(int ExitCode, string Output, string Error);

[Collection(DatabaseCollection.Name)]
public class CommandTests
{
    private const string SampleCode = "041fe1e8";
    private const string MismatchMessage = "The code does not match. Nothing was saved. Run preview again.";
    private const string RecordedMessage = "Charges are already recorded. Nothing was saved.";

    private const string SamplePreview =
        """
        Closing day: 2026-12-31

        Charges
        1  Alice Turner   2026-12-01  £24.00  31 of 31 days at £24.00 a month
        2  Ben Hughes     2026-12-05  £20.90  27 of 31 days at £24.00 a month
        3  Chloe Walker   2026-12-14   £9.87  18 of 31 days at £17.00 a month
        6  Farid Khan     2026-10-31  £24.00  30 of 30 days at £24.00 a month
        6  Farid Khan     2026-11-30  £24.00  31 of 31 days at £24.00 a month

        No charge
        4  Daniel Reed    Due on the closing day
        5  Erin Clarke    Yearly subscriptions are not charged
        7  Grace Bennett  Next due after the closing day
        8  Harry Morris   Comes to less than half a penny

        Number of charges: 5
        Total: £102.77
        Confirmation code: 041fe1e8

        To record these charges, run:
        dotnet run --project src/LastOrders -- apply --close 2026-12-31 --confirm 041fe1e8

        """;

    private static readonly SavedCharge[] SampleCharges =
    [
        new(1, new DateOnly(2026, 12, 1), 24.00m),
        new(2, new DateOnly(2026, 12, 5), 20.90m),
        new(3, new DateOnly(2026, 12, 14), 9.87m),
        new(6, new DateOnly(2026, 10, 31), 24.00m),
        new(6, new DateOnly(2026, 11, 30), 24.00m),
    ];

    private readonly TestDatabase _testDatabase;

    public CommandTests(TestDatabase testDatabase)
    {
        _testDatabase = testDatabase;
        _testDatabase.LoadSampleData();
    }

    private CommandResult Run(params string[] arguments) =>
        RunWith(_testDatabase.ConnectionString, "en_GB.UTF-8", arguments);

    private CommandResult Preview(string closingDay = "2026-12-31") => Run("preview", "--close", closingDay);

    private CommandResult Apply(string code, string closingDay = "2026-12-31") =>
        Run("apply", "--close", closingDay, "--confirm", code);

    private static CommandResult RunWith(string connectionString, string language, string[] arguments)
    {
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "LastOrders.dll"));
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        start.Environment["LAST_ORDERS_CONNECTION"] = connectionString;
        start.Environment["LC_ALL"] = language;

        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();

        return new CommandResult(process.ExitCode, output.ReplaceLineEndings("\n"), error.Result.Trim());
    }

    private static string CodeIn(CommandResult preview) =>
        Regex.Match(preview.Output, "Confirmation code: ([0-9a-f]{8})").Groups[1].Value;

    private static void AssertRefused(string message, CommandResult result)
    {
        Assert.Equal(1, result.ExitCode);
        Assert.Equal(message, result.Error);
        Assert.Empty(result.Output);
    }

    [Theory]
    [InlineData("en_GB.UTF-8")]
    [InlineData("fr_FR.UTF-8")]
    [InlineData("ar_SA.UTF-8")]
    public void Preview_shows_every_member_in_any_culture_and_saves_nothing(string language)
    {
        var result = RunWith(_testDatabase.ConnectionString, language, ["preview", "--close", "2026-12-31"]);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(SamplePreview, result.Output);
        Assert.Empty(result.Error);
        Assert.Empty(_testDatabase.ReadCharges());
    }

    [Fact]
    public void Apply_saves_exactly_the_previewed_charges()
    {
        var result = Apply(SampleCode.ToUpperInvariant());

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("Charges recorded: 5\nTotal: £102.77\n", result.Output);
        Assert.Equal(SampleCharges, _testDatabase.ReadCharges());
    }

    [Fact]
    public void Repeating_apply_is_refused()
    {
        Apply(SampleCode);

        var result = Apply(SampleCode);

        AssertRefused(RecordedMessage, result);
        Assert.Equal(SampleCharges, _testDatabase.ReadCharges());
    }

    [Fact]
    public void Apply_is_refused_after_a_due_date_changes_and_a_fresh_code_is_taken()
    {
        _testDatabase.Empty();
        _testDatabase.Execute(
            """
            INSERT INTO Subscriptions (Id, Member, Price, BillingInterval, NextDueDate, BillingDay)
            VALUES (1, 'Sam Example', 24.00, 'Monthly', '2026-12-01', 1);
            """);
        Assert.Equal(0, Apply(CodeIn(Preview())).ExitCode);
        _testDatabase.Execute("UPDATE Subscriptions SET NextDueDate = '2026-12-05', BillingDay = 5;");

        var result = Apply(CodeIn(Preview()));

        AssertRefused(RecordedMessage, result);
        Assert.Single(_testDatabase.ReadCharges());
    }

    [Fact]
    public void Preview_says_when_charges_are_already_recorded()
    {
        Apply(SampleCode);

        var result = Preview();

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Charges are already recorded.", result.Output);
        Assert.Contains("may differ from what was recorded.", result.Output);
        Assert.DoesNotContain("apply --close", result.Output);
    }

    [Fact]
    public void Apply_refuses_the_old_code_after_two_members_swap_prices()
    {
        _testDatabase.Execute(
            "UPDATE Subscriptions SET NextDueDate = '2026-12-01', BillingDay = 1 WHERE Id = 3;");
        var before = Preview();
        _testDatabase.Execute("UPDATE Subscriptions SET Price = 17.00 WHERE Id = 1;");
        _testDatabase.Execute("UPDATE Subscriptions SET Price = 24.00 WHERE Id = 3;");
        var after = Preview();

        var result = Apply(CodeIn(before));

        Assert.Contains("Total: £109.90", before.Output);
        Assert.Contains("Total: £109.90", after.Output);
        AssertRefused(MismatchMessage, result);
        Assert.Empty(_testDatabase.ReadCharges());
    }

    [Theory]
    [InlineData("UPDATE Subscriptions SET Member = 'Harry Norris' WHERE Id = 8")]
    [InlineData("INSERT INTO Subscriptions VALUES (9, 'Ivy Cole', 24, 'Monthly', '2027-01-09', 9)")]
    [InlineData("DELETE FROM Subscriptions WHERE Id = 8")]
    public void Apply_refuses_the_old_code_after_an_uncharged_member_changes(string change)
    {
        var before = Preview();
        _testDatabase.Execute(change);

        var result = Apply(CodeIn(before));

        AssertRefused(MismatchMessage, result);
        Assert.Empty(_testDatabase.ReadCharges());
    }

    [Theory]
    [InlineData("00000000")]
    [InlineData("041f")]
    [InlineData("041fe1e80")]
    [InlineData("")]
    public void Apply_refuses_a_wrong_code(string code)
    {
        var result = Apply(code);

        AssertRefused(MismatchMessage, result);
        Assert.Empty(_testDatabase.ReadCharges());
    }

    [Fact]
    public void Preview_offers_no_apply_when_there_is_nothing_to_charge()
    {
        var result = Preview("2026-10-01");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Charges\nNone\n", result.Output);
        Assert.Contains("There is nothing to charge.", result.Output);
        Assert.DoesNotContain("apply --close", result.Output);
    }

    [Fact]
    public void Apply_refuses_when_there_is_nothing_to_charge()
    {
        var result = Apply("00000000", "2026-10-01");

        AssertRefused("There is nothing to charge. Nothing was saved.", result);
        Assert.Empty(_testDatabase.ReadCharges());
    }

    [Theory]
    [InlineData("")]
    [InlineData("undo --close 2026-12-31")]
    [InlineData("preview")]
    [InlineData("preview --close")]
    [InlineData("preview --close 31/12/2026")]
    [InlineData("preview --close 2026-02-30")]
    [InlineData("preview --close 2026-12-31 --close 2026-12-31")]
    [InlineData("preview --close 2026-12-31 --confirm 041fe1e8")]
    [InlineData("preview --until 2026-12-31")]
    [InlineData("apply --close 2026-12-31")]
    [InlineData("apply --confirm 041fe1e8")]
    [InlineData("apply --close 2026-12-31 --force yes")]
    public void Shows_usage_for_a_wrong_command(string commandLine)
    {
        var result = Run(commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        Assert.Equal(2, result.ExitCode);
        Assert.StartsWith("Usage:", result.Error);
        Assert.Empty(result.Output);
        Assert.Empty(_testDatabase.ReadCharges());
    }

    [Theory]
    [InlineData("Server=127.0.0.1,1;User ID=sa;Password=unused;Connect Timeout=2")]
    [InlineData("this is not a connection string")]
    [InlineData("")]
    public void Reports_a_database_problem_without_a_stack_trace(string connectionString)
    {
        var result = RunWith(connectionString, "en_GB.UTF-8", ["preview", "--close", "2026-12-31"]);

        Assert.Equal(1, result.ExitCode);
        Assert.StartsWith("Stopped:", result.Error);
        Assert.DoesNotContain("   at ", result.Error);
        Assert.Empty(result.Output);
    }
}
