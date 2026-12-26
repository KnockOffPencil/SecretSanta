using System.Diagnostics;
using System.Runtime.InteropServices;
using SecretSanta.Desktop;

internal static class UiChecks {
  public static void Run(SecretSantaEvent exportedEvent, string outputDirectory, ISecretSantaRepository repository) =>
    RunOnUiThread(() => {
      CheckParticipantForm();
      CheckNavigation();
      CheckSorting();
      CheckSettings();
      CheckEventForm();
      CheckExportOverwrite(exportedEvent, outputDirectory, repository);
      CheckOpenEventFolder(exportedEvent, outputDirectory);
      CheckEmailAndDelete(exportedEvent, outputDirectory, repository);
    });

  public static void RunNavigation() => RunOnUiThread(CheckNavigation);
  public static void RunSorting() => RunOnUiThread(CheckSorting);
  public static void RunSettings() => RunOnUiThread(CheckSettings);
  public static void RunEventWorkflow() => RunOnUiThread(CheckEventForm);

  public static async Task RunExportAsync() {
    var root = Path.Combine(Path.GetTempPath(), "SecretSantaExportUi-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root);
    try {
      var repository = new JsonSecretSantaRepository(Path.Combine(root, "data"));
      var participants = new[] { new Participant { FullName = "Alice" }, new Participant { FullName = "Bob" } };
      var service = new EventService(repository, new AssignmentService());
      var item = await service.CreateAsync(2026, participants, false);
      await service.FinalizeAsync(item);
      var output = await new AssignmentExportService().ExportAsync(item, Path.Combine(root, "exports"));
      File.WriteAllText(Path.Combine(output, "Alice.txt"), "do not overwrite");
      RunOnUiThread(() => { CheckExportOverwrite(item, output, repository); CheckOpenEventFolder(item, output); });
    } finally { Directory.Delete(root, true); }
  }

  private static void RunOnUiThread(Action checks) {
    Exception? failure = null;
    var thread = new Thread(() => {
      using var host = new Form { ShowInTaskbar = false, WindowState = FormWindowState.Minimized };
      host.Shown += (_, _) => {
        try {
          checks();
        } catch (Exception exception) {
          failure = exception;
        } finally {
          host.Close();
        }
      };
      Application.Run(host);
    });
    thread.IsBackground = true;
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    if (!thread.Join(TimeSpan.FromSeconds(15))) {
      throw new TimeoutException("Event form UI check timed out.");
    }
    if (failure != null) {
      throw new InvalidOperationException("Event form UI check failed.", failure);
    }
  }

  private static void CheckParticipantForm() {
    var alice = new Participant { FullName = "Alice", Email = "alice@example.com", IsActive = false };
    var repository = new ParticipantRepository(alice);
    using var form = new Form1(repository);
    form.Show();
    var grid = Find<DataGridView>(form, _ => true);
    var action = Find<Button>(form, button => button.Text == "Add participant");
    var clear = Find<Button>(form, button => button.Text == "New participant");
    var delete = Find<Button>(form, button => button.Text == "Delete");
    var next = Find<Button>(form, button => button.Text == "Next: Events");
    var inputs = grid.Parent!.Controls.OfType<TextBox>().OrderBy(input => input.Left).ToArray();
    WaitUntil(() => action.Enabled && grid.Rows.Count == 1);
    Require(grid.SelectedRows.Count == 0 && !delete.Enabled, "initially ready to add");
    Require(next.Font.Bold && next.Width > delete.Width, "next phase is visually emphasized");

    grid.CurrentCell = grid.Rows[0].Cells[1];
    grid.Rows[0].Selected = true;
    Require(action.Text == "Save changes" && delete.Enabled, "selection enters edit mode");
    Require(inputs[0].Text == "Alice" && inputs[1].Text == "alice@example.com", "selection fills fields");
    inputs[0].Text = "Alice Updated";
    action.PerformClick();
    WaitUntil(() => repository.Participants[0].FullName == "Alice Updated");
    Require(repository.Participants.Count == 1 && repository.Participants[0].Id == alice.Id
      && !repository.Participants[0].IsActive, "save updates existing participant and keeps participation");

    clear.PerformClick();
    Require(grid.SelectedRows.Count == 0 && grid.CurrentCell == null && inputs.All(input => input.Text == ""),
      "new participant clears selection and fields");
    Require(action.Text == "Add participant" && !delete.Enabled, "new participant enters add mode");
    grid.CurrentCell = grid.Rows[0].Cells[1];
    grid.Rows[0].Selected = true;
    Require(action.Text == "Save changes" && inputs[0].Text == "Alice Updated", "same row can be reselected");
    clear.PerformClick();
    inputs[0].Text = "Bob";
    inputs[1].Text = "bob@example.com";
    action.PerformClick();
    WaitUntil(() => repository.Participants.Count == 2 && action.Enabled);
    Require(repository.Participants.Any(participant => participant.FullName == "Bob" && participant.IsActive),
      "add creates a new active participant");
    Require(action.Text == "Add participant" && grid.SelectedRows.Count == 0 && inputs.All(input => input.Text == ""),
      "successful add returns to empty add mode");
    form.Close();
  }

  private static void CheckNavigation() {
    var repository = new DelayedRepository {
      Participants = [new Participant { FullName = "Alice" }, new Participant { FullName = "Bob" }]
    };
    using var form = new Form1(repository, new TestSettingsStore());
    form.Show();
    var next = Find<Button>(form, button => button.Text == "Next: Events");
    var grid = Find<DataGridView>(form, _ => true);
    var inputs = grid.Parent!.Controls.OfType<TextBox>().OrderBy(input => input.Left).ToArray();
    WaitUntil(() => next.Enabled && grid.Rows.Count == 2);
    Require(grid.SelectedRows.Count == 0 && grid.CurrentCell == null && inputs.All(input => input.Text == ""),
      "participants initially opens without a selected row");
    inputs[0].Text = "Unfinished entry";
    var nextBounds = form.RectangleToClient(next.RectangleToScreen(next.ClientRectangle));
    var window = form.Handle;
    var openForms = Application.OpenForms.Count;
    next.PerformClick();
    var create = Find<Button>(form, button => button.Text == "Generate event");
    var back = Find<Button>(form, button => button.Text == "Back: Participants");
    WaitUntil(() => create.Enabled);
    Require(form.Handle == window && Application.OpenForms.Cast<Form>().Count(item => item.TopLevel) == openForms
      && create.FindForm() is EventForm { TopLevel: false }, "events are hosted inside the original window");
    var page = create.FindForm()!;
    var email = Find<Button>(form, button => button.Text == "New emails to participants");
    Require(page.ClientSize == form.ClientSize && page.ClientRectangle.Contains(page.RectangleToClient(email.RectangleToScreen(email.ClientRectangle))),
      "event page fits the main window and email action is visible");
    Require(form.RectangleToClient(back.RectangleToScreen(back.ClientRectangle)) == nextBounds
      && back.BackColor == next.BackColor && back.ForeColor == next.ForeColor && back.Font.Bold == next.Font.Bold
      && back.FlatStyle == next.FlatStyle && back.UseVisualStyleBackColor == next.UseVisualStyleBackColor,
      "back button matches next button position and appearance");
    var originalSize = form.ClientSize;
    form.ClientSize = new Size(originalSize.Width + 120, originalSize.Height + 80);
    Application.DoEvents();
    var resizedBack = form.RectangleToClient(back.RectangleToScreen(back.ClientRectangle));
    Require(form.ClientSize.Width - resizedBack.Right == 130 && form.ClientSize.Height - resizedBack.Bottom == 22,
      "back button retains bottom-right margins after resizing");
    Require(!grid.Visible && Find<Label>(form, label => label.Text == "Selected participants: 2").Visible,
      "events page displays selected participant count");
    create.PerformClick();
    WaitUntil(() => repository.SaveStarted);
    Require(!back.Enabled, "back disabled while event operation is in progress");
    form.Close();
    Require(!form.IsDisposed && !grid.Visible, "main window cannot close during event operation");
    repository.CompleteSave();
    WaitUntil(() => back.Enabled && create.Enabled);
    back.PerformClick();
    Require(grid.Visible && inputs[0].Text == "Unfinished entry" && form.Handle == window,
      "back restores participant page and unsaved input in same window");
    Require(form.RectangleToClient(next.RectangleToScreen(next.ClientRectangle)) == resizedBack,
      "next button matches back position after resizing");
    form.ClientSize = originalSize;
    var action = Find<Button>(form, button => button.Text == "Add participant");
    inputs[0].Text = "Carol";
    action.PerformClick();
    WaitUntil(() => action.Enabled && grid.Rows.Count == 3);
    grid.CurrentCell = grid.Rows[0].Cells[1];
    grid.Rows[0].Selected = true;
    Require(action.Text == "Save changes", "selection enters edit mode before navigating");
    next.PerformClick();
    create = Find<Button>(form, button => button.Text == "Generate event");
    back = Find<Button>(form, button => button.Text == "Back: Participants");
    WaitUntil(() => create.Enabled);
    Require(Find<Label>(form, label => label.Text == "Selected participants: 3").Visible,
      "reopening events uses updated participant selection");
    Require(Find<ComboBox>(form, _ => true).Items.Count == 1, "saved event is reloaded when returning to events");
    back.PerformClick();
    Require(grid.Visible && grid.Rows.Count == 3 && grid.SelectedRows.Count == 0 && grid.CurrentCell == null
      && inputs.All(input => input.Text == "") && action.Text == "Add participant", "return clears selected row and unchanged fields");
    grid.CurrentCell = grid.Rows[0].Cells[1];
    grid.Rows[0].Selected = true;
    inputs[0].Text = "Unsaved edit";
    next.PerformClick();
    create = Find<Button>(form, button => button.Text == "Generate event");
    back = Find<Button>(form, button => button.Text == "Back: Participants");
    WaitUntil(() => create.Enabled);
    back.PerformClick();
    Require(grid.SelectedRows.Count == 0 && grid.CurrentCell == null && action.Text == "Add participant"
      && inputs[0].Text == "Unsaved edit", "return deselects row without discarding unsaved edits");
    form.Close();
  }

  private static void CheckSorting() {
    var alice = new Participant { FullName = "Alice", Email = "z@example.com", IsActive = true };
    var bob = new Participant { FullName = "Bob", Email = "a@example.com", IsActive = false };
    var carol = new Participant { FullName = "Carol", Email = "m@example.com", IsActive = true };
    var repository = new DelayedRepository { Participants = [carol, bob, alice] };
    using var form = new Form1(repository, new TestSettingsStore());
    form.Show();
    var grid = Find<DataGridView>(form, _ => true);
    var next = Find<Button>(form, button => button.Text == "Next: Events");
    var action = Find<Button>(form, button => button.Text == "Add participant");
    var inputs = grid.Parent!.Controls.OfType<TextBox>().OrderBy(input => input.Left).ToArray();
    WaitUntil(() => next.Enabled && grid.Rows.Count == 3);
    Require(grid.Columns[0].HeaderText == "Active", "active header label");
    Require(grid.Columns.Cast<DataGridViewColumn>().All(column =>
      column.AutoSizeMode == DataGridViewAutoSizeColumnMode.NotSet || column.AutoSizeMode == DataGridViewAutoSizeColumnMode.None),
      "participant columns allow manual resizing");
    inputs[0].Text = "Unsaved new participant";
    ClickHeader(grid, 0);
    Require(grid.CurrentCell == null, "active header sort does not set a current cell");
    Require(grid.SelectedRows.Count == 0, "active header sort does not select the first row");
    Require(action.Text == "Add participant" && inputs[0].Text == "Unsaved new participant",
      "active header sort preserves unsaved input");
    ClickHeader(grid, 1);
    Require(grid.Rows.Cast<DataGridViewRow>().Select(row => RowParticipant(row).FullName)
      .SequenceEqual(["Alice", "Bob", "Carol"]), "name ascending");
    Require(grid.CurrentCell == null && grid.SelectedRows.Count == 0 && action.Text == "Add participant"
      && inputs[0].Text == "Unsaved new participant", "header sort preserves no selection and unsaved input");
    ClickHeader(grid, 1);
    Require(RowParticipant(grid.Rows[0]).Id == carol.Id
      && grid.Columns[1].HeaderCell.SortGlyphDirection == SortOrder.Descending, "name descending and glyph");
    ClickHeader(grid, 2);
    Require(grid.Rows.Cast<DataGridViewRow>().Select(row => RowParticipant(row).Id)
      .SequenceEqual([bob.Id, carol.Id, alice.Id]), "email ascending");
    Require(grid.Columns[1].HeaderCell.SortGlyphDirection == SortOrder.None, "previous sort glyph cleared");
    ClickHeader(grid, 2);
    Require(RowParticipant(grid.Rows[0]).Id == alice.Id, "email descending");
    grid.CurrentCell = grid.Rows[1].Cells[1];
    grid.Rows[1].Selected = true;
    var selected = RowParticipant(grid.Rows[1]);
    inputs[0].Text = "Unsaved edit";
    ClickHeader(grid, 0);
    Require(!RowParticipant(grid.Rows[0]).IsActive && grid.Columns[0].HeaderCell.SortGlyphDirection == SortOrder.Ascending,
      "active ascending");
    Require(grid.SelectedRows.Count == 1 && RowParticipant(grid.SelectedRows[0]).Id == selected.Id
      && action.Text == "Save changes" && inputs[0].Text == "Unsaved edit", "sort preserves selected participant and unsaved edit");
    ClickHeader(grid, 0);
    Require(RowParticipant(grid.Rows[0]).IsActive && !RowParticipant(grid.Rows[2]).IsActive,
      "active descending");
    Require(repository.Participants.Count == 3 && repository.ParticipantSaveCount == 0
      && !bob.IsActive && alice.IsActive && carol.IsActive, "sorting does not write or change participants");
    action.PerformClick();
    WaitUntil(() => action.Enabled && repository.Participants.Any(item => item.Id == selected.Id && item.FullName == "Unsaved edit"));
    Require(grid.Columns[0].HeaderCell.SortGlyphDirection == SortOrder.None, "editing clears stale sort indicator");
    ClickHeader(grid, 0);
    var bobRow = grid.Rows.Cast<DataGridViewRow>().Single(row => RowParticipant(row).Id == bob.Id);
    var cell = grid.GetCellDisplayRectangle(0, bobRow.Index, true);
    ClickGrid(grid, cell.Left + cell.Width / 2, cell.Top + cell.Height / 2);
    WaitUntil(() => next.Enabled && repository.Participants.Single(item => item.Id == bob.Id).IsActive);
    Require(grid.Columns[0].HeaderCell.SortGlyphDirection == SortOrder.None && repository.ParticipantSaveCount == 2,
      "editing active checkbox after sort saves the correct participant and clears sort indicator");
    var oldNameWidth = grid.Columns[1].Width;
    DragColumnDivider(grid, 1, 35);
    Require(grid.Columns[1].Width > oldNameWidth, "participant column divider changes width");
    form.Close();
  }

  private static Participant RowParticipant(DataGridViewRow row) =>
    row.DataBoundItem as Participant ?? throw new InvalidOperationException("Participant row has no participant.");

  [DllImport("user32.dll")]
  private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);

