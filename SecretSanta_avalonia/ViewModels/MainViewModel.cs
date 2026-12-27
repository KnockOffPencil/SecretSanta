using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using SecretSanta_avalonia.Services;

namespace SecretSanta_avalonia.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private readonly ISecretSantaRepository _repository;
    private readonly IAppSettingsStore _settingsStore;
    private readonly EventService _eventService;
    public Func<string, string, Task<bool>>? ConfirmAsync { get; set; }

    public MainViewModel()
    {
        var dataDirectory = PortableJsonAppSettingsStore.DefaultDataDirectory();
        var protection = new LinuxDataProtectionService();
        _repository = new PortableJsonSecretSantaRepository(dataDirectory, protection);
        _settingsStore = new PortableJsonAppSettingsStore(dataDirectory, protection);
        _eventService = new EventService(_repository, new AssignmentService());
    }

    public ObservableCollection<Participant> Participants { get; } = [];
    public ObservableCollection<SecretSantaEvent> Events { get; } = [];

    [ObservableProperty]
    public partial string Status { get; set; } = "Ready.";

    [ObservableProperty]
    public partial string FullName { get; set; } = "";

    [ObservableProperty]
    public partial string Email { get; set; } = "";

    [ObservableProperty]
    public partial Participant? SelectedParticipant { get; set; }

    [ObservableProperty]
    public partial SecretSantaEvent? SelectedEvent { get; set; }

    [ObservableProperty]
    public partial int EventYear { get; set; } = DateTime.Today.Year;

    [ObservableProperty]
    public partial bool ExcludePreviousAssignments { get; set; }

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial string OutputDirectory { get; set; } = "";

    [ObservableProperty]
    public partial string ParticipantActionText { get; set; } = "Add participant";

    public async Task InitializeAsync()
    {
        await ReloadAsync();
    }

    [RelayCommand]
    private async Task ReloadAsync()
    {
        IsBusy = true;
        try {
            var participants = await _repository.GetParticipantsAsync();
            var events = await _repository.GetEventsAsync();
            Participants.Clear();
            Events.Clear();
            foreach (var participant in participants.OrderBy(item => item.FullName)) {
                Participants.Add(participant);
            }
            foreach (var item in events.OrderByDescending(item => item.CreatedAt)) {
                Events.Add(item);
            }
            var settings = await _settingsStore.LoadAsync();
            OutputDirectory = PortableJsonAppSettingsStore.ResolveExportDirectory(
                settings.LastExportDirectory);
            Status = $"{Participants.Count} participant(s) and {Events.Count} event(s) loaded.";
        } catch (Exception exception) {
            Status = $"Could not load data: {exception.Message}";
        } finally {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task SaveParticipantAsync()
    {
        var fullName = FullName.Trim();
        var email = Email.Trim();
        if (string.IsNullOrWhiteSpace(fullName)) {
            Status = "Enter a participant name.";
            return;
        }
        if (email.Length > 0 && !email.Contains('@')) {
            Status = "Enter a valid email address or leave it blank.";
            return;
        }

        IsBusy = true;
        try {
            var isNew = SelectedParticipant == null;
            var participant = new Participant {
                Id = SelectedParticipant?.Id ?? Guid.NewGuid(),
                FullName = fullName,
                Email = email,
                IsActive = SelectedParticipant?.IsActive ?? true
            };
            await _repository.SaveParticipantAsync(participant);
            await ReloadParticipantsAsync();
            if (isNew) {
                SelectedParticipant = null;
                FullName = "";
                Email = "";
                Status = $"Added {participant.FullName}.";
            } else {
                SelectedParticipant = Participants.FirstOrDefault(item => item.Id == participant.Id);
                Status = "Participant saved.";
            }
        } catch (Exception exception) {
            Status = $"Could not save participant: {exception.Message}";
        } finally {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void NewParticipant()
    {
        SelectedParticipant = null;
        FullName = "";
        Email = "";
        Status = "Enter a name to add a participant.";
    }

    [RelayCommand]
    private async Task ToggleParticipantAsync(Participant participant)
    {
        IsBusy = true;
        try {
            var updated = new Participant {
                Id = participant.Id,
                FullName = participant.FullName,
                Email = participant.Email,
                IsActive = participant.IsActive
            };
            await _repository.SaveParticipantAsync(updated);
            Status = $"Updated participation for {participant.FullName}.";
        } catch (Exception exception) {
            participant.IsActive = !participant.IsActive;
            Status = $"Could not update participant: {exception.Message}";
        } finally {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void SortParticipants(string column)
    {
        var selected = SelectedParticipant;
        var ascending = ParticipantSort != (column, true);
        var sorted = column switch {
            "Active" => ascending
                ? Participants.OrderBy(item => item.IsActive)
                : Participants.OrderByDescending(item => item.IsActive),
            "Email" => ascending
                ? Participants.OrderBy(item => item.Email, StringComparer.CurrentCultureIgnoreCase)
                : Participants.OrderByDescending(item => item.Email, StringComparer.CurrentCultureIgnoreCase),
            _ => ascending
                ? Participants.OrderBy(item => item.FullName, StringComparer.CurrentCultureIgnoreCase)
                : Participants.OrderByDescending(item => item.FullName, StringComparer.CurrentCultureIgnoreCase)
        };
        var rows = sorted.ToList();
        Participants.Clear();
        foreach (var participant in rows) {
            Participants.Add(participant);
        }
        SelectedParticipant = selected;
        ParticipantSort = (column, ascending);
    }

    private (string Column, bool Ascending) ParticipantSort { get; set; }

    [RelayCommand]
    private async Task DeleteParticipantAsync()
    {
        if (SelectedParticipant == null) {
            return;
        }

        if (!await Confirm(
            "Delete participant",
            $"Delete {SelectedParticipant.FullName}?")) {
            return;
        }

        IsBusy = true;
        try {
            await _repository.DeleteParticipantAsync(SelectedParticipant.Id);
            await ReloadParticipantsAsync();
            NewParticipant();
            Status = "Participant deleted.";
        } catch (Exception exception) {
            Status = $"Could not delete participant: {exception.Message}";
        } finally {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task GenerateEventAsync()
    {
        var activeParticipants = Participants.Where(participant => participant.IsActive).ToList();
        IsBusy = true;
        try {
            var item = await _eventService.CreateAsync(
                EventYear,
                activeParticipants,
                ExcludePreviousAssignments);
            foreach (var unfinished in Events.Where(existing =>
                existing.Status != EventStatus.Finalized).ToList()) {
                Events.Remove(unfinished);
            }
            Events.Insert(0, item);
            SelectedEvent = item;
            Status = "Event generated and saved.";
        } catch (Exception exception) when (exception is ArgumentException or InvalidOperationException
            or IOException or UnauthorizedAccessException or System.Text.Json.JsonException) {
            Status = exception.Message;
        } finally {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task FinalizeEventAsync()
    {
        if (SelectedEvent == null) {
            return;
        }

        if (!await Confirm(
            "Finalize event",
            "Finalize this event? Its assignments will be used as history.")) {
            return;
        }

        IsBusy = true;
        try {
            await _eventService.FinalizeAsync(SelectedEvent);
            Status = "Event finalized.";
        } catch (Exception exception) when (exception is InvalidOperationException or IOException
            or UnauthorizedAccessException or System.Text.Json.JsonException) {
            Status = exception.Message;
        } finally {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ExportEventAsync()
    {
        if (SelectedEvent == null) {
            return;
        }

        IsBusy = true;
        try {
            var settings = await _settingsStore.LoadAsync();
            var directory = ValidateDirectory(OutputDirectory);
            settings.LastExportDirectory = directory;
            var eventDirectory = Path.Combine(
                directory,
                SelectedEvent.Year.ToString(),
                SelectedEvent.Id.ToString());
            if (Directory.Exists(eventDirectory) && !await Confirm(
                "Overwrite assignment files",
                $"The event folder already exists:\n{eventDirectory}\n\nOverwrite matching assignment files?")) {
                Status = $"Export cancelled. Existing folder: {eventDirectory}";
                return;
            }
            var result = await new AssignmentExportService().ExportWithConfirmationAsync(
                SelectedEvent,
                directory,
                _ => true);
            if (!result.Exported) {
                Status = $"Export cancelled. Existing folder: {result.Directory}";
                return;
            }
            var output = result.Directory;
            settings.EventExportDirectories[SelectedEvent.Id] = output;
            await _settingsStore.SaveAsync(settings);
            await _eventService.RememberExportDirectoryAsync(SelectedEvent, output);
            Status = $"Assignments exported to {output}.";
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or InvalidOperationException or ArgumentException or System.Text.Json.JsonException) {
            Status = $"Could not export event: {exception.Message}";
        } finally {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        IsBusy = true;
        try {
            var directory = ValidateDirectory(OutputDirectory);
            var settings = await _settingsStore.LoadAsync();
            settings.LastExportDirectory = directory;
            await _settingsStore.SaveAsync(settings);
            OutputDirectory = directory;
            Status = $"Output folder saved: {directory}";
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or ArgumentException or System.Text.Json.JsonException) {
            Status = $"Could not save settings: {exception.Message}";
        } finally {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task CreateEmailDraftsAsync()
    {
        if (SelectedEvent == null) {
            return;
        }

        IsBusy = true;
        try {
            var participants = await _repository.GetParticipantsAsync();
            var links = new EventEmailService().CreateDraftLinks(SelectedEvent, participants);
            if (!await Confirm(
                "Create email drafts",
                $"Open {links.Count} separate email drafts? Attach each giver's assignment file manually and verify the recipient before sending.")) {
                return;
            }
            foreach (var link in links) {
                Process.Start(new ProcessStartInfo(link) { UseShellExecute = true });
            }
            Status = $"Requested {links.Count} email draft(s). Attach each assignment before sending.";
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception
            or System.Text.Json.JsonException) {
            Status = $"Could not create email drafts: {exception.Message}";
        } finally {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task OpenEventFolderAsync()
    {
        if (SelectedEvent == null) {
            return;
        }

        try {
            var settings = await _settingsStore.LoadAsync();
            var directory = settings.EventExportDirectories.TryGetValue(
                SelectedEvent.Id, out var saved)
                ? saved
                : SelectedEvent.ExportDirectory;
            Process.Start(new ProcessStartInfo(ValidateDirectory(directory ?? "")) {
                UseShellExecute = true
            });
            Status = $"Opened {directory}.";
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or ArgumentException or System.ComponentModel.Win32Exception
            or System.Text.Json.JsonException) {
            Status = $"Could not open event folder: {exception.Message}";
        }
    }

    [RelayCommand]
    private async Task DeleteEventAsync()
    {
        if (SelectedEvent == null) {
            return;
        }

        if (!await Confirm(
            "Delete event",
            $"Delete the {SelectedEvent.Year} {SelectedEvent.Status} event? This removes its assignment history. Exported files will not be deleted.")) {
            return;
        }

        IsBusy = true;
        try {
            var id = SelectedEvent.Id;
            await _repository.DeleteEventAsync(id);
            var settings = await _settingsStore.LoadAsync();
            settings.EventExportDirectories.Remove(id);
            await _settingsStore.SaveAsync(settings);
            Events.Remove(SelectedEvent);
            SelectedEvent = null;
            Status = "Event deleted.";
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or InvalidOperationException or System.Text.Json.JsonException) {
            Status = exception.Message;
        } finally {
            IsBusy = false;
        }
    }

    partial void OnSelectedParticipantChanged(Participant? value)
    {
        ParticipantActionText = value == null ? "Add participant" : "Save changes";
        if (value == null) {
            return;
        }
        FullName = value.FullName;
        Email = value.Email;
    }

    private async Task ReloadParticipantsAsync()
    {
        var participants = await _repository.GetParticipantsAsync();
        Participants.Clear();
        foreach (var participant in participants.OrderBy(item => item.FullName)) {
            Participants.Add(participant);
        }
    }

    private static string ValidateDirectory(string path)
    {
        var value = path.Trim();
        if (!Path.IsPathFullyQualified(value) || !Directory.Exists(value)) {
            throw new DirectoryNotFoundException("Choose an existing, absolute output folder.");
        }
        return Path.GetFullPath(value);
    }

    private Task<bool> Confirm(string title, string message)
    {
        if (ConfirmAsync == null) {
            throw new InvalidOperationException("Confirmation dialogs are unavailable.");
        }
        return ConfirmAsync(title, message);
    }
}
