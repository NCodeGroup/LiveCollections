// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace NCode.LiveCollections.Site.Tests;

public sealed partial class SitePagesTests
{
    private const string SolutionFileName = "NCode.LiveCollections.slnx";

    /// <summary>
    /// The tag that opens the home page's "Find your situation" list, which links every guide.
    /// </summary>
    private const string SituationsStart = "<Situations>";

    /// <summary>
    /// The tag that closes the home page's "Find your situation" list.
    /// </summary>
    private const string SituationsEnd = "</Situations>";

    private static readonly string BeginMarker = "// begin-" + "snippet: ";

    [GeneratedRegex(@"snippet=([A-Za-z0-9][A-Za-z0-9_.-]*)")]
    private static partial Regex SnippetKeyRegex();

    [GeneratedRegex(@"\]\((/[^)\s]*)\)")]
    private static partial Regex MarkdownLinkRegex();

    [GeneratedRegex("href=\"(/[^\"]*)\"")]
    private static partial Regex HrefRegex();

    [GeneratedRegex(@"link:[ \t]*(/\S*)")]
    private static partial Regex FrontmatterLinkRegex();

    [Fact]
    public void Pages_WhenSearched_AreFound()
    {
        var root = RepositoryRoot();

        var pages = PageFiles(root);

        Assert.NotEmpty(pages);
    }

    [Fact]
    public void Samples_WhenSearched_AreFound()
    {
        var root = RepositoryRoot();

        var keys = DefinedKeys(root);

        Assert.NotEmpty(keys);
    }

    [Fact]
    public void Pages_WhenTheyIncludeASample_NameARegionOfThisProject()
    {
        var root = RepositoryRoot();
        var defined = DefinedKeys(root);
        var failures = new List<string>();

        foreach (var page in PageFiles(root))
        {
            var text = File.ReadAllText(page);
            var keys = SnippetKeyRegex().Matches(text).Select(match => match.Groups[1].Value);

            foreach (var key in keys)
            {
                if (!defined.Contains(key))
                {
                    failures.Add($"{RelativePath(root, page)} names the sample '{key}', which no region of the site tests defines.");
                }
            }
        }

        var message = string.Join(Environment.NewLine, failures);
        Assert.True(failures.Count == 0, message);
    }

    [Fact]
    public void Samples_WhenDefined_AreShownOnAPage()
    {
        var root = RepositoryRoot();
        var used = PageFiles(root)
            .SelectMany(SnippetKeysOf)
            .ToHashSet(StringComparer.Ordinal);

        var failures = DefinedKeys(root)
            .Where(key => !used.Contains(key))
            .Select(key => $"The sample '{key}' is defined but no page shows it.")
            .ToList();

        var message = string.Join(Environment.NewLine, failures);
        Assert.True(failures.Count == 0, message);
    }

    [Fact]
    public void Guides_WhenWritten_HaveAPitfallsSection()
    {
        var root = RepositoryRoot();
        var guides = Path.Combine(root, "docs", "site", "guides");
        var failures = new List<string>();

        if (Directory.Exists(guides))
        {
            foreach (var guide in Directory.EnumerateFiles(guides, "*.mdx", SearchOption.TopDirectoryOnly))
            {
                var lines = File.ReadAllLines(guide);

                if (!lines.Contains("## Pitfalls", StringComparer.Ordinal))
                {
                    failures.Add($"{RelativePath(root, guide)} has no '## Pitfalls' heading.");
                }

                if (!lines.Contains("<Pitfalls>", StringComparer.Ordinal))
                {
                    failures.Add($"{RelativePath(root, guide)} has no '<Pitfalls>' block.");
                }
            }
        }

        var message = string.Join(Environment.NewLine, failures);
        Assert.True(failures.Count == 0, message);
    }

