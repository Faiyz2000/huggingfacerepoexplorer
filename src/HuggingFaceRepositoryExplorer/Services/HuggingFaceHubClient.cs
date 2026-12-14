using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using HuggingFaceRepositoryExplorer.Models;
namespace HuggingFaceRepositoryExplorer.Services;
public sealed class HuggingFaceHubClient : IDisposable
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(30) };
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    public HuggingFaceHubClient() => _http.DefaultRequestHeaders.UserAgent.ParseAdd("HuggingFaceRepositoryExplorer/1.0");
    public void SetToken(string? token) => _http.DefaultRequestHeaders.Authorization =
        string.IsNullOrWhiteSpace(token) ? null : new AuthenticationHeaderValue("Bearer", token.Trim());

    public async Task<IReadOnlyList<HubRepository>> SearchAsync(string type, string query, int limit, CancellationToken ct)
    {
        string endpoint = Endpoint(type);
        string url = $"https://huggingface.co/api/{endpoint}?search={Uri.EscapeDataString(query)}&limit={limit}&sort=downloads&direction=-1";
        using var response = await _http.GetAsync(url, ct);
        await EnsureSuccess(response);
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        return await JsonSerializer.DeserializeAsync<List<HubRepository>>(stream, JsonOptions, ct) ?? [];
    }

    public async Task<IReadOnlyList<HubFile>> GetFilesAsync(string type, string repoId, string revision, CancellationToken ct)
    {
        string url = $"https://huggingface.co/api/{Endpoint(type)}/{EscapeRepo(repoId)}/tree/{Uri.EscapeDataString(revision)}?recursive=true&expand=true";
        using var response = await _http.GetAsync(url, ct);
        await EnsureSuccess(response);
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        return await JsonSerializer.DeserializeAsync<List<HubFile>>(stream, JsonOptions, ct) ?? [];
    }

    public async Task DownloadRepositoryAsync(string type, string repoId, string revision, string archiveRoot,
        IProgress<(int Current, int Total, string File)> progress, CancellationToken ct)
    {
        var files = (await GetFilesAsync(type, repoId, revision, ct)).Where(f => f.Type == "file" && !string.IsNullOrWhiteSpace(f.Path)).ToList();
        if (files.Count == 0) throw new InvalidOperationException("The Hub returned no downloadable files.");
        string repoRoot = Path.GetFullPath(Path.Combine(archiveRoot, Endpoint(type), repoId.Replace('/', Path.DirectorySeparatorChar)));
        Directory.CreateDirectory(repoRoot);
        for (int i = 0; i < files.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            HubFile file = files[i];
            string destination = Path.GetFullPath(Path.Combine(repoRoot, file.Path.Replace('/', Path.DirectorySeparatorChar)));
            string prefix = repoRoot.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!destination.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The Hub returned an unsafe repository file path: " + file.Path);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            string downloadPrefix = type switch { "dataset" => "datasets/", "space" => "spaces/", _ => "" };
            string url = $"https://huggingface.co/{downloadPrefix}{EscapeRepo(repoId)}/resolve/{Uri.EscapeDataString(revision)}/{EscapePath(file.Path)}";
            using var response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            await EnsureSuccess(response);
            await using var input = await response.Content.ReadAsStreamAsync(ct);
            await using var output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None, 131072, true);
            await input.CopyToAsync(output, ct);
            progress.Report((i + 1, files.Count, file.Path));
        }
    }

    private static string Endpoint(string type) => type switch { "dataset" => "datasets", "space" => "spaces", _ => "models" };
    private static string EscapeRepo(string id) => string.Join("/", id.Split('/').Select(Uri.EscapeDataString));
    private static string EscapePath(string path) => string.Join("/", path.Split('/').Select(Uri.EscapeDataString));
    private static async Task EnsureSuccess(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode) return;
        string body = await response.Content.ReadAsStringAsync();
        string detail = string.IsNullOrWhiteSpace(body) ? response.ReasonPhrase ?? "Hub request failed" : body;
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new HttpRequestException("Access denied. For gated/private repositories, supply a token with permission. " + detail, null, response.StatusCode);
        throw new HttpRequestException($"Hugging Face Hub returned {(int)response.StatusCode}: {detail}", null, response.StatusCode);
    }
    public void Dispose() => _http.Dispose();
}