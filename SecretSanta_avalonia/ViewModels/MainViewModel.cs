using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;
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
            Status = $"{Participants.Count} participant(s) and {Events.Count} event(s) loaded.";
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or System.Text.Json.JsonException) {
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

        IsBusy = true;
        try {
            var participant = SelectedParticipant ?? new Participant();
            participant.FullName = fullName;
            participant.Email = email;
            await _repository.SaveParticipantAsync(participant);
            await ReloadParticipantsAsync();
            SelectedParticipant = Participants.FirstOrDefault(item => item.Id == participant.Id);
            Status = "Participant saved.";
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or System.Text.Json.JsonException) {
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
    private async Task DeleteParticipantAsync()
    {
        if (SelectedParticipant == null) {
            return;
        }

        IsBusy = true;
        try {
            await _repository.DeleteParticipantAsync(SelectedParticipant.Id);
            await ReloadParticipantsAsync();
            NewParticipant();
            Status = "Participant deleted.";
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or System.Text.Json.JsonException) {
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
            var directory = PortableJsonAppSettingsStore.ResolveExportDirectory(settings.LastExportDirectory);
            settings.LastExportDirectory = directory;
            var output = await new AssignmentExportService().ExportAsync(SelectedEvent, directory);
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
    private async Task DeleteEventAsync()
    {
        if (SelectedEvent == null) {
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
}
