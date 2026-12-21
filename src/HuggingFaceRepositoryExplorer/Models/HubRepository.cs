using System.Text.Json.Serialization;
namespace HuggingFaceRepositoryExplorer.Models;
public sealed class HubRepository
{
 [JsonPropertyName("id")] public string Id {get;set;}="";
 [JsonPropertyName("modelId")] public string? ModelId {get;set;}
 [JsonPropertyName("downloads")] public long Downloads {get;set;}
 [JsonPropertyName("likes")] public int Likes {get;set;}
 [JsonPropertyName("usedStorage")] public long? UsedStorage {get;set;}
 public string RepoSizeLabel=>UsedStorage is null?"—":FormatSize(UsedStorage.Value);
 private static string FormatSize(long bytes){string[] u=["B","KiB","MiB","GiB","TiB"];double v=bytes;int i=0;while(v>=1024&&i<u.Length-1){v/=1024;i++;}return $"{v:0.##} {u[i]}";}
 [JsonPropertyName("pipeline_tag")] public string? PipelineTag {get;set;}
 [JsonPropertyName("tags")] public List<string> Tags {get;set;}=[];
 [JsonPropertyName("lastModified")] public string? LastModified {get;set;}
 [JsonIgnore] public string DownloadedLocally {get;set;}="No";
 public string RepositoryId=>string.IsNullOrWhiteSpace(ModelId)?Id:ModelId;
 public string LastModifiedLabel=>DateTime.TryParse(LastModified,out var d)?d.ToLocalTime().ToString("yyyy-MM-dd HH:mm"):"—";
}
public sealed class HubFile
{
 [JsonPropertyName("path")] public string Path {get;set;}="";
 [JsonPropertyName("type")] public string Type {get;set;}="file";
 [JsonPropertyName("size")] public long? Size {get;set;}
 public string SizeLabel=>Size is null?"—":FormatSize(Size.Value);
 private static string FormatSize(long bytes){string[] u=["B","KiB","MiB","GiB","TiB"];double v=bytes;int i=0;while(v>=1024&&i<u.Length-1){v/=1024;i++;}return $"{v:0.##} {u[i]}";}
}
public sealed class LocalRepositoryRecord
{
 public int Number {get;set;}
 public string RepositoryId {get;set;}="";
 public string Availability {get;set;}="Missing";
 public string Language {get;set;}="Unknown";
 public int Stars {get;set;}
 public string Status {get;set;}="Missing";
 public string LastUpdated {get;set;}="—";
 public long RepoSizeBytes {get;set;}
 public string RepoSizeLabel=>FormatSize(RepoSizeBytes);
 private static string FormatSize(long bytes){string[] u=["B","KiB","MiB","GiB","TiB"];double v=bytes;int i=0;while(v>=1024&&i<u.Length-1){v/=1024;i++;}return $"{v:0.##} {u[i]}";}
 public string Type {get;set;}="model";
 public string PipelineTag {get;set;}="—";
 public string LastModifiedRaw {get;set;}="";
 public string LocalPath {get;set;}="";
}