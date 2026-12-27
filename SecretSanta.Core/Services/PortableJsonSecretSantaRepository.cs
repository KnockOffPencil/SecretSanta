using System.Text.Json;
using System.Text.Json.Serialization;

public sealed class PortableJsonSecretSantaRepository : ISecretSantaRepository {
  private static readonly JsonSerializerOptions JsonOptions = new() {
    WriteIndented = true,
    Converters = { new JsonStringEnumConverter() }
  };

  private readonly string _directory;
  private readonly IDataProtectionService _protection;
  private readonly byte[] _protectedFilePrefix;
  private readonly SemaphoreSlim _fileLock = new(1, 1);
  private string ParticipantsPath => Path.Combine(_directory, "participants.json");
  private string EventsPath => Path.Combine(_directory, "events.json");

  public PortableJsonSecretSantaRepository(
    string dataDirectory,
    IDataProtectionService protection
  ) {
    ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
    ArgumentNullException.ThrowIfNull(protection);
    ArgumentException.ThrowIfNullOrWhiteSpace(protection.FilePrefix);
    _directory = Path.GetFullPath(dataDirectory);
    _protection = protection;
    _protectedFilePrefix = System.Text.Encoding.UTF8.GetBytes(protection.FilePrefix);
  }

  public async Task<List<Participant>> GetParticipantsAsync(CancellationToken cancellationToken = default) {
    return await ReadLockedAsync<List<Participant>>(ParticipantsPath, cancellationToken);
  }

  public async Task SaveParticipantAsync(Participant participant, CancellationToken cancellationToken = default) {
    ArgumentNullException.ThrowIfNull(participant);
    await _fileLock.WaitAsync(cancellationToken).ConfigureAwait(false);
    try {
      var participants = await ReadAsync<List<Participant>>(ParticipantsPath, cancellationToken);
      participants.RemoveAll(saved => saved.Id == participant.Id);
      participants.Add(participant);
      await WriteAsync(ParticipantsPath, participants, cancellationToken);
    } finally {
      _fileLock.Release();
    }
  }

  public async Task DeleteParticipantAsync(Guid participantId, CancellationToken cancellationToken = default) {
    await _fileLock.WaitAsync(cancellationToken).ConfigureAwait(false);
    try {
      var participants = await ReadAsync<List<Participant>>(ParticipantsPath, cancellationToken);
      participants.RemoveAll(saved => saved.Id == participantId);
      await WriteAsync(ParticipantsPath, participants, cancellationToken);
    } finally {
      _fileLock.Release();
    }
  }

  public async Task<List<SecretSantaEvent>> GetEventsAsync(CancellationToken cancellationToken = default) {
    return await ReadLockedAsync<List<SecretSantaEvent>>(EventsPath, cancellationToken);
  }

  public async Task SaveEventAsync(SecretSantaEvent secretSantaEvent, CancellationToken cancellationToken = default) {
    ArgumentNullException.ThrowIfNull(secretSantaEvent);
    await _fileLock.WaitAsync(cancellationToken).ConfigureAwait(false);
    try {
      var events = await ReadAsync<List<SecretSantaEvent>>(EventsPath, cancellationToken);
      events.RemoveAll(saved => saved.Id == secretSantaEvent.Id);
      events.Add(secretSantaEvent);
      await WriteAsync(EventsPath, events, cancellationToken);
    } finally {
      _fileLock.Release();
    }
  }

  public async Task ReplaceUnfinalizedEventsAsync(
    SecretSantaEvent secretSantaEvent,
    CancellationToken cancellationToken = default
  ) {
    ArgumentNullException.ThrowIfNull(secretSantaEvent);
    if (secretSantaEvent.Status != EventStatus.Generated) {
      throw new ArgumentException("The replacement event must be generated.", nameof(secretSantaEvent));
    }

    await _fileLock.WaitAsync(cancellationToken).ConfigureAwait(false);
    try {
      var events = await ReadAsync<List<SecretSantaEvent>>(EventsPath, cancellationToken);
      if (events.Any(item => item.Id == secretSantaEvent.Id && item.Status == EventStatus.Finalized)) {
        throw new InvalidOperationException("A finalized event has the same ID.");
      }
      events.RemoveAll(item => item.Status != EventStatus.Finalized);
      events.Add(secretSantaEvent);
      await WriteAsync(EventsPath, events, cancellationToken);
    } finally {
      _fileLock.Release();
    }
  }

