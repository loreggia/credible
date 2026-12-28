using System.Security.Cryptography;
using Credible.Shared.Extensions;

namespace Credible.Shared;

[Flags]
public enum CharacterClass
{
    Alphabetic = 1,
    Numeric = 2,
    Special = 4,
    Custom = 8,
    All = Alphabetic | Numeric | Special | Custom,
}

public static class RandomStringGenerator
{
    public const string Alphabetic = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    public const string Numeric = "0123456789";
    public const string Special = ".,-_$!?^()[]{}";

    public static string GetString(
        int length,
        CharacterClass characterClass = CharacterClass.All,
        string? customChars = null
    )
    {
        if (characterClass == CharacterClass.Custom && customChars?.Length == 0)
        {
            throw new ArgumentException("No custom characters specified.", nameof(customChars));
        }

        var characterSpaces = GetCharacterSpaces(characterClass, customChars);
        return GetString(length, characterSpaces);
    }

    public static string GetString(int length, string[] characterSpaces)
    {
        if (characterSpaces.Length == 0)
        {
            throw new ArgumentException("No character spaces specified.", nameof(characterSpaces));
        }

        var result = new char[length];

        for (var i = 0; i < length; i++)
        {
            var characterSpace = characterSpaces[i % characterSpaces.Length];
            var charIndex = RandomNumberGenerator.GetInt32(characterSpace.Length);
            result[i] = characterSpace[charIndex];
        }

        result.Shuffle();

        return new string(result);
    }

    private static string[] GetCharacterSpaces(CharacterClass characterClass, string? customChars = null)
    {
        var result = new List<string>();

        if (characterClass.HasFlag(CharacterClass.Alphabetic))
        {
            result.Add(Alphabetic);
            result.Add(Alphabetic.ToLowerInvariant());
        }

        if (characterClass.HasFlag(CharacterClass.Numeric))
        {
            result.Add(Numeric);
        }

        if (characterClass.HasFlag(CharacterClass.Special))
        {
            result.Add(Special);
        }

        if (characterClass.HasFlag(CharacterClass.Custom) && customChars != null)
        {
            result.Add(customChars);
        }

        return result.ToArray();
    }
}
