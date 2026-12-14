using System.Text.Json;
using HuggingFaceRepositoryExplorer.Models;
namespace HuggingFaceRepositoryExplorer.Services;
public sealed class LocalArchiveCatalog
{
    private sealed class Entry { public string RepositoryId {get;set;}=""; public string Type {get;set;}="model"; public int Stars {get;set;} public string LastModified {get;set;}=""; public bool Archived {get;set;} }
    private static readonly JsonSerializerOptions Opt=new(){WriteIndented=true,PropertyNameCaseInsensitive=true};
    private static string Index(string root)=>Path.Combine(root,"Index","repositories.json");
    private static List<Entry> Load(string root){var p=Index(root);if(!File.Exists(p))return [];try{return JsonSerializer.Deserialize<List<Entry>>(File.ReadAllText(p),Opt)??[];}catch{return [];}}
    private static void Save(string root,List<Entry> data){var p=Index(root);Directory.CreateDirectory(Path.GetDirectoryName(p)!);File.WriteAllText(p,JsonSerializer.Serialize(data,Opt));}
    private static string TypeFolder(string type)=>type switch{"dataset"=>"datasets","space"=>"spaces",_=>"models"};
    private static string RepoPath(string root,string type,string id)=>Path.GetFullPath(Path.Combine(root,TypeFolder(type),id.Replace('/',Path.DirectorySeparatorChar)));
    public void Track(IEnumerable<HubRepository> repos,string type,string root){if(string.IsNullOrWhiteSpace(root))return;Directory.CreateDirectory(root);var all=Load(root);foreach(var r in repos){var e=all.FirstOrDefault(x=>x.Type==type&&x.RepositoryId==r.RepositoryId);if(e==null)all.Add(e=new(){Type=type,RepositoryId=r.RepositoryId});e.Stars=r.Likes;e.LastModified=r.LastModified??e.LastModified;}Save(root,all);}
    public void SaveDownloaded(string root,HubRepository r,string type){Track([r],type,root);var p=RepoPath(root,type,r.RepositoryId);Directory.CreateDirectory(p);File.WriteAllText(Path.Combine(p,".hfarchive.json"),JsonSerializer.Serialize(new Entry{Type=type,RepositoryId=r.RepositoryId,Stars=r.Likes,LastModified=r.LastModified??""},Opt));}
    public List<LocalRepositoryRecord> GetRecords(string root)
    {
        var all=Load(root);
        if(!Directory.Exists(root))return [];
        foreach(var type in new[]{"model","dataset","space"})
        {
            var baseDir=Path.Combine(root,TypeFolder(type));if(!Directory.Exists(baseDir))continue;
            foreach(var ownerDir in Directory.EnumerateDirectories(baseDir))
            foreach(var repoDir in Directory.EnumerateDirectories(ownerDir))
            {
                var id=Path.GetFileName(ownerDir)+"/"+Path.GetFileName(repoDir);
                if(!all.Any(x=>x.Type==type&&x.RepositoryId.Equals(id,StringComparison.OrdinalIgnoreCase)))
                {
                    var marker=Path.Combine(repoDir,".hfarchive.json");Entry? metadata=null;
                    try{if(File.Exists(marker))metadata=JsonSerializer.Deserialize<Entry>(File.ReadAllText(marker),Opt);}catch{}
                    all.Add(metadata??new Entry{Type=type,RepositoryId=id});
                }
            }
        }
        all=all.Where(e=>Directory.Exists(RepoPath(root,e.Type,e.RepositoryId))).ToList();
        var rows=new List<LocalRepositoryRecord>();
        foreach(var e in all.OrderBy(x=>x.Type).ThenBy(x=>x.RepositoryId,StringComparer.OrdinalIgnoreCase))
        {
            var p=RepoPath(root,e.Type,e.RepositoryId);bool folder=Directory.Exists(p);
            var files=folder?Directory.EnumerateFiles(p,"*",SearchOption.AllDirectories).Where(f=>!f.EndsWith(".hfarchive.json",StringComparison.OrdinalIgnoreCase)&&!f.EndsWith("repo-info.json",StringComparison.OrdinalIgnoreCase)).ToList():[];
            bool available=files.Count>0;
            var marker=Path.Combine(p,".hfarchive.json");
            if(File.Exists(marker)){try{var m=JsonSerializer.Deserialize<Entry>(File.ReadAllText(marker),Opt);if(m!=null){e.Stars=m.Stars;e.LastModified=m.LastModified;e.Archived=m.Archived;}}catch{}}
            DateTime latest=DateTime.MinValue;foreach(var f in files){try{var t=File.GetLastWriteTime(f);if(t>latest)latest=t;}catch{}}
            var last=latest!=DateTime.MinValue?latest.ToString("yyyy-MM-dd HH:mm"):DateTime.TryParse(e.LastModified,out var hubDate)?hubDate.ToLocalTime().ToString("yyyy-MM-dd HH:mm"):"—";
            rows.Add(new(){Number=rows.Count+1,RepositoryId=e.RepositoryId,Availability=available?"Available":"Missing",Language=available?Language(p):"Unknown",Stars=e.Stars,Status=!available?"Missing":e.Archived?"Archived":"Downloaded",LastUpdated=last,Type=e.Type,LastModifiedRaw=e.LastModified,LocalPath=p});
        }
        Save(root,all);return rows;
    }
    public void SetArchived(string root,LocalRepositoryRecord r,bool value){var p=Path.Combine(r.LocalPath,".hfarchive.json");var e=File.Exists(p)?JsonSerializer.Deserialize<Entry>(File.ReadAllText(p),Opt)??new Entry():new Entry{RepositoryId=r.RepositoryId,Type=r.Type,Stars=r.Stars,LastModified=r.LastModifiedRaw};e.Archived=value;File.WriteAllText(p,JsonSerializer.Serialize(e,Opt));var all=Load(root);var x=all.FirstOrDefault(z=>z.Type==r.Type&&z.RepositoryId==r.RepositoryId);if(x!=null)x.Archived=value;Save(root,all);}
    public string CreateLogFile(string root,string repo,string type){var dir=Path.Combine(root,"Log");Directory.CreateDirectory(dir);var stamp=DateTime.Now.ToString("yyyyMMdd_HHmmss");int n=1;string p;do{p=Path.Combine(dir,$"{stamp}_{n++:000}.log");}while(File.Exists(p));File.WriteAllText(p,$"Repository: {repo}{Environment.NewLine}Type: {type}{Environment.NewLine}Started: {DateTime.Now:O}{Environment.NewLine}");return p;}
    public void WriteLog(string path,string message){if(!string.IsNullOrEmpty(path))File.AppendAllText(path,$"[{DateTime.Now:O}] {message}{Environment.NewLine}");}
    private static string Language(string root){var map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){{".py","Python"},{".js","JavaScript"},{".jsx","JavaScript"},{".ts","TypeScript"},{".tsx","TypeScript"},{".cs","C#"},{".cpp","C++"},{".c","C"},{".java","Java"},{".go","Go"},{".rs","Rust"},{".rb","Ruby"},{".php","PHP"},{".swift","Swift"},{".kt","Kotlin"},{".ipynb","Jupyter Notebook"},{".sh","Shell"},{".ps1","PowerShell"},{".sql","SQL"}};var counts=new Dictionary<string,int>();try{foreach(var f in Directory.EnumerateFiles(root,"*",SearchOption.AllDirectories)){if(map.TryGetValue(Path.GetExtension(f),out var lang))counts[lang]=counts.GetValueOrDefault(lang)+1;}}catch{}return counts.OrderByDescending(x=>x.Value).Select(x=>x.Key).FirstOrDefault()??"No source detected";}
}