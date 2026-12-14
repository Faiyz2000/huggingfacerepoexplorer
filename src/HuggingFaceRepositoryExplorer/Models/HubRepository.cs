using System.Text.Json.Serialization;
namespace HuggingFaceRepositoryExplorer.Models;
public sealed class HubRepository
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("modelId")] public string? ModelId { get; set; }
    [JsonPropertyName("downloads")] public long Downloads { get; set; }
    [JsonPropertyName("likes")] public int Likes { get; set; }
    [JsonPropertyName("pipeline_tag")] public string? PipelineTag { get; set; }
    [JsonPropertyName("tags")] public List<string> Tags { get; set; } = [];
    public string RepositoryId => string.IsNullOrWhiteSpace(ModelId) ? Id : ModelId;
}
public sealed class HubFile
{
    [JsonPropertyName("path")] public string Path { get; set; } = "";
    [JsonPropertyName("type")] public string Type { get; set; } = "file";
    [JsonPropertyName("size")] public long? Size { get; set; }
    public string SizeLabel => Size is null ? "—" : FormatSize(Size.Value);
    private static string FormatSize(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes; int unit = 0;
        while (value >= 1024 && unit < units.Length - 1) { value /= 1024; unit++; }
        return $"{value:0.##} {units[unit]}";
    }
}