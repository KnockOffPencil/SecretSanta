using System.ComponentModel;

namespace SecretSanta.Desktop;

public partial class Form1 : Form
{
    private readonly ISecretSantaRepository _repository;
    private readonly BindingList<Participant> _participants = new();
    private Participant? _selectedParticipant;
    private bool _participantsLoaded;
    private bool _isBusy;
    private bool _clearingSelection;
    private Participant? _selectionBeforeHeaderClick;
    private int _columnBeforeHeaderClick;
    private DataGridViewColumn? _sortedColumn;
    private ListSortDirection _sortDirection;
    private readonly Panel _participantsPage;
    private readonly IAppSettingsStore? _settingsStore;
    private readonly StorageLocation? _storageLocation;
    private EventForm? _eventPage;

    public Form1() : this(new JsonSecretSantaRepository())
    {
    }

    internal Form1(StorageLocation location) : this(new JsonSecretSantaRepository(location), location.Settings)
    {
        _storageLocation = location;
        settingsButton.Enabled = true;
    }

    internal Form1(ISecretSantaRepository repository, IAppSettingsStore? settingsStore = null)
    {
        _repository = repository;
        _settingsStore = settingsStore;
        InitializeComponent();
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

        _participantsPage = new Panel { Bounds = ClientRectangle, Dock = DockStyle.Fill };
        var participantControls = Controls.Cast<Control>().ToArray();
        Controls.Add(_participantsPage);
        _participantsPage.Controls.AddRange(participantControls);

        participantsGrid.DataSource = _participants;
        participantsGrid.SelectionChanged += ParticipantsGrid_SelectionChanged;
        participantsGrid.HeaderMouseDownStarting += ParticipantsGrid_HeaderMouseDownStarting;
        participantsGrid.HeaderMouseDownFinished += ParticipantsGrid_HeaderMouseDownFinished;
        participantsGrid.ColumnHeaderMouseClick += ParticipantsGrid_ColumnHeaderMouseClick;
        participantsGrid.CellValueChanged += ParticipantsGrid_CellValueChanged;
        participantsGrid.CurrentCellDirtyStateChanged += ParticipantsGrid_CurrentCellDirtyStateChanged;
        participantActionButton.Click += ParticipantActionButton_Click;
        newParticipantButton.Click += NewParticipantButton_Click;
        deleteButton.Click += DeleteButton_Click;
        eventsButton.Click += EventsButton_Click;
        settingsButton.Click += (_, _) => ShowSettings();
        retryButton.Click += async (_, _) => await LoadParticipantsAsync();
        FormClosing += Form1_FormClosing;
        Shown += Form1_Shown;
        SetBusy(false);
    }

    private async void Form1_Shown(object? sender, EventArgs e)
    {
        await LoadParticipantsAsync();
    }