  private static void ClickHeader(DataGridView grid, int column) {
    var rect = grid.GetCellDisplayRectangle(column, -1, true);
    ClickGrid(grid, rect.Left + rect.Width / 2, rect.Top + rect.Height / 2);
  }

  private static void DragColumnDivider(DataGridView grid, int column, int deltaX) {
    var rect = grid.GetCellDisplayRectangle(column, -1, true);
    var x = rect.Right - 1;
    var y = rect.Top + rect.Height / 2;
    var start = (IntPtr)((y << 16) | (x & 0xffff));
    var end = (IntPtr)((y << 16) | ((x + deltaX) & 0xffff));
    SendMessage(grid.Handle, 0x0201, (IntPtr)1, start);
    SendMessage(grid.Handle, 0x0200, (IntPtr)1, end);
    SendMessage(grid.Handle, 0x0202, IntPtr.Zero, end);
    Application.DoEvents();
  }

  private static void ClickGrid(DataGridView grid, int x, int y) {
    var position = (IntPtr)((y << 16) | (x & 0xffff));
    SendMessage(grid.Handle, 0x0201, (IntPtr)1, position);
    SendMessage(grid.Handle, 0x0202, IntPtr.Zero, position);
    Application.DoEvents();
  }

  private static void CheckSettings() {
    var root = Path.Combine(Path.GetTempPath(), "SecretSantaSettingsUi-" + Guid.NewGuid().ToString("N"));
    var registryKey = @"Software\KnockOffPencil\SecretSantaTests\" + Guid.NewGuid().ToString("N");
    Directory.CreateDirectory(root);
    try {
      var control = Path.Combine(root, "control");
      var output = Path.Combine(root, "output");
      var data = Path.Combine(root, "data");
      Directory.CreateDirectory(output);
      Directory.CreateDirectory(data);
      using var location = new StorageLocation(control, registryKey);
      using var form = new Form1(location);
      form.Show();
      var next = Find<Button>(form, button => button.Text == "Next: Events");
      var settings = Find<Button>(form, button => button.Text == "Settings");
      var grid = Find<DataGridView>(form, _ => true);
      var inputs = grid.Parent!.Controls.OfType<TextBox>().OrderBy(input => input.Left).ToArray();
      WaitUntil(() => next.Enabled);
      inputs[0].Text = "Unsaved participant";
      Require(settings.Enabled && settings.Left > next.Right && settings.BackColor == SystemColors.Control
        && settings.Height == next.Height, "participant Settings button is neutral and beside Next");
      RunSettingsDialog(settings, dialog => {
        var folder = Find<TextBox>(dialog, input => input.AccessibleName == "Output folder");
        var dataFolder = Find<TextBox>(dialog, input => input.AccessibleName == "App data folder");
        WaitUntil(() => Find<Button>(dialog, button => button.Text == "Save").Enabled);
        Require(dataFolder.Text == control, "dialog displays current app data location");
        folder.Text = output;
        dataFolder.Text = data;
        Find<Button>(dialog, button => button.Text == "Cancel").PerformClick();
      });
      Require(location.DirectoryPath == control && inputs[0].Text == "Unsaved participant",
        "cancel keeps app data location and participant input");
      RunSettingsDialog(settings, dialog => {
        var folder = Find<TextBox>(dialog, input => input.AccessibleName == "Output folder");
        var dataFolder = Find<TextBox>(dialog, input => input.AccessibleName == "App data folder");
        var save = Find<Button>(dialog, button => button.Text == "Save");
        WaitUntil(() => save.Enabled);
        folder.Text = output;
        dataFolder.Text = data;
        save.PerformClick();
      });
      Require(location.DirectoryPath == data && !File.Exists(Path.Combine(data, "settings.json"))
        && inputs[0].Text == "Unsaved participant", "save moves data without clearing participant input");
      next.PerformClick();
      var create = Find<Button>(form, button => button.Text == "Generate event");
      var back = Find<Button>(form, button => button.Text == "Back: Participants");
      var page = create.FindForm()!;
      settings = Find<Button>(page, button => button.Text == "Settings");
      WaitUntil(() => create.Enabled && settings.Enabled);
      Require(settings.Left > back.Right && settings.Height == back.Height, "events Settings button sits beside Back");
      RunSettingsDialog(settings, dialog => {
        var folder = Find<TextBox>(dialog, input => input.AccessibleName == "Output folder");
        var dataFolder = Find<TextBox>(dialog, input => input.AccessibleName == "App data folder");
        WaitUntil(() => Find<Button>(dialog, button => button.Text == "Save").Enabled);
        Require(folder.Text == output && dataFolder.Text == data, "events Settings shows saved paths");
        Find<Button>(dialog, button => button.Text == "Cancel").PerformClick();
      });
      WaitUntil(() => create.Enabled);
      Require(FindOrNull<TextBox>(page, input => input.AccessibleName == "Output folder") == null,
        "output folder field removed from events");
      back.PerformClick();
      var conflict = Path.Combine(root, "conflict");
      Directory.CreateDirectory(conflict);
      File.WriteAllText(Path.Combine(conflict, "participants.json"), "existing destination");
      var choices = new Queue<string>([output, conflict]);
      var opened = new List<string>();
      var replace = false;
      using (var dialog = new SettingsForm(location, location.Settings,
        _ => choices.Dequeue(), opened.Add, files => {
          Require(files.SequenceEqual(["participants.json"]), "confirmation identifies conflicting files");
          return replace;
        })) {
        dialog.Show(form);
        var outputField = Find<TextBox>(dialog, input => input.AccessibleName == "Output folder");
        var dataField = Find<TextBox>(dialog, input => input.AccessibleName == "App data folder");
        var save = Find<Button>(dialog, button => button.Text == "Save");
        WaitUntil(() => save.Enabled);
        Find<Button>(outputField.Parent!, button => button.Text == "Browse...").PerformClick();
        Find<Button>(dataField.Parent!, button => button.Text == "Browse...").PerformClick();
        Find<Button>(outputField.Parent!, button => button.Text == "Open folder").PerformClick();
        Find<Button>(dataField.Parent!, button => button.Text == "Open folder").PerformClick();
        Require(opened.SequenceEqual([output, conflict]), "browse and open use the chosen folders");
        save.PerformClick();
        Require(!dialog.IsDisposed && location.DirectoryPath == data
          && File.ReadAllText(Path.Combine(conflict, "participants.json")) == "existing destination",
          "declining replacement leaves both locations untouched");
        replace = true;
        save.PerformClick();
        WaitUntil(() => dialog.IsDisposed);
        Require(location.DirectoryPath == conflict && !File.Exists(Path.Combine(conflict, "participants.json")),
          "confirmed replacement moves data even when a source file is absent");
      }
      form.Close();
    } finally {
      Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(registryKey, false);
      Directory.Delete(root, true);
    }
  }

