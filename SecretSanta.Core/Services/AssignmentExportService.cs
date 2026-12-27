using System.Text;

public sealed class AssignmentExportService {
  public async Task<string> ExportAsync(
    SecretSantaEvent secretSantaEvent,
    string destinationDirectory,
    CancellationToken cancellationToken = default
  ) {
    var result = await ExportCoreAsync(secretSantaEvent, destinationDirectory, null, cancellationToken);
    return result.Directory;
  }

  public Task<AssignmentExportResult> ExportWithConfirmationAsync(
    SecretSantaEvent secretSantaEvent,
    string destinationDirectory,
    Func<string, bool> confirmOverwrite,
    CancellationToken cancellationToken = default
  ) {
    ArgumentNullException.ThrowIfNull(confirmOverwrite);
    return ExportCoreAsync(secretSantaEvent, destinationDirectory, confirmOverwrite, cancellationToken);
  }

  private async Task<AssignmentExportResult> ExportCoreAsync(
    SecretSantaEvent secretSantaEvent,
    string destinationDirectory,
    Func<string, bool>? confirmOverwrite,
    CancellationToken cancellationToken
  ) {
    ArgumentNullException.ThrowIfNull(secretSantaEvent);
    ArgumentException.ThrowIfNullOrWhiteSpace(destinationDirectory);
    if (secretSantaEvent.Status != EventStatus.Finalized) {
      throw new InvalidOperationException("Only finalized events can be exported.");
    }

    var participants = secretSantaEvent.Participants.ToList();
    var assignments = secretSantaEvent.Assignments.ToList();
    if (participants.Count < 2 || assignments.Count != participants.Count
      || participants.Select(participant => participant.ParticipantId).Distinct().Count() != participants.Count) {
      throw new InvalidOperationException("The event has incomplete participant or assignment records.");
    }

    var names = participants.ToDictionary(participant => participant.ParticipantId, participant => participant.FullNameSnapshot);
    if (names.Values.Any(name => !IsValidFileName(name))) {
      throw new InvalidOperationException("An event participant name is missing or cannot be used as a file name.");
    }
    if (names.Values.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Count) {
      throw new InvalidOperationException("Event participant names must be unique for export.");
    }
    if (assignments.Select(assignment => assignment.GiverId).Distinct().Count() != names.Count
      || assignments.Select(assignment => assignment.ReceiverId).Distinct().Count() != names.Count
      || assignments.Any(assignment => assignment.GiverId == assignment.ReceiverId
        || !names.ContainsKey(assignment.GiverId) || !names.ContainsKey(assignment.ReceiverId))) {
      throw new InvalidOperationException("The event has invalid assignment records.");
    }

    var eventDirectory = Path.Combine(destinationDirectory, secretSantaEvent.Year.ToString(), secretSantaEvent.Id.ToString());
    var files = assignments.Select(assignment => new {
      Path = Path.Combine(eventDirectory, names[assignment.GiverId] + ".txt"),
      Content = $"Giver: {names[assignment.GiverId]}{Environment.NewLine}"
        + $"Receiver: {names[assignment.ReceiverId]}{Environment.NewLine}"
        + $"Year: {secretSantaEvent.Year}{Environment.NewLine}"
    }).ToList();

    cancellationToken.ThrowIfCancellationRequested();
    var overwrite = false;
    if (Directory.Exists(eventDirectory) && confirmOverwrite != null) {
      if (!confirmOverwrite(eventDirectory)) {
        return new AssignmentExportResult(eventDirectory, false);
      }
      overwrite = true;
    }

    Directory.CreateDirectory(eventDirectory);
    if (!overwrite && files.Any(file => File.Exists(file.Path))) {
      throw new IOException("An export file already exists. Choose another destination or confirm overwrite.");
    }

    foreach (var file in files) {
      if (overwrite) {
        var temporaryPath = Path.Combine(eventDirectory, $".{Guid.NewGuid():N}.tmp");
        try {
          await WriteFileAsync(temporaryPath, file.Content, cancellationToken);
          File.Move(temporaryPath, file.Path, overwrite: true);
        } finally {
          if (File.Exists(temporaryPath)) {
            File.Delete(temporaryPath);
          }
        }
      } else {
        await WriteFileAsync(file.Path, file.Content, cancellationToken);
      }
    }

    return new AssignmentExportResult(eventDirectory, true);
  }

  private static async Task WriteFileAsync(string path, string content, CancellationToken cancellationToken) {
    await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
    await using var writer = new StreamWriter(stream, new UTF8Encoding(false));
    await writer.WriteAsync(content.AsMemory(), cancellationToken);
  }

  private static bool IsValidFileName(string name) {
    if (string.IsNullOrWhiteSpace(name) || name != name.Trim() || name.EndsWith('.')
      || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) {
      return false;
    }

    var baseName = name.Split('.')[0];
    string[] reserved = ["CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7",
      "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"];
    return !reserved.Contains(baseName, StringComparer.OrdinalIgnoreCase);
  }
}

public sealed record AssignmentExportResult(string Directory, bool Exported);
