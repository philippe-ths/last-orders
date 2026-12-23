using System.Globalization;

namespace LastOrders;

public static class PreviewText
{
    public static string Create(DateOnly closingDay, IReadOnlyList<ClosingResult> results)
    {
        var charges = results.SelectMany(result => result.Charges).ToList();
        var idWidth = results.Select(result => Id(result.Subscription).Length).DefaultIfEmpty().Max();
        var memberWidth = results.Select(result => Member(result.Subscription).Length).DefaultIfEmpty().Max();
        var amountWidth = charges.Select(charge => Money(charge.Amount).Length).DefaultIfEmpty().Max();

        string Who(Subscription subscription) =>
            $"{Id(subscription).PadLeft(idWidth)}  {Member(subscription).PadRight(memberWidth)}";

        var lines = new List<string> { $"Closing day: {Date(closingDay)}", "", "Charges" };

        foreach (var result in results)
        {
            foreach (var charge in result.Charges)
            {
                var amount = Money(charge.Amount).PadLeft(amountWidth);
                var days = $"{charge.DaysCharged} of {charge.DaysInPeriod} days";
                var price = Money(result.Subscription.Price);
                lines.Add($"{Who(result.Subscription)}  {Date(charge.DueDate)}  {amount}  {days} at {price} a month");
            }
        }

        if (charges.Count == 0)
        {
            lines.Add("None");
        }

        lines.AddRange(["", "No charge"]);
        var notCharged = results.Where(result => result.Charges.Count == 0).ToList();

        foreach (var result in notCharged)
        {
            lines.Add($"{Who(result.Subscription)}  {Explain(result.NoChargeReason)}");
        }

        if (notCharged.Count == 0)
        {
            lines.Add("None");
        }

        lines.AddRange(
        [
            "",
            $"Number of charges: {charges.Count}",
            $"Total: {Money(charges.Sum(charge => charge.Amount))}",
        ]);

        return string.Join("\n", lines);
    }

    public static string Money(decimal amount)
    {
        return "£" + amount.ToString("0.00", CultureInfo.InvariantCulture);
    }

    private static string Id(Subscription subscription)
    {
        return subscription.Id.ToString(CultureInfo.InvariantCulture);
    }

    private static string Member(Subscription subscription)
    {
        return string.Concat(subscription.Member.Select(letter => char.IsControl(letter) ? '?' : letter));
    }

    private static string Date(DateOnly date)
    {
        return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static string Explain(NoChargeReason? reason)
    {
        return reason switch
        {
            NoChargeReason.DueAfterClosingDay => "Next due after the closing day",
            NoChargeReason.DueOnClosingDay => "Due on the closing day",
            NoChargeReason.Yearly => "Yearly subscriptions are not charged",
            NoChargeReason.UnderHalfAPenny => "Comes to less than half a penny",
            _ => throw new InvalidOperationException($"No explanation for reason {reason}."),
        };
    }
}
