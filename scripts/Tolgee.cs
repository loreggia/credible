#:package ResXResourceReader.NetStandard
#:property PublishAot=false

// Moves the texts between the .resx files and the local Tolgee (the AppHost's "tolgee" resource), where the languages can
// be edited side by side:
//   dotnet scripts/Tolgee.cs push [--force]  files to Tolgee
//   dotnet scripts/Tolgee.cs pull [--force]  Tolgee to files
//   dotnet scripts/Tolgee.cs tag             updates the tags "uncommitted" and "not-in-main", e.g. after a commit
// Both directions compare with the texts of the last push or pull, and stop if they'd overwrite a change on the other side.
// Everything Tolgee needs is created when it's missing, so its data can be thrown away and pushed again.

using System.Collections;
using System.ComponentModel.Design;
using System.Diagnostics;
using System.Globalization;
using System.Resources.NetStandard;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

const string SyncFile = ".tolgee-sync.json";

if (args is not (["push" or "pull"] or ["push" or "pull", "--force"] or ["tag"]))
{
    Console.Error.WriteLine("Usage: dotnet scripts/Tolgee.cs push|pull|tag [--force]");
    return 2;
}

try
{
    Directory.SetCurrentDirectory(Git.Run("rev-parse", "--show-toplevel")!);
    var tolgee = await TolgeeProject.OpenAsync(
        Environment.GetEnvironmentVariable("TOLGEE_URL") ?? "http://localhost:8086",
        [Fields.BaseLanguage, .. ResxFile.FindAll().Select(f => f.Language)],
        create: args[0] == "push"
    );
    var force = args.Contains("--force");

    switch (args[0])
    {
        case "push":
            await PushAsync(tolgee, force);
            break;
        case "pull":
            await PullAsync(tolgee, force);
            break;
    }

    await TagAsync(tolgee);
    return 0;
}
catch (ToolException ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

static async Task PushAsync(TolgeeProject tolgee, bool force)
{
    var files = ReadFiles(File.ReadAllText);
    var current = await tolgee.ReadAsync();
    // without any texts, it's a new project
    if (!force && current.Count > 0)
    {
        EnsureNothingIsLost(current, files, "Tolgee", "the files", "push");
    }

    await tolgee.WriteAsync(files, current);

    var rest = Compare(await tolgee.ReadAsync(), files);
    if (rest.Count > 0)
    {
        throw new ToolException($"Tolgee changed these texts:\n{string.Join('\n', rest)}");
    }

    WriteLastSync(files);
    Console.WriteLine($"Pushed {files.Count} keys");
}

static async Task PullAsync(TolgeeProject tolgee, bool force)
{
    var files = ReadFiles(File.ReadAllText);
    var texts = await tolgee.ReadAsync();
    if (!force)
    {
        EnsureNothingIsLost(files, texts, "the files", "Tolgee", "pull");
    }

    WriteFiles(texts, tolgee.Languages);
    WriteLastSync(texts);
    Console.WriteLine($"Pulled {texts.Count} keys");
}

// Tags the keys that differ from the last commit, and from where the branch left main
static async Task TagAsync(TolgeeProject tolgee)
{
    var files = ReadFiles(File.ReadAllText);
    var mergeBase = Git.Run("merge-base", "HEAD", "origin/main") ?? throw new ToolException("There's no origin/main.");
    foreach (var (tag, revision) in new[] { ("uncommitted", "HEAD"), ("not-in-main", mergeBase) })
    {
        var before = ReadFiles(path => Git.Run("show", $"{revision}:{path}"));
        var changed = Compare(before, files).Select(c => c.Id).Where(files.ContainsKey).ToHashSet();
        await tolgee.TagAsync(tag, changed);
        Console.WriteLine($"Tagged {changed.Count} keys as {tag}");
    }
}

static Dictionary<TextId, Fields> ReadFiles(Func<string, string?> readFile)
{
    var texts = new Dictionary<TextId, Fields>();
    foreach (var file in ResxFile.FindAll())
    {
        foreach (var (key, text, comment) in file.Parse(readFile(file.Path)))
        {
            var id = new TextId(file.Namespace, key);
            var fields = texts.TryGetValue(id, out var existing) ? existing : texts[id] = [];
            fields.Set(file.Language, text);
            if (file.Language == Fields.BaseLanguage)
            {
                fields.Set(Fields.Comment, comment);
            }
        }
    }

    return texts;
}

static void WriteFiles(Dictionary<TextId, Fields> texts, IReadOnlyList<string> languages)
{
    var namespaces = ResxFile.FindAll().Select(f => f.Namespace).ToHashSet();
    if (texts.Keys.FirstOrDefault(id => id.Namespace == null || !namespaces.Contains(id.Namespace)) is { } unknown)
    {
        throw new ToolException($"\"{unknown}\" is in a namespace that has no file. Move it to another one.");
    }

    foreach (var file in namespaces.SelectMany(n => languages.Select(l => new ResxFile(n, l))))
    {
        var entries = texts
            .Where(t => t.Key.Namespace == file.Namespace && t.Value.ContainsKey(file.Language))
            .Select(t => new ResxEntry(
                t.Key.Key,
                t.Value[file.Language],
                file.Language == Fields.BaseLanguage ? t.Value.GetValueOrDefault(Fields.Comment) : null
            ))
            .ToList();
        var before = File.Exists(file.Path) ? File.ReadAllText(file.Path).ReplaceLineEndings("\n") : null;
        var english = new ResxFile(file.Namespace, Fields.BaseLanguage).Path;
        var after = ResxFile.Serialize(entries, before ?? File.ReadAllText(english).ReplaceLineEndings("\n"));
        if (after != before && (before != null || entries.Count > 0))
        {
            File.WriteAllText(file.Path, after);
            Console.WriteLine($"Updated {file.Path}");
        }
    }
}

// Stops if replacing the texts in the target loses changes made there since the last sync
static void EnsureNothingIsLost(
    Dictionary<TextId, Fields> target,
    Dictionary<TextId, Fields> source,
    string targetName,
    string sourceName,
    string command
)
{
    var lastSync = ReadLastSync();
    var lost = Compare(target, source)
        .Where(c => c.From != lastSync.GetValueOrDefault(c.Id)?.GetValueOrDefault(c.Field))
        .Select(c => $"{c.Id} ({c.Field})\n  {targetName}: {c.From ?? "(none)"}\n  {sourceName}: {c.To ?? "(none)"}")
        .ToList();
    if (lost.Count > 0)
    {
        throw new ToolException(
            $"""
            These texts were changed in {targetName} and differ in {sourceName}:

            {string.Join('\n', lost)}

            Nothing was changed. To overwrite them, run: dotnet scripts/Tolgee.cs {command} --force
            """
        );
    }
}

static List<Change> Compare(Dictionary<TextId, Fields> before, Dictionary<TextId, Fields> after) =>
    before
        .Keys.Union(after.Keys)
        .SelectMany(id =>
        {
            var from = before.GetValueOrDefault(id) ?? [];
            var to = after.GetValueOrDefault(id) ?? [];
            return from
                .Keys.Union(to.Keys)
                .Select(f => new Change(id, f, from.GetValueOrDefault(f), to.GetValueOrDefault(f)));
        })
        .Where(c => c.From != c.To)
        .ToList();

static Dictionary<TextId, Fields> ReadLastSync() =>
    File.Exists(SyncFile)
        ? JsonSerializer
            .Deserialize<List<SyncedText>>(File.ReadAllText(SyncFile))!
            .ToDictionary(t => new TextId(t.Namespace, t.Key), t => t.Fields)
        : [];

static void WriteLastSync(Dictionary<TextId, Fields> texts) =>
    File.WriteAllText(
        SyncFile,
        JsonSerializer.Serialize(texts.Select(t => new SyncedText(t.Key.Namespace, t.Key.Key, t.Value)))
    );

/// <summary>
/// A key in a namespace (<c>project/area</c>, e.g. <c>Credible.Server.UI/LayoutTexts</c>).
/// </summary>
internal sealed record TextId(string? Namespace, string Key)
{
    public override string ToString() => $"{Namespace} {Key}";
}

/// <summary>
/// What a key has: its text per language, and its comment. Missing and empty ones are left out.
/// </summary>
internal sealed class Fields : Dictionary<string, string>
{
    public const string BaseLanguage = "en";
    public const string Comment = "comment";

    public void Set(string field, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            this[field] = value.ReplaceLineEndings("\n");
        }
    }
}