  private static void RunSettingsDialog(Button settings, Action<Form> check) {
    Exception? failure = null;
    using var timer = new System.Windows.Forms.Timer { Interval = 20 };
    timer.Tick += (_, _) => {
      var dialog = Application.OpenForms.OfType<SettingsForm>().FirstOrDefault();
      if (dialog == null) return;
      timer.Stop();
      try { check(dialog); } catch (Exception exception) { failure = exception; dialog.Close(); }
    };
    timer.Start();
    settings.PerformClick();
    if (failure != null) throw new InvalidOperationException("Settings dialog check failed.", failure);
  }

  private static void CheckEventForm() {
    var repository = new DelayedRepository();
    var participants = new[] { new Participant { FullName = "Alice" }, new Participant { FullName = "Bob" } };
    using var form = new EventForm(repository, participants, _ => { }, settingsStore: new TestSettingsStore(), confirmDelete: _ => true);
    form.SettingsRequested += (_, _) => { };
    form.Show();
    var create = Find<Button>(form, button => button.Text == "Generate event");
    var finalize = Find<Button>(form, button => button.Text == "Finalize");
    var export = Find<Button>(form, button => button.Text == "Export assignments");
    var email = Find<Button>(form, button => button.Text == "New emails to participants");
    var delete = Find<Button>(form, button => button.Text == "Delete event");
    var settings = Find<Button>(form, button => button.Text == "Settings");
    var events = Find<ComboBox>(form, _ => true);
    WaitUntil(() => create.Enabled);
    Require(settings.Enabled, "settings available when event screen is idle");
    create.PerformClick();
    WaitUntil(() => repository.SaveStarted);
    Require(!create.Enabled && !finalize.Enabled && !export.Enabled && !settings.Enabled, "controls disabled while saving");
    form.Close();
    Require(!form.IsDisposed, "window remains open while saving");
    repository.CompleteSave();
    WaitUntil(() => create.Enabled && finalize.Enabled && events.SelectedItem != null);
    Require(!export.Enabled && !email.Enabled && delete.Enabled, "generated event can be deleted but not exported or emailed");
    Require(events.Items.Count == 1, "saved event appears without a second load");
    var firstId = repository.Events.Single().Id;
    create.PerformClick();
    WaitUntil(() => create.Enabled && repository.Events.Single().Id != firstId);
    Require(events.Items.Count == 1 && repository.Events.Count == 1, "regenerating replaces unfinished event in UI and storage");
    Require(repository.LoadCount == 1, "creation does not reload saved events");
    delete.PerformClick();
    WaitUntil(() => create.Enabled && events.Items.Count == 0);
    Require(repository.Events.Count == 0, "confirmed deletion removes generated event");
    form.Close();
  }

