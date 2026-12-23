using Xunit;

namespace LastOrders.Tests;

public class ClosingCalculatorTests
{
    private static readonly DateOnly EndOfYear = new(2026, 12, 31);

    private static Subscription Monthly(decimal price, DateOnly nextDueDate, int? billingDay = null, int id = 1) =>
        new(id, "Sam Example", price, BillingInterval.Monthly, nextDueDate, billingDay ?? nextDueDate.Day);

    private static Subscription Yearly(decimal price, DateOnly nextDueDate, int id = 1) =>
        new(id, "Alex Example", price, BillingInterval.Yearly, nextDueDate, null);

    private static ClosingResult CalculateOne(Subscription subscription, DateOnly closingDay) =>
        Assert.Single(ClosingCalculator.Calculate([subscription], closingDay));

    private static void AssertNoCharge(NoChargeReason expected, ClosingResult result)
    {
        Assert.Empty(result.Charges);
        Assert.Equal(expected, result.NoChargeReason);
    }

    public static TheoryData<decimal, DateOnly, DateOnly, decimal, int, int> SingleChargeRows => new()
    {
        { 24m, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), 24.00m, 31, 31 },
        { 24m, new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 31), 20.90m, 27, 31 },
        { 17m, new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 31), 9.87m, 18, 31 },
        { 10.05m, new DateOnly(2026, 11, 16), new DateOnly(2026, 11, 30), 5.03m, 15, 30 },
        { 24.15m, new DateOnly(2026, 11, 24), new DateOnly(2026, 11, 30), 5.64m, 7, 30 },
    };

    [Theory]
    [MemberData(nameof(SingleChargeRows))]
    public void Charges_the_worked_example_amount(decimal price, DateOnly dueDate, DateOnly closingDay,
        decimal expected, int daysCharged, int daysInPeriod)
    {
        var result = CalculateOne(Monthly(price, dueDate), closingDay);

        Assert.Equal([new Charge(1, dueDate, expected, daysCharged, daysInPeriod)], result.Charges);
        Assert.Null(result.NoChargeReason);
    }

    [Fact]
    public void Charges_nothing_when_due_on_the_closing_day()
    {
        var result = CalculateOne(Monthly(24m, new DateOnly(2026, 12, 31)), EndOfYear);

        AssertNoCharge(NoChargeReason.DueOnClosingDay, result);
    }

    [Fact]
    public void Charges_nothing_for_a_yearly_subscription()
    {
        var result = CalculateOne(Yearly(200m, new DateOnly(2026, 12, 10)), EndOfYear);

        AssertNoCharge(NoChargeReason.Yearly, result);
    }

    [Fact]
    public void Says_due_on_the_closing_day_for_a_yearly_subscription_due_that_day()
    {
        var result = CalculateOne(Yearly(200m, EndOfYear), EndOfYear);

        AssertNoCharge(NoChargeReason.DueOnClosingDay, result);
    }

    [Fact]
    public void Charges_two_full_months_for_billing_day_31_and_nothing_on_the_closing_day()
    {
        var result = CalculateOne(Monthly(24m, new DateOnly(2026, 10, 31), 31), EndOfYear);

        Assert.Equal(
            [
                new Charge(1, new DateOnly(2026, 10, 31), 24.00m, 30, 30),
                new Charge(1, new DateOnly(2026, 11, 30), 24.00m, 31, 31),
            ],
            result.Charges);
        Assert.Null(result.NoChargeReason);
    }

    [Fact]
    public void Charges_part_of_a_short_month()
    {
        var result = CalculateOne(Monthly(24m, new DateOnly(2027, 2, 28), 31), new DateOnly(2027, 3, 15));

        Assert.Equal([new Charge(1, new DateOnly(2027, 2, 28), 12.39m, 16, 31)], result.Charges);
    }

    [Fact]
    public void Charges_nothing_when_the_amount_is_under_half_a_penny()
    {
        var result = CalculateOne(Monthly(0.01m, new DateOnly(2026, 12, 30)), EndOfYear);

        AssertNoCharge(NoChargeReason.UnderHalfAPenny, result);
    }

    [Fact]
    public void Keeps_the_full_charge_when_the_later_final_charge_is_under_half_a_penny()
    {
        var result = CalculateOne(Monthly(0.01m, new DateOnly(2026, 11, 30)), EndOfYear);

        Assert.Equal([new Charge(1, new DateOnly(2026, 11, 30), 0.01m, 30, 30)], result.Charges);
        Assert.Null(result.NoChargeReason);
    }

    [Fact]
    public void Charges_nothing_when_due_after_the_closing_day()
    {
        var result = CalculateOne(Monthly(24m, new DateOnly(2027, 1, 1)), EndOfYear);

        AssertNoCharge(NoChargeReason.DueAfterClosingDay, result);
    }

    [Fact]
    public void Says_due_after_the_closing_day_for_a_yearly_subscription_due_after_it()
    {
        var result = CalculateOne(Yearly(200m, new DateOnly(2027, 1, 10)), EndOfYear);

        AssertNoCharge(NoChargeReason.DueAfterClosingDay, result);
    }

    [Fact]
    public void Returns_to_the_billing_day_after_a_short_month()
    {
        var result = CalculateOne(Monthly(24m, new DateOnly(2027, 1, 31), 31), new DateOnly(2027, 4, 29));

        Assert.Equal(
            [
                new Charge(1, new DateOnly(2027, 1, 31), 24.00m, 28, 28),
                new Charge(1, new DateOnly(2027, 2, 28), 24.00m, 31, 31),
                new Charge(1, new DateOnly(2027, 3, 31), 24.00m, 30, 30),
            ],
            result.Charges);
    }

    [Fact]
    public void Uses_the_29th_of_February_in_a_leap_year()
    {
        var result = CalculateOne(Monthly(24m, new DateOnly(2028, 1, 31), 31), new DateOnly(2028, 3, 15));

        Assert.Equal(
            [
                new Charge(1, new DateOnly(2028, 1, 31), 24.00m, 29, 29),
                new Charge(1, new DateOnly(2028, 2, 29), 12.39m, 16, 31),
            ],
            result.Charges);
    }

    [Fact]
    public void Charges_full_price_when_the_period_ends_on_the_closing_day()
    {
        var result = CalculateOne(Monthly(24m, new DateOnly(2026, 12, 15)), new DateOnly(2027, 1, 14));

        Assert.Equal([new Charge(1, new DateOnly(2026, 12, 15), 24.00m, 31, 31)], result.Charges);
    }

    [Fact]
    public void Returns_every_subscription_in_input_order()
    {
        Subscription[] subscriptions =
        [
            Yearly(200m, new DateOnly(2026, 12, 10), id: 3),
            Monthly(24m, new DateOnly(2026, 12, 1), id: 1),
            Monthly(24m, new DateOnly(2027, 1, 1), id: 2),
        ];

        var results = ClosingCalculator.Calculate(subscriptions, EndOfYear);

        Assert.Equal(subscriptions, results.Select(result => result.Subscription));
    }

    [Fact]
    public void Rejects_a_monthly_subscription_without_a_billing_day()
    {
        var subscription = new Subscription(
            7, "Sam Example", 24m, BillingInterval.Monthly, new DateOnly(2026, 12, 1), null);

        var error = Assert.Throws<ArgumentException>(
            () => ClosingCalculator.Calculate([subscription], EndOfYear));

        Assert.Contains("Subscription 7 is monthly but has no billing day", error.Message);
    }
}
