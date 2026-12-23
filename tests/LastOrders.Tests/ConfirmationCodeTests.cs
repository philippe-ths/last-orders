using Xunit;

namespace LastOrders.Tests;

public class ConfirmationCodeTests
{
    private const string PreviewText = "Closing day: 2026-12-31\n1  Sam Example  £24.00";
    private const string ExpectedCode = "c297ea68";

    [Fact]
    public void Matches_the_code_worked_out_with_shasum()
    {
        Assert.Equal(ExpectedCode, ConfirmationCode.Create(PreviewText));
    }

    [Fact]
    public void Changes_when_the_text_changes()
    {
        Assert.NotEqual(ExpectedCode, ConfirmationCode.Create(PreviewText.Replace("Sam", "Pam")));
    }
}