    private void Form1_FormClosing(object? sender, FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing && (_isBusy || _eventPage?.IsBusy == true))
        {
            e.Cancel = true;
            if (_eventPage?.IsBusy == true)
            {
                _eventPage.ShowBusyMessage();
            }
            else
            {
                statusLabel.Text = "Please wait for the current operation to finish.";
            }
        }
    }

    private void EventsButton_Click(object? sender, EventArgs e)
    {
        var page = new EventForm(_repository, _participants.Where(p => p.IsActive).ToList(), _settingsStore)
        {
            TopLevel = false,
            FormBorderStyle = FormBorderStyle.None,
            MinimumSize = Size.Empty,
            Dock = DockStyle.Fill
        };
        if (_storageLocation != null)
        {
            page.SettingsRequested += (_, _) => ShowSettings();
        }
        page.BackRequested += (_, _) =>
        {
            _eventPage = null;
            Controls.Remove(page);
            page.Dispose();
            var selected = _selectedParticipant;
            var name = fullNameTextBox.Text;
            var email = emailTextBox.Text;
            var preserveInput = selected == null || name != selected.FullName || email != selected.Email;
            _participantsPage.Show();
            eventsButton.Focus();
            ClearInput();
            if (preserveInput)
            {
                fullNameTextBox.Text = name;
                emailTextBox.Text = email;
            }
            if (selected != null)
            {
                statusLabel.Text = preserveInput
                    ? "No participant selected. Unsaved text retained; select a participant to edit or add a new one."
                    : "Enter a name to add a participant.";
            }
        };
        _eventPage = page;
        _participantsPage.Hide();
        Controls.Add(page);
        page.Show();
    }

    private void ShowSettings()
    {
        if (_storageLocation == null || _settingsStore == null) return;
        using var settings = new SettingsForm(_storageLocation, _settingsStore);
        settings.ShowDialog(this);
    }

    private async Task LoadParticipantsAsync()
    {
        SetBusy(true);
        try
        {
            var participants = await _repository.GetParticipantsAsync();
            _participants.Clear();
            foreach (var participant in participants.OrderBy(p => p.FullName))
            {
                _participants.Add(participant);
            }

            ClearInput();
            ClearSortIndicator();
            _participantsLoaded = true;
            statusLabel.Text = $"{_participants.Count} participant(s) loaded. Enter a name to add a participant.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            _participantsLoaded = false;
            ShowError("Could not load participants. Correct the storage problem and retry.", exception);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void ParticipantActionButton_Click(object? sender, EventArgs e)
    {
        if (_selectedParticipant == null)
        {
            await AddParticipantAsync();
        }
        else
        {
            await SaveParticipantAsync();
        }
    }

    private void NewParticipantButton_Click(object? sender, EventArgs e)
    {
        ClearInput();
        statusLabel.Text = "Enter a name to add a participant.";
        fullNameTextBox.Focus();
    }

    private async Task AddParticipantAsync()
    {
        if (!TryGetParticipantInput(out var fullName, out var email))
        {
            return;
        }

        SetBusy(true);
        try
        {
            var participant = new Participant {
                FullName = fullName,
                Email = email,
                IsActive = true
            };
            await _repository.SaveParticipantAsync(participant);
            _participants.Add(participant);
            ClearSortIndicator();
            ClearInput();
            statusLabel.Text = $"Added {participant.FullName}.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            ShowError("Could not add participant.", exception);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task SaveParticipantAsync()
    {
        if (_selectedParticipant == null)
        {
            statusLabel.Text = "Select a participant to save.";
            return;
        }

        if (!TryGetParticipantInput(out var fullName, out var email))
        {
            return;
        }

        var participant = _selectedParticipant;
        var updated = new Participant {
            Id = participant.Id,
            FullName = fullName,
            Email = email,
            IsActive = participant.IsActive
        };
        SetBusy(true);
        try
        {
            await _repository.SaveParticipantAsync(updated);
            participant.FullName = fullName;
            participant.Email = email;
            ClearSortIndicator();
            participantsGrid.Refresh();
            statusLabel.Text = $"Saved {participant.FullName}.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            ShowError("Could not save participant. Your changes have not been saved.", exception);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void DeleteButton_Click(object? sender, EventArgs e)
    {
        if (_selectedParticipant == null)
        {
            statusLabel.Text = "Select a participant to delete.";
            return;
        }

        var confirmation = MessageBox.Show(
            $"Delete {_selectedParticipant.FullName}?",
            "Confirm deletion",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);
        if (confirmation != DialogResult.Yes)
        {
            return;
        }

        SetBusy(true);
        try
        {
            await _repository.DeleteParticipantAsync(_selectedParticipant.Id);
            _participants.Remove(_selectedParticipant);
            ClearSortIndicator();
            ClearInput();
            statusLabel.Text = "Participant deleted.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            ShowError("Could not delete participant.", exception);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void ParticipantsGrid_HeaderMouseDownStarting(object? sender, EventArgs e)
    {
        _selectionBeforeHeaderClick = _selectedParticipant;
        _columnBeforeHeaderClick = participantsGrid.CurrentCell?.ColumnIndex ?? 0;
        _clearingSelection = true;
    }

    private void ParticipantsGrid_HeaderMouseDownFinished(object? sender, EventArgs e)
    {
        try
        {
            participantsGrid.CurrentCell = null;
            participantsGrid.ClearSelection();
            if (_selectionBeforeHeaderClick != null)
            {
                var index = _participants.IndexOf(_selectionBeforeHeaderClick);
                participantsGrid.CurrentCell = participantsGrid.Rows[index].Cells[_columnBeforeHeaderClick];
                participantsGrid.Rows[index].Selected = true;
            }
        }
        finally
        {
            _clearingSelection = false;
        }
    }

    private void ParticipantsGrid_ColumnHeaderMouseClick(object? sender, DataGridViewCellMouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || e.ColumnIndex < 0)
        {
            return;
        }

        var column = participantsGrid.Columns[e.ColumnIndex];
        var direction = _sortedColumn == column && _sortDirection == ListSortDirection.Ascending
            ? ListSortDirection.Descending : ListSortDirection.Ascending;
        var sorted = column.Name switch
        {
            "Active" => direction == ListSortDirection.Ascending
                ? _participants.OrderBy(p => p.IsActive).ToList() : _participants.OrderByDescending(p => p.IsActive).ToList(),
            "FullName" => direction == ListSortDirection.Ascending
                ? _participants.OrderBy(p => p.FullName, StringComparer.CurrentCultureIgnoreCase).ToList()
                : _participants.OrderByDescending(p => p.FullName, StringComparer.CurrentCultureIgnoreCase).ToList(),
            "Email" => direction == ListSortDirection.Ascending
                ? _participants.OrderBy(p => p.Email, StringComparer.CurrentCultureIgnoreCase).ToList()
                : _participants.OrderByDescending(p => p.Email, StringComparer.CurrentCultureIgnoreCase).ToList(),
            _ => throw new InvalidOperationException("Unknown participant column.")
        };
        var selected = _selectedParticipant;
        var currentColumn = participantsGrid.CurrentCell?.ColumnIndex ?? 0;
        _clearingSelection = true;
        try
        {
            _participants.RaiseListChangedEvents = false;
            try
            {
                _participants.Clear();
                foreach (var participant in sorted)
                {
                    _participants.Add(participant);
                }
            }
            finally
            {
                _participants.RaiseListChangedEvents = true;
                _participants.ResetBindings();
            }
            participantsGrid.CurrentCell = null;
            participantsGrid.ClearSelection();
            if (selected != null)
            {
                var index = sorted.IndexOf(selected);
                participantsGrid.CurrentCell = participantsGrid.Rows[index].Cells[currentColumn];
                participantsGrid.Rows[index].Selected = true;
            }
        }
        finally
        {
            _clearingSelection = false;
        }
        if (_sortedColumn != null)
        {
            _sortedColumn.HeaderCell.SortGlyphDirection = SortOrder.None;
        }
        _sortedColumn = column;
        _sortDirection = direction;
        column.HeaderCell.SortGlyphDirection = direction == ListSortDirection.Ascending ? SortOrder.Ascending : SortOrder.Descending;
    }

    private void ClearSortIndicator()
    {
        if (_sortedColumn != null)
        {
            _sortedColumn.HeaderCell.SortGlyphDirection = SortOrder.None;
            _sortedColumn = null;
        }
    }

    private void ParticipantsGrid_SelectionChanged(object? sender, EventArgs e)
    {
        if (_clearingSelection)
        {
            return;
        }

        _selectedParticipant = participantsGrid.SelectedRows.Count == 1
            ? participantsGrid.SelectedRows[0].DataBoundItem as Participant
            : null;

        if (_selectedParticipant != null)
        {
            fullNameTextBox.Text = _selectedParticipant.FullName;
            emailTextBox.Text = _selectedParticipant.Email;
        }
        else
        {
            fullNameTextBox.Clear();
            emailTextBox.Clear();
        }
        UpdateParticipantActions();
    }

    private void ParticipantsGrid_CurrentCellDirtyStateChanged(object? sender, EventArgs e)
    {
        if (participantsGrid.IsCurrentCellDirty)
        {
            participantsGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        }
    }

    private async void ParticipantsGrid_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
    {
        if (!_participantsLoaded || _clearingSelection || e.RowIndex < 0 || e.ColumnIndex < 0
            || participantsGrid.Columns[e.ColumnIndex].Name != "Active")
        {
            return;
        }

        if (participantsGrid.Rows[e.RowIndex].DataBoundItem is Participant participant)
        {
            var isActive = Convert.ToBoolean(participantsGrid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value);
            SetBusy(true);
            try
            {
                participant.IsActive = isActive;
                await _repository.SaveParticipantAsync(participant);
                ClearSortIndicator();
                statusLabel.Text = $"Updated participation for {participant.FullName}.";
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                participant.IsActive = !isActive;
                participantsGrid.Refresh();
                ShowError("Could not update participant.", exception);
            }
            finally
            {
                SetBusy(false);
            }
        }
    }

    private bool TryGetParticipantInput(out string fullName, out string email)
    {
        fullName = fullNameTextBox.Text.Trim();
        email = emailTextBox.Text.Trim();

        if (fullName.Length == 0)
        {
            statusLabel.Text = "Full name is required.";
            fullNameTextBox.Focus();
            return false;
        }

        if (email.Length > 0 && !email.Contains('@'))
        {
            statusLabel.Text = "Enter a valid email address or leave it blank.";
            emailTextBox.Focus();
            return false;
        }

        return true;
    }

    private void ClearInput()
    {
        _clearingSelection = true;
        try
        {
            participantsGrid.CurrentCell = null;
            participantsGrid.ClearSelection();
            _selectedParticipant = null;
            fullNameTextBox.Clear();
            emailTextBox.Clear();
        }
        finally
        {
            _clearingSelection = false;
        }
        UpdateParticipantActions();
    }

    private void UpdateParticipantActions()
    {
        participantActionButton.Text = _selectedParticipant == null ? "Add participant" : "Save changes";
        deleteButton.Enabled = !_isBusy && _participantsLoaded && _selectedParticipant != null;
    }

    private void SetBusy(bool isBusy)
    {
        _isBusy = isBusy;
        var enabled = !isBusy && _participantsLoaded;
        participantActionButton.Enabled = enabled;
        newParticipantButton.Enabled = enabled;
        UpdateParticipantActions();
        eventsButton.Enabled = enabled;
        settingsButton.Enabled = !isBusy && _storageLocation != null;
        fullNameTextBox.Enabled = enabled;
        emailTextBox.Enabled = enabled;
        participantsGrid.Enabled = enabled;
        retryButton.Visible = !_participantsLoaded;
        retryButton.Enabled = !isBusy;
    }

    private void ShowError(string message, Exception exception)
    {
        statusLabel.Text = message;
        MessageBox.Show(
            $"{message}\n\n{exception.Message}",
            "Secret Santa",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }
}
