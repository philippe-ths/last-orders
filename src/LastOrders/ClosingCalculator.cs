namespace LastOrders;

public enum NoChargeReason
{
    DueAfterClosingDay,
    DueOnClosingDay,
    Yearly,
    UnderHalfAPenny,
}

public record Charge(
    int SubscriptionId,
    DateOnly DueDate,
    decimal Amount,
    int DaysCharged,
    int DaysInPeriod);

public record ClosingResult(
    Subscription Subscription,
    IReadOnlyList<Charge> Charges,
    NoChargeReason? NoChargeReason);

public static class ClosingCalculator
{
    public static IReadOnlyList<ClosingResult> Calculate(
        IEnumerable<Subscription> subscriptions,
        DateOnly closingDay)
    {
        return subscriptions
            .Select(subscription => CalculateOne(subscription, closingDay))
            .ToList();
    }

    private static ClosingResult CalculateOne(Subscription subscription, DateOnly closingDay)
    {
        if (subscription.BillingInterval == BillingInterval.Monthly && subscription.BillingDay is null)
        {
            throw new ArgumentException(
                $"Subscription {subscription.Id} is monthly but has no billing day.");
        }

        if (subscription.NextDueDate > closingDay)
        {
            return NoCharge(subscription, NoChargeReason.DueAfterClosingDay);
        }

        if (subscription.NextDueDate == closingDay)
        {
            return NoCharge(subscription, NoChargeReason.DueOnClosingDay);
        }

        if (subscription.BillingInterval == BillingInterval.Yearly)
        {
            return NoCharge(subscription, NoChargeReason.Yearly);
        }

        var charges = MonthlyCharges(subscription, subscription.BillingDay!.Value, closingDay);

        if (charges.Count == 0)
        {
            return NoCharge(subscription, NoChargeReason.UnderHalfAPenny);
        }

        return new ClosingResult(subscription, charges, null);
    }

    private static ClosingResult NoCharge(Subscription subscription, NoChargeReason reason)
    {
        return new ClosingResult(subscription, [], reason);
    }

    private static List<Charge> MonthlyCharges(
        Subscription subscription,
        int billingDay,
        DateOnly closingDay)
    {
        var charges = new List<Charge>();
        var dueDate = subscription.NextDueDate;

        while (dueDate < closingDay)
        {
            var followingDueDate = DueDateInMonthAfter(dueDate, billingDay);
            var lastDayOfPeriod = followingDueDate.AddDays(-1);
            var daysInPeriod = followingDueDate.DayNumber - dueDate.DayNumber;
            var daysCharged = daysInPeriod;
            var amount = subscription.Price;

            if (lastDayOfPeriod > closingDay)
            {
                daysCharged = closingDay.DayNumber - dueDate.DayNumber + 1;
                amount = Math.Round(
                    subscription.Price * daysCharged / daysInPeriod,
                    2,
                    MidpointRounding.AwayFromZero);
            }

            if (amount > 0)
            {
                charges.Add(new Charge(subscription.Id, dueDate, amount, daysCharged, daysInPeriod));
            }

            dueDate = followingDueDate;
        }

        return charges;
    }

    private static DateOnly DueDateInMonthAfter(DateOnly dueDate, int billingDay)
    {
        var nextMonth = dueDate.AddMonths(1);
        var daysInNextMonth = DateTime.DaysInMonth(nextMonth.Year, nextMonth.Month);

        return new DateOnly(nextMonth.Year, nextMonth.Month, Math.Min(billingDay, daysInNextMonth));
    }
}
