using System.ComponentModel;
using HuggingFaceRepositoryExplorer.Models;
using HuggingFaceRepositoryExplorer.Services;
namespace HuggingFaceRepositoryExplorer;
public sealed class MainForm:Form
{
 private readonly HuggingFaceHubClient _hub=new();
 private readonly LocalArchiveCatalog _catalog=new();
 private readonly ComboBox _kind=new(); private readonly TextBox _query=new(),_token=new(),_archive=new(),_repositoryLink=new();
 private readonly DataGridView _hubGrid=new(),_localGrid=new();
 private readonly Label _status=new(),_activity=new(),_remainingTime=new(); private readonly SegmentedDownloadProgressBar _progress=new();
 private SplitContainer? _workspaceSplit;
 private bool _splitInitialized; private bool _switchingGrid; private DataGridView? _activeGrid;
 private readonly Button _search=new(),_download=new(),_viewQueue=new(),_startQueue=new(),_clearQueue=new(),_downloadInfo=new(),_viewInfo=new(),_fontPlus=new(),_fontMinus=new(),_refresh=new(),_archiveToggle=new(),_localViewInfo=new(),_localFontPlus=new(),_localFontMinus=new(),_delete=new(),_checkUpdates=new();
 private readonly Label _queueCount=new();
 private sealed record QueuedRepository(HubRepository Repository,string Type);
 private readonly List<QueuedRepository> _downloadQueue=[];
 private readonly Label _diskSpace=new();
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
  _progressTimer.Tick+=(_,_)=>RefreshProgress();Shown+=async(_,_)=>{InitializeWorkspaceSplit();InitializeOuterSplit();RefreshLocal();SetActiveGrid(_hubGrid);await SearchHubAsync();};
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
  footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,560));
  footer.RowStyles.Add(new RowStyle(SizeType.Absolute,28));footer.RowStyles.Add(new RowStyle(SizeType.Absolute,28));
  _status.Text="Ready — Hugging Face Hub";_status.ForeColor=Color.Silver;_status.TextAlign=ContentAlignment.MiddleLeft;
  _progress.Dock=DockStyle.Fill;_progress.MinimumSize=new Size(260,28);
  var progressPanel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0)};progressPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));progressPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,190));
  _remainingTime.Text="File ETA: —  |  Repo ETA: —";_remainingTime.Dock=DockStyle.Fill;_remainingTime.ForeColor=Color.FromArgb(134,239,172);_remainingTime.TextAlign=ContentAlignment.MiddleRight;_remainingTime.Font=new Font("Segoe UI Semibold",8.5F);progressPanel.Controls.Add(_progress,0,0);progressPanel.Controls.Add(_remainingTime,1,0);
  _activity.Text="Hub search results are shown on the left; actual local archive folders are shown on the right.";
  _activity.ForeColor=Color.FromArgb(156,163,175);_activity.TextAlign=ContentAlignment.MiddleLeft;
  footer.Controls.Add(_status,0,0);footer.Controls.Add(progressPanel,1,0);footer.Controls.Add(_activity,0,1);footer.SetColumnSpan(_activity,2);root.Controls.Add(footer,0,1);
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
  var inputs=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=6,RowCount=3,Padding=new Padding(0,3,0,0)};
  inputs.RowStyles.Add(new RowStyle(SizeType.Percent,34));inputs.RowStyles.Add(new RowStyle(SizeType.Percent,33));inputs.RowStyles.Add(new RowStyle(SizeType.Percent,33));
  inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,115));inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,115));inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,110));
  inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,145));inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,95));
  _kind.DropDownStyle=ComboBoxStyle.DropDownList;_kind.Items.AddRange(["Models","Datasets","Spaces"]);_kind.SelectedIndex=0;StyleInput(_kind);
  _query.Dock=DockStyle.Fill;_query.PlaceholderText="Search words or paste a Hugging Face repository URL";StyleInput(_query);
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
  inputs.Controls.Add(_archive,1,1);inputs.SetColumnSpan(_archive,4);inputs.Controls.Add(browse,5,1);_archive.TextChanged+=(_,_)=>UpdateDiskSpaceNote();
  var linkLabel=new Label{Text="Highlighted repository link",Dock=DockStyle.Fill,ForeColor=Color.Silver,TextAlign=ContentAlignment.MiddleLeft};
  _repositoryLink.Dock=DockStyle.Fill;_repositoryLink.ReadOnly=true;_repositoryLink.TabStop=false;_repositoryLink.PlaceholderText="Select a repository in either grid to display its Hugging Face link";StyleInput(_repositoryLink);
  inputs.Controls.Add(linkLabel,0,2);inputs.Controls.Add(_repositoryLink,1,2);inputs.SetColumnSpan(_repositoryLink,5);
  header.Controls.Add(inputs,0,1);host.Controls.Add(header);
 }
 private void InitializeOuterSplit(){if(_outerSplitInitialized||_outerSplit is not{} s)return;_outerSplitInitialized=true;try{s.SplitterDistance=Math.Clamp(165,130,s.Height-400-s.SplitterWidth);s.Panel1MinSize=130;s.Panel2MinSize=400;}catch(InvalidOperationException){s.Panel1MinSize=0;s.Panel2MinSize=0;}}
 private void InitializeWorkspaceSplit(){if(_splitInitialized||_workspaceSplit is not{} s)return;_splitInitialized=true;try{s.SplitterDistance=Math.Clamp(s.Width/2,350,s.Width-350-s.SplitterWidth);s.Panel1MinSize=350;s.Panel2MinSize=350;}catch(InvalidOperationException){s.Panel1MinSize=0;s.Panel2MinSize=0;}}
 private void BuildHubPane(Control host)
 {
  var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,BackColor=Color.FromArgb(17,24,39),Padding=new Padding(3)};
  layout.RowStyles.Add(new RowStyle(SizeType.Absolute,34));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,124));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  var title=new Label{Text="HUGGING FACE REPOSITORY SEARCH",Dock=DockStyle.Fill,ForeColor=Color.FromArgb(250,204,21),Font=new Font("Segoe UI Semibold",10),TextAlign=ContentAlignment.MiddleLeft};layout.Controls.Add(title,0,0);
  var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true,AutoScroll=false};
  _download.Text="Add selected to queue";StyleButton(_download,Color.FromArgb(13,148,136));_download.Width=155;_download.Enabled=false;_download.Click+=(_,_)=>AddSelectedToQueue();
  _viewQueue.Text="View queue";StyleButton(_viewQueue,Color.FromArgb(75,85,99));_viewQueue.Width=105;_viewQueue.Click+=(_,_)=>ShowDownloadQueue();
  _startQueue.Text="Start queue";StyleButton(_startQueue,Color.FromArgb(37,99,235));_startQueue.Width=105;_startQueue.Click+=async(_,_)=>await DownloadQueuedAsync();
  _clearQueue.Text="Clear queue";StyleButton(_clearQueue,Color.FromArgb(127,29,29));_clearQueue.Width=100;_clearQueue.Click+=(_,_)=>{_downloadQueue.Clear();UpdateDownloadButton();_activity.Text="Download queue cleared.";};
  _queueCount.Text="Queue: 0";_queueCount.AutoSize=true;_queueCount.ForeColor=Color.FromArgb(134,239,172);_queueCount.TextAlign=ContentAlignment.MiddleCenter;_queueCount.Margin=new Padding(8,8,4,4);
  _downloadInfo.Text="Download repo info";StyleButton(_downloadInfo,Color.FromArgb(37,99,235));_downloadInfo.Width=145;_downloadInfo.Click+=async(_,_)=>await DownloadRepositoryInfoAsync();
  _viewInfo.Text="View repo info";StyleButton(_viewInfo,Color.FromArgb(75,85,99));_viewInfo.Width=125;_viewInfo.Click+=async(_,_)=>await ViewRepositoryInfoAsync();
  _fontPlus.Text="Font +";StyleButton(_fontPlus,Color.FromArgb(75,85,99));_fontPlus.Width=68;_fontPlus.Click+=(_,_)=>ChangeGridFont(.5F);
  _fontMinus.Text="Font −";StyleButton(_fontMinus,Color.FromArgb(75,85,99));_fontMinus.Width=68;_fontMinus.Click+=(_,_)=>ChangeGridFont(-.5F);
  bar.Controls.AddRange([_download,_viewQueue,_startQueue,_clearQueue,_queueCount,_downloadInfo,_viewInfo,_fontPlus,_fontMinus]);layout.Controls.Add(bar,0,1);
  ConfigureGrid(_hubGrid);_hubGrid.MultiSelect=true;_hubGrid.Enter+=(_,_)=>SetActiveGrid(_hubGrid);_hubGrid.SelectionChanged+=(_,_)=>{UpdateHighlightedRepositoryLink();UpdateDownloadButton();};_hubGrid.CurrentCellChanged+=(_,_)=>UpdateHighlightedRepositoryLink();_hubGrid.CellDoubleClick+=async(_,e)=>{if(e.RowIndex>=0)await OpenHubRepositoryDetailsAsync();};AddColumn(_hubGrid,"RepositoryId","REPOSITORY / OWNER",210);AddColumn(_hubGrid,"RepoSizeLabel","REPO SIZE (GiB)",100);AddColumn(_hubGrid,"DownloadedLocally","DOWNLOADED",90);AddColumn(_hubGrid,"Downloads","DOWNLOADS",85);AddColumn(_hubGrid,"Likes","STARS",65);AddColumn(_hubGrid,"PipelineTag","TASK",130);AddColumn(_hubGrid,"LanguageSupportLabel","LANGUAGES / ARABIC",205);AddColumn(_hubGrid,"LastModifiedLabel","LAST UPDATED",135);layout.Controls.Add(_hubGrid,0,2);host.Controls.Add(layout);
 }
 private void BuildLocalPane(Control host)
 {
  var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,BackColor=Color.FromArgb(17,24,39),Padding=new Padding(3)};
  layout.RowStyles.Add(new RowStyle(SizeType.Absolute,34));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,124));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  var heading=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));heading.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  var title=new Label{Text="LOCAL ARCHIVE CONTENTS",Dock=DockStyle.Fill,ForeColor=Color.FromArgb(250,204,21),Font=new Font("Segoe UI Semibold",10),TextAlign=ContentAlignment.MiddleLeft};
  _diskSpace.Dock=DockStyle.Fill;_diskSpace.ForeColor=Color.FromArgb(134,239,172);_diskSpace.TextAlign=ContentAlignment.MiddleRight;_diskSpace.Font=new Font("Segoe UI Semibold",8.5F);heading.Controls.Add(title,0,0);heading.Controls.Add(_diskSpace,1,0);layout.Controls.Add(heading,0,0);
  var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true,AutoScroll=false};
  _refresh.Text="Refresh local folder";StyleButton(_refresh,Color.FromArgb(75,85,99));_refresh.Width=145;_refresh.Click+=(_,_)=>RefreshLocal();
  _archiveToggle.Text="Mark as archived";StyleButton(_archiveToggle,Color.FromArgb(13,148,136));_archiveToggle.Width=145;_archiveToggle.Click+=(_,_)=>ToggleArchived();
  _localViewInfo.Text="View repo info";StyleButton(_localViewInfo,Color.FromArgb(37,99,235));_localViewInfo.Width=125;_localViewInfo.Click+=async(_,_)=>await OpenLocalRepositoryDetailsAsync();
  _localFontPlus.Text="Font +";StyleButton(_localFontPlus,Color.FromArgb(75,85,99));_localFontPlus.Width=68;_localFontPlus.Click+=(_,_)=>ChangeGridFont(.5F);
  _localFontMinus.Text="Font −";StyleButton(_localFontMinus,Color.FromArgb(75,85,99));_localFontMinus.Width=68;_localFontMinus.Click+=(_,_)=>ChangeGridFont(-.5F);
  _checkUpdates.Text="Check repo updates";StyleButton(_checkUpdates,Color.FromArgb(37,99,235));_checkUpdates.Width=145;_checkUpdates.Click+=async(_,_)=>await CheckSelectedRepositoryUpdatesAsync();
  _delete.Text="Delete";StyleButton(_delete,Color.FromArgb(185,28,28));_delete.Width=78;_delete.Click+=async(_,_)=>await DeleteSelectedRepositoryAsync();
  bar.Controls.AddRange([_refresh,_archiveToggle,_localViewInfo,_localFontPlus,_localFontMinus,_checkUpdates,_delete]);layout.Controls.Add(bar,0,1);
  ConfigureGrid(_localGrid);_localGrid.MultiSelect=true;_localGrid.Enter+=(_,_)=>SetActiveGrid(_localGrid);_localGrid.SelectionChanged+=(_,_)=>{UpdateArchiveButton();UpdateHighlightedRepositoryLink();};_localGrid.CurrentCellChanged+=(_,_)=>UpdateHighlightedRepositoryLink();_localGrid.CellDoubleClick+=async(_,e)=>{if(e.RowIndex>=0)await OpenLocalRepositoryDetailsAsync();};
  AddColumn(_localGrid,"Number","NO.",48);AddColumn(_localGrid,"RepositoryId","REPOSITORY / OWNER",195);AddColumn(_localGrid,"RepoSizeLabel","REPO SIZE (GiB)",100);AddColumn(_localGrid,"Availability","REPO INFO",90);AddColumn(_localGrid,"Language","LANGUAGE",110);AddColumn(_localGrid,"Stars","STARS",55);AddColumn(_localGrid,"PipelineTag","TASK",130);AddColumn(_localGrid,"Status","STATUS",95);AddColumn(_localGrid,"LastUpdated","LAST UPDATED",130);
  layout.Controls.Add(_localGrid,0,2);host.Controls.Add(layout);
 }
 private static void AddColumn(DataGridView g,string property,string header,int width)=>g.Columns.Add(new DataGridViewTextBoxColumn{DataPropertyName=property,HeaderText=header,Width=width,SortMode=DataGridViewColumnSortMode.Automatic});
 private static void ConfigureGrid(DataGridView g){g.Dock=DockStyle.Fill;g.BackgroundColor=Color.FromArgb(31,41,55);g.BorderStyle=BorderStyle.FixedSingle;g.GridColor=Color.FromArgb(75,85,99);g.EnableHeadersVisualStyles=false;g.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.Single;g.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;g.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(55,65,81);g.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;g.ColumnHeadersDefaultCellStyle.Font=new Font("Segoe UI Semibold",9);g.DefaultCellStyle.BackColor=Color.FromArgb(31,41,55);g.DefaultCellStyle.ForeColor=Color.FromArgb(229,231,235);g.DefaultCellStyle.SelectionBackColor=Color.FromArgb(13,148,136);g.DefaultCellStyle.SelectionForeColor=Color.White;g.RowHeadersVisible=false;g.AllowUserToAddRows=false;g.ReadOnly=true;g.MultiSelect=true;g.SelectionMode=DataGridViewSelectionMode.FullRowSelect;g.AutoGenerateColumns=false;g.RowTemplate.Height=28;g.AllowUserToOrderColumns=true;}
 private static void StyleInput(Control c){c.BackColor=Color.FromArgb(17,24,39);c.ForeColor=Color.White;c.Font=new Font("Segoe UI",9.5F);c.Margin=new Padding(4);}
 private static void StyleButton(Button b,Color color){b.BackColor=color;b.ForeColor=Color.White;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=1;b.FlatAppearance.BorderColor=Color.FromArgb(107,114,128);b.Font=new Font("Segoe UI Semibold",9);b.Margin=new Padding(3);b.Height=34;}
 private async Task SearchHubAsync()
 {
  try{_hub.SetToken(_token.Text);_search.Enabled=false;_status.Text="Searching Hugging Face Hub…";_activity.Text="Resolving repository query…";
   var isDirect=TryParseRepositoryInput(_query.Text,out var directType,out var directId,out var parseError);
   if(parseError is not null)throw new FormatException(parseError);
   if(isDirect&&directType is not null)_kind.SelectedIndex=directType switch{"dataset"=>1,"space"=>2,_=>0};
   var found=isDirect?new List<HubRepository>{await _hub.GetRepositoryInfoAsync(Type,directId!,_closing.Token)}:await _hub.SearchAsync(Type,_query.Text.Trim(),100,_closing.Token);
   if(isDirect)found[0].UsedStorage=await _hub.GetRepositorySizeAsync(Type,directId!,"main",_closing.Token);
   foreach(var item in found)item.DownloadedLocally=_catalog.IsDownloaded(_archive.Text,Type,item.RepositoryId)?"Yes":"No";
   _hubGrid.DataSource=null;_hubGrid.DataSource=new SortableBindingList<HubRepository>(found);_status.Text=$"{found.Count:N0} repositories found";_activity.Text="Select a Hub result to download. Local inventory is read from disk independently.";
  }catch(Exception ex){ShowError(ex);}finally{_search.Enabled=true;}
 }
 private async Task<HubRepository?> ResolveSelectedRepositoryAsync()
 {
  var isDirect=TryParseRepositoryInput(_query.Text,out var directType,out var directId,out var parseError);
  if(parseError is not null)throw new FormatException(parseError);
  if(isDirect&&directType is not null)_kind.SelectedIndex=directType switch{"dataset"=>1,"space"=>2,_=>0};
  if(isDirect){_hub.SetToken(_token.Text);var repo=await _hub.GetRepositoryInfoAsync(Type,directId!,_closing.Token);repo.UsedStorage=await _hub.GetRepositorySizeAsync(Type,directId!,"main",_closing.Token);repo.DownloadedLocally=_catalog.IsDownloaded(_archive.Text,Type,repo.RepositoryId)?"Yes":"No";_hubGrid.DataSource=null;_hubGrid.DataSource=new SortableBindingList<HubRepository>([repo]);if(_hubGrid.Rows.Count>0){_hubGrid.ClearSelection();_hubGrid.Rows[0].Selected=true;_hubGrid.CurrentCell=_hubGrid.Rows[0].Cells[0];}return repo;}return SelectedHub;
 }
 private void AddSelectedToQueue()
 {
  if(_activeGrid!=_hubGrid||_hubGrid.SelectedRows.Count==0){UpdateDownloadButton();return;}
  var selected=_hubGrid.Rows.Cast<DataGridViewRow>().Where(r=>r.Selected&&r.DataBoundItem is HubRepository).Select(r=>(HubRepository)r.DataBoundItem!).ToList();
  int added=0,alreadyQueued=0;
  foreach(var repo in selected)
  {
   if(_downloadQueue.Any(q=>q.Type.Equals(Type,StringComparison.OrdinalIgnoreCase)&&q.Repository.RepositoryId.Equals(repo.RepositoryId,StringComparison.OrdinalIgnoreCase))){alreadyQueued++;continue;}
   _downloadQueue.Add(new QueuedRepository(repo,Type));added++;
  }
  UpdateDownloadButton();
  _activity.Text=$"Added {added} repository/repositories to the queue; {alreadyQueued} duplicate(s) were already queued.";
 }
 private void ShowDownloadQueue()
 {
  using var dialog=new Form{Text="Download queue",StartPosition=FormStartPosition.CenterParent,Size=new Size(760,430),MinimumSize=new Size(560,300),BackColor=Color.FromArgb(17,24,39),ForeColor=Color.White};
  var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(10)};
  layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,48));
  var grid=new DataGridView();ConfigureGrid(grid);grid.MultiSelect=true;grid.ReadOnly=true;grid.AutoGenerateColumns=false;
  AddColumn(grid,"Type","TYPE",90);AddColumn(grid,"RepositoryId","REPOSITORY / OWNER",390);AddColumn(grid,"RepoSizeLabel","ESTIMATED SIZE",130);
  foreach(var item in _downloadQueue){int index=grid.Rows.Add(item.Type,item.Repository.RepositoryId,item.Repository.RepoSizeLabel);grid.Rows[index].Tag=item;}
  var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft};
  var close=new Button{Text="Close",Width=90};StyleButton(close,Color.FromArgb(75,85,99));close.Click+=(_,_)=>dialog.Close();
  var remove=new Button{Text="Remove selected",Width=145};StyleButton(remove,Color.FromArgb(185,28,28));
  remove.Click+=(_,_)=>{foreach(DataGridViewRow row in grid.SelectedRows.Cast<DataGridViewRow>().ToList())if(row.Tag is QueuedRepository item){_downloadQueue.Remove(item);grid.Rows.Remove(row);}UpdateDownloadButton();};
  buttons.Controls.AddRange([close,remove]);layout.Controls.Add(grid,0,0);layout.Controls.Add(buttons,0,1);dialog.Controls.Add(layout);dialog.ShowDialog(this);
 }
 private async Task DownloadQueuedAsync()
 {
  if(_downloadQueue.Count==0){MessageBox.Show(this,"The download queue is empty.");return;}
  if(string.IsNullOrWhiteSpace(_archive.Text)){MessageBox.Show(this,"Choose an archive destination.");return;}
  var queued=_downloadQueue.ToList();
  _download.Enabled=false;_startQueue.Enabled=false;_clearQueue.Enabled=false;_viewQueue.Enabled=false;_search.Enabled=false;
  int completed=0,failed=0;
  try
  {
   _status.Text="Calculating total queued repository size…";
   _activity.Text="Checking the current size of every queued repository.";
   _hub.SetToken(_token.Text);
   var sizes=new Dictionary<QueuedRepository,long>();
   foreach(var item in queued)
    sizes[item]=await _hub.GetRepositorySizeAsync(item.Type,item.Repository.RepositoryId,"main",_closing.Token);
   long totalSize=sizes.Values.Sum();
   var prompt=$"The download queue contains {queued.Count:N0} {(queued.Count==1?"repository":"repositories")} with a combined size of {FormatBytes(totalSize)}.\n\nDo you want to start downloading the queue?";
   if(MessageBox.Show(this,prompt,"Confirm download queue",MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)
   {
    _status.Text="Queue download cancelled.";
    _activity.Text="The queued repositories were retained; no downloads were started.";
    return;
   }
   for(int i=0;i<queued.Count;i++)
   {
    var item=queued[i];
    _status.Text=$"Downloading queued repository {i+1} of {queued.Count}";
    _activity.Text="Preparing "+item.Repository.RepositoryId;
    try
    {
     if(await DownloadRepositoryAsync(item.Repository,item.Type,sizes[item]))
     {
      completed++;_downloadQueue.Remove(item);
     }
    }
    catch(Exception ex)
    {
     failed++;_catalog.WriteLog(_log,"ERROR | "+ex);_activity.Text="Failed: "+item.Repository.RepositoryId+" — "+ex.Message;_status.Text=$"Queue item {i+1}/{queued.Count} failed";
     if(MessageBox.Show(this,$"Could not download {item.Repository.RepositoryId}.\n\n{ex.Message}\n\nContinue with the remaining queued repositories?","Repository download failed",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button1)!=DialogResult.Yes)break;
    }
    UpdateDownloadButton();
   }
   RefreshLocal();UpdateHubDownloadedStatus();
   _status.Text=$"Queue finished: {completed} completed, {failed} failed";
   _activity.Text=failed==0?"All queued downloads completed.":$"{failed} failed item(s) remain in the queue for retry.";
   MessageBox.Show(this,$"Queue processing finished.\n\nCompleted: {completed}\nFailed: {failed}\nOriginally queued: {queued.Count}\nRemaining in queue: {_downloadQueue.Count}",Text,MessageBoxButtons.OK,failed==0?MessageBoxIcon.Information:MessageBoxIcon.Warning);
  }
  catch(Exception ex){ShowError(ex);}
  finally{_downloading=false;_progressTimer.Stop();_search.Enabled=true;UpdateDownloadButton();}
 }
 private async Task<bool> DownloadRepositoryAsync(HubRepository repo,string repositoryType,long repoSize)
 {
  _hub.SetToken(_token.Text);
  var latestRepo=await _hub.GetRepositoryInfoAsync(repositoryType,repo.RepositoryId,_closing.Token);
  var metadataJson=await _hub.GetRepositoryInfoJsonAsync(repositoryType,repo.RepositoryId,_closing.Token);
  var modelCard=await _hub.GetModelCardAsync(repositoryType,repo.RepositoryId,"main",_closing.Token);
  _progress.ResetProgress();_latest=null;_remainingTime.Text="File ETA: calculating…  |  Repo ETA: calculating…";_downloading=true;
  _log=_catalog.CreateLogFile(_archive.Text,repo.RepositoryId,repositoryType);_catalog.WriteLog(_log,"DOWNLOAD START | Size: "+FormatBytes(repoSize));
  _activity.Text="Downloading "+repo.RepositoryId+"…";_progressTimer.Start();
  var progress=new Progress<DownloadProgress>(p=>_latest=p);
  await _hub.DownloadRepositoryAsync(repositoryType,repo.RepositoryId,"main",_archive.Text,progress,_closing.Token);
  string repoFolder=Path.Combine(_archive.Text,repositoryType=="model"?"models":repositoryType=="dataset"?"datasets":"spaces",repo.RepositoryId.Replace('/',Path.DirectorySeparatorChar));
  await OfflineModelCardBuilder.BuildOfflineReplicaAsync(modelCard,repoFolder,repo.RepositoryId,repositoryType,"main",_token.Text,_closing.Token);
  _catalog.SaveRepositoryInfo(_archive.Text,repositoryType,repo.RepositoryId,metadataJson,modelCard,latestRepo.Likes,latestRepo.LastModified);
  _catalog.SaveDownloaded(_archive.Text,latestRepo,repositoryType);_catalog.WriteLog(_log,"DOWNLOAD COMPLETE");
  UpdateHubDownloadedStatus();UpdateDiskSpaceNote();_progress.SetProgress(1,1);_remainingTime.Text="File ETA: complete  |  Repo ETA: complete";return true;
 }
 private async Task DownloadRepositoryInfoAsync()
 {
  try{var repo=await ResolveSelectedRepositoryAsync();if(repo is null){MessageBox.Show(this,"Select a Hub result or enter a repository URL / ID.");return;}_hub.SetToken(_token.Text);var json=await _hub.GetRepositoryInfoJsonAsync(Type,repo.RepositoryId,_closing.Token);var latest=await _hub.GetRepositoryInfoAsync(Type,repo.RepositoryId,_closing.Token);var card=await _hub.GetModelCardAsync(Type,repo.RepositoryId,"main",_closing.Token);var folder=Path.Combine(_archive.Text,Type=="model"?"models":Type=="dataset"?"datasets":"spaces",repo.RepositoryId.Replace('/',Path.DirectorySeparatorChar));await OfflineModelCardBuilder.BuildOfflineReplicaAsync(card,folder,repo.RepositoryId,Type,"main",_token.Text,_closing.Token);_catalog.SaveRepositoryInfo(_archive.Text,Type,repo.RepositoryId,json,card,latest.Likes,latest.LastModified);_status.Text="Repository information and Model Card saved: "+folder;_activity.Text="Model Card, current metadata, and update history saved.";RefreshLocal();UpdateHubDownloadedStatus();}catch(Exception ex){ShowError(ex);}
 }
 private async Task ViewRepositoryInfoAsync()
 {
  try{var repo=await ResolveSelectedRepositoryAsync();if(repo is null){MessageBox.Show(this,"Select a Hub result or enter a repository URL / ID.");return;}_hub.SetToken(_token.Text);var card=await _hub.GetModelCardAsync(Type,repo.RepositoryId,"main",_closing.Token);string temp=Path.Combine(Path.GetTempPath(),"HFRepoExplorer",Guid.NewGuid().ToString("N"));var html=await OfflineModelCardBuilder.BuildOfflineReplicaAsync(card,temp,repo.RepositoryId,Type,"main",_token.Text,_closing.Token);ShowModelCardHtmlDialog(repo.RepositoryId,html,"Hugging Face Model Card");}catch(Exception ex){ShowError(ex);}
 }
 private async Task OpenHubRepositoryDetailsAsync()
 {
  var repo=SelectedHub;if(repo is null)return;
  try{_hub.SetToken(_token.Text);_status.Text="Retrieving Hub repository details…";_activity.Text="Downloading repository metadata from Hugging Face.";var card=await _hub.GetModelCardAsync(Type,repo.RepositoryId,"main",_closing.Token);string temp=Path.Combine(Path.GetTempPath(),"HFRepoExplorer",Guid.NewGuid().ToString("N"));var html=await OfflineModelCardBuilder.BuildOfflineReplicaAsync(card,temp,repo.RepositoryId,Type,"main",_token.Text,_closing.Token);ShowModelCardHtmlDialog(repo.RepositoryId,html,"Hugging Face Model Card");_status.Text="Model Card loaded: "+repo.RepositoryId;}
  catch(Exception ex){ShowError(ex);}
 }
 private async Task OpenLocalRepositoryDetailsAsync()
 {
  var row=SelectedLocal;if(row is null)return;
  try
  {
   var htmlFile=Path.Combine(row.LocalPath,"ModelCard.html");
   if(!File.Exists(htmlFile))
   {
    var file=Path.Combine(row.LocalPath,"ModelCard.md");var legacy=Path.Combine(row.LocalPath,"README.md");var card=File.Exists(file)?await File.ReadAllTextAsync(file,_closing.Token):File.Exists(legacy)?await File.ReadAllTextAsync(legacy,_closing.Token):"";
    if(string.IsNullOrWhiteSpace(card)){MessageBox.Show(this,"No locally saved Model Card is available for this repository. Use Download repo info or Check repo updates while online to retrieve it.","Model Card unavailable",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
    htmlFile=await OfflineModelCardBuilder.BuildOfflineReplicaAsync(card,row.LocalPath,row.RepositoryId,row.Type,"main",_token.Text,_closing.Token);
   }
   _status.Text="Opening offline Model Card replica.";ShowModelCardHtmlDialog(row.RepositoryId,htmlFile,"Local archive — offline HTML replica");
  }
  catch(Exception ex){ShowError(ex);}
 }
 private void ShowModelCardHtmlDialog(string repositoryId,string htmlPath,string source)
 {
  using var dialog=new Form{Text="Model Card — "+repositoryId,Size=new Size(1100,780),MinimumSize=new Size(700,500),StartPosition=FormStartPosition.CenterParent,BackColor=Color.FromArgb(17,24,39)};
  var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(8)};layout.RowStyles.Add(new RowStyle(SizeType.Absolute,28));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  var label=new Label{Text=source+"  |  Rendered offline Model Card",Dock=DockStyle.Fill,ForeColor=Color.FromArgb(250,204,21),TextAlign=ContentAlignment.MiddleLeft};
  var browser=new WebBrowser{Dock=DockStyle.Fill,ScriptErrorsSuppressed=true,WebBrowserShortcutsEnabled=true,AllowWebBrowserDrop=false};
  layout.Controls.Add(label,0,0);layout.Controls.Add(browser,0,1);dialog.Controls.Add(layout);browser.Navigate(Path.GetFullPath(htmlPath));dialog.ShowDialog(this);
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
 private static bool TryParseRepositoryInput(string input,out string? repositoryType,out string? repositoryId,out string? error)
 {
  repositoryType=null;repositoryId=null;error=null;
  var value=input.Trim();if(string.IsNullOrWhiteSpace(value))return false;
  var urlValue=value;
  if(urlValue.StartsWith("www.huggingface.co/",StringComparison.OrdinalIgnoreCase)||
     urlValue.StartsWith("huggingface.co/",StringComparison.OrdinalIgnoreCase)||
     urlValue.StartsWith("hf.co/",StringComparison.OrdinalIgnoreCase))
   urlValue="https://"+urlValue;
  if(Uri.TryCreate(urlValue,UriKind.Absolute,out var uri)&&
     (uri.Scheme==Uri.UriSchemeHttp||uri.Scheme==Uri.UriSchemeHttps))
  {
   var host=uri.Host.ToLowerInvariant();
   if(host!="huggingface.co"&&host!="www.huggingface.co"&&host!="hf.co"&&host!="www.hf.co")
   {error="The supplied link is not a Hugging Face repository URL. Paste a huggingface.co repository link or enter search words.";return false;}
   var parts=uri.AbsolutePath.Trim('/').Split('/',StringSplitOptions.RemoveEmptyEntries).Select(Uri.UnescapeDataString).ToArray();
   if(parts.Length>0&&(parts[0]=="models"||parts[0]=="datasets"||parts[0]=="spaces"))
   {
    repositoryType=parts[0] switch{"datasets"=>"dataset","spaces"=>"space",_=>"model"};
    parts=parts.Skip(1).ToArray();
   }
   if(parts.Length<2){error="The Hugging Face URL does not contain an owner and repository name.";return false;}
   repositoryId=parts[0]+"/"+parts[1];
   return true;
  }
  value=value.Trim('/');
  if(value.Count(ch=>ch=='/')==1&&!value.Contains(' ')&&!value.Contains('?')&&!value.Contains('#'))
  {repositoryId=value;return true;}
  if(value.Contains("://",StringComparison.Ordinal)||value.StartsWith("www.",StringComparison.OrdinalIgnoreCase))
   error="Unsupported link. Use a Hugging Face repository URL.";
  return false;
 }
 private void RefreshLocal()
 {
  try{var rows=_catalog.GetRecords(_archive.Text);UpdateDiskSpaceNote();_localGrid.DataSource=null;_localGrid.DataSource=new SortableBindingList<LocalRepositoryRecord>(rows);_status.Text=$"{rows.Count:N0} repositories found in {_archive.Text}";_activity.Text="Local list reflects folders physically present under models, datasets, and spaces.";UpdateArchiveButton();}
  catch(Exception ex){_status.Text="Unable to scan local archive";ShowError(ex);}
 }
 private async Task CheckSelectedRepositoryUpdatesAsync()
 {
  if(SelectedLocal is not{} row){MessageBox.Show(this,"Select a local repository first.");return;}
  try{_hub.SetToken(_token.Text);_checkUpdates.Enabled=false;_status.Text="Checking Hugging Face for repository updates…";_activity.Text="Refreshing stars, repository metadata, and Model Card while preserving the previous snapshot in history.";var metadata=await _hub.GetRepositoryInfoJsonAsync(row.Type,row.RepositoryId,_closing.Token);var latest=await _hub.GetRepositoryInfoAsync(row.Type,row.RepositoryId,_closing.Token);var card=await _hub.GetModelCardAsync(row.Type,row.RepositoryId,"main",_closing.Token);await OfflineModelCardBuilder.BuildOfflineReplicaAsync(card,row.LocalPath,row.RepositoryId,row.Type,"main",_token.Text,_closing.Token);_catalog.SaveRepositoryInfo(_archive.Text,row.Type,row.RepositoryId,metadata,card,latest.Likes,latest.LastModified);_status.Text=$"Repository updated: {row.RepositoryId} — {latest.Likes:N0} stars";_activity.Text="Latest metadata and Model Card saved; previous versions retained in repo-info-history.jsonl.";RefreshLocal();UpdateHubDownloadedStatus();}
  catch(Exception ex){ShowError(ex);}finally{_checkUpdates.Enabled=true;}
 }
 private async Task DeleteSelectedRepositoryAsync()
 {
  if(SelectedLocal is not{} row){MessageBox.Show(this,"Select a local repository to delete.");return;}
  var answer=MessageBox.Show(this,$"Permanently delete the local repository and all its downloaded files?\n\n{row.RepositoryId}\n{row.LocalPath}\n\nThis cannot be undone.","Confirm repository deletion",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2);
  if(answer!=DialogResult.Yes)return;
  try{_catalog.DeleteRepository(_archive.Text,row);RefreshLocal();UpdateHubDownloadedStatus();_status.Text="Deleted local repository: "+row.RepositoryId;_activity.Text="The local repository folder and its index entry were removed.";}catch(Exception ex){ShowError(ex);}
 }
 private void UpdateHubDownloadedStatus(){if(_hubGrid.DataSource is not SortableBindingList<HubRepository> list)return;foreach(var r in list)r.DownloadedLocally=_catalog.IsDownloaded(_archive.Text,Type,r.RepositoryId)?"Yes":"No";_hubGrid.Refresh();}
 private void UpdateDiskSpaceNote()
 {
  try{var full=Path.GetFullPath(_archive.Text);var root=Path.GetPathRoot(full);if(string.IsNullOrWhiteSpace(root)){_diskSpace.Text="Free space: unavailable";return;}var drive=new DriveInfo(root);_diskSpace.Text=drive.IsReady?$"Free space: {FormatBytes(drive.AvailableFreeSpace)} ({drive.Name})":"Free space: drive unavailable";}
  catch{_diskSpace.Text="Free space: unavailable";}
 }
 private void ToggleArchived(){if(SelectedLocal is not{} row)return;_catalog.SetArchived(_archive.Text,row,row.Status!="Archived");RefreshLocal();}
 private void UpdateArchiveButton(){if(_activeGrid!=_localGrid||SelectedLocal is not{} row){_archiveToggle.Enabled=false;return;}_archiveToggle.Enabled=row.Availability=="Available";_archiveToggle.Text=row.Status=="Archived"?"Remove archived mark":"Mark as archived";}
 private void SetActiveGrid(DataGridView grid)
 {
  if(_switchingGrid)return;
  _switchingGrid=true;
  try
  {
   _activeGrid=grid;
   var other=grid==_hubGrid?_localGrid:_hubGrid;
   other.ClearSelection();other.CurrentCell=null;
   if(grid.SelectedRows.Count==0&&grid.CurrentRow is{} current)current.Selected=true;
   UpdateDownloadButton();UpdateArchiveButton();UpdateHighlightedRepositoryLink();
  }
  finally{_switchingGrid=false;}
 }
 private void UpdateDownloadButton()
 {
  bool busy=_downloading||!_search.Enabled;
  _download.Enabled=!busy&&_activeGrid==_hubGrid&&_hubGrid.SelectedRows.Count>0;
  _viewQueue.Enabled=!busy&&_downloadQueue.Count>0;
  _startQueue.Enabled=!busy&&_downloadQueue.Count>0;
  _clearQueue.Enabled=!busy&&_downloadQueue.Count>0;
  _queueCount.Text=$"Queue: {_downloadQueue.Count}";
 }
 private void UpdateHighlightedRepositoryLink()
 {
  if(_activeGrid==_hubGrid&&SelectedHub is{} hub)_repositoryLink.Text=$"https://huggingface.co/{(Type=="model"?"":Type+"s/")}{hub.RepositoryId}";
  else if(_activeGrid==_localGrid&&SelectedLocal is{} local)_repositoryLink.Text=$"https://huggingface.co/{(local.Type=="model"?"":local.Type+"s/")}{local.RepositoryId}";
  else _repositoryLink.Clear();
 }
 private void ChangeGridFont(float delta){_gridFontSize=Math.Clamp(_gridFontSize+delta,7F,18F);foreach(var grid in new[]{_hubGrid,_localGrid}){grid.DefaultCellStyle.Font=new Font("Segoe UI",_gridFontSize);grid.ColumnHeadersDefaultCellStyle.Font=new Font("Segoe UI Semibold",_gridFontSize);grid.RowTemplate.Height=(int)(_gridFontSize*3.1F);}}
 private void RefreshProgress(){if(!_downloading||_latest is not{} p)return;double fileFraction=p.FileBytesTotal>0?Math.Clamp((double)p.FileBytesReceived/p.FileBytesTotal,0,1):0;_progress.SetProgress(fileFraction,p.Fraction);string fileEta=p.FileEstimatedRemaining is{} feta?FormatDuration(feta):p.FileBytesTotal>0&&p.FileBytesReceived>=p.FileBytesTotal?"complete":"calculating…";string repoEta=p.EstimatedRemaining is{} reta?FormatDuration(reta):p.TotalBytes>0&&p.TotalBytesReceived>=p.TotalBytes?"complete":"calculating…";_remainingTime.Text=$"File ETA: {fileEta}  |  Repo ETA: {repoEta}";_status.Text=$"Downloading file {p.FileNumber}/{p.FileCount} — repository {p.Percent:0.0}%";_activity.Text=$"Current file: {p.CurrentFile} | {FormatBytes(p.FileBytesReceived)} / {FormatBytes(p.FileBytesTotal)} | Repository: {FormatBytes(p.TotalBytesReceived)} / {FormatBytes(p.TotalBytes)}";}
 private static string FormatDuration(TimeSpan t){if(t<TimeSpan.Zero)t=TimeSpan.Zero;return t.TotalHours>=1?$"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}":$"{t.Minutes:00}:{t.Seconds:00}";}
 private static string FormatBytes(long b){string[] u=["B","KiB","MiB","GiB","TiB"];double n=b;int i=0;while(n>=1024&&i<u.Length-1){n/=1024;i++;}return $"{n:0.##} {u[i]}";}
 private void ShowError(Exception ex)=>MessageBox.Show(this,ex.Message,"Hugging Face Hub error",MessageBoxButtons.OK,MessageBoxIcon.Warning);
}