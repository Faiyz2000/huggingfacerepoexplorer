using System.Net;
using System.Net.Http.Headers;
using System.Diagnostics;
using System.Text.Json;
using HuggingFaceRepositoryExplorer.Models;
namespace HuggingFaceRepositoryExplorer.Services;
public sealed record DownloadProgress(int FileNumber,int FileCount,string CurrentFile,long FileBytesReceived,long FileBytesTotal,long TotalBytesReceived,long TotalBytes,TimeSpan? EstimatedRemaining,TimeSpan? FileEstimatedRemaining)
{
 public double Fraction=>TotalBytes>0?Math.Clamp((double)TotalBytesReceived/TotalBytes,0,1):FileCount>0?(double)FileNumber/FileCount:0;
 public double Percent=>Fraction*100;
}
public sealed class HuggingFaceHubClient:IDisposable
{
 private readonly HttpClient _http=new(){Timeout=TimeSpan.FromMinutes(30)};
 private static readonly JsonSerializerOptions JsonOptions=new(){PropertyNameCaseInsensitive=true};
 public HuggingFaceHubClient()=>_http.DefaultRequestHeaders.UserAgent.ParseAdd("HuggingFaceRepositoryExplorer/1.1");
 public void SetToken(string? token)=>_http.DefaultRequestHeaders.Authorization=string.IsNullOrWhiteSpace(token)?null:new AuthenticationHeaderValue("Bearer",token.Trim());
 public async Task<IReadOnlyList<HubRepository>> SearchAsync(string type,string query,int limit,CancellationToken ct)
 {
  string url=$"https://huggingface.co/api/{Endpoint(type)}?search={Uri.EscapeDataString(query)}&limit={limit}&sort=downloads&direction=-1";
  using var response=await _http.GetAsync(url,ct);await EnsureSuccess(response);await using var stream=await response.Content.ReadAsStreamAsync(ct);
  var repositories=await JsonSerializer.DeserializeAsync<List<HubRepository>>(stream,JsonOptions,ct)??[];
  using var gate=new SemaphoreSlim(6);
  await Task.WhenAll(repositories.Select(async repository=>
  {
   await gate.WaitAsync(ct);
   try{repository.UsedStorage=await GetRepositorySizeAsync(type,repository.RepositoryId,"main",ct);}
   catch(OperationCanceledException){throw;}
   catch{repository.UsedStorage=null;}
   finally{gate.Release();}
  }));
  return repositories;
 }
 public async Task<string> GetRepositoryInfoJsonAsync(string type,string repoId,CancellationToken ct){string url=$"https://huggingface.co/api/{Endpoint(type)}/{EscapeRepo(repoId)}";using var response=await _http.GetAsync(url,ct);await EnsureSuccess(response);return await response.Content.ReadAsStringAsync(ct);}
 public async Task<string> GetModelCardAsync(string type,string repoId,string revision,CancellationToken ct)
 {
  string prefix=type switch{"dataset"=>"datasets/","space"=>"spaces/",_=>""};string url=$"https://huggingface.co/{prefix}{EscapeRepo(repoId)}/resolve/{Uri.EscapeDataString(revision)}/README.md";
  using var response=await _http.GetAsync(url,ct);if(response.StatusCode==HttpStatusCode.NotFound)return "";await EnsureSuccess(response);return await response.Content.ReadAsStringAsync(ct);
 }
 public async Task<HubRepository> GetRepositoryInfoAsync(string type,string repoId,CancellationToken ct){string url=$"https://huggingface.co/api/{Endpoint(type)}/{EscapeRepo(repoId)}?{SearchExpand(type).TrimStart('&')}";using var response=await _http.GetAsync(url,ct);await EnsureSuccess(response);await using var stream=await response.Content.ReadAsStreamAsync(ct);return await JsonSerializer.DeserializeAsync<HubRepository>(stream,JsonOptions,ct)??throw new InvalidDataException("The Hub returned empty repository metadata.");}
 public async Task<long> GetRepositorySizeAsync(string type,string repoId,string revision,CancellationToken ct){var files=await GetFilesAsync(type,repoId,revision,ct);return files.Where(f=>f.Type=="file").Sum(f=>Math.Max(0,f.Size??0));}
 public async Task<IReadOnlyList<HubFile>> GetFilesAsync(string type,string repoId,string revision,CancellationToken ct){string url=$"https://huggingface.co/api/{Endpoint(type)}/{EscapeRepo(repoId)}/tree/{Uri.EscapeDataString(revision)}?recursive=true&expand=true";using var response=await _http.GetAsync(url,ct);await EnsureSuccess(response);await using var stream=await response.Content.ReadAsStreamAsync(ct);return await JsonSerializer.DeserializeAsync<List<HubFile>>(stream,JsonOptions,ct)??[];}
 public async Task DownloadRepositoryAsync(string type,string repoId,string revision,string archiveRoot,IProgress<DownloadProgress> progress,CancellationToken ct)
 {
  var files=(await GetFilesAsync(type,repoId,revision,ct)).Where(f=>f.Type=="file"&&!string.IsNullOrWhiteSpace(f.Path)).ToList();if(files.Count==0)throw new InvalidOperationException("The Hub returned no downloadable files.");
  string repoRoot=Path.GetFullPath(Path.Combine(archiveRoot,Endpoint(type),repoId.Replace('/',Path.DirectorySeparatorChar)));Directory.CreateDirectory(repoRoot);
  long total=files.Sum(f=>Math.Max(0,f.Size??0)),received=0;var stopwatch=Stopwatch.StartNew();
  for(int i=0;i<files.Count;i++)
  {
   ct.ThrowIfCancellationRequested();var file=files[i];string dest=Path.GetFullPath(Path.Combine(repoRoot,file.Path.Replace('/',Path.DirectorySeparatorChar)));string prefix=repoRoot.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
   if(!dest.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Unsafe repository file path: "+file.Path);
   Directory.CreateDirectory(Path.GetDirectoryName(dest)!);string dp=type switch{"dataset"=>"datasets/","space"=>"spaces/",_=>""};
   string url=$"https://huggingface.co/{dp}{EscapeRepo(repoId)}/resolve/{Uri.EscapeDataString(revision)}/{EscapePath(file.Path)}";
   using var response=await _http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,ct);await EnsureSuccess(response);await using var input=await response.Content.ReadAsStreamAsync(ct);await using var output=new FileStream(dest,FileMode.Create,FileAccess.Write,FileShare.None,131072,true);
   long fileTotal=file.Size??response.Content.Headers.ContentLength??0,fileReceived=0;var fileStopwatch=Stopwatch.StartNew();byte[] buffer=new byte[131072];int read;progress.Report(new(i+1,files.Count,file.Path,0,fileTotal,received,total,EstimateRemaining(stopwatch,received,total),null));
   while((read=await input.ReadAsync(buffer,ct))>0){await output.WriteAsync(buffer.AsMemory(0,read),ct);fileReceived+=read;received+=read;progress.Report(new(i+1,files.Count,file.Path,fileReceived,fileTotal,received,total,EstimateRemaining(stopwatch,received,total),EstimateRemaining(fileStopwatch,fileReceived,fileTotal)));}
  }
  progress.Report(new(files.Count,files.Count,"Complete",total,total,received,total,TimeSpan.Zero,TimeSpan.Zero));
 }
 private static TimeSpan? EstimateRemaining(Stopwatch sw,long received,long total)=>received>0&&total>received?TimeSpan.FromSeconds(sw.Elapsed.TotalSeconds*(total-received)/received):null;
 private static string SearchExpand(string type)=>type switch{"space"=>"&expand[]=likes&expand[]=lastModified&expand[]=usedStorage","dataset"=>"&expand[]=downloads&expand[]=likes&expand[]=lastModified&expand[]=usedStorage",_=>"&expand[]=downloads&expand[]=likes&expand[]=pipeline_tag&expand[]=lastModified&expand[]=usedStorage"};
 private static string Endpoint(string type)=>type switch{"dataset"=>"datasets","space"=>"spaces",_=>"models"};
 private static string EscapeRepo(string id)=>string.Join("/",id.Split('/').Select(Uri.EscapeDataString));
 private static string EscapePath(string path)=>string.Join("/",path.Split('/').Select(Uri.EscapeDataString));
 private static async Task EnsureSuccess(HttpResponseMessage response){if(response.IsSuccessStatusCode)return;string body=await response.Content.ReadAsStringAsync();string detail=string.IsNullOrWhiteSpace(body)?response.ReasonPhrase??"Hub request failed":body;if(response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)throw new HttpRequestException("Access denied. For gated/private repositories, supply a token with permission. "+detail,null,response.StatusCode);throw new HttpRequestException($"Hugging Face Hub returned {(int)response.StatusCode}: {detail}",null,response.StatusCode);}
 public void Dispose()=>_http.Dispose();
}