    [Fact]
    public void HomePage_WhenWritten_ListsEveryGuideUnderFindYourSituation()
    {
        var root = RepositoryRoot();
        var homePath = Path.Combine(root, "docs", "site", "index.mdx");
        var home = File.ReadAllText(homePath);
        var start = home.IndexOf(SituationsStart, StringComparison.Ordinal);
        var end = home.IndexOf(SituationsEnd, StringComparison.Ordinal);
        var guidesFolder = Path.Combine(root, "docs", "site", "guides");
        var guides = Directory
            .EnumerateFiles(guidesFolder, "*.mdx", SearchOption.TopDirectoryOnly)
            .Order(StringComparer.Ordinal)
            .ToList();
        var failures = new List<string>();

        Assert.NotEmpty(guides);
        Assert.True(start >= 0 && end > start, $"docs/site/index.mdx has no {SituationsStart} block closed by {SituationsEnd}.");

        var situations = home[start..end];

        foreach (var guide in guides)
        {
            var name = Path.GetFileNameWithoutExtension(guide);
            var relative = RelativePath(root, guide);

            if (!situations.Contains($"](/guides/{name}/)", StringComparison.Ordinal))
            {
                failures.Add($"docs/site/index.mdx lists no situation for {relative}: add a link to /guides/{name}/ inside {SituationsStart}.");
            }
        }

        var message = string.Join(Environment.NewLine, failures);
        Assert.True(failures.Count == 0, message);
    }

    [Fact]
    public void Pages_WhenTheyLinkWithinTheSite_LinkAnExistingPage()
    {
        var root = RepositoryRoot();
        var siteRoot = Path.Combine(root, "docs", "site");
        var failures = new List<string>();

        foreach (var page in PageFiles(root))
        {
            var text = File.ReadAllText(page);
            var markdownLinks = MarkdownLinkRegex().Matches(text);
            var hrefs = HrefRegex().Matches(text);
            var frontmatterLinks = FrontmatterLinkRegex().Matches(text);
            var targets = markdownLinks
                .Concat(hrefs)
                .Concat(frontmatterLinks)
                .Select(match => match.Groups[1].Value);

            foreach (var target in targets)
            {
                var hashIndex = target.IndexOf('#', StringComparison.Ordinal);
                var path = hashIndex < 0 ? target : target[..hashIndex];

                if (!path.EndsWith('/'))
                {
                    failures.Add($"{RelativePath(root, page)} links '{target}', which does not end with '/'.");
                    continue;
                }

                // The toolchain generates these pages and its build validates their links.
                if (path.StartsWith("/reference/api/", StringComparison.Ordinal))
                {
                    continue;
                }

                var relative = path.Trim('/');
                var rootIndex = Path.Combine(siteRoot, "index.mdx");
                var pageFile = Path.Combine(siteRoot, relative + ".mdx");
                var pageIndex = Path.Combine(siteRoot, relative, "index.mdx");
                var exists = relative.Length == 0
                    ? File.Exists(rootIndex)
                    : File.Exists(pageFile) || File.Exists(pageIndex);

                if (!exists)
                {
                    failures.Add($"{RelativePath(root, page)} links '{target}', which names no page.");
                }
            }
        }

        var message = string.Join(Environment.NewLine, failures);
        Assert.True(failures.Count == 0, message);
    }

    [Fact]
    public void DataSources_WhenWritten_LinkAnExistingGuideAndNameThePublicApi()
    {
        var root = RepositoryRoot();
        var siteRoot = Path.Combine(root, "docs", "site");
        var dataPath = Path.Combine(siteRoot, "_components", "data", "data-sources.json");
        var dataText = File.ReadAllText(dataPath);
        var data = JsonNode.Parse(dataText);
        var outcomes = data?["outcomes"]?.AsArray();
        var publicApi = PublicApiLines(root);
        var failures = new List<string>();

        Assert.NotNull(outcomes);
        Assert.NotEmpty(outcomes);
        Assert.NotEmpty(publicApi);

        foreach (var outcome in outcomes)
        {
            var id = outcome?["id"]?.GetValue<string>() ?? string.Empty;
            var guide = outcome?["guide"]?.GetValue<string>() ?? string.Empty;
            var name = outcome?["name"]?.GetValue<string>() ?? string.Empty;
            var member = name.Replace("`", string.Empty, StringComparison.Ordinal);
            var hashIndex = guide.IndexOf('#', StringComparison.Ordinal);
            var path = hashIndex < 0 ? guide : guide[..hashIndex];
            var fragment = hashIndex < 0 ? string.Empty : guide[(hashIndex + 1)..];
            var relative = path.Trim('/');
            var guideFile = Path.Combine(siteRoot, relative + ".mdx");

            if (!path.StartsWith("/guides/", StringComparison.Ordinal) || !File.Exists(guideFile))
            {
                failures.Add($"data-sources.json: outcome {id} links '{guide}', which names no page under docs/site/guides/.");
            }
            else if (fragment.Length > 0)
            {
                var slugs = HeadingSlugs(guideFile);

                if (!slugs.Contains(fragment))
                {
                    failures.Add($"data-sources.json: outcome {id} links '{guide}', whose page has no heading #{fragment}.");
                }
            }

            var callSuffix = $".{member}(";
            var genericSuffix = $".{member}<";
            var named = publicApi.Any(line =>
                line.Contains(callSuffix, StringComparison.Ordinal) || line.Contains(genericSuffix, StringComparison.Ordinal));

            if (member.Length == 0 || !named)
            {
                failures.Add($"data-sources.json: outcome {id} names '{name}', which no line of the public API declares.");
            }
        }

        var message = string.Join(Environment.NewLine, failures);
        Assert.True(failures.Count == 0, message);
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var solutionFile = Path.Combine(directory.FullName, SolutionFileName);
            if (File.Exists(solutionFile))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException($"No folder above '{AppContext.BaseDirectory}' holds {SolutionFileName}.");
    }