  private static void CheckExportOverwrite(
    SecretSantaEvent exportedEvent, string outputDirectory, ISecretSantaRepository repository
  ) {
    var destination = Directory.GetParent(outputDirectory)!.Parent!.FullName;
    var existingFile = Path.Combine(outputDirectory, "Alice.txt");
    var unrelatedFile = Path.Combine(outputDirectory, "unrelated.txt");
    File.WriteAllText(unrelatedFile, "keep this");
    var confirmationCount = 0;
    var overwrite = false;
    var settings = new TestSettingsStore { Value = new AppSettings { LastExportDirectory = destination } };
    string? opened = null;
    using (var form = new EventForm(repository, [], path => opened = path, path => {
      Require(path == outputDirectory, "confirmation identifies event folder");
      confirmationCount++;
      return overwrite;
    }, settings)) {
      form.Show();
      var create = Find<Button>(form, button => button.Text == "Generate event");
      var export = Find<Button>(form, button => button.Text == "Export assignments");
      var open = Find<Button>(form, button => button.Text == "Open event folder");
      var events = Find<ComboBox>(form, _ => true);
      WaitUntil(() => create.Enabled);
      Require(!open.Enabled, "event folder disabled without selection");
      Require(open.Parent == export.Parent && open.Parent!.Controls.GetChildIndex(open) == open.Parent.Controls.GetChildIndex(export) + 1,
        "event folder button follows export button");
      events.SelectedIndex = 0;
      Require(!open.Enabled, "event without recorded export is unavailable");
      export.PerformClick();
      WaitUntil(() => confirmationCount == 1 && export.Enabled && open.Enabled);
      Require(File.ReadAllText(existingFile) == "do not overwrite", "cancel leaves existing files unchanged");
      Require(open.Enabled, "cancel enables event folder");
      open.PerformClick();
      Require(opened == outputDirectory, "cancel opens existing event folder");
      Require(settings.Value.EventExportDirectories[exportedEvent.Id] == outputDirectory, "cancel remembers event folder");
      Require(settings.Value.LastExportDirectory == destination, "cancel preserves the configured output folder");
      form.Close();
    }

    overwrite = true;
    var freshDestination = Path.Combine(destination, "fresh-ui-export");
    Directory.CreateDirectory(freshDestination);
    using (var form = new EventForm(repository, [], path => opened = path, path => {
      Require(path == outputDirectory, "overwrite confirmation identifies event folder");
      confirmationCount++;
      return overwrite;
    }, settings)) {
      form.SettingsRequested += (_, _) => settings.Value.LastExportDirectory = freshDestination;
      form.Show();
      var create = Find<Button>(form, button => button.Text == "Generate event");
      var export = Find<Button>(form, button => button.Text == "Export assignments");
      var open = Find<Button>(form, button => button.Text == "Open event folder");
      var events = Find<ComboBox>(form, _ => true);
      WaitUntil(() => create.Enabled);
      events.SelectedIndex = 0;
      Require(open.Enabled, "previously recorded folder available after reopening");
      export.PerformClick();
      WaitUntil(() => confirmationCount == 2 && export.Enabled && open.Enabled);
      Require(File.ReadAllText(existingFile).StartsWith("Giver: Alice"), "confirmed overwrite replaces assignment");
      Require(File.ReadAllText(unrelatedFile) == "keep this", "overwrite preserves unrelated files");
      Require(open.Enabled, "overwrite leaves folder available");
      opened = null;
      open.PerformClick();
      Require(opened == outputDirectory, "overwrite opens event folder");
      Require(settings.Value.LastExportDirectory == destination, "successful export saves output folder");
      var otherId = Guid.NewGuid();
      settings.Value.EventExportDirectories[otherId] = destination;
      var settingsButton = Find<Button>(form, button => button.Text == "Settings");
      settingsButton.PerformClick();
      WaitUntil(() => create.Enabled);
      export.PerformClick();
      WaitUntil(() => export.Enabled && open.Enabled && settings.Value.LastExportDirectory == freshDestination);
      var freshEventFolder = Path.Combine(freshDestination, exportedEvent.Year.ToString(), exportedEvent.Id.ToString());
      Require(settings.Value.EventExportDirectories[exportedEvent.Id] == freshEventFolder
        && settings.Value.EventExportDirectories[otherId] == destination, "new export updates only selected event folder");
      opened = null;
      open.PerformClick();
      Require(opened == freshEventFolder, $"new export opens its event folder (enabled: {open.Enabled}, exists: {Directory.Exists(freshEventFolder)}, selected: {events.SelectedItem}, opened: {opened}, expected: {freshEventFolder})");
      form.Close();
    }
    exportedEvent.ExportDirectory = outputDirectory;
  }