internal sealed record Change(TextId Id, string Field, string? From, string? To);

internal sealed record SyncedText(string? Namespace, string Key, Fields Fields);

internal sealed record ResxEntry(string Key, string Text, string? Comment);

internal sealed class ToolException(string message) : Exception(message);

/// <summary>
/// A file with texts: <c>src/project/Resources/area[.language].resx</c>.
/// </summary>
internal sealed record ResxFile(string Namespace, string Language)
{
    public string Path
    {
        get
        {
            var (project, area) = (Namespace.Split('/')[0], Namespace.Split('/')[1]);
            var suffix = Language == Fields.BaseLanguage ? "" : $".{Language}";
            return $"src/{project}/Resources/{area}{suffix}.resx";
        }
    }

    public static List<ResxFile> FindAll() =>
        Directory
            .EnumerateDirectories("src")
            .Select(project => System.IO.Path.Combine(project, "Resources"))
            .Where(Directory.Exists)
            .SelectMany(directory => Directory.EnumerateFiles(directory, "*Texts*.resx"))
            .Select(path =>
            {
                var project = path.Split('/', '\\')[1];
                var name = System.IO.Path.GetFileNameWithoutExtension(path).Split('.');
                return new ResxFile($"{project}/{name[0]}", name.ElementAtOrDefault(1) ?? Fields.BaseLanguage);
            })
            .ToList();

