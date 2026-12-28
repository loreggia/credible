using System.Collections;
using System.Resources.NetStandard;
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
    public async Task Files_AreInTheFormThatTolgeePullWrites(string file)
    {
        foreach (var language in Languages.Supported)
        {
            var path = language == Languages.Default ? file : Path.ChangeExtension(file, $".{language}.resx");
            var content = (await File.ReadAllTextAsync(Path.Combine(GetSourceDirectory(), path))).ReplaceLineEndings(
                "\n"
            );

            // the comment that Visual Studio adds is kept by a pull, but not by the writer
            content = HeaderCommentRegex().Replace(content, "");

            // otherwise a pull changes more than the texts, see ResxFile.Serialize in scripts/Tolgee.cs
            await Assert.That(content).IsEqualTo(Rewrite(content, withComments: language == Languages.Default));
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

    private static string Escape(string text) => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    /// <summary>
    /// Writes a file again as it should be.
    /// </summary>
    /// <param name="content">The file's content.</param>
    /// <param name="withComments">Whether to keep the comments: they're for the key, so only the English file has them.</param>
    private static string Rewrite(string content, bool withComments)
    {
        using var reader = ResXResourceReader.FromFileContents(content);
        reader.UseResXDataNodes = true;
        var output = new StringWriter { NewLine = "\n" };
        using (var writer = new ResXResourceWriter(output))
        {
            foreach (var node in reader.Cast<DictionaryEntry>().Select(e => (ResXDataNode)e.Value!))
            {
                node.Comment = withComments ? node.Comment : null;
                writer.AddResource(node);
            }
        }

        return output.ToString().Replace("utf-16", "utf-8") + "\n";
    }

    private static IEnumerable<string> Placeholders(string text) =>
        PlaceholderRegex().Matches(text.Replace("{{", "").Replace("}}", "")).Select(m => m.Value).Distinct();

    private static string GetSourceDirectory([CallerFilePath] string path = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, ".."));

    [GeneratedRegex(@"(?<=<root>\n)  <!--.*?-->\n", RegexOptions.Singleline)]
    private static partial Regex HeaderCommentRegex();

    [GeneratedRegex(@"\{\d+[^}]*\}")]
    private static partial Regex PlaceholderRegex();
}
