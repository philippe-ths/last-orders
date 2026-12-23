using System.Globalization;
using System.Text;
using LastOrders;

const string Usage = """
    Usage:
      LastOrders preview --close yyyy-MM-dd
      LastOrders apply --close yyyy-MM-dd --confirm CODE
    """;

Console.OutputEncoding = Encoding.UTF8;

var (closeText, typedCode) = args switch
{
    ["preview", "--close", var close] => (close, null),
    ["apply", "--close", var close, "--confirm", var code] => (close, code),
    _ => ((string?)null, (string?)null),
};

if (!DateOnly.TryParseExact(
    closeText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var closingDay))
{
    Console.Error.WriteLine(Usage);
    return 2;
}

try
{
    var database = new Database(Database.ConnectionString);
    var results = ClosingCalculator.Calculate(database.ReadSubscriptions(), closingDay);
    var charges = results.SelectMany(result => result.Charges).ToList();
    var previewText = PreviewText.Create(closingDay, results);
    var expectedCode = ConfirmationCode.Create(previewText);

    if (typedCode is null)
    {
        var alreadyRecorded = database.HasCharges();
        Console.WriteLine(previewText);
        Console.WriteLine($"Confirmation code: {expectedCode}");
        Console.WriteLine();

        if (alreadyRecorded)
        {
            Console.WriteLine("Charges are already recorded. Nothing more can be applied.");
            Console.WriteLine("The list above is worked out now and may differ from what was recorded.");
        }
        else if (charges.Count == 0)
        {
            Console.WriteLine("There is nothing to charge.");
        }
        else
        {
            Console.WriteLine("To record these charges, run:");
            Console.WriteLine(
                $"dotnet run --project src/LastOrders -- apply --close {closeText} --confirm {expectedCode}");
        }

        return 0;
    }

    if (charges.Count == 0)
    {
        return Refuse("There is nothing to charge. Nothing was saved.");
    }

    if (!expectedCode.Equals(typedCode, StringComparison.OrdinalIgnoreCase))
    {
        return Refuse("The code does not match. Nothing was saved. Run preview again.");
    }

    if (!database.SaveCharges(charges))
    {
        return Refuse("Charges are already recorded. Nothing was saved.");
    }

    Console.WriteLine($"Charges recorded: {charges.Count}");
    Console.WriteLine($"Total: {PreviewText.Money(charges.Sum(charge => charge.Amount))}");
    return 0;
}
catch (Exception error)
{
    return Refuse($"Stopped: {error.Message}");
}

static int Refuse(string message)
{
    Console.Error.WriteLine(message);
    return 1;
}
