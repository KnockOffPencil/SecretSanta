using System.Text.Json;
using System.Text.Json.Serialization;
using System.Security.Cryptography;

public sealed class JsonSecretSantaRepository : ISecretSantaRepository {
  private static readonly IDataProtectionService _dataProtection = new WindowsDataProtectionService();
  private static readonly byte[] _protectedFilePrefix =
    System.Text.Encoding.UTF8.GetBytes(_dataProtection.FilePrefix);
  private static readonly JsonSerializerOptions _jsonOptions = new() {
    WriteIndented = true,
    Converters = { new JsonStringEnumConverter() }
  };

  private readonly Func<string> _directory;
  private readonly bool _requireDirectory;
  private string _participantsPath => Path.Combine(_directory(), "participants.json");
  private string _eventsPath => Path.Combine(_directory(), "events.json");
  private readonly SemaphoreSlim _fileLock = new(1, 1);

  public JsonSecretSantaRepository()
    : this(
      Path.Combine(
        Environment.GetFolderPath(
          Environment.SpecialFolder.LocalApplicationData),
        "SecretSanta")) {
  }

  public JsonSecretSantaRepository(string dataDirectory) {
    ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
    _directory = () => dataDirectory;
  }

  public JsonSecretSantaRepository(StorageLocation location) {
    ArgumentNullException.ThrowIfNull(location);
    _directory = () => location.GetAvailableDirectory();
    _requireDirectory = true;
  }

  public async Task<List<Participant>> GetParticipantsAsync(
    CancellationToken cancellationToken = default
  ) {
    await _fileLock.WaitAsync(cancellationToken).ConfigureAwait(false);
    try {
      return await ReadAsync<List<Participant>>(
        _participantsPath,
        cancellationToken, _requireDirectory);
    } finally {
      _fileLock.Release();
    }
  }

  public async Task SaveParticipantAsync(
    Participant participant,
    CancellationToken cancellationToken = default
  ) {
    ArgumentNullException.ThrowIfNull(participant);

    await _fileLock.WaitAsync(cancellationToken).ConfigureAwait(false);
    try {
      var participants = await ReadAsync<List<Participant>>(
        _participantsPath,
        cancellationToken, _requireDirectory);
      participants.RemoveAll(saved => saved.Id == participant.Id);
      participants.Add(participant);
      await WriteAsync(_participantsPath, participants, cancellationToken, _requireDirectory);
    } finally {
      _fileLock.Release();
    }
  }

  public async Task DeleteParticipantAsync(
    Guid participantId,
    CancellationToken cancellationToken = default
  ) {
    await _fileLock.WaitAsync(cancellationToken).ConfigureAwait(false);
    try {
      var participants = await ReadAsync<List<Participant>>(
        _participantsPath,
        cancellationToken, _requireDirectory);
      participants.RemoveAll(saved => saved.Id == participantId);
      await WriteAsync(_participantsPath, participants, cancellationToken, _requireDirectory);
    } finally {
      _fileLock.Release();
    }
  }

  public async Task<List<SecretSantaEvent>> GetEventsAsync(
    CancellationToken cancellationToken = default
  ) {
    await _fileLock.WaitAsync(cancellationToken).ConfigureAwait(false);
    try {
      return await ReadAsync<List<SecretSantaEvent>>(
        _eventsPath,
        cancellationToken, _requireDirectory);
    } finally {
      _fileLock.Release();
    }
  }

  public async Task SaveEventAsync(
    SecretSantaEvent secretSantaEvent,
    CancellationToken cancellationToken = default
  ) {
    ArgumentNullException.ThrowIfNull(secretSantaEvent);

    await _fileLock.WaitAsync(cancellationToken).ConfigureAwait(false);
    try {
      var events = await ReadAsync<List<SecretSantaEvent>>(
        _eventsPath,
        cancellationToken, _requireDirectory);
      events.RemoveAll(saved => saved.Id == secretSantaEvent.Id);
      events.Add(secretSantaEvent);
      await WriteAsync(_eventsPath, events, cancellationToken, _requireDirectory);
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
      var events = await ReadAsync<List<SecretSantaEvent>>(_eventsPath, cancellationToken, _requireDirectory);
      if (events.Any(item => item.Id == secretSantaEvent.Id && item.Status == EventStatus.Finalized)) {
        throw new InvalidOperationException("A finalized event has the same ID.");
      }
      events.RemoveAll(item => item.Status != EventStatus.Finalized);
      events.Add(secretSantaEvent);
      await WriteAsync(_eventsPath, events, cancellationToken, _requireDirectory);
    } finally {
      _fileLock.Release();
    }
  }

  public async Task DeleteEventAsync(Guid eventId, CancellationToken cancellationToken = default) {
    await _fileLock.WaitAsync(cancellationToken).ConfigureAwait(false);
    try {
      var events = await ReadAsync<List<SecretSantaEvent>>(_eventsPath, cancellationToken, _requireDirectory);
      if (events.RemoveAll(item => item.Id == eventId) == 0) {
        throw new InvalidOperationException("The selected event no longer exists.");
      }
      await WriteAsync(_eventsPath, events, cancellationToken, _requireDirectory);
    } finally {
      _fileLock.Release();
    }
  }

