using HuggingFaceRepositoryExplorer.Models;
using HuggingFaceRepositoryExplorer.Services;

namespace HuggingFaceRepositoryExplorer;

public sealed class MainForm : Form
{
    private readonly HuggingFaceHubClient _hub = new();
    private readonly ComboBox _kind = new();
    private readonly TextBox _query = new();
    private readonly TextBox _token = new();
    private readonly TextBox _archive = new();
    private readonly DataGridView _repos = new();
    private readonly DataGridView _files = new();
    private readonly Label _status = new();
    private readonly ProgressBar _progress = new();
    private readonly Button _search = new();
    private readonly Button _download = new();
    private readonly CancellationTokenSource _closing = new();
    private HubRepository? Selected => _repos.CurrentRow?.DataBoundItem as HubRepository;

    public MainForm()
    {
        Text = "Hugging Face Repository Explorer";
        MinimumSize = new Size(1050, 680);
        Size = new Size(1320, 820);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(17, 24, 39);
        ForeColor = Color.FromArgb(229, 231, 235);
        Font = new Font("Segoe UI", 9.5F);
        BuildInterface();
        Shown += async (_, _) => await SearchHubAsync();
        FormClosed += (_, _) => { _closing.Cancel(); _hub.Dispose(); };
    }

    private void BuildInterface()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(18), BackColor = BackColor };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 105));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        Controls.Add(root);

        var masthead = new Panel { Dock = DockStyle.Fill };
        masthead.Controls.Add(new Label { Text = "HUGGING FACE  /  HUB EXPLORER", Font = new Font("Segoe UI", 10, FontStyle.Bold), ForeColor = Color.FromArgb(250, 204, 21), AutoSize = true, Location = new Point(0, 2) });
        masthead.Controls.Add(new Label { Text = "Discover. Inspect. Archive.", Font = new Font("Segoe UI Semibold", 22), ForeColor = Color.White, AutoSize = true, Location = new Point(0, 25) });
        root.Controls.Add(masthead, 0, 0);

        var controls = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 2, Padding = new Padding(10), BackColor = Color.FromArgb(31, 41, 55) };
        controls.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
        controls.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        controls.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
        controls.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
        controls.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105));
        _kind.DropDownStyle = ComboBoxStyle.DropDownList;
        _kind.Items.AddRange(["Models", "Datasets", "Spaces"]);
        _kind.SelectedIndex = 0;
        StyleInput(_kind);
        _query.PlaceholderText = "Search by repository name or keyword";
        _query.Dock = DockStyle.Fill;
        StyleInput(_query);
        _search.Text = "Search Hub";
        StyleButton(_search, Color.FromArgb(217, 119, 6));
        _search.Click += async (_, _) => await SearchHubAsync();
        controls.Controls.Add(_kind, 0, 0);
        controls.Controls.Add(_query, 1, 0);
        controls.Controls.Add(_search, 2, 0);

        var tokenLabel = new Label { Text = "Optional HF access token", Dock = DockStyle.Fill, ForeColor = Color.Silver, TextAlign = ContentAlignment.MiddleLeft };
        _token.PasswordChar = '●';
        _token.Dock = DockStyle.Fill;
        StyleInput(_token);
        var pathLabel = new Label { Text = "Archive destination", Dock = DockStyle.Fill, ForeColor = Color.Silver, TextAlign = ContentAlignment.MiddleLeft };
        _archive.Text = @"D:\HuggingfaceArchive";
        _archive.Dock = DockStyle.Fill;
        StyleInput(_archive);
        var browse = new Button { Text = "Browse…" };
        StyleButton(browse, Color.FromArgb(75, 85, 99));
        browse.Click += (_, _) =>
        {
            using var dialog = new FolderBrowserDialog { SelectedPath = _archive.Text };
            if (dialog.ShowDialog(this) == DialogResult.OK) _archive.Text = dialog.SelectedPath;
        };
        controls.Controls.Add(tokenLabel, 0, 1);
        controls.Controls.Add(_token, 1, 1);
        controls.Controls.Add(pathLabel, 2, 1);
        controls.Controls.Add(_archive, 3, 1);
        controls.Controls.Add(browse, 4, 1);
        root.Controls.Add(controls, 0, 1);

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, SplitterDistance = 400, Panel1MinSize = 300, Panel2MinSize = 280, BackColor = BackColor };
        ConfigureGrid(_repos);
        _repos.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "RepositoryId", HeaderText = "REPOSITORY", Width = 260 });
        _repos.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Downloads", HeaderText = "DOWNLOADS", Width = 105 });
        _repos.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Likes", HeaderText = "LIKES", Width = 65 });
        _repos.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PipelineTag", HeaderText = "TASK", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _repos.SelectionChanged += async (_, _) => await LoadRepositoryFilesAsync();
        split.Panel1.Controls.Add(_repos);

        var detail = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(12), BackColor = Color.FromArgb(31, 41, 55) };
        detail.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        detail.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        detail.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        detail.Controls.Add(new Label { Text = "REPOSITORY FILES", Dock = DockStyle.Fill, ForeColor = Color.FromArgb(250, 204, 21), Font = new Font("Segoe UI", 10, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        ConfigureGrid(_files);
        _files.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Path", HeaderText = "FILE PATH", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _files.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "SizeLabel", HeaderText = "SIZE", Width = 90 });
        detail.Controls.Add(_files, 0, 1);
        _download.Text = "Download complete repository";
        StyleButton(_download, Color.FromArgb(13, 148, 136));
        _download.Click += async (_, _) => await DownloadSelectedAsync();
        detail.Controls.Add(_download, 0, 2);
        split.Panel2.Controls.Add(detail);
        root.Controls.Add(split, 0, 2);

        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
        _status.Text = "Ready — connected to the public Hub API";
        _status.ForeColor = Color.Silver;
        _status.TextAlign = ContentAlignment.MiddleLeft;
        _progress.Dock = DockStyle.Fill;
        footer.Controls.Add(_status, 0, 0);
        footer.Controls.Add(_progress, 1, 0);
        root.Controls.Add(footer, 0, 3);
    }

    private static void ConfigureGrid(DataGridView grid)
    {
        grid.Dock = DockStyle.Fill;
        grid.BackgroundColor = Color.FromArgb(31, 41, 55);
        grid.BorderStyle = BorderStyle.None;
        grid.GridColor = Color.FromArgb(55, 65, 81);
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(55, 65, 81);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        grid.DefaultCellStyle.BackColor = Color.FromArgb(31, 41, 55);
        grid.DefaultCellStyle.ForeColor = Color.FromArgb(229, 231, 235);
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(13, 148, 136);
        grid.DefaultCellStyle.SelectionForeColor = Color.White;
        grid.RowHeadersVisible = false;
        grid.AllowUserToAddRows = false;
        grid.ReadOnly = true;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.AutoGenerateColumns = false;
    }

    private static void StyleInput(Control control)
    {
        control.BackColor = Color.FromArgb(17, 24, 39);
        control.ForeColor = Color.White;
        control.Font = new Font("Segoe UI", 9.5F);
        control.Margin = new Padding(4);
    }

    private static void StyleButton(Button button, Color color)
    {
        button.BackColor = color;
        button.ForeColor = Color.White;
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.Font = new Font("Segoe UI Semibold", 9F);
        button.Dock = DockStyle.Fill;
        button.Margin = new Padding(4);
    }

    private string RepositoryType => _kind.SelectedIndex switch { 1 => "dataset", 2 => "space", _ => "model" };

    private async Task SearchHubAsync()
    {
        try
        {
            _hub.SetToken(_token.Text);
            _search.Enabled = false;
            _status.Text = "Searching Hugging Face Hub…";
            var found = await _hub.SearchAsync(RepositoryType, _query.Text.Trim(), 100, _closing.Token);
            _repos.DataSource = null;
            _repos.DataSource = found.ToList();
            _status.Text = $"{found.Count:N0} repositories found";
            if (found.Count > 0) await LoadRepositoryFilesAsync();
            else _files.DataSource = null;
        }
        catch (Exception ex) { ShowError(ex); }
        finally { _search.Enabled = true; }
    }

    private async Task LoadRepositoryFilesAsync()
    {
        if (Selected is not { } repo) return;
        try
        {
            _hub.SetToken(_token.Text);
            _files.DataSource = null;
            var entries = await _hub.GetFilesAsync(RepositoryType, repo.RepositoryId, "main", _closing.Token);
            var fileEntries = entries.Where(x => x.Type == "file").ToList();
            _files.DataSource = fileEntries;
            _status.Text = $"{repo.RepositoryId} — {fileEntries.Count:N0} files";
        }
        catch (Exception ex) { _status.Text = "Unable to load repository tree"; ShowError(ex); }
    }

    private async Task DownloadSelectedAsync()
    {
        if (Selected is not { } repo) { MessageBox.Show(this, "Select a repository first."); return; }
        if (string.IsNullOrWhiteSpace(_archive.Text)) { MessageBox.Show(this, "Choose an archive destination."); return; }
        try
        {
            _hub.SetToken(_token.Text);
            _download.Enabled = false;
            _progress.Value = 0;
            var progress = new Progress<(int Current, int Total, string File)>(p =>
            {
                _progress.Maximum = Math.Max(1, p.Total);
                _progress.Value = Math.Min(p.Current, _progress.Maximum);
                _status.Text = $"Downloading {p.Current}/{p.Total}: {p.File}";
            });
            await _hub.DownloadRepositoryAsync(RepositoryType, repo.RepositoryId, "main", _archive.Text, progress, _closing.Token);
            _status.Text = "Archive complete: " + Path.Combine(_archive.Text, RepositoryType + "s", repo.RepositoryId);
            MessageBox.Show(this, "Repository download completed.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { ShowError(ex); }
        finally { _download.Enabled = true; }
    }

    private void ShowError(Exception ex) =>
        MessageBox.Show(this, ex.Message, "Hugging Face Hub error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
}