    public IEnumerable<ResxEntry> Parse(string? content)
    {
        if (content == null)
        {
            yield break;
        }

        using var reader = ResXResourceReader.FromFileContents(content);
        reader.UseResXDataNodes = true;
        foreach (DictionaryEntry entry in reader)
        {
            var node = (ResXDataNode)entry.Value!;
            yield return node.GetValue((ITypeResolutionService?)null) is string text
                ? new ResxEntry(node.Name, text, node.Comment)
                : throw new ToolException($"{node.Name} in {Path} isn't a text.");
        }
    }

    /// <summary>
    /// Always gives the form that Visual Studio saves, so that a pull changes nothing but the texts (checked by
    /// <c>ResourceFilesTest</c>).
    /// </summary>
    /// <param name="entries">The texts.</param>
    /// <param name="template">
    /// The file to take the comment at the top from: Visual Studio adds one, but <see cref="ResXResourceWriter"/> doesn't.
    /// </param>
    public static string Serialize(IEnumerable<ResxEntry> entries, string template)
    {
        using var stream = new MemoryStream();
        using (var streamWriter = new StreamWriter(stream, new UTF8Encoding(false)) { NewLine = "\n" })
        using (var writer = new ResXResourceWriter(streamWriter))
        {
            foreach (var (key, text, keyComment) in entries.OrderBy(e => e.Key, StringComparer.Ordinal))
            {
                writer.AddResource(new ResXDataNode(key, text) { Comment = keyComment });
            }
        }

        const string start = "<root>\n";
        var comment = Regex.Match(template, $"(?<={start})  <!--.*?-->\n", RegexOptions.Singleline).Value;
        return Encoding.UTF8.GetString(stream.ToArray()).Replace(start, start + comment) + "\n";
    }
}

/// <summary>
/// The project in Tolgee, through its API.
/// </summary>
internal sealed class TolgeeProject
{
    private const string Name = "Credible";

    private readonly HttpClient _client;
    private readonly string _path;
    private readonly Dictionary<TextId, long> _keyIds = [];

    private TolgeeProject(HttpClient client, long id, IReadOnlyList<string> languages)
    {
        _client = client;
        _path = $"v2/projects/{id}";
        Languages = languages;
    }

    public IReadOnlyList<string> Languages { get; }

