namespace Credible.Shared.Tests;

public class RandomStringGeneratorTest
{
    [Fact]
    public void GetString_AllClasses_WithCustom()
    {
        var customChars = "'\"`";
        var result = RandomStringGenerator.GetString(20, CharacterClass.All, customChars);

        Assert.Equal(20, result.Length);

        var alphaCount = result.Count(c => RandomStringGenerator.Alphabetic.Contains(c));
        Assert.True(alphaCount > 0);
        var numericCount = result.Count(c => RandomStringGenerator.Numeric.Contains(c));
        Assert.True(numericCount > 0);
        var specialCount = result.Count(c => RandomStringGenerator.Special.Contains(c));
        Assert.True(specialCount > 0);
        var customCount = result.Count(c => customChars.Contains(c));
        Assert.True(customCount > 0);
    }

    [Fact]
    public void GetString_AllClasses_WithoutCustom()
    {
        var result = RandomStringGenerator.GetString(42, CharacterClass.All);

        Assert.Equal(42, result.Length);

        var alphaCount = result.Count(c => RandomStringGenerator.Alphabetic.Contains(c));
        Assert.True(alphaCount > 0);
        var numericCount = result.Count(c => RandomStringGenerator.Numeric.Contains(c));
        Assert.True(numericCount > 0);
        var specialCount = result.Count(c => RandomStringGenerator.Special.Contains(c));
        Assert.True(specialCount > 0);
    }

    [Fact]
    public void GetString_Alphabetic()
    {
        var result = RandomStringGenerator.GetString(10, CharacterClass.Alphabetic);

        Assert.Equal(10, result.Length);

        var upperCount = result.Count(c => RandomStringGenerator.Alphabetic.Contains(c));
        var lowerCount = result.Count(c => RandomStringGenerator.Alphabetic.ToLower().Contains(c));
        Assert.Equal(5, upperCount);
        Assert.Equal(5, lowerCount);
    }

    [Fact]
    public void GetString_Custom()
    {
        var customChars = "äöüàéè";
        var result = RandomStringGenerator.GetString(9, CharacterClass.Custom, customChars);

        Assert.Equal(9, result.Length);
        Assert.All(result, c => Assert.True(customChars.Contains(c)));
    }

    [Fact]
    public void GetString_Custom_WithoutChars()
    {
        Assert.Throws<ArgumentException>(() => RandomStringGenerator.GetString(15, CharacterClass.Custom));
    }

    [Fact]
    public void GetString_Numeric()
    {
        var result = RandomStringGenerator.GetString(22, CharacterClass.Numeric);

        Assert.Equal(22, result.Length);
        Assert.All(result, c => Assert.True(RandomStringGenerator.Numeric.Contains(c)));
    }

    [Fact]
    public void GetString_Special()
    {
        var result = RandomStringGenerator.GetString(77, CharacterClass.Special);

        Assert.Equal(77, result.Length);
        Assert.All(result, c => Assert.True(RandomStringGenerator.Special.Contains(c)));
    }
}