    private static IEnumerable<string> SnippetKeysOf(string page)
    {
        var text = File.ReadAllText(page);
        return SnippetKeyRegex().Matches(text).Select(match => match.Groups[1].Value);
    }

    private static string RelativePath(string root, string path) =>
        Path.GetRelativePath(root, path).Replace('\\', '/');

    /// <summary>
    /// Returns the lines of every package's PublicAPI.Shipped.txt and PublicAPI.Unshipped.txt under src/, without
    /// empty lines, comment lines and the lines an Unshipped file marks *REMOVED*.
    /// </summary>
    /// <returns>The lines, in file order.</returns>
    private static List<string> PublicApiLines(string root)
    {
        var sourceRoot = Path.Combine(root, "src");
        var lines = new List<string>();

        foreach (var file in Directory.EnumerateFiles(sourceRoot, "PublicAPI.*.txt", SearchOption.AllDirectories))
        {
            var fileLines = File.ReadAllLines(file);
            var apiLines = fileLines.Where(line => line.Length > 0 && !line.StartsWith('#') && !line.StartsWith("*REMOVED*", StringComparison.Ordinal));
            lines.AddRange(apiLines);
        }

        return lines;
    }

    /// <summary>
    /// Returns the anchors of a page's headings as the site writes them: each heading's text in lower case, without
    /// any character but letters, digits, spaces and hyphens, and with each space written as a hyphen.
    /// </summary>
    /// <returns>The anchors, compared ordinally.</returns>
    private static HashSet<string> HeadingSlugs(string page)
    {
        var slugs = new HashSet<string>(StringComparer.Ordinal);

        foreach (var line in File.ReadAllLines(page))
        {
            if (!line.StartsWith('#'))
            {
                continue;
            }

            var text = line.TrimStart('#').Trim();
            var kept = text
                .Where(character => char.IsLetterOrDigit(character) || character is ' ' or '-')
                .Select(char.ToLowerInvariant)
                .ToArray();
            var slug = new string(kept).Replace(' ', '-');
            slugs.Add(slug);
        }

        return slugs;
    }

    private static List<string> PageFiles(string root)
    {
        var siteRoot = Path.Combine(root, "docs", "site");

        return Directory.Exists(siteRoot)
            ? Directory.EnumerateFiles(siteRoot, "*.mdx", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToList()
            : [];
    }

    private static HashSet<string> DefinedKeys(string root)
    {
        var projectRoot = Path.Combine(root, "tests", "NCode.LiveCollections.Site.Tests");
        var keys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var file in Directory.EnumerateFiles(projectRoot, "*.cs", SearchOption.AllDirectories))
        {
            var segments = Path.GetRelativePath(projectRoot, file).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (segments.Any(segment => segment is "bin" or "obj"))
            {
                continue;
            }

            foreach (var line in File.ReadAllLines(file))
            {
                var trimmed = line.Trim();
                if (trimmed.StartsWith(BeginMarker, StringComparison.Ordinal))
                {
                    var key = trimmed[BeginMarker.Length..].Trim();
                    keys.Add(key);
                }
            }
        }

        return keys;
    }
}
