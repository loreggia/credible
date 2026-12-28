using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Credible.Shared.Tests;

/// <summary>
/// Checks the texts of all projects (<c>Resources/*Texts.resx</c>): each must be translated into every language.
/// </summary>
public partial class ResourceFilesTest
{
    public static IEnumerable<string> EnglishFiles() =>
        Directory
            .EnumerateDirectories(GetSourceDirectory())
            .Select(project => Path.Combine(project, "Resources"))
            .Where(Directory.Exists)
            .SelectMany(directory => Directory.EnumerateFiles(directory, "*Texts.resx"))
            .Select(file => Path.GetRelativePath(GetSourceDirectory(), file));

    [Test]
    [MethodDataSource(nameof(EnglishFiles))]
    public async Task EveryText_IsTranslated(string file)
    {
        var english = Read(file);

        foreach (var language in Languages.Supported.Where(l => l != Languages.Default))
        {
            var translated = Read(Path.ChangeExtension(file, $".{language}.resx"));

            await Assert.That(translated.Keys).IsEquivalentTo(english.Keys);
            foreach (var (key, text) in english)
            {
                await Assert
                    .That(Placeholders(translated[key]))
                    .IsEquivalentTo(Placeholders(text))
                    .Because($"{key} must have the same placeholders in {language}");
            }
        }
    }

    [Test]
    [MethodDataSource(nameof(EnglishFiles))]
    public async Task Texts_AreSortedAndNotEmpty(string file)
    {
        foreach (var language in Languages.Supported)
        {
            var texts = Read(language == Languages.Default ? file : Path.ChangeExtension(file, $".{language}.resx"));

            await Assert.That(texts.Where(t => string.IsNullOrWhiteSpace(t.Value)).Select(t => t.Key)).IsEmpty();
            await Assert
                .That(string.Join('\n', texts.Keys))
                .IsEqualTo(string.Join('\n', texts.Keys.Order(StringComparer.Ordinal)));
        }
    }

    [Test]
    public async Task Translations_HaveAnEnglishFileAndASupportedLanguage()
    {
        var files = Directory
            .EnumerateDirectories(GetSourceDirectory())
            .Select(project => Path.Combine(project, "Resources"))
            .Where(Directory.Exists)
            .SelectMany(directory => Directory.EnumerateFiles(directory, "*.resx"))
            .Select(file => Path.GetRelativePath(GetSourceDirectory(), file));
        var expected = EnglishFiles()
            .SelectMany(file =>
                Languages.Supported.Select(l =>
                    l == Languages.Default ? file : Path.ChangeExtension(file, $".{l}.resx")
                )
            );

        await Assert
            .That(files.Except(expected))
            .IsEmpty()
            .Because("a file needs a <Area>Texts.resx beside it and a language in Languages.All");
    }

    [Test]
    public async Task Files_AreFound()
    {
        await Assert.That(EnglishFiles()).IsNotEmpty();
    }

    /// <summary>
    /// The texts of a file by their key, in the file's order.
    /// </summary>
    private static OrderedDictionary<string, string> Read(string file)
    {
        var texts = new OrderedDictionary<string, string>();
        foreach (var data in XDocument.Load(Path.Combine(GetSourceDirectory(), file)).Root!.Elements("data"))
        {
            texts.Add(data.Attribute("name")!.Value, data.Element("value")?.Value ?? "");
        }

        return texts;
    }

    private static IEnumerable<string> Placeholders(string text) =>
        PlaceholderRegex().Matches(text.Replace("{{", "").Replace("}}", "")).Select(m => m.Value).Distinct();

    private static string GetSourceDirectory([CallerFilePath] string path = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, ".."));

    [GeneratedRegex(@"\{\d+[^}]*\}")]
    private static partial Regex PlaceholderRegex();
}
