using System.Security.Cryptography;

namespace Credible.Shared.Extensions;

public static class ArrayExtensions
{
    public static void Shuffle<T>(this T[] array)
    {
        var n = array.Length;

        while (n > 1)
        {
            var k = RandomNumberGenerator.GetInt32(n--);
            (array[n], array[k]) = (array[k], array[n]);
        }
    }
}
