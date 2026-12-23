namespace LastOrders;

public enum BillingInterval
{
    Monthly,
    Yearly,
}

public record Subscription(
    int Id,
    string Member,
    decimal Price,
    BillingInterval BillingInterval,
    DateOnly NextDueDate,
    int? BillingDay);
