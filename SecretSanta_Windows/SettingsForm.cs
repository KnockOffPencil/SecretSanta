using System.ComponentModel;
using System.Diagnostics;

namespace SecretSanta.Desktop;

internal sealed class SettingsForm : Form {
  private readonly StorageLocation _location;
  private readonly IAppSettingsStore _store;
  private readonly Func<string, string?> _chooseFolder;
  private readonly Action<string> _openFolder;
  private readonly Func<IReadOnlyList<string>, bool> _confirmConflicts;
  private readonly TextBox _output = new() { Width = 430, AccessibleName = "Output folder" };
  private readonly TextBox _data = new() { Width = 430, AccessibleName = "App data folder" };
  private readonly Button _save = new() { Text = "Save", AutoSize = true };
  private readonly Button _cancel = new() { Text = "Cancel", AutoSize = true };
  private readonly FlowLayoutPanel _panel = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(12), AutoScroll = true };
  private AppSettings? _settings;
  private bool _busy;

  public SettingsForm(StorageLocation location, IAppSettingsStore store,
    Func<string, string?>? chooseFolder = null, Action<string>? openFolder = null,
    Func<IReadOnlyList<string>, bool>? confirmConflicts = null) {
    _location = location;
    _store = store;
    _chooseFolder = chooseFolder ?? ChooseFolder;
    _openFolder = openFolder ?? OpenFolder;
    _confirmConflicts = confirmConflicts ?? ConfirmConflicts;
    Text = "Settings";
    ClientSize = new Size(700, 230);
    MinimumSize = new Size(700, 269);
    StartPosition = FormStartPosition.CenterParent;
    _panel.Controls.Add(new Label { Text = "Output folder:", AutoSize = true });
    _panel.Controls.Add(FolderRow(_output));
    _panel.Controls.Add(new Label { Text = "App data folder:", AutoSize = true, Margin = new Padding(3, 10, 3, 3) });
    _panel.Controls.Add(FolderRow(_data));
    var actions = new FlowLayoutPanel { AutoSize = true };
    actions.Controls.AddRange([_save, _cancel]);
    _panel.Controls.Add(actions);
    Controls.Add(_panel);
    _save.Enabled = false;
    _cancel.Click += (_, _) => Close();
    _save.Click += Save_Click;
    Shown += async (_, _) => await LoadSettingsAsync();
    FormClosing += (_, e) => { if (_busy && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };
  }

  private FlowLayoutPanel FolderRow(TextBox input) {
    var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
    var browse = new Button { Text = "Browse...", AutoSize = true };
    var open = new Button { Text = "Open folder", AutoSize = true };
    browse.Click += (_, _) => {
      var selected = _chooseFolder(input.Text);
      if (selected != null) input.Text = selected;
    };
    open.Click += (_, _) => {
      try {
        _openFolder(ValidateFolder(input.Text));
      } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or Win32Exception or InvalidOperationException) {
        MessageBox.Show(this, $"Could not open folder: {exception.Message}", "Settings error", MessageBoxButtons.OK, MessageBoxIcon.Error);
      }
    };
    row.Controls.AddRange([input, browse, open]);
    return row;
  }

  private async Task LoadSettingsAsync() {
    try {
      _settings = await _store.LoadAsync();
      _output.Text = JsonAppSettingsStore.ResolveExportDirectory(_settings.LastExportDirectory);
      _data.Text = _location.GetAvailableDirectory();
      _save.Enabled = true;
    } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) {
      MessageBox.Show(this, $"Could not load settings: {exception.Message}\n\nNo changes can be saved.", "Settings error", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
  }

  private async void Save_Click(object? sender, EventArgs e) {
    if (_settings == null) return;
    try {
      var output = ValidateFolder(_output.Text);
      var data = ValidateFolder(_data.Text);
      var moving = !StringComparer.OrdinalIgnoreCase.Equals(Path.TrimEndingDirectorySeparator(data), Path.TrimEndingDirectorySeparator(_location.GetAvailableDirectory()));
      var conflicts = moving ? _location.Conflicts(data) : [];
      if (conflicts.Count > 0 && !_confirmConflicts(conflicts)) return;
      _busy = true;
      _panel.Enabled = false;
      var updated = new AppSettings { LastExportDirectory = output, EventExportDirectories = new(_settings.EventExportDirectories) };
      await _location.SaveAsync(data, updated, conflicts);
      _busy = false;
      DialogResult = DialogResult.OK;
      Close();
    } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ArgumentException or NotSupportedException) {
      MessageBox.Show(this, $"Could not complete the settings change: {exception.Message}\n\nThe move may already have taken effect. Restart after correcting the problem if recovery is needed.", "Settings error", MessageBoxButtons.OK, MessageBoxIcon.Error);
    } finally {
      _busy = false;
      if (!IsDisposed) { _panel.Enabled = true; _save.Enabled = _settings != null; }
    }
  }

  private string? ChooseFolder(string current) {
    using var dialog = new FolderBrowserDialog { Description = "Choose an existing folder" };
    if (Directory.Exists(current)) dialog.InitialDirectory = current;
    return dialog.ShowDialog(this) == DialogResult.OK ? dialog.SelectedPath : null;
  }

  private static void OpenFolder(string path) {
    var info = new ProcessStartInfo("explorer.exe") { UseShellExecute = false };
    info.ArgumentList.Add(path);
    Process.Start(info);
  }

  private bool ConfirmConflicts(IReadOnlyList<string> conflicts) => MessageBox.Show(this,
    "The selected folder already contains: " + string.Join(", ", conflicts) + ".\n\nReplace these files with the current app data?",
    "Replace app data?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

  private static string ValidateFolder(string input) {
    var path = input.Trim();
    if (!Path.IsPathFullyQualified(path) || !Directory.Exists(path)) throw new DirectoryNotFoundException("Choose an existing, absolute folder.");
    return Path.GetFullPath(path);
  }
}