  public async Task<List<Assignment>> GetPreviousAssignmentsAsync(
    IEnumerable<Guid> participantIds,
    CancellationToken cancellationToken = default
  ) {
    ArgumentNullException.ThrowIfNull(participantIds);

    var ids = participantIds
      .Distinct()
      .ToList();
    var events = (await GetEventsAsync(cancellationToken))
      .Where(secretSantaEvent => secretSantaEvent.Status == EventStatus.Finalized)
      .OrderByDescending(secretSantaEvent => secretSantaEvent.CreatedAt)
      .ToList();
    var previousAssignments = new List<Assignment>();

    for (var firstIndex = 0; firstIndex < ids.Count; firstIndex++) {
      for (var secondIndex = firstIndex + 1; secondIndex < ids.Count; secondIndex++) {
        var firstId = ids[firstIndex];
        var secondId = ids[secondIndex];
        var sharedEvent = events
          .FirstOrDefault(secretSantaEvent =>
            EventContainsBothParticipants(
              secretSantaEvent,
              firstId,
              secondId));

        if (sharedEvent == null) {
          continue;
        }

        var pairAssignments = sharedEvent.Assignments
          .Where(assignment =>
            (AssignmentGiverId(assignment) == firstId
              && AssignmentReceiverId(assignment) == secondId)
            || (AssignmentGiverId(assignment) == secondId
              && AssignmentReceiverId(assignment) == firstId))
          .ToList();
        previousAssignments.AddRange(pairAssignments);
      }
    }

    return previousAssignments;
  }

  private static bool EventContainsBothParticipants(
    SecretSantaEvent secretSantaEvent,
    Guid firstId,
    Guid secondId
  ) {
    var participantIds = secretSantaEvent.Participants
      .Select(participation => participation.ParticipantId)
      .ToHashSet();

    if (participantIds.Count > 0) {
      return participantIds.Contains(firstId)
        && participantIds.Contains(secondId);
    }

    var assignmentIds = secretSantaEvent.Assignments
      .SelectMany(assignment => new[] {
        AssignmentGiverId(assignment),
        AssignmentReceiverId(assignment)
      })
      .ToHashSet();
    return assignmentIds.Contains(firstId)
      && assignmentIds.Contains(secondId);
  }

  private static Guid AssignmentGiverId(Assignment assignment) {
    return assignment.Giver?.Id ?? assignment.GiverId;
  }

  private static Guid AssignmentReceiverId(Assignment assignment) {
    return assignment.Receiver?.Id ?? assignment.ReceiverId;
  }

  internal static async Task<T> ReadAsync<T>(
    string path,
    CancellationToken cancellationToken,
    bool requireDirectory = false
  ) {
    byte[] bytes;
    try {
      bytes = await File.ReadAllBytesAsync(path, cancellationToken);
    } catch (FileNotFoundException) when (!requireDirectory || Directory.Exists(Path.GetDirectoryName(Path.GetFullPath(path)))) {
      return Activator.CreateInstance<T>();
    } catch (DirectoryNotFoundException) when (!requireDirectory) {
      return Activator.CreateInstance<T>();
    }

    var encrypted = bytes.AsSpan().StartsWith(_protectedFilePrefix);
    var json = encrypted
      ? await _dataProtection.UnprotectAsync(bytes[_protectedFilePrefix.Length..], cancellationToken)
      : bytes;
    var value = Deserialize<T>(json, path);
    if (!encrypted) {
      await WriteAsync(path, value, cancellationToken, requireDirectory);
    }
    return value;
  }

  internal static T Deserialize<T>(byte[] bytes, string path) {
    var json = bytes;
    if (bytes.AsSpan().StartsWith(_protectedFilePrefix)) {
      try {
        json = ProtectedData.Unprotect(bytes[_protectedFilePrefix.Length..], null, DataProtectionScope.CurrentUser);
      } catch (CryptographicException exception) {
        throw new JsonException($"The protected data file '{path}' could not be decrypted.", exception);
      }
    } else {
      json = bytes;
    }

    var value = JsonSerializer.Deserialize<T>(json, _jsonOptions);
    if (value is null
      || value is List<Participant> participants && participants.Any(participant => participant is null)
      || value is List<SecretSantaEvent> events && events.Any(item => item is null
        || item.Participants is null || item.Assignments is null
        || item.Participants.Any(participant => participant is null)
        || item.Assignments.Any(assignment => assignment is null))) {
      throw new JsonException($"The data file '{path}' contains an invalid collection.");
    }
    return value;
  }

  internal static async Task WriteAsync<T>(
    string path,
    T value,
    CancellationToken cancellationToken,
    bool requireDirectory = false
  ) {
    if (!requireDirectory) {
      Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
    }
    var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
    try {
      var json = JsonSerializer.SerializeToUtf8Bytes(value, _jsonOptions);
      var encrypted = await _dataProtection.ProtectAsync(json, cancellationToken);
      var protectedBytes = new byte[_protectedFilePrefix.Length + encrypted.Length];
      _protectedFilePrefix.CopyTo(protectedBytes, 0);
      encrypted.CopyTo(protectedBytes, _protectedFilePrefix.Length);
      await using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
        await stream.WriteAsync(protectedBytes, cancellationToken);
        stream.Flush(true);
      }

      File.Move(temporaryPath, path, overwrite: true);
    } finally {
      if (File.Exists(temporaryPath)) {
        File.Delete(temporaryPath);
      }
    }
  }
}
