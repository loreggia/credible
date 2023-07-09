using System.Security.Cryptography;

namespace Credible.Shared.Extensions;

public static class ListExtensions
{
    public static void Shuffle<T>(this IList<T> array)
    {
        var n = array.Count;

        while (n > 1)
        {
            var k = RandomNumberGenerator.GetInt32(n--);
            (array[n], array[k]) = (array[k], array[n]);
        }
    }
}