  private static void CheckOpenEventFolder(SecretSantaEvent exportedEvent, string outputDirectory) {
    var second = new SecretSantaEvent { Year = exportedEvent.Year - 1, Status = EventStatus.Finalized };
    var generated = new SecretSantaEvent { Year = exportedEvent.Year - 2, Status = EventStatus.Generated };
    var missing = new SecretSantaEvent { Year = exportedEvent.Year - 3, Status = EventStatus.Finalized, ExportDirectory = outputDirectory };
    var unknown = new SecretSantaEvent { Year = exportedEvent.Year - 4, Status = EventStatus.Finalized };
    var relative = new SecretSantaEvent { Year = exportedEvent.Year - 5, Status = EventStatus.Finalized };
    var repository = new DelayedRepository { Events = [exportedEvent, second, generated, missing, unknown, relative] };
    string? opened = null;
    var destination = Directory.GetParent(outputDirectory)!.Parent!.FullName;
    var secondFolder = Path.Combine(destination, "second-event-folder");
    Directory.CreateDirectory(secondFolder);
    var settings = new TestSettingsStore { Value = new AppSettings {
      LastExportDirectory = destination,
      EventExportDirectories = {
        [second.Id] = secondFolder, [generated.Id] = outputDirectory,
        [missing.Id] = Path.Combine(destination, "missing"), [relative.Id] = "relative"
      }
    } };
    using var form = new EventForm(repository, [], path => opened = path, settingsStore: settings);
    form.Show();
    var create = Find<Button>(form, button => button.Text == "Generate event");
    var openFolder = Find<Button>(form, button => button.Text == "Open event folder");
    var events = Find<ComboBox>(form, _ => true);
    WaitUntil(() => create.Enabled);
    Require(!openFolder.Enabled, "folder button disabled without selection");
    events.SelectedIndex = 0;
    Require(openFolder.Enabled, "legacy event folder recognized");
    openFolder.PerformClick();
    Require(opened == outputDirectory, "legacy folder opens for its event");
    events.SelectedIndex = 1;
    Require(openFolder.Enabled, "another finalized event has its own folder");
    openFolder.PerformClick();
    Require(opened == secondFolder, "different event opens its own folder");
    Directory.Delete(secondFolder);
    events.SelectedIndex = 2;
    Require(!openFolder.Enabled, "generated event cannot open folder");
    events.SelectedIndex = 1;
    Require(!openFolder.Enabled, "deleted folder is disabled on reselection");
    events.SelectedIndex = 3;
    Require(!openFolder.Enabled, "missing saved path does not fall back to legacy path");
    events.SelectedIndex = 4;
    Require(!openFolder.Enabled, "event without saved path cannot open folder");
    events.SelectedIndex = 5;
    Require(!openFolder.Enabled, "relative saved path cannot open folder");
    events.SelectedIndex = -1;
    Require(!openFolder.Enabled, "clearing selection disables folder button");
    form.Close();
  }

