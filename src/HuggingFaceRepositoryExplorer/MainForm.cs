using System.ComponentModel;
using HuggingFaceRepositoryExplorer.Models;
using HuggingFaceRepositoryExplorer.Services;
namespace HuggingFaceRepositoryExplorer;
public sealed class MainForm:Form
{
 private readonly HuggingFaceHubClient _hub=new();
 private readonly LocalArchiveCatalog _catalog=new();
 private readonly ComboBox _kind=new(); private readonly TextBox _query=new(),_token=new(),_archive=new();
 private readonly DataGridView _hubGrid=new(),_localGrid=new();
 private readonly Label _status=new(),_activity=new(); private readonly ProgressBar _progress=new();
 private SplitContainer? _workspaceSplit;
 private bool _splitInitialized;
 private readonly Button _search=new(),_download=new(),_downloadInfo=new(),_viewInfo=new(),_fontPlus=new(),_fontMinus=new(),_refresh=new(),_archiveToggle=new();
 private readonly System.Windows.Forms.Timer _progressTimer=new(){Interval=500};
 private readonly CancellationTokenSource _closing=new();
 private float _gridFontSize=9F; private DownloadProgress? _latest; private bool _downloading; private string _log="";
 private HubRepository? SelectedHub=>_hubGrid.CurrentRow?.DataBoundItem as HubRepository;
 private LocalRepositoryRecord? SelectedLocal=>_localGrid.CurrentRow?.DataBoundItem as LocalRepositoryRecord;
 private string Type=>_kind.SelectedIndex switch{1=>"dataset",2=>"space",_=>"model"};
 public MainForm()
 {
  Text="Hugging Face Repository Explorer";MinimumSize=new Size(1120,700);Size=new Size(1500,900);StartPosition=FormStartPosition.CenterScreen;
  BackColor=Color.FromArgb(17,24,39);ForeColor=Color.FromArgb(229,231,235);Font=new Font("Segoe UI",9.5F);BuildInterface();
  _progressTimer.Tick+=(_,_)=>RefreshProgress();Shown+=async(_,_)=>{InitializeWorkspaceSplit();InitializeOuterSplit();RefreshLocal();await SearchHubAsync();};
  FormClosed+=(_,_)=>{_progressTimer.Stop();_closing.Cancel();_hub.Dispose();_progressTimer.Dispose();};
 }
 private SplitContainer? _outerSplit;
 private bool _outerSplitInitialized;
 private void BuildInterface()
 {
  var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(10),BackColor=BackColor};
  root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,64));Controls.Add(root);
  _outerSplit=new SplitContainer{Dock=DockStyle.Fill,Orientation=Orientation.Horizontal,SplitterWidth=10,BorderStyle=BorderStyle.Fixed3D,BackColor=Color.FromArgb(107,114,128)};
  var headerFrame=new Panel{Dock=DockStyle.Fill,BorderStyle=BorderStyle.FixedSingle,BackColor=Color.FromArgb(31,41,55),Padding=new Padding(8)};
  _outerSplit.Panel1.Controls.Add(headerFrame);
  BuildHeader(headerFrame);
  var workspace=new SplitContainer{Dock=DockStyle.Fill,Orientation=Orientation.Vertical,SplitterWidth=10,BorderStyle=BorderStyle.Fixed3D,BackColor=Color.FromArgb(107,114,128)};
  _workspaceSplit=workspace;
  var leftFrame=new Panel{Dock=DockStyle.Fill,BorderStyle=BorderStyle.FixedSingle,BackColor=Color.FromArgb(17,24,39),Padding=new Padding(3)};
  var rightFrame=new Panel{Dock=DockStyle.Fill,BorderStyle=BorderStyle.FixedSingle,BackColor=Color.FromArgb(17,24,39),Padding=new Padding(3)};
  workspace.Panel1.Controls.Add(leftFrame);workspace.Panel2.Controls.Add(rightFrame);
  BuildHubPane(leftFrame);BuildLocalPane(rightFrame);
  _outerSplit.Panel2.Controls.Add(workspace);root.Controls.Add(_outerSplit,0,0);
  var footer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,Padding=new Padding(3)};
  footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,260));
  footer.RowStyles.Add(new RowStyle(SizeType.Absolute,28));footer.RowStyles.Add(new RowStyle(SizeType.Absolute,28));
  _status.Text="Ready — Hugging Face Hub";_status.ForeColor=Color.Silver;_status.TextAlign=ContentAlignment.MiddleLeft;
  _progress.Dock=DockStyle.Fill;_progress.Minimum=0;_progress.Maximum=1000;
  _activity.Text="Hub search results are shown on the left; actual local archive folders are shown on the right.";
  _activity.ForeColor=Color.FromArgb(156,163,175);_activity.TextAlign=ContentAlignment.MiddleLeft;
  footer.Controls.Add(_status,0,0);footer.Controls.Add(_progress,1,0);footer.Controls.Add(_activity,0,1);footer.SetColumnSpan(_activity,2);root.Controls.Add(footer,0,1);
 }
 private void BuildHeader(Control host)
 {
  var header=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,BackColor=Color.FromArgb(31,41,55)};
  header.RowStyles.Add(new RowStyle(SizeType.Absolute,42));header.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  var headingBar=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,BackColor=Color.FromArgb(31,41,55)};
  headingBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));headingBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,150));
  var heading=new Label{Text="HUGGING FACE  /  HUB EXPLORER     —     Discover. Inspect. Archive.",Dock=DockStyle.Fill,ForeColor=Color.FromArgb(250,204,21),Font=new Font("Segoe UI Semibold",15),TextAlign=ContentAlignment.MiddleLeft};
  var version=new Label{Text="Version "+(System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)??"1.0.4"),Dock=DockStyle.Fill,ForeColor=Color.FromArgb(156,163,175),Font=new Font("Segoe UI",9),TextAlign=ContentAlignment.MiddleRight};
  headingBar.Controls.Add(heading,0,0);headingBar.Controls.Add(version,1,0);header.Controls.Add(headingBar,0,0);
  var inputs=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=6,RowCount=2,Padding=new Padding(0,3,0,0)};
  inputs.RowStyles.Add(new RowStyle(SizeType.Percent,50));inputs.RowStyles.Add(new RowStyle(SizeType.Percent,50));
  inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,115));inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,115));inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,110));
  inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,145));inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,95));
  _kind.DropDownStyle=ComboBoxStyle.DropDownList;_kind.Items.AddRange(["Models","Datasets","Spaces"]);_kind.SelectedIndex=0;StyleInput(_kind);
  _query.Dock=DockStyle.Fill;_query.PlaceholderText="Enter search terms, owner/repository, or Hugging Face URL";StyleInput(_query);
  _search.Text="Search Hub";StyleButton(_search,Color.FromArgb(217,119,6));_search.Click+=async(_,_)=>await SearchHubAsync();
  _query.KeyDown+=async(_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;await SearchHubAsync();}};
  var tokenLabel=new Label{Text="HF token",Dock=DockStyle.Fill,ForeColor=Color.Silver,TextAlign=ContentAlignment.MiddleLeft};
  _token.Dock=DockStyle.Fill;_token.PasswordChar='●';StyleInput(_token);
  var pathLabel=new Label{Text="Archive folder",Dock=DockStyle.Fill,ForeColor=Color.Silver,TextAlign=ContentAlignment.MiddleLeft};
  _archive.Text=@"D:\HuggingfaceArchive";_archive.Dock=DockStyle.Fill;StyleInput(_archive);
  var browse=new Button{Text="Browse…"};StyleButton(browse,Color.FromArgb(75,85,99));
  browse.Click+=(_,_)=>{using var d=new FolderBrowserDialog{SelectedPath=_archive.Text};if(d.ShowDialog(this)==DialogResult.OK){_archive.Text=d.SelectedPath;RefreshLocal();}};
  inputs.Controls.Add(_kind,0,0);inputs.Controls.Add(_query,1,0);inputs.Controls.Add(_search,2,0);
  inputs.Controls.Add(tokenLabel,3,0);inputs.Controls.Add(_token,4,0);inputs.Controls.Add(pathLabel,0,1);
  inputs.Controls.Add(_archive,1,1);inputs.SetColumnSpan(_archive,4);inputs.Controls.Add(browse,5,1);
  header.Controls.Add(inputs,0,1);host.Controls.Add(header);
 }
 private void InitializeOuterSplit(){if(_outerSplitInitialized||_outerSplit is not{} s)return;_outerSplitInitialized=true;try{s.SplitterDistance=Math.Clamp(165,130,s.Height-400-s.SplitterWidth);s.Panel1MinSize=130;s.Panel2MinSize=400;}catch(InvalidOperationException){s.Panel1MinSize=0;s.Panel2MinSize=0;}}
 private void InitializeWorkspaceSplit(){if(_splitInitialized||_workspaceSplit is not{} s)return;_splitInitialized=true;try{s.SplitterDistance=Math.Clamp(s.Width/2,350,s.Width-350-s.SplitterWidth);s.Panel1MinSize=350;s.Panel2MinSize=350;}catch(InvalidOperationException){s.Panel1MinSize=0;s.Panel2MinSize=0;}}
 private void BuildHubPane(Control host)
 {
  var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,BackColor=Color.FromArgb(17,24,39),Padding=new Padding(3)};
  layout.RowStyles.Add(new RowStyle(SizeType.Absolute,34));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,43));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  var title=new Label{Text="HUGGING FACE REPOSITORY SEARCH",Dock=DockStyle.Fill,ForeColor=Color.FromArgb(250,204,21),Font=new Font("Segoe UI Semibold",10),TextAlign=ContentAlignment.MiddleLeft};layout.Controls.Add(title,0,0);
  var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true};
  _download.Text="Download repository";StyleButton(_download,Color.FromArgb(13,148,136));_download.Width=160;_download.Click+=async(_,_)=>await DownloadSelectedAsync();
  _downloadInfo.Text="Download repo info";StyleButton(_downloadInfo,Color.FromArgb(37,99,235));_downloadInfo.Width=145;_downloadInfo.Click+=async(_,_)=>await DownloadRepositoryInfoAsync();
  _viewInfo.Text="View repo info";StyleButton(_viewInfo,Color.FromArgb(75,85,99));_viewInfo.Width=125;_viewInfo.Click+=async(_,_)=>await ViewRepositoryInfoAsync();
  _fontPlus.Text="Font +";StyleButton(_fontPlus,Color.FromArgb(75,85,99));_fontPlus.Width=68;_fontPlus.Click+=(_,_)=>ChangeGridFont(.5F);
  _fontMinus.Text="Font −";StyleButton(_fontMinus,Color.FromArgb(75,85,99));_fontMinus.Width=68;_fontMinus.Click+=(_,_)=>ChangeGridFont(-.5F);
  bar.Controls.AddRange([_download,_downloadInfo,_viewInfo,_fontPlus,_fontMinus]);layout.Controls.Add(bar,0,1);
  ConfigureGrid(_hubGrid);_hubGrid.CellDoubleClick+=async(_,e)=>{if(e.RowIndex>=0)await OpenHubRepositoryDetailsAsync();};AddColumn(_hubGrid,"RepositoryId","REPOSITORY / OWNER",260);AddColumn(_hubGrid,"Downloads","DOWNLOADS",85);AddColumn(_hubGrid,"Likes","STARS",65);AddColumn(_hubGrid,"PipelineTag","TASK",130);AddColumn(_hubGrid,"LastModifiedLabel","LAST UPDATED",135);layout.Controls.Add(_hubGrid,0,2);host.Controls.Add(layout);
 }
 private void BuildLocalPane(Control host)
 {
  var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,BackColor=Color.FromArgb(17,24,39),Padding=new Padding(3)};
  layout.RowStyles.Add(new RowStyle(SizeType.Absolute,34));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,43));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  var title=new Label{Text="LOCAL ARCHIVE CONTENTS",Dock=DockStyle.Fill,ForeColor=Color.FromArgb(250,204,21),Font=new Font("Segoe UI Semibold",10),TextAlign=ContentAlignment.MiddleLeft};layout.Controls.Add(title,0,0);
  var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true};
  _refresh.Text="Refresh local folder";StyleButton(_refresh,Color.FromArgb(75,85,99));_refresh.Width=145;_refresh.Click+=(_,_)=>RefreshLocal();
  _archiveToggle.Text="Mark as archived";StyleButton(_archiveToggle,Color.FromArgb(13,148,136));_archiveToggle.Width=145;_archiveToggle.Click+=(_,_)=>ToggleArchived();
  bar.Controls.AddRange([_refresh,_archiveToggle]);layout.Controls.Add(bar,0,1);
  ConfigureGrid(_localGrid);_localGrid.SelectionChanged+=(_,_)=>UpdateArchiveButton();_localGrid.CellDoubleClick+=async(_,e)=>{if(e.RowIndex>=0)await OpenLocalRepositoryDetailsAsync();};
  AddColumn(_localGrid,"Number","NO.",48);AddColumn(_localGrid,"RepositoryId","REPOSITORY / OWNER",220);AddColumn(_localGrid,"Availability","REPO INFO",90);AddColumn(_localGrid,"Language","LANGUAGE",110);AddColumn(_localGrid,"Stars","STARS",55);AddColumn(_localGrid,"Status","STATUS",95);AddColumn(_localGrid,"LastUpdated","LAST UPDATED",130);
  layout.Controls.Add(_localGrid,0,2);host.Controls.Add(layout);
 }
 private static void AddColumn(DataGridView g,string property,string header,int width)=>g.Columns.Add(new DataGridViewTextBoxColumn{DataPropertyName=property,HeaderText=header,Width=width,SortMode=DataGridViewColumnSortMode.Automatic});
 private static void ConfigureGrid(DataGridView g){g.Dock=DockStyle.Fill;g.BackgroundColor=Color.FromArgb(31,41,55);g.BorderStyle=BorderStyle.FixedSingle;g.GridColor=Color.FromArgb(75,85,99);g.EnableHeadersVisualStyles=false;g.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.Single;g.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;g.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(55,65,81);g.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;g.ColumnHeadersDefaultCellStyle.Font=new Font("Segoe UI Semibold",9);g.DefaultCellStyle.BackColor=Color.FromArgb(31,41,55);g.DefaultCellStyle.ForeColor=Color.FromArgb(229,231,235);g.DefaultCellStyle.SelectionBackColor=Color.FromArgb(13,148,136);g.DefaultCellStyle.SelectionForeColor=Color.White;g.RowHeadersVisible=false;g.AllowUserToAddRows=false;g.ReadOnly=true;g.MultiSelect=false;g.SelectionMode=DataGridViewSelectionMode.FullRowSelect;g.AutoGenerateColumns=false;g.RowTemplate.Height=28;g.AllowUserToOrderColumns=true;}
 private static void StyleInput(Control c){c.BackColor=Color.FromArgb(17,24,39);c.ForeColor=Color.White;c.Font=new Font("Segoe UI",9.5F);c.Margin=new Padding(4);}
 private static void StyleButton(Button b,Color color){b.BackColor=color;b.ForeColor=Color.White;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=1;b.FlatAppearance.BorderColor=Color.FromArgb(107,114,128);b.Font=new Font("Segoe UI Semibold",9);b.Margin=new Padding(3);b.Height=34;}
 private async Task SearchHubAsync()
 {
  try{_hub.SetToken(_token.Text);_search.Enabled=false;_status.Text="Searching Hugging Face Hub…";_activity.Text="Resolving repository query…";
   var directId=ParseRepositoryId(_query.Text);var found=directId is null?await _hub.SearchAsync(Type,_query.Text.Trim(),100,_closing.Token):new List<HubRepository>{await _hub.GetRepositoryInfoAsync(Type,directId,_closing.Token)};
   _hubGrid.DataSource=null;_hubGrid.DataSource=new SortableBindingList<HubRepository>(found);_status.Text=$"{found.Count:N0} repositories found";_activity.Text="Select a Hub result to download. Local inventory is read from disk independently.";
  }catch(Exception ex){ShowError(ex);}finally{_search.Enabled=true;}
 }
 private async Task<HubRepository?> ResolveSelectedRepositoryAsync()
 {
  var directId=ParseRepositoryId(_query.Text);if(directId is not null){_hub.SetToken(_token.Text);var repo=await _hub.GetRepositoryInfoAsync(Type,directId,_closing.Token);_hubGrid.DataSource=null;_hubGrid.DataSource=new SortableBindingList<HubRepository>([repo]);if(_hubGrid.Rows.Count>0){_hubGrid.ClearSelection();_hubGrid.Rows[0].Selected=true;_hubGrid.CurrentCell=_hubGrid.Rows[0].Cells[0];}return repo;}return SelectedHub;
 }
 private async Task DownloadSelectedAsync()
 {
  HubRepository? repo;try{repo=await ResolveSelectedRepositoryAsync();}catch(Exception ex){ShowError(ex);return;}if(repo is null){MessageBox.Show(this,"Select a Hub result or enter a Hugging Face URL / owner/repository ID.");return;}
  if(string.IsNullOrWhiteSpace(_archive.Text)){MessageBox.Show(this,"Choose an archive destination.");return;}
  try{_hub.SetToken(_token.Text);_download.Enabled=false;_progress.Value=0;_latest=null;_downloading=true;_log=_catalog.CreateLogFile(_archive.Text,repo.RepositoryId,Type);_catalog.WriteLog(_log,"DOWNLOAD START");_activity.Text="Preparing repository file list…";_progressTimer.Start();var progress=new Progress<DownloadProgress>(p=>_latest=p);await _hub.DownloadRepositoryAsync(Type,repo.RepositoryId,"main",_archive.Text,progress,_closing.Token);_catalog.SaveDownloaded(_archive.Text,repo,Type);_catalog.WriteLog(_log,"DOWNLOAD COMPLETE");_status.Text="Archive complete: "+Path.Combine(_archive.Text,Type+"s",repo.RepositoryId);_activity.Text="Download completed.";_progress.Value=1000;RefreshLocal();MessageBox.Show(this,"Repository download completed.",Text,MessageBoxButtons.OK,MessageBoxIcon.Information);}
  catch(Exception ex){_catalog.WriteLog(_log,"ERROR | "+ex);_activity.Text="Download failed: "+ex.Message;ShowError(ex);}finally{_downloading=false;_progressTimer.Stop();_download.Enabled=true;}
 }
 private async Task DownloadRepositoryInfoAsync()
 {
  try{var repo=await ResolveSelectedRepositoryAsync();if(repo is null){MessageBox.Show(this,"Select a Hub result or enter a repository URL / ID.");return;}_hub.SetToken(_token.Text);var endpoint=Type=="model"?"models":Type=="dataset"?"datasets":"spaces";var json=await _hub.GetRepositoryInfoJsonAsync(Type,repo.RepositoryId,_closing.Token);var folder=Path.Combine(_archive.Text,endpoint,repo.RepositoryId.Replace('/',Path.DirectorySeparatorChar));Directory.CreateDirectory(folder);var file=Path.Combine(folder,"repo-info.json");await File.WriteAllTextAsync(file,json,_closing.Token);_status.Text="Repository info saved: "+file;_activity.Text="Metadata JSON downloaded.";RefreshLocal();}catch(Exception ex){ShowError(ex);}
 }
 private async Task ViewRepositoryInfoAsync()
 {
  try{var repo=await ResolveSelectedRepositoryAsync();if(repo is null){MessageBox.Show(this,"Select a Hub result or enter a repository URL / ID.");return;}_hub.SetToken(_token.Text);var json=await _hub.GetRepositoryInfoJsonAsync(Type,repo.RepositoryId,_closing.Token);using var doc=System.Text.Json.JsonDocument.Parse(json);using var dialog=new Form{Text="Repository information — "+repo.RepositoryId,Size=new Size(850,650),StartPosition=FormStartPosition.CenterParent,BackColor=Color.FromArgb(17,24,39)};var box=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,Dock=DockStyle.Fill,WordWrap=false,Font=new Font("Consolas",10),BackColor=Color.FromArgb(31,41,55),ForeColor=Color.White,Text=System.Text.Json.JsonSerializer.Serialize(doc.RootElement,new System.Text.Json.JsonSerializerOptions{WriteIndented=true})};dialog.Controls.Add(box);dialog.ShowDialog(this);}catch(Exception ex){ShowError(ex);}
 }
 private async Task OpenHubRepositoryDetailsAsync()
 {
  var repo=SelectedHub;if(repo is null)return;
  try{_hub.SetToken(_token.Text);_status.Text="Retrieving Hub repository details…";_activity.Text="Downloading repository metadata from Hugging Face.";var json=await _hub.GetRepositoryInfoJsonAsync(Type,repo.RepositoryId,_closing.Token);ShowRepositoryInfoDialog(repo.RepositoryId,json,"Hugging Face Hub");_status.Text="Repository details loaded: "+repo.RepositoryId;}
  catch(Exception ex){ShowError(ex);}
 }
 private async Task OpenLocalRepositoryDetailsAsync()
 {
  var row=SelectedLocal;if(row is null)return;
  try
  {
   var file=Path.Combine(row.LocalPath,"repo-info.json");string json;
   if(File.Exists(file)){json=await File.ReadAllTextAsync(file,_closing.Token);_status.Text="Opening saved repository information.";}
   else
   {
    _hub.SetToken(_token.Text);_status.Text="Retrieving metadata for archived repository…";_activity.Text="Downloading repository information and saving it inside the local repository folder.";
    json=await _hub.GetRepositoryInfoJsonAsync(row.Type,row.RepositoryId,_closing.Token);
    await File.WriteAllTextAsync(file,json,_closing.Token);
    _catalog.WriteLog(_log,"Repository metadata saved: "+file);
    _status.Text="Repository information saved: "+file;
   }
   ShowRepositoryInfoDialog(row.RepositoryId,json,file);
  }
  catch(Exception ex){ShowError(ex);}
 }
 private void ShowRepositoryInfoDialog(string repositoryId,string json,string source)
 {
  using var document=System.Text.Json.JsonDocument.Parse(json);
  var pretty=System.Text.Json.JsonSerializer.Serialize(document.RootElement,new System.Text.Json.JsonSerializerOptions{WriteIndented=true});
  using var dialog=new Form{Text="Repository information — "+repositoryId,Size=new Size(1000,720),MinimumSize=new Size(700,500),StartPosition=FormStartPosition.CenterParent,BackColor=Color.FromArgb(17,24,39)};
  var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(8)};
  layout.RowStyles.Add(new RowStyle(SizeType.Absolute,28));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  var label=new Label{Text=source,Dock=DockStyle.Fill,ForeColor=Color.FromArgb(250,204,21),TextAlign=ContentAlignment.MiddleLeft};
  var box=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,Dock=DockStyle.Fill,WordWrap=false,Font=new Font("Consolas",10),BackColor=Color.FromArgb(31,41,55),ForeColor=Color.White,Text=pretty};
  layout.Controls.Add(label,0,0);layout.Controls.Add(box,0,1);dialog.Controls.Add(layout);dialog.ShowDialog(this);
 }
 private static string? ParseRepositoryId(string input)
 {
  var value=input.Trim();if(string.IsNullOrWhiteSpace(value))return null;
  if(Uri.TryCreate(value,UriKind.Absolute,out var uri)){if(!uri.Host.EndsWith("huggingface.co",StringComparison.OrdinalIgnoreCase))return null;var parts=uri.AbsolutePath.Trim('/').Split('/',StringSplitOptions.RemoveEmptyEntries);if(parts.Length>=3&&parts[0] is "models" or "datasets" or "spaces")return string.Join("/",parts.Skip(1).Take(2));if(parts.Length>=2)return string.Join("/",parts.Take(2));return null;}
  value=value.Trim('/');return value.Count(ch=>ch=='/')==1&&!value.Contains(' ')?value:null;
 }
 private void RefreshLocal()
 {
  try{var rows=_catalog.GetRecords(_archive.Text);_localGrid.DataSource=null;_localGrid.DataSource=new SortableBindingList<LocalRepositoryRecord>(rows);_status.Text=$"{rows.Count:N0} repositories found in {_archive.Text}";_activity.Text="Local list reflects folders physically present under models, datasets, and spaces.";UpdateArchiveButton();}
  catch(Exception ex){_status.Text="Unable to scan local archive";ShowError(ex);}
 }
 private void ToggleArchived(){if(SelectedLocal is not{} row)return;_catalog.SetArchived(_archive.Text,row,row.Status!="Archived");RefreshLocal();}
 private void UpdateArchiveButton(){if(SelectedLocal is not{} row){_archiveToggle.Enabled=false;return;}_archiveToggle.Enabled=row.Availability=="Available";_archiveToggle.Text=row.Status=="Archived"?"Remove archived mark":"Mark as archived";}
 private void ChangeGridFont(float delta){_gridFontSize=Math.Clamp(_gridFontSize+delta,7F,18F);foreach(var grid in new[]{_hubGrid,_localGrid}){grid.DefaultCellStyle.Font=new Font("Segoe UI",_gridFontSize);grid.ColumnHeadersDefaultCellStyle.Font=new Font("Segoe UI Semibold",_gridFontSize);grid.RowTemplate.Height=(int)(_gridFontSize*3.1F);}}
 private void RefreshProgress(){if(!_downloading||_latest is not{} p)return;_progress.Value=Math.Clamp((int)(p.Fraction*1000),0,1000);_status.Text=$"Downloading {p.FileNumber}/{p.FileCount} files — {p.Percent:0.0}%";_activity.Text=$"{p.CurrentFile} | {FormatBytes(p.FileBytesReceived)} / {FormatBytes(p.FileBytesTotal)} | Total {FormatBytes(p.TotalBytesReceived)} / {FormatBytes(p.TotalBytes)}";}
 private static string FormatBytes(long b){string[] u=["B","KB","MB","GB","TB"];double n=b;int i=0;while(n>=1024&&i<u.Length-1){n/=1024;i++;}return $"{n:0.##} {u[i]}";}
 private void ShowError(Exception ex)=>MessageBox.Show(this,ex.Message,"Hugging Face Hub error",MessageBoxButtons.OK,MessageBoxIcon.Warning);
}