    /// <summary>
    /// Opens the project, and adds missing languages.
    /// </summary>
    /// <param name="url">Tolgee's URL.</param>
    /// <param name="languages">The languages of the files.</param>
    /// <param name="create">Whether to create the project if it's missing.</param>
    public static async Task<TolgeeProject> OpenAsync(string url, IEnumerable<string> languages, bool create)
    {
        var client = new HttpClient { BaseAddress = new Uri(url) };
        var tags = languages.Distinct().ToList();

        var projects = await SendAsync<ProjectList>(client, HttpMethod.Get, $"v2/projects?search={Name}");
        var project = projects.Embedded?.Projects.FirstOrDefault(p => p.Name == Name);
        if (project == null)
        {
            if (!create)
            {
                throw new ToolException("Tolgee has no texts yet. Run: dotnet scripts/Tolgee.cs push");
            }

            project = await CreateAsync(client, tags);
        }

        var path = $"v2/projects/{project.Id}/languages";
        var existing = await SendAsync<LanguageList>(client, HttpMethod.Get, $"{path}?size=1000");
        var existingTags = existing.Embedded!.Languages.Select(l => l.Tag).ToList();
        foreach (var tag in tags.Except(existingTags))
        {
            await SendAsync(client, HttpMethod.Post, path, Describe(tag));
        }

        return new TolgeeProject(client, project.Id, existingTags.Union(tags).ToList());
    }

    public async Task<Dictionary<TextId, Fields>> ReadAsync()
    {
        _keyIds.Clear();
        var texts = new Dictionary<TextId, Fields>();
        var query = $"size=1000&{string.Join('&', Languages.Select(l => $"languages={l}"))}";
        string? cursor = null;
        do
        {
            var page = await SendAsync<KeyList>(
                _client,
                HttpMethod.Get,
                $"{_path}/translations?{query}{(cursor == null ? "" : $"&cursor={cursor}")}"
            );
            foreach (var key in page.Embedded?.Keys ?? [])
            {
                var id = new TextId(key.KeyNamespace, key.KeyName);
                if (key.KeyIsPlural)
                {
                    throw new ToolException($"\"{id}\" is a plural, which .NET doesn't know. Use a key for each form.");
                }

                var fields = new Fields();
                fields.Set(Fields.Comment, key.KeyDescription);
                foreach (var (language, translation) in key.Translations)
                {
                    fields.Set(language, translation.Text);
                }

                _keyIds.Add(id, key.KeyId);
                texts.Add(id, fields);
            }

            cursor = page.NextCursor;
        } while (cursor != null);

        return texts;
    }

    /// <summary>
    /// Replaces the texts.
    /// </summary>
    /// <param name="texts">The new texts.</param>
    /// <param name="current">The current ones, as just read.</param>
    public async Task WriteAsync(Dictionary<TextId, Fields> texts, Dictionary<TextId, Fields> current)
    {
        foreach (var (id, fields) in texts)
        {
            var before = current.GetValueOrDefault(id) ?? [];
            var translations = Languages
                .Where(l => before.GetValueOrDefault(l) != fields.GetValueOrDefault(l))
                .ToDictionary(l => l, l => fields.GetValueOrDefault(l));
            if (translations.Count > 0)
            {
                var key = await SendAsync<SavedKey>(
                    _client,
                    HttpMethod.Post,
                    $"{_path}/translations",
                    new
                    {
                        key = id.Key,
                        id.Namespace,
                        translations,
                    }
                );
                _keyIds[id] = key.KeyId;
            }

            var comment = fields.GetValueOrDefault(Fields.Comment);
            if (before.GetValueOrDefault(Fields.Comment) != comment)
            {
                await SendAsync(
                    _client,
                    HttpMethod.Put,
                    $"{_path}/keys/{_keyIds[id]}",
                    new
                    {
                        name = id.Key,
                        id.Namespace,
                        description = comment,
                    }
                );
            }
        }

        var removed = current.Keys.Except(texts.Keys).Select(id => _keyIds[id]).ToList();
        if (removed.Count > 0)
        {
            await SendAsync(_client, HttpMethod.Delete, $"{_path}/keys", new { ids = removed });
        }
    }