  private static void CheckEmailAndDelete(SecretSantaEvent secretSantaEvent, string outputDirectory, ISecretSantaRepository repository) {
    var allowDelete = false;
    var deleteConfirmations = 0;
    var allowEmail = false;
    var drafts = new List<string>();
    var settings = new TestSettingsStore { Value = new AppSettings {
      EventExportDirectories = { [secretSantaEvent.Id] = outputDirectory }
    } };
    using var form = new EventForm(repository, [], _ => { }, settingsStore: settings,
      confirmDelete: _ => { deleteConfirmations++; return allowDelete; },
      confirmEmails: count => allowEmail && count == secretSantaEvent.Participants.Count,
      openEmail: drafts.Add);
    form.Show();
    var create = Find<Button>(form, button => button.Text == "Generate event");
    var events = Find<ComboBox>(form, _ => true);
    var email = Find<Button>(form, button => button.Text == "New emails to participants");
    var open = Find<Button>(form, button => button.Text == "Open event folder");
    var delete = Find<Button>(form, button => button.Text == "Delete event");
    WaitUntil(() => create.Enabled);
    Require(!email.Enabled && !delete.Enabled, "email and deletion require selected event");
    Require(email.Parent == open.Parent && email.Parent!.Controls.GetChildIndex(email) == email.Parent.Controls.GetChildIndex(open) + 1,
      "email button follows open event folder");
    events.SelectedIndex = 0;
    Require(email.Enabled && delete.Enabled, "finalized event enables email and delete");
    email.PerformClick();
    WaitUntil(() => email.Enabled);
    Require(drafts.Count == 0, "cancelling email confirmation creates no drafts");
    allowEmail = true;
    email.PerformClick();
    WaitUntil(() => email.Enabled && delete.Enabled && drafts.Count == secretSantaEvent.Participants.Count);
    foreach (var giver in secretSantaEvent.Participants) {
      var link = drafts.Single(value => value.StartsWith("mailto:" + giver.FullNameSnapshot.ToLowerInvariant() + "@example.com?"));
      Require(link.Contains("subject=" + Uri.EscapeDataString($"Secret Santa {secretSantaEvent.Year:D4} giver: {giver.FullNameSnapshot}"))
        && link.Contains("body=" + Uri.EscapeDataString("Please see the attached assignment.")), "individual draft subject and body");
    }
    delete.PerformClick();
    Require(deleteConfirmations == 1 && events.Items.Count == 1, "cancelling delete keeps event");
    allowDelete = true;
    delete.PerformClick();
    Require(deleteConfirmations == 2, "confirmed delete starts");
    WaitUntil(() => create.Enabled && events.Items.Count == 0);
    Require(!email.Enabled && !delete.Enabled && !open.Enabled, "delete clears selection actions");
    Require(!settings.Value.EventExportDirectories.ContainsKey(secretSantaEvent.Id), "delete removes event folder setting");
    Require(Directory.Exists(outputDirectory), "delete keeps exported files");
    var remaining = repository.GetEventsAsync();
    WaitUntil(() => remaining.IsCompleted);
    Require(remaining.GetAwaiter().GetResult().Count == 0, "confirmed deletion persists");
    form.Close();
  }

