using System.ComponentModel;
using System.Diagnostics;

namespace SecretSanta.Desktop;

public sealed class EventForm : Form {
  private readonly ISecretSantaRepository _repository;
  private readonly IReadOnlyCollection<Participant> _selectedParticipants;
  private readonly EventService _eventService;
  private readonly AssignmentExportService _exportService = new();
  private readonly Action<string> _openFolder;
  private readonly Func<string, bool> _confirmOverwrite;
  private readonly Func<SecretSantaEvent, bool> _confirmDelete;
  private readonly Func<int, bool> _confirmEmails;
  private readonly Action<string> _openEmail;
  private readonly EventEmailService _emailService = new();
  private readonly IAppSettingsStore _settingsStore;
  private string _outputDirectory = "";
  private readonly Button _settingsButton = new() { Text = "Settings" };
  private readonly NumericUpDown _year = new() { Minimum = 1, Maximum = 9999, Value = DateTime.Today.Year, Width = 90 };
  private readonly CheckBox _excludePrevious = new() { Text = "Exclude previous pairings", AutoSize = true };
  private readonly Button _create = new() { Text = "Generate event", AutoSize = true };
  private readonly ComboBox _events = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 420 };
  private readonly Button _finalize = new() { Text = "Finalize", AutoSize = true };
  private readonly Button _export = new() { Text = "Export assignments", AutoSize = true };
  private readonly Button _openExportFolder = new() { Text = "Open event folder", AutoSize = true };
  private readonly Button _email = new() { Text = "New emails to participants", AutoSize = true };
  private readonly Button _delete = new() { Text = "Delete event", AutoSize = true };
  private readonly Button _retry = new() { Text = "Retry loading", AutoSize = true };
  private readonly Button _back = new() { Text = "Back: Participants" };
  private readonly Label _status = new() { AutoSize = true, MaximumSize = new Size(600, 0) };
  private bool _eventsLoaded;
  private bool _isBusy;
  private bool _settingsLoaded;
  private AppSettings _settings = new();

  internal bool IsBusy => _isBusy;
  internal event EventHandler? BackRequested;
  internal event EventHandler? SettingsRequested;

  public EventForm(ISecretSantaRepository repository, IReadOnlyCollection<Participant> selectedParticipants)
    : this(repository, selectedParticipants, OpenFolder) {
  }

  internal EventForm(ISecretSantaRepository repository, IReadOnlyCollection<Participant> selectedParticipants,
    IAppSettingsStore? settingsStore) : this(repository, selectedParticipants, OpenFolder, settingsStore: settingsStore) {
  }

  internal EventForm(
    ISecretSantaRepository repository,
    IReadOnlyCollection<Participant> selectedParticipants,
    Action<string> openFolder,
    Func<string, bool>? confirmOverwrite = null,
    IAppSettingsStore? settingsStore = null,
    Func<SecretSantaEvent, bool>? confirmDelete = null,
    Func<int, bool>? confirmEmails = null,
    Action<string>? openEmail = null
  ) {
    _repository = repository;
    _settingsStore = settingsStore ?? new RegistryAppSettingsStore();
    _selectedParticipants = selectedParticipants;
    _openFolder = openFolder;
    _confirmOverwrite = confirmOverwrite ?? ConfirmOverwrite;
    _confirmDelete = confirmDelete ?? ConfirmDelete;
    _confirmEmails = confirmEmails ?? ConfirmEmails;
    _openEmail = openEmail ?? OpenEmail;
    _eventService = new EventService(repository, new AssignmentService());
    Text = "Events";
    ClientSize = new Size(940, 380);
    MinimumSize = new Size(940, 380);
    StartPosition = FormStartPosition.CenterParent;

    var panel = new FlowLayoutPanel {
      Dock = DockStyle.Fill,
      FlowDirection = FlowDirection.TopDown,
      WrapContents = false,
      Padding = new Padding(12),
      AutoScroll = true
    };
    var createRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
    createRow.Controls.AddRange([new Label { Text = "Event year:", AutoSize = true, Margin = new Padding(3, 7, 3, 3) },
      _year, _excludePrevious, _create]);
    var actionRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
    actionRow.Controls.AddRange([_finalize, _export, _openExportFolder, _email]);
    var managementRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
    managementRow.Controls.AddRange([_delete, _retry]);
    var navigationRow = new Panel { Dock = DockStyle.Bottom, Size = new Size(ClientSize.Width, 70) };
    _back.Location = new Point(navigationRow.Width - 306, 10);
    _back.Size = new Size(176, 38);
    _back.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
    _back.BackColor = SystemColors.Highlight;
    _back.ForeColor = SystemColors.HighlightText;
    _back.Font = new Font(Font, FontStyle.Bold);
    _back.FlatStyle = FlatStyle.Flat;
    _back.UseVisualStyleBackColor = false;
    _settingsButton.Location = new Point(navigationRow.Width - 124, 10);
    _settingsButton.Size = new Size(100, 38);
    _settingsButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
    _settingsButton.BackColor = SystemColors.Control;
    _settingsButton.ForeColor = SystemColors.ControlText;
    _settingsButton.Font = new Font(Font, FontStyle.Bold);
    _settingsButton.FlatStyle = FlatStyle.Flat;
    _settingsButton.UseVisualStyleBackColor = false;
    navigationRow.Controls.AddRange([_back, _settingsButton]);
    panel.Controls.AddRange([
      new Label { Text = $"Selected participants: {_selectedParticipants.Count}", AutoSize = true },
      new Label { Text = "Select participants on the main screen before opening Events.", AutoSize = true },
      createRow,
      new Label { Text = "Saved events:", AutoSize = true, Margin = new Padding(3, 12, 3, 3) },
      _events, actionRow, managementRow, _status
    ]);
    Controls.Add(panel);
    Controls.Add(navigationRow);
    Shown += async (_, _) => {
      SetBusy(true);
      await LoadOutputFolderAsync();
      await LoadEventsAsync();
    };
    FormClosing += EventForm_FormClosing;
    _events.SelectedIndexChanged += (_, _) => UpdateButtons();
    _back.Click += (_, _) => BackRequested?.Invoke(this, EventArgs.Empty);
    _settingsButton.Click += async (_, _) => {
      SettingsRequested?.Invoke(this, EventArgs.Empty);
      SetBusy(true);
      try { await LoadOutputFolderAsync(); }
      finally { SetBusy(false); }
    };
    _create.Click += Create_Click;
    _finalize.Click += Finalize_Click;
    _export.Click += Export_Click;
    _email.Click += Email_Click;
    _delete.Click += Delete_Click;
    _openExportFolder.Click += OpenExportFolder_Click;
    _retry.Click += async (_, _) => await LoadEventsAsync();
    SetBusy(false);
  }

  private void EventForm_FormClosing(object? sender, FormClosingEventArgs e) {
    if (_isBusy && e.CloseReason == CloseReason.UserClosing) {
      e.Cancel = true;
      ShowBusyMessage();
    }
  }

  internal void ShowBusyMessage() => _status.Text = "Please wait for the current operation to finish.";

  private async Task LoadOutputFolderAsync() {
    try {
      _settings = await _settingsStore.LoadAsync();
      _settingsLoaded = true;
      foreach (var item in _events.Items.OfType<EventItem>()) {
        if (!_settings.EventExportDirectories.ContainsKey(item.Event.Id) && !string.IsNullOrWhiteSpace(item.Event.ExportDirectory)) {
          _settings.EventExportDirectories[item.Event.Id] = item.Event.ExportDirectory;
        }
      }
      _outputDirectory = JsonAppSettingsStore.ResolveExportDirectory(_settings.LastExportDirectory);
    } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) {
      _settingsLoaded = false;
      _outputDirectory = JsonAppSettingsStore.DefaultExportDirectory();
      MessageBox.Show(this, "Could not load app settings. The default output folder will be used. "
        + "Check the registry settings before exporting.", "Settings error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
  }

  private async Task LoadEventsAsync() {
    SetBusy(true);
    try {
      var events = await _repository.GetEventsAsync();
      _events.Items.Clear();
      foreach (var secretSantaEvent in events.OrderByDescending(item => item.Year).ThenByDescending(item => item.CreatedAt)) {
        if (!_settings.EventExportDirectories.ContainsKey(secretSantaEvent.Id)
          && !string.IsNullOrWhiteSpace(secretSantaEvent.ExportDirectory)) {
          _settings.EventExportDirectories[secretSantaEvent.Id] = secretSantaEvent.ExportDirectory;
        }
        _events.Items.Add(new EventItem(secretSantaEvent));
      }
      _eventsLoaded = true;
      _status.Text = events.Count == 0 ? "No saved events." : $"{events.Count} event(s) loaded.";
    } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) {
      _eventsLoaded = false;
      _status.Text = "Could not load events. Correct the storage problem and retry.";
      MessageBox.Show(this, _status.Text, "Storage error", MessageBoxButtons.OK, MessageBoxIcon.Error);
    } finally {
      SetBusy(false);
    }
  }

  private async void Create_Click(object? sender, EventArgs e) {
    SetBusy(true);
    try {
      var secretSantaEvent = await _eventService.CreateAsync((int)_year.Value, _selectedParticipants, _excludePrevious.Checked);
      foreach (var old in _events.Items.OfType<EventItem>().Where(item => item.Event.Status != EventStatus.Finalized).ToList()) {
        _events.Items.Remove(old);
      }
      var item = new EventItem(secretSantaEvent);
      _events.Items.Insert(0, item);
      _events.SelectedItem = item;
      _status.Text = "Assignments generated and saved. Finalize the event before exporting.";
    } catch (ArgumentException exception) {
      MessageBox.Show(this, exception.Message, "Cannot create event", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    } catch (InvalidOperationException) {
      MessageBox.Show(this, "A valid set of assignments could not be generated with these settings.",
        "Cannot create event", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) {
      MessageBox.Show(this, "Could not save or load event data. Check the storage location and try again.",
        "Storage error", MessageBoxButtons.OK, MessageBoxIcon.Error);
    } finally {
      SetBusy(false);
    }
  }

  private async void Finalize_Click(object? sender, EventArgs e) {
    if (_events.SelectedItem is not EventItem selected) {
      return;
    }
    if (MessageBox.Show(this, "Finalize this event? Its assignments will be used as history.", "Finalize event",
      MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) {
      return;
    }
    SetBusy(true);
    try {
      await _eventService.FinalizeAsync(selected.Event);
      var index = _events.SelectedIndex;
      _events.Items[index] = new EventItem(selected.Event);
      _events.SelectedIndex = index;
      _status.Text = "Event finalized. Assignments are ready to export.";
    } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException
      or InvalidOperationException) {
      MessageBox.Show(this, "Could not finalize the event. Check the event and storage location.",
        "Finalize error", MessageBoxButtons.OK, MessageBoxIcon.Error);
    } finally {
      SetBusy(false);
    }
  }

  private async void Export_Click(object? sender, EventArgs e) {
    if (_events.SelectedItem is not EventItem selected) {
      return;
    }
    SetBusy(true);
    try {
      var destination = GetOutputFolder();
      var result = await _exportService.ExportWithConfirmationAsync(selected.Event, destination, _confirmOverwrite);
      var path = Path.GetFullPath(result.Directory);
      var outcome = result.Exported ? "Exported to" : "Export cancelled. Existing folder:";
      _status.Text = $"{outcome} {path}";
      _settings.EventExportDirectories[selected.Event.Id] = path;
      if (result.Exported) {
        _settings.LastExportDirectory = destination;
      }
      try {
        if (!_settingsLoaded) {
          throw new IOException("App settings could not be loaded and will not be overwritten.");
        }
        await _settingsStore.SaveAsync(_settings);
      } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) {
        _status.Text = $"{outcome} {path}; event folder was not saved in settings.";
        MessageBox.Show(this, "The event folder is available for this session, but could not be saved in settings. "
          + "Check the registry settings before restarting.", "Settings error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
      }
    } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException
      or InvalidOperationException or NotSupportedException) {
      MessageBox.Show(this, $"Export failed: {exception.Message}\n\nSome files may have been created or replaced.",
        "Export error", MessageBoxButtons.OK, MessageBoxIcon.Error);
    } finally {
      SetBusy(false);
    }
  }

  private async void Delete_Click(object? sender, EventArgs e) {
    if (_events.SelectedItem is not EventItem selected || !_confirmDelete(selected.Event)) {
      return;
    }
    SetBusy(true);
    try {
      await _repository.DeleteEventAsync(selected.Event.Id);
      _events.Items.Remove(selected);
      _status.Text = "Event deleted. Exported files were not deleted.";
      if (_settings.EventExportDirectories.Remove(selected.Event.Id)) {
        try {
          if (!_settingsLoaded) {
            throw new IOException("App settings could not be loaded and will not be overwritten.");
          }
          await _settingsStore.SaveAsync(_settings);
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) {
          _status.Text += " Its folder setting could not be removed.";
          MessageBox.Show(this, "The event was deleted, but its folder setting could not be removed from the registry.",
            "Settings error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
      }
    } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidOperationException) {
      MessageBox.Show(this, $"Could not delete the event: {exception.Message}", "Delete error", MessageBoxButtons.OK, MessageBoxIcon.Error);
    } finally {
      SetBusy(false);
    }
  }

  private async void Email_Click(object? sender, EventArgs e) {
    if (_events.SelectedItem is not EventItem selected) {
      return;
    }
    SetBusy(true);
    var opened = 0;
    try {
      var participants = await _repository.GetParticipantsAsync();
      var links = _emailService.CreateDraftLinks(selected.Event, participants);
      if (!_confirmEmails(links.Count)) {
        return;
      }
      foreach (var link in links) {
        _openEmail(link);
        opened++;
      }
      _status.Text = $"Requested {opened} email draft(s). Attach each giver's assignment before sending.";
    } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException
      or InvalidOperationException or ArgumentException or Win32Exception) {
      MessageBox.Show(this, $"Could not create all email drafts. {opened} draft(s) were requested.\n\n{exception.Message}",
        "Email error", MessageBoxButtons.OK, MessageBoxIcon.Error);
    } finally {
      SetBusy(false);
    }
  }

  private bool ConfirmDelete(SecretSantaEvent secretSantaEvent) => MessageBox.Show(this,
    $"Delete the {secretSantaEvent.Year} {secretSantaEvent.Status} event? This removes its assignment history. Exported files will not be deleted.",
    "Delete event", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

  private bool ConfirmEmails(int count) => MessageBox.Show(this,
    $"Open {count} separate email drafts? You must attach each giver's assignment file manually and verify the recipient before sending.",
    "Create email drafts", MessageBoxButtons.OKCancel, MessageBoxIcon.Information, MessageBoxDefaultButton.Button2) == DialogResult.OK;

  private static void OpenEmail(string link) => Process.Start(new ProcessStartInfo(link) { UseShellExecute = true });

  private string GetOutputFolder() {
    var path = _outputDirectory.Trim();
    if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) || !Directory.Exists(path)) {
      throw new DirectoryNotFoundException("Choose an existing, absolute output folder.");
    }
    return Path.GetFullPath(path);
  }

  private bool ConfirmOverwrite(string directory) {
    return MessageBox.Show(this,
      $"The event folder already exists:\n{directory}\n\nOverwrite matching assignment files?",
      "Confirm overwrite", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2)
      == DialogResult.OK;
  }

  private void OpenExportFolder_Click(object? sender, EventArgs e) {
    try {
      var path = GetSelectedEventDirectory();
      if (path == null) {
        throw new DirectoryNotFoundException("The selected event's exported folder no longer exists or cannot be accessed.");
      }
      _openFolder(path);
    } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException
      or InvalidOperationException or Win32Exception) {
      MessageBox.Show(this, $"Could not open the event folder: {exception.Message}",
        "Open folder error", MessageBoxButtons.OK, MessageBoxIcon.Error);
      UpdateButtons();
    }
  }

  private string? GetSelectedEventDirectory() {
    if (_events.SelectedItem is not EventItem selected || selected.Event.Status != EventStatus.Finalized
      || !_settings.EventExportDirectories.TryGetValue(selected.Event.Id, out var path)
      || string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) || !Directory.Exists(path)) {
      return null;
    }
    return path;
  }

  private static void OpenFolder(string path) {
    var startInfo = new ProcessStartInfo("explorer.exe") { UseShellExecute = false };
    startInfo.ArgumentList.Add(path);
    Process.Start(startInfo);
  }

  private void SetBusy(bool busy) {
    _isBusy = busy;
    var enabled = !busy && _eventsLoaded;
    _year.Enabled = enabled;
    _excludePrevious.Enabled = enabled;
    _create.Enabled = enabled;
    _events.Enabled = enabled;
    _settingsButton.Enabled = !busy && SettingsRequested != null;
    _back.Enabled = !busy;
    _retry.Visible = !_eventsLoaded;
    _retry.Enabled = !busy;
    UpdateButtons();
  }

  private void UpdateButtons() {
    var status = (_events.SelectedItem as EventItem)?.Event.Status;
    _finalize.Enabled = !_isBusy && _eventsLoaded && status == EventStatus.Generated;
    _export.Enabled = !_isBusy && _eventsLoaded && status == EventStatus.Finalized;
    _openExportFolder.Enabled = !_isBusy && _eventsLoaded && GetSelectedEventDirectory() != null;
    _email.Enabled = !_isBusy && _eventsLoaded && status == EventStatus.Finalized;
    _delete.Enabled = !_isBusy && _eventsLoaded && status != null;
  }

  private sealed record EventItem(SecretSantaEvent Event) {
    public override string ToString() => $"{Event.Year} - {Event.Status} - {Event.Id}";
  }
}
