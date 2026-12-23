using Xunit;

namespace LastOrders.Tests;

public class PreviewTextTests
{
    private static readonly DateOnly ClosingDay = new(2026, 12, 31);

    private static string Preview(params Subscription[] subscriptions) =>
        PreviewText.Create(ClosingDay, ClosingCalculator.Calculate(subscriptions, ClosingDay));

    private static Subscription FullMonth(int id, string member, decimal price) =>
        new(id, member, price, BillingInterval.Monthly, new DateOnly(2026, 12, 1), 1);

    [Fact]
    public void Lines_up_ids_names_and_amounts_and_says_when_everyone_is_charged()
    {
        const string expected =
            """
            Closing day: 2026-12-31

            Charges
             9  Sam Example    2026-12-01     £5.00  31 of 31 days at £5.00 a month
            10  Alexandra Lee  2026-12-01  £1234.50  31 of 31 days at £1234.50 a month

            No charge
            None

            Number of charges: 2
            Total: £1239.50
            """;

        var text = Preview(FullMonth(9, "Sam Example", 5m), FullMonth(10, "Alexandra Lee", 1234.50m));

        Assert.Equal(expected, text);
    }

    [Theory]
    [InlineData("Sam\n2  Fake Person")]
    [InlineData("Sam\r2  Fake Person")]
    [InlineData("Sam\u001b2  Fake Person")]
    public void Keeps_a_name_with_control_characters_on_one_line(string member)
    {
        var text = Preview(FullMonth(1, member, 24m));

        Assert.Contains("1  Sam?2  Fake Person  2026-12-01", text);
    }
}
