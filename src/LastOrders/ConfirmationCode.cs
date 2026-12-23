using System.Security.Cryptography;
using System.Text;

namespace LastOrders;

public static class ConfirmationCode
{
    private const int CodeLength = 8;

    public static string Create(string previewText)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(previewText));

        return Convert.ToHexStringLower(hash)[..CodeLength];
    }
}
