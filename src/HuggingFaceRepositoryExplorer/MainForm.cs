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
 private readonly Button _search=new(),_download=new(),_refresh=new(),_archiveToggle=new();
 private readonly System.Windows.Forms.Timer _progressTimer=new(){Interval=500};
 private readonly CancellationTokenSource _closing=new();
 private DownloadProgress? _latest; private bool _downloading; private string _log="";
 private HubRepository? SelectedHub=>_hubGrid.CurrentRow?.DataBoundItem as HubRepository;
 private LocalRepositoryRecord? SelectedLocal=>_localGrid.CurrentRow?.DataBoundItem as LocalRepositoryRecord;
 private string Type=>_kind.SelectedIndex switch{1=>"dataset",2=>"space",_=>"model"};
 public MainForm()
 {
  Text="Hugging Face Repository Explorer";MinimumSize=new Size(1120,700);Size=new Size(1500,900);StartPosition=FormStartPosition.CenterScreen;
  BackColor=Color.FromArgb(17,24,39);ForeColor=Color.FromArgb(229,231,235);Font=new Font("Segoe UI",9.5F);BuildInterface();
  _progressTimer.Tick+=(_,_)=>RefreshProgress();Shown+=async(_,_)=>{RefreshLocal();await SearchHubAsync();};
  FormClosed+=(_,_)=>{_progressTimer.Stop();_closing.Cancel();_hub.Dispose();_progressTimer.Dispose();};
 }
 private void BuildInterface()
 {
  var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(18),BackColor=BackColor};
  root.RowStyles.Add(new RowStyle(SizeType.Absolute,76));root.RowStyles.Add(new RowStyle(SizeType.Absolute,105));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,62));Controls.Add(root);
  var head=new Panel{Dock=DockStyle.Fill};head.Controls.Add(new Label{Text="HUGGING FACE  /  HUB EXPLORER",Font=new Font("Segoe UI",10,FontStyle.Bold),ForeColor=Color.FromArgb(250,204,21),AutoSize=true,Location=new Point(0,2)});head.Controls.Add(new Label{Text="Discover. Inspect. Archive.",Font=new Font("Segoe UI Semibold",22),ForeColor=Color.White,AutoSize=true,Location=new Point(0,25)});root.Controls.Add(head,0,0);
  var controls=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=5,RowCount=2,Padding=new Padding(10),BackColor=Color.FromArgb(31,41,55)};
  controls.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,125));controls.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));controls.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,115));controls.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,125));controls.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,105));
  _kind.DropDownStyle=ComboBoxStyle.DropDownList;_kind.Items.AddRange(["Models","Datasets","Spaces"]);_kind.SelectedIndex=0;StyleInput(_kind);
  _query.PlaceholderText="Search by repository name or keyword";_query.Dock=DockStyle.Fill;StyleInput(_query);
  _search.Text="Search Hub";StyleButton(_search,Color.FromArgb(217,119,6));_search.Click+=async(_,_)=>await SearchHubAsync();
  controls.Controls.Add(_kind,0,0);controls.Controls.Add(_query,1,0);controls.Controls.Add(_search,2,0);
  var tokenLabel=new Label{Text="Optional HF access token",Dock=DockStyle.Fill,ForeColor=Color.Silver,TextAlign=ContentAlignment.MiddleLeft};_token.PasswordChar='●';_token.Dock=DockStyle.Fill;StyleInput(_token);
  var pathLabel=new Label{Text="Archive destination",Dock=DockStyle.Fill,ForeColor=Color.Silver,TextAlign=ContentAlignment.MiddleLeft};_archive.Text=@"D:\HuggingfaceArchive";_archive.Dock=DockStyle.Fill;StyleInput(_archive);
  var browse=new Button{Text="Browse…"};StyleButton(browse,Color.FromArgb(75,85,99));browse.Click+=(_,_)=>{using var d=new FolderBrowserDialog{SelectedPath=_archive.Text};if(d.ShowDialog(this)==DialogResult.OK){_archive.Text=d.SelectedPath;RefreshLocal();}};
  controls.Controls.Add(tokenLabel,0,1);controls.Controls.Add(_token,1,1);controls.Controls.Add(pathLabel,2,1);controls.Controls.Add(_archive,3,1);controls.Controls.Add(browse,4,1);root.Controls.Add(controls,0,1);
  var tabs=new TabControl{Dock=DockStyle.Fill,Font=new Font("Segoe UI Semibold",10)};
  var hubTab=new TabPage("Hugging Face Search"){BackColor=Color.FromArgb(17,24,39),ForeColor=Color.White};
  var localTab=new TabPage("Local Archive"){BackColor=Color.FromArgb(17,24,39),ForeColor=Color.White};
  ConfigureGrid(_hubGrid);AddColumn(_hubGrid,"RepositoryId","REPOSITORY / OWNER",360);AddColumn(_hubGrid,"Downloads","DOWNLOADS",110);AddColumn(_hubGrid,"Likes","STARS",75);AddColumn(_hubGrid,"PipelineTag","TASK",180);AddColumn(_hubGrid,"LastModifiedLabel","LAST UPDATED",160);hubTab.Controls.Add(_hubGrid);
  var hubLayout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(8)};hubLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,44));hubLayout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  var hubToolbar=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};_download.Text="Download selected repository";StyleButton(_download,Color.FromArgb(13,148,136));_download.Width=230;_download.Click+=async(_,_)=>await DownloadSelectedAsync();hubToolbar.Controls.Add(_download);hubLayout.Controls.Add(hubToolbar,0,0);hubLayout.Controls.Add(_hubGrid,0,1);hubTab.Controls.Clear();hubTab.Controls.Add(hubLayout);
  var localLayout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(8)};localLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,44));localLayout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  var localToolbar=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};_refresh.Text="Refresh local list";StyleButton(_refresh,Color.FromArgb(75,85,99));_refresh.Width=150;_refresh.Click+=(_,_)=>RefreshLocal();
  _archiveToggle.Text="Mark as archived";StyleButton(_archiveToggle,Color.FromArgb(13,148,136));_archiveToggle.Width=165;_archiveToggle.Click+=(_,_)=>ToggleArchived();
  localToolbar.Controls.AddRange([_refresh,_archiveToggle]);localLayout.Controls.Add(localToolbar,0,0);
  ConfigureGrid(_localGrid);AddColumn(_localGrid,"Number","NO.",55);AddColumn(_localGrid,"RepositoryId","REPO NAME (OWNER/REPO)",300);AddColumn(_localGrid,"Availability","REPO INFO",115);AddColumn(_localGrid,"Language","LANGUAGE",145);AddColumn(_localGrid,"Stars","STARS",80);AddColumn(_localGrid,"Status","STATUS",115);AddColumn(_localGrid,"LastUpdated","LAST UPDATED",160);
  localLayout.Controls.Add(_localGrid,0,1);localTab.Controls.Add(localLayout);tabs.TabPages.AddRange([hubTab,localTab]);tabs.SelectedIndexChanged+=(_,_)=>{if(tabs.SelectedIndex==1)RefreshLocal();};root.Controls.Add(tabs,0,2);
  var footer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(2)};footer.RowStyles.Add(new RowStyle(SizeType.Absolute,27));footer.RowStyles.Add(new RowStyle(SizeType.Absolute,28));
  var statusRow=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2};statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,250));
  _status.Text="Ready — connected to the public Hub API";_status.ForeColor=Color.Silver;_status.TextAlign=ContentAlignment.MiddleLeft;_progress.Dock=DockStyle.Fill;_progress.Minimum=0;_progress.Maximum=1000;
  statusRow.Controls.Add(_status,0,0);statusRow.Controls.Add(_progress,1,0);_activity.Text="Idle";_activity.ForeColor=Color.FromArgb(156,163,175);_activity.TextAlign=ContentAlignment.MiddleLeft;footer.Controls.Add(statusRow,0,0);footer.Controls.Add(_activity,0,1);root.Controls.Add(footer,0,3);
 }
 private static void AddColumn(DataGridView g,string property,string header,int width)=>g.Columns.Add(new DataGridViewTextBoxColumn{DataPropertyName=property,HeaderText=header,Width=width,SortMode=DataGridViewColumnSortMode.Automatic});
 private static void ConfigureGrid(DataGridView g){g.Dock=DockStyle.Fill;g.BackgroundColor=Color.FromArgb(31,41,55);g.BorderStyle=BorderStyle.None;g.GridColor=Color.FromArgb(55,65,81);g.EnableHeadersVisualStyles=false;g.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(55,65,81);g.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;g.ColumnHeadersDefaultCellStyle.Font=new Font("Segoe UI Semibold",9);g.DefaultCellStyle.BackColor=Color.FromArgb(31,41,55);g.DefaultCellStyle.ForeColor=Color.FromArgb(229,231,235);g.DefaultCellStyle.SelectionBackColor=Color.FromArgb(13,148,136);g.DefaultCellStyle.SelectionForeColor=Color.White;g.RowHeadersVisible=false;g.AllowUserToAddRows=false;g.ReadOnly=true;g.MultiSelect=false;g.SelectionMode=DataGridViewSelectionMode.FullRowSelect;g.AutoGenerateColumns=false;g.RowTemplate.Height=28;}
 private static void StyleInput(Control c){c.BackColor=Color.FromArgb(17,24,39);c.ForeColor=Color.White;c.Font=new Font("Segoe UI",9.5F);c.Margin=new Padding(4);}
 private static void StyleButton(Button b,Color color){b.BackColor=color;b.ForeColor=Color.White;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.Font=new Font("Segoe UI Semibold",9);b.Dock=DockStyle.Fill;b.Margin=new Padding(4);}
 private async Task SearchHubAsync(){try{_hub.SetToken(_token.Text);_search.Enabled=false;_status.Text="Searching Hugging Face Hub…";_activity.Text="Retrieving repository metadata";var found=await _hub.SearchAsync(Type,_query.Text.Trim(),100,_closing.Token);_hubGrid.DataSource=null;_hubGrid.DataSource=found.ToList();_catalog.Track(found,Type,_archive.Text);_status.Text=$"{found.Count:N0} repositories found";_activity.Text="Search complete. Select a repository to download.";_download.Enabled=found.Count>0;}catch(Exception ex){ShowError(ex);}finally{_search.Enabled=true;}}
 private async Task DownloadSelectedAsync(){if(SelectedHub is not{} repo){MessageBox.Show(this,"Select a repository in Hugging Face Search first.");return;}if(string.IsNullOrWhiteSpace(_archive.Text)){MessageBox.Show(this,"Choose an archive destination.");return;}string type=Type;try{_hub.SetToken(_token.Text);_download.Enabled=false;_progress.Value=0;_latest=null;_downloading=true;_log=_catalog.CreateLogFile(_archive.Text,repo.RepositoryId,type);_catalog.WriteLog(_log,"DOWNLOAD START");_activity.Text="Preparing repository file list…";_progressTimer.Start();var progress=new Progress<DownloadProgress>(p=>_latest=p);await _hub.DownloadRepositoryAsync(type,repo.RepositoryId,"main",_archive.Text,progress,_closing.Token);_catalog.SaveDownloaded(_archive.Text,repo,type);_catalog.WriteLog(_log,"DOWNLOAD COMPLETE");_status.Text="Archive complete: "+Path.Combine(_archive.Text,type+"s",repo.RepositoryId);_activity.Text="Download completed successfully.";_progress.Value=1000;RefreshLocal();MessageBox.Show(this,"Repository download completed.",Text,MessageBoxButtons.OK,MessageBoxIcon.Information);}catch(Exception ex){_catalog.WriteLog(_log,"ERROR | "+ex);_activity.Text="Download failed: "+ex.Message;ShowError(ex);}finally{_downloading=false;_progressTimer.Stop();_download.Enabled=SelectedHub!=null;}}
 private void RefreshProgress(){if(!_downloading||_latest is not{} p)return;_progress.Value=Math.Clamp((int)(p.Fraction*1000),0,1000);_status.Text=$"Downloading {p.FileNumber}/{p.FileCount} files — {p.Percent:0.0}%";_activity.Text=$"{p.CurrentFile} | {Size(p.FileBytesReceived)} / {Size(p.FileBytesTotal)} | Total {Size(p.TotalBytesReceived)} / {Size(p.TotalBytes)}";}
 private void RefreshLocal(){try{var rows=_catalog.GetRecords(_archive.Text);_localGrid.DataSource=null;_localGrid.DataSource=rows;_status.Text=$"{rows.Count:N0} repositories in local archive index";UpdateArchiveButton();}catch(Exception ex){_status.Text="Unable to read local archive";ShowError(ex);}}
 private void ToggleArchived(){if(SelectedLocal is not{} row)return;_catalog.SetArchived(_archive.Text,row,row.Status!="Archived");RefreshLocal();}
 private void UpdateArchiveButton(){if(SelectedLocal is not{} row){_archiveToggle.Enabled=false;return;}_archiveToggle.Enabled=row.Availability=="Available";_archiveToggle.Text=row.Status=="Archived"?"Remove archived mark":"Mark as archived";}
 private static string Size(long b){string[] u=["B","KB","MB","GB","TB"];double n=b;int i=0;while(n>=1024&&i<u.Length-1){n/=1024;i++;}return $"{n:0.##} {u[i]}";}
 private void ShowError(Exception ex)=>MessageBox.Show(this,ex.Message,"Hugging Face Hub error",MessageBoxButtons.OK,MessageBoxIcon.Warning);
}