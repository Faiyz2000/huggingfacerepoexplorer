using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Markdig;

namespace HuggingFaceRepositoryExplorer.Services;

public static class OfflineModelCardBuilder
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(3) };
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UseAdvancedExtensions().Build();
    private static readonly Regex ImagePattern = new(@"!\[(?<alt>[^\]]*)\]\((?<url><[^>]+>|[^)\s]+)(?<tail>[^)]*)\)", RegexOptions.Compiled);

    public static async Task<string> BuildOfflineReplicaAsync(string markdown, string outputDirectory, string repositoryId, string type, string revision, string? token, CancellationToken ct)
    {
        Directory.CreateDirectory(outputDirectory);
        string assetsDirectory = Path.Combine(outputDirectory, "ModelCardAssets");
        Directory.CreateDirectory(assetsDirectory);
        string prefix = type switch { "dataset" => "datasets/", "space" => "spaces/", _ => "" };
        string baseUrl = $"https://huggingface.co/{prefix}{string.Join("/", repositoryId.Split('/').Select(Uri.EscapeDataString))}/resolve/{Uri.EscapeDataString(revision)}/";
        var replacements = new Dictionary<string, string>(StringComparer.Ordinal);
        string sourceMarkdown = markdown ?? "";
        var output = new StringBuilder(sourceMarkdown.Length);
        int cursor = 0;
        foreach (Match match in ImagePattern.Matches(sourceMarkdown))
        {
            output.Append(sourceMarkdown, cursor, match.Index - cursor);
            string rawUrl = match.Groups["url"].Value.Trim('<', '>');
            string localReference = rawUrl;
            if (!string.IsNullOrWhiteSpace(rawUrl) && !rawUrl.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                if (!replacements.TryGetValue(rawUrl, out var cachedReference))
                {
                    try
                    {
                        var uri = Uri.TryCreate(rawUrl, UriKind.Absolute, out var absolute) ? absolute : new Uri(new Uri(baseUrl), rawUrl);
                        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
                        if (!string.IsNullOrWhiteSpace(token) && (uri.Host.Equals("huggingface.co", StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith(".huggingface.co", StringComparison.OrdinalIgnoreCase))) request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token.Trim());
                        using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
                        response.EnsureSuccessStatusCode();
                        var bytes = await response.Content.ReadAsByteArrayAsync(ct);
                        string extension = Path.GetExtension(uri.AbsolutePath);
                        if (string.IsNullOrWhiteSpace(extension) || extension.Length > 8) extension = ".img";
                        string name = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawUrl))).ToLowerInvariant()[..20] + extension;
                        await File.WriteAllBytesAsync(Path.Combine(assetsDirectory, name), bytes, ct);
                        localReference = "ModelCardAssets/" + name;
                    }
                    catch { localReference = rawUrl; }
                    replacements[rawUrl] = localReference;
                }
                else
                {
                    localReference = cachedReference;
                }
            }
            output.Append("![").Append(match.Groups["alt"].Value).Append("](").Append(localReference).Append(match.Groups["tail"].Value).Append(')');
            cursor = match.Index + match.Length;
        }
        output.Append(sourceMarkdown, cursor, sourceMarkdown.Length - cursor);
        string localizedMarkdown = output.ToString();
        string rendered = Markdown.ToHtml(localizedMarkdown, Pipeline);
        string safeTitle = System.Net.WebUtility.HtmlEncode(repositoryId);
        string html = $$"""
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>{{safeTitle}} — Hugging Face Model Card</title>
<style>
:root{color-scheme:light dark}*{box-sizing:border-box}body{margin:0;background:#111827;color:#e5e7eb;font:15px/1.65 "Segoe UI",Arial,sans-serif}
header{position:sticky;top:0;background:#1f2937;border-bottom:1px solid #4b5563;padding:12px 24px;color:#facc15;font-weight:600;z-index:2}
main{max-width:1120px;margin:24px auto;padding:28px 42px;background:#1f2937;border:1px solid #374151;border-radius:10px;overflow-wrap:anywhere}
h1,h2,h3,h4{color:#f9fafb;line-height:1.3;margin-top:1.5em}h1{margin-top:0}a{color:#60a5fa}img{max-width:100%;height:auto;border-radius:5px}
pre{overflow:auto;background:#0b1220;padding:16px;border-radius:7px;border:1px solid #374151}code{font-family:Consolas,monospace} :not(pre)>code{background:#374151;padding:2px 5px;border-radius:4px}
table{border-collapse:collapse;display:block;overflow-x:auto}th,td{border:1px solid #4b5563;padding:8px 12px}blockquote{border-left:4px solid #6b7280;margin-left:0;padding:4px 16px;color:#d1d5db}
hr{border:0;border-top:1px solid #4b5563;margin:28px 0}details{border:1px solid #4b5563;padding:10px;border-radius:6px}
</style>
</head>
<body><header>{{safeTitle}} — Offline Model Card</header><main>{{rendered}}</main></body>
</html>
""";
        string htmlPath = Path.Combine(outputDirectory, "ModelCard.html");
        await File.WriteAllTextAsync(htmlPath, html, new UTF8Encoding(false), ct);
        return htmlPath;
    }
}