  public async Task DeleteEventAsync(Guid eventId, CancellationToken cancellationToken = default) {
    await _fileLock.WaitAsync(cancellationToken).ConfigureAwait(false);
    try {
      var events = await ReadAsync<List<SecretSantaEvent>>(EventsPath, cancellationToken);
      if (events.RemoveAll(item => item.Id == eventId) == 0) {
        throw new InvalidOperationException("The selected event no longer exists.");
      }
      await WriteAsync(EventsPath, events, cancellationToken);
    } finally {
      _fileLock.Release();
    }
  }

  public async Task<List<Assignment>> GetPreviousAssignmentsAsync(
    IEnumerable<Guid> participantIds,
    CancellationToken cancellationToken = default
  ) {
    ArgumentNullException.ThrowIfNull(participantIds);
    var ids = participantIds.Distinct().ToList();
    var events = (await GetEventsAsync(cancellationToken))
      .Where(item => item.Status == EventStatus.Finalized)
      .OrderByDescending(item => item.CreatedAt)
      .ToList();
    var previousAssignments = new List<Assignment>();

    for (var firstIndex = 0; firstIndex < ids.Count; firstIndex++) {
      for (var secondIndex = firstIndex + 1; secondIndex < ids.Count; secondIndex++) {
        var firstId = ids[firstIndex];
        var secondId = ids[secondIndex];
        var sharedEvent = events.FirstOrDefault(item => EventContainsBothParticipants(item, firstId, secondId));
        if (sharedEvent != null) {
          previousAssignments.AddRange(sharedEvent.Assignments.Where(assignment =>
            assignment.GiverId == firstId && assignment.ReceiverId == secondId
            || assignment.GiverId == secondId && assignment.ReceiverId == firstId));
        }
      }
    }

    return previousAssignments;
  }

  private async Task<T> ReadLockedAsync<T>(string path, CancellationToken cancellationToken) where T : new() {
    await _fileLock.WaitAsync(cancellationToken).ConfigureAwait(false);
    try {
      return await ReadAsync<T>(path, cancellationToken);
    } finally {
      _fileLock.Release();
    }
  }

  private async Task<T> ReadAsync<T>(string path, CancellationToken cancellationToken) where T : new() {
    try {
      var bytes = await File.ReadAllBytesAsync(path, cancellationToken);
      var encrypted = bytes.AsSpan().StartsWith(_protectedFilePrefix);
      var json = encrypted
        ? await _protection.UnprotectAsync(bytes[_protectedFilePrefix.Length..], cancellationToken)
        : bytes;
      var value = JsonSerializer.Deserialize<T>(json, JsonOptions);
      if (value is null
        || value is List<Participant> participants && participants.Any(participant => participant is null)
        || value is List<SecretSantaEvent> events && events.Any(item => item is null
          || item.Participants is null || item.Assignments is null
          || item.Participants.Any(participant => participant is null)
          || item.Assignments.Any(assignment => assignment is null))) {
        throw new JsonException($"The data file '{path}' contains an invalid collection.");
      }
      if (!encrypted) {
        await WriteAsync(path, value, cancellationToken);
      }
      return value;
    } catch (FileNotFoundException) {
      return new T();
    } catch (DirectoryNotFoundException) {
      return new T();
    }
  }

  private async Task WriteAsync<T>(string path, T value, CancellationToken cancellationToken) {
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
    try {
      await using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
        var json = JsonSerializer.SerializeToUtf8Bytes(value, JsonOptions);
        var encrypted = await _protection.ProtectAsync(json, cancellationToken);
        await stream.WriteAsync(_protectedFilePrefix, cancellationToken);
        await stream.WriteAsync(encrypted, cancellationToken);
        stream.Flush(true);
      }
      File.Move(temporaryPath, path, overwrite: true);
    } finally {
      if (File.Exists(temporaryPath)) {
        File.Delete(temporaryPath);
      }
    }
  }

  private static bool EventContainsBothParticipants(SecretSantaEvent item, Guid firstId, Guid secondId) {
    var participantIds = item.Participants.Select(participation => participation.ParticipantId).ToHashSet();
    if (participantIds.Count > 0) {
      return participantIds.Contains(firstId) && participantIds.Contains(secondId);
    }

    var assignmentIds = item.Assignments
      .SelectMany(assignment => new[] { assignment.GiverId, assignment.ReceiverId })
      .ToHashSet();
    return assignmentIds.Contains(firstId) && assignmentIds.Contains(secondId);
  }
}