    /// <summary>
    /// Sets a tag on the keys, and removes it from all others.
    /// </summary>
    /// <param name="tag">The tag.</param>
    /// <param name="ids">The keys.</param>
    public Task TagAsync(string tag, IEnumerable<TextId> ids) =>
        SendAsync(
            _client,
            HttpMethod.Put,
            $"{_path}/tag-complex",
            new
            {
                filterKeys = ids.Select(id => new { name = id.Key, id.Namespace }),
                tagFiltered = new[] { tag },
                untagOther = new[] { tag },
            }
        );

    private static async Task<Project> CreateAsync(HttpClient client, List<string> languages)
    {
        var organizations = await SendAsync<OrganizationList>(
            client,
            HttpMethod.Get,
            "v2/organizations?filterCurrentUserOwner=true"
        );
        var project = await SendAsync<Project>(
            client,
            HttpMethod.Post,
            "v2/projects",
            new
            {
                Name,
                organizationId = organizations.Embedded!.Organizations[0].Id,
                baseLanguageTag = Fields.BaseLanguage,
                languages = languages.Select(Describe),
                icuPlaceholders = false,
            }
        );
        await SendAsync(
            client,
            HttpMethod.Put,
            $"v2/projects/{project.Id}",
            new
            {
                Name,
                baseLanguageId = project.BaseLanguage!.Id,
                useNamespaces = true,
                icuPlaceholders = false,
            }
        );
        Console.WriteLine($"Created the project {Name}");
        return project;
    }

    private static object Describe(string language)
    {
        var culture = CultureInfo.GetCultureInfo(language);
        return new
        {
            tag = language,
            name = culture.EnglishName,
            originalName = culture.NativeName,
        };
    }

    private static async Task<T> SendAsync<T>(HttpClient client, HttpMethod method, string path, object? body = null)
    {
        using var response = await SendAsync(client, method, path, body);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        object? body = null
    )
    {
        using var request = new HttpRequestMessage(method, path);
        request.Content = body == null ? null : JsonContent.Create(body);
        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request);
        }
        catch (HttpRequestException ex)
        {
            throw new ToolException(
                $"Tolgee can't be reached at {client.BaseAddress} ({ex.Message}). Start the AppHost's \"tolgee\" resource."
            );
        }

        return response.IsSuccessStatusCode
            ? response
            : throw new ToolException(
                $"{method} {path}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}"
            );
    }

    private sealed record ProjectList([property: JsonPropertyName("_embedded")] ProjectList.Items? Embedded)
    {
        public sealed record Items(List<Project> Projects);
    }

    private sealed record Project(long Id, string Name, Language? BaseLanguage);

    private sealed record OrganizationList([property: JsonPropertyName("_embedded")] OrganizationList.Items? Embedded)
    {
        public sealed record Items(List<Organization> Organizations);
    }

    private sealed record Organization(long Id);

    private sealed record LanguageList([property: JsonPropertyName("_embedded")] LanguageList.Items? Embedded)
    {
        public sealed record Items(List<Language> Languages);
    }

    private sealed record Language(long Id, string Tag);

    private sealed record KeyList([property: JsonPropertyName("_embedded")] KeyList.Items? Embedded, string? NextCursor)
    {
        public sealed record Items(List<Key> Keys);
    }

    private sealed record Key(
        long KeyId,
        string KeyName,
        string? KeyNamespace,
        string? KeyDescription,
        bool KeyIsPlural,
        Dictionary<string, Translation> Translations
    );

    private sealed record Translation(string? Text);

    private sealed record SavedKey(long KeyId);
}

internal static class Git
{
    /// <summary>
    /// Runs git and returns its output, or null if it fails, e.g. because a file doesn't exist in a revision.
    /// </summary>
    /// <param name="arguments">The arguments.</param>
    public static string? Run(params string[] arguments)
    {
        var info = new ProcessStartInfo("git", arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        using var process = Process.Start(info)!;
        // read, so that it can't fill up and block git
        _ = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0 ? output.Trim() : null;
    }
}