  private static T Find<T>(Control parent, Func<T, bool> predicate) where T : Control {
    foreach (Control child in parent.Controls) {
      if (child is T match && predicate(match)) {
        return match;
      }
      var nested = FindOrNull(child, predicate);
      if (nested != null) {
        return nested;
      }
    }
    throw new InvalidOperationException($"Control {typeof(T).Name} not found.");
  }

  private static T? FindOrNull<T>(Control parent, Func<T, bool> predicate) where T : Control {
    foreach (Control child in parent.Controls) {
      if (child is T match && predicate(match)) {
        return match;
      }
      var nested = FindOrNull(child, predicate);
      if (nested != null) {
        return nested;
      }
    }
    return null;
  }

  private static void WaitUntil(Func<bool> condition) {
    var timer = Stopwatch.StartNew();
    while (!condition()) {
      Application.DoEvents();
      if (timer.Elapsed > TimeSpan.FromSeconds(5)) {
        throw new TimeoutException("UI condition was not reached.");
      }
      Thread.Sleep(10);
    }
  }

  private static void Require(bool condition, string message) {
    if (!condition) {
      throw new InvalidOperationException(message);
    }
  }

  private sealed class TestSettingsStore : IAppSettingsStore {
    public AppSettings Value { get; set; } = new();
    public Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default) => Task.FromResult(Value);
    public Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default) {
      Value = settings;
      return Task.CompletedTask;
    }
  }

  private sealed class ParticipantRepository(Participant initial) : ISecretSantaRepository {
    public List<Participant> Participants { get; } = [initial];

    public Task<List<Participant>> GetParticipantsAsync(CancellationToken cancellationToken = default) =>
      Task.FromResult(Participants.ToList());

    public Task SaveParticipantAsync(Participant participant, CancellationToken cancellationToken = default) {
      Participants.RemoveAll(saved => saved.Id == participant.Id);
      Participants.Add(participant);
      return Task.CompletedTask;
    }

    public Task DeleteParticipantAsync(Guid participantId, CancellationToken cancellationToken = default) =>
      throw new NotSupportedException();
    public Task<List<SecretSantaEvent>> GetEventsAsync(CancellationToken cancellationToken = default) =>
      throw new NotSupportedException();
    public Task SaveEventAsync(SecretSantaEvent secretSantaEvent, CancellationToken cancellationToken = default) =>
      throw new NotSupportedException();
    public Task ReplaceUnfinalizedEventsAsync(SecretSantaEvent secretSantaEvent, CancellationToken cancellationToken = default) =>
      throw new NotSupportedException();
    public Task DeleteEventAsync(Guid eventId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task<List<Assignment>> GetPreviousAssignmentsAsync(IEnumerable<Guid> participantIds,
      CancellationToken cancellationToken = default) => throw new NotSupportedException();
  }

  private sealed class DelayedRepository : ISecretSantaRepository {
    private readonly TaskCompletionSource _save = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public bool SaveStarted { get; private set; }
    public int LoadCount { get; private set; }
    public int ParticipantSaveCount { get; private set; }
    public List<SecretSantaEvent> Events { get; init; } = [];
    public List<Participant> Participants { get; init; } = [];

    public Task<List<SecretSantaEvent>> GetEventsAsync(CancellationToken cancellationToken = default) {
      LoadCount++;
      return Task.FromResult(Events);
    }

    public Task SaveEventAsync(SecretSantaEvent secretSantaEvent, CancellationToken cancellationToken = default) =>
      throw new NotSupportedException();

    public async Task ReplaceUnfinalizedEventsAsync(SecretSantaEvent secretSantaEvent, CancellationToken cancellationToken = default) {
      SaveStarted = true;
      await _save.Task;
      Events.RemoveAll(item => item.Status != EventStatus.Finalized);
      Events.Add(secretSantaEvent);
    }

    public Task DeleteEventAsync(Guid eventId, CancellationToken cancellationToken = default) {
      if (Events.RemoveAll(item => item.Id == eventId) == 0) {
        throw new InvalidOperationException("Missing event.");
      }
      return Task.CompletedTask;
    }

    public void CompleteSave() => _save.SetResult();

    public Task<List<Participant>> GetParticipantsAsync(CancellationToken cancellationToken = default) =>
      Task.FromResult(Participants.ToList());
    public Task SaveParticipantAsync(Participant participant, CancellationToken cancellationToken = default) {
      ParticipantSaveCount++;
      Participants.RemoveAll(item => item.Id == participant.Id);
      Participants.Add(participant);
      return Task.CompletedTask;
    }
    public Task DeleteParticipantAsync(Guid participantId, CancellationToken cancellationToken = default) =>
      throw new NotSupportedException();
    public Task<List<Assignment>> GetPreviousAssignmentsAsync(IEnumerable<Guid> participantIds,
      CancellationToken cancellationToken = default) => throw new NotSupportedException();
  }
}
