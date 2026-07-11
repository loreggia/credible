namespace Credible.Shared.Tests;

public class RandomStringGeneratorTest
{
    [Test]
    public async Task GetString_AllClasses_WithCustom()
    {
        var customChars = "'\"`";
        var result = RandomStringGenerator.GetString(20, CharacterClass.All, customChars);

        await Assert.That(result.Length).IsEqualTo(20);

        var alphaCount = result.Count(c => RandomStringGenerator.Alphabetic.Contains(c));
        await Assert.That(alphaCount).IsPositive();
        var numericCount = result.Count(c => RandomStringGenerator.Numeric.Contains(c));
        await Assert.That(numericCount).IsPositive();
        var specialCount = result.Count(c => RandomStringGenerator.Special.Contains(c));
        await Assert.That(specialCount).IsPositive();
        var customCount = result.Count(c => customChars.Contains(c));
        await Assert.That(customCount).IsPositive();
    }

    [Test]
    public async Task GetString_AllClasses_WithoutCustom()
    {
        var result = RandomStringGenerator.GetString(42, CharacterClass.All);

        await Assert.That(result.Length).IsEqualTo(42);

        var alphaCount = result.Count(c => RandomStringGenerator.Alphabetic.Contains(c));
        await Assert.That(alphaCount).IsPositive();
        var numericCount = result.Count(c => RandomStringGenerator.Numeric.Contains(c));
        await Assert.That(numericCount).IsPositive();
        var specialCount = result.Count(c => RandomStringGenerator.Special.Contains(c));
        await Assert.That(specialCount).IsPositive();
    }

    [Test]
    public async Task GetString_Alphabetic()
    {
        var result = RandomStringGenerator.GetString(10, CharacterClass.Alphabetic);

        await Assert.That(result.Length).IsEqualTo(10);

        var upperCount = result.Count(c => RandomStringGenerator.Alphabetic.Contains(c));
        var lowerCount = result.Count(c => RandomStringGenerator.Alphabetic.ToLower().Contains(c));
        await Assert.That(upperCount).IsEqualTo(5);
        await Assert.That(lowerCount).IsEqualTo(5);
    }

    [Test]
    public async Task GetString_Custom()
    {
        var customChars = "äöüàéè";
        var result = RandomStringGenerator.GetString(9, CharacterClass.Custom, customChars);

        await Assert.That(result.Length).IsEqualTo(9);
        await Assert.That(result.ToCharArray()).All(customChars.Contains);
    }

    [Test]
    public void GetString_Custom_WithoutChars()
    {
        Assert.Throws<ArgumentException>(() => RandomStringGenerator.GetString(15, CharacterClass.Custom));
    }

    [Test]
    public async Task GetString_Numeric()
    {
        var result = RandomStringGenerator.GetString(22, CharacterClass.Numeric);

        await Assert.That(result.Length).IsEqualTo(22);
        await Assert.That(result.ToCharArray()).All(RandomStringGenerator.Numeric.Contains);
    }

    [Test]
    public async Task GetString_Special()
    {
        var result = RandomStringGenerator.GetString(77, CharacterClass.Special);

        await Assert.That(result.Length).IsEqualTo(77);
        await Assert.That(result.ToCharArray()).All(RandomStringGenerator.Special.Contains);
    }
}
