public sealed class EventService {
  private readonly ISecretSantaRepository _repository;
  private readonly IAssignmentService _assignmentService;

  public EventService(ISecretSantaRepository repository, IAssignmentService assignmentService) {
    _repository = repository;
    _assignmentService = assignmentService;
  }

  public async Task<SecretSantaEvent> CreateAsync(
    int year,
    IReadOnlyCollection<Participant> participants,
    bool excludePreviousAssignments,
    CancellationToken cancellationToken = default
  ) {
    ArgumentNullException.ThrowIfNull(participants);
    if (year < 1 || year > 9999) {
      throw new ArgumentOutOfRangeException(nameof(year), "Enter a valid year.");
    }

    var selected = participants.ToList();
    if (selected.Count < 2 || selected.Any(participant => !participant.IsActive)) {
      throw new ArgumentException("Select at least two active participants.", nameof(participants));
    }
    if (selected.Any(participant => string.IsNullOrWhiteSpace(participant.FullName))) {
      throw new ArgumentException("All selected participants must have a name.", nameof(participants));
    }

    var previousAssignments = excludePreviousAssignments
      ? await _repository.GetPreviousAssignmentsAsync(selected.Select(participant => participant.Id), cancellationToken)
      : null;
    var assignments = _assignmentService.GenerateAssignments(selected, previousAssignments);
    var secretSantaEvent = new SecretSantaEvent {
      Year = year,
      ExcludePreviousAssignments = excludePreviousAssignments,
      Status = EventStatus.Generated
    };
    secretSantaEvent.Participants = selected.Select(participant => new EventParticipant {
      EventId = secretSantaEvent.Id,
      ParticipantId = participant.Id,
      FullNameSnapshot = participant.FullName.Trim()
    }).ToList();
    foreach (var assignment in assignments) {
      assignment.EventId = secretSantaEvent.Id;
    }
    secretSantaEvent.Assignments = assignments;
    await _repository.ReplaceUnfinalizedEventsAsync(secretSantaEvent, cancellationToken);
    return secretSantaEvent;
  }

  public async Task FinalizeAsync(SecretSantaEvent secretSantaEvent, CancellationToken cancellationToken = default) {
    ArgumentNullException.ThrowIfNull(secretSantaEvent);
    if (secretSantaEvent.Status != EventStatus.Generated) {
      throw new InvalidOperationException("Only generated events can be finalized.");
    }

    var finalizedEvent = new SecretSantaEvent {
      Id = secretSantaEvent.Id,
      Year = secretSantaEvent.Year,
      CreatedAt = secretSantaEvent.CreatedAt,
      ExcludePreviousAssignments = secretSantaEvent.ExcludePreviousAssignments,
      ExportDirectory = secretSantaEvent.ExportDirectory,
      Participants = secretSantaEvent.Participants,
      Assignments = secretSantaEvent.Assignments,
      Status = EventStatus.Finalized
    };
    await _repository.SaveEventAsync(finalizedEvent, cancellationToken);
    secretSantaEvent.Status = EventStatus.Finalized;
  }

  public async Task RememberExportDirectoryAsync(
    SecretSantaEvent secretSantaEvent,
    string directory,
    CancellationToken cancellationToken = default
  ) {
    ArgumentNullException.ThrowIfNull(secretSantaEvent);
    ArgumentException.ThrowIfNullOrWhiteSpace(directory);
    if (secretSantaEvent.Status != EventStatus.Finalized) {
      throw new InvalidOperationException("Only finalized events can have an export folder.");
    }

    var fullPath = Path.GetFullPath(directory);
    var updatedEvent = new SecretSantaEvent {
      Id = secretSantaEvent.Id,
      Year = secretSantaEvent.Year,
      CreatedAt = secretSantaEvent.CreatedAt,
      ExcludePreviousAssignments = secretSantaEvent.ExcludePreviousAssignments,
      ExportDirectory = fullPath,
      Participants = secretSantaEvent.Participants,
      Assignments = secretSantaEvent.Assignments,
      Status = secretSantaEvent.Status
    };
    await _repository.SaveEventAsync(updatedEvent, cancellationToken);
    secretSantaEvent.ExportDirectory = fullPath;
  }
}
