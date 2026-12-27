using System.Text.Json;

public sealed class StorageLocation : IDisposable {
  private static readonly string[] DataFiles = ["participants.json", "events.json"];
  private static readonly string[] LegacyDataFiles = ["participants.json", "events.json", "settings.json"];
  private readonly string _controlDirectory;
  public RegistryAppSettingsStore Settings { get; }
  private readonly FileStream _instanceLock;
  private string PointerPath => Path.Combine(_controlDirectory, "location.json");
  private string JournalPath => Path.Combine(_controlDirectory, "move-journal.json");
  public string DirectoryPath { get; private set; }

  public StorageLocation(string controlDirectory, string registryKeyPath = RegistryAppSettingsStore.DefaultKeyPath) {
    ArgumentException.ThrowIfNullOrWhiteSpace(controlDirectory);
    Settings = new RegistryAppSettingsStore(registryKeyPath);
    _controlDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(controlDirectory));
    Directory.CreateDirectory(_controlDirectory);
    _instanceLock = new FileStream(Path.Combine(_controlDirectory, "storage.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    try {
      Recover();
      DirectoryPath = ReadLocation();
      if (!Directory.Exists(DirectoryPath)) {
        throw new DirectoryNotFoundException($"The configured app-data folder is unavailable: {DirectoryPath}");
      }
      if (!Settings.IsInitialized) {
        var legacy = JsonAppSettingsStore.LoadForMigration(DirectoryPath);
        Settings.Write(DirectoryPath, legacy);
      }
    } catch {
      _instanceLock.Dispose();
      throw;
    }
  }

  public static string DefaultDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SecretSanta");

  public string GetAvailableDirectory() {
    if (ControlFileExists(JournalPath)) throw new IOException("An app-data move requires recovery. Restart the application after correcting the storage problem.");
    return ValidateDirectory(DirectoryPath);
  }

  private string ReadLocation() {
    if (Settings.IsInitialized) return Path.TrimEndingDirectorySeparator(Path.GetFullPath(Settings.Read().Directory));
    if (!ControlFileExists(PointerPath)) return _controlDirectory;
    var location = JsonSerializer.Deserialize<LocationPointer>(File.ReadAllText(PointerPath));
    if (location == null || string.IsNullOrWhiteSpace(location.DirectoryPath) || !Path.IsPathFullyQualified(location.DirectoryPath)) {
      throw new JsonException("The app-data location pointer is invalid.");
    }
    return Path.TrimEndingDirectorySeparator(Path.GetFullPath(location.DirectoryPath));
  }

  public IReadOnlyList<string> Conflicts(string destination) {
    var path = ValidateDirectory(destination);
    return DataFiles.Where(name => File.Exists(Path.Combine(path, name))).ToArray();
  }

  public async Task SaveAsync(string destination, AppSettings settings, IReadOnlyCollection<string> approvedConflicts) {
    ArgumentNullException.ThrowIfNull(settings);
    ArgumentNullException.ThrowIfNull(approvedConflicts);
    var target = ValidateDirectory(destination);
    var source = GetAvailableDirectory();
    if (StringComparer.OrdinalIgnoreCase.Equals(target, source)) {
      await Settings.SaveAsync(settings);
      return;
    }
    if (DirectoriesAlias(source, target)) {
      throw new IOException("The selected app-data folder refers to the current folder using another path.");
    }
    if (Conflicts(target).Any(name => !approvedConflicts.Contains(name, StringComparer.OrdinalIgnoreCase))) {
      throw new IOException("The destination contains application data files that were not approved for replacement.");
    }

    var id = Guid.NewGuid().ToString("N");
    var staging = Path.Combine(_controlDirectory, "move-" + id);
    Directory.CreateDirectory(staging);
    var journal = new MoveJournal { Id = id, Source = source, Target = target, Phase = "preparing", RegistrySettings = true, SourceFiles = [], TargetFiles = [] };
    WriteRecord(JournalPath, journal);
    try {
      var sourceNames = Directory.EnumerateFiles(source).Select(Path.GetFileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
      var targetNames = Directory.EnumerateFiles(target).Select(Path.GetFileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
      foreach (var name in DataFiles) {
        var sourceFile = Path.Combine(source, name);
        var targetFile = Path.Combine(target, name);
        if (sourceNames.Contains(name)) {
          var snapshot = Path.Combine(staging, "source-" + name);
          CopyVerified(sourceFile, snapshot, false);
          journal.SourceFiles.Add(name);
        }
        if (targetNames.Contains(name)) {
          if (!approvedConflicts.Contains(name, StringComparer.OrdinalIgnoreCase)) throw new IOException($"The destination now contains {name}.");
          var backup = Path.Combine(staging, "backup-" + name);
          CopyVerified(targetFile, backup, false);
          journal.TargetFiles.Add(name);
        }
      }
      ValidateDirectory(source);
      ValidateDirectory(target);
      // Recovery rolls back until the location pointer commits the new directory.
      journal.Phase = "installing";
      WriteRecord(JournalPath, journal);
      foreach (var name in DataFiles) {
        var stagedFile = Path.Combine(staging, "source-" + name);
        var targetFile = Path.Combine(target, name);
        var hadTarget = journal.TargetFiles.Contains(name);
        if (hadTarget && (!File.Exists(targetFile) || !FilesMatch(targetFile, Path.Combine(staging, "backup-" + name)))) {
          throw new IOException($"The destination {name} changed during the move.");
        }
        if (File.Exists(stagedFile)) {
          InstallVerified(stagedFile, targetFile, hadTarget);
        } else if (hadTarget) {
          File.Delete(targetFile);
        } else if (File.Exists(targetFile)) {
          throw new IOException($"An unapproved {name} appeared at the destination.");
        }
      }
      Settings.Write(target, settings);
      DirectoryPath = target;
      CompleteMove(journal, staging);
    } catch {
      Recover();
      DirectoryPath = ReadLocation();
      throw;
    }
  }

  private void Recover() {
    if (!ControlFileExists(JournalPath)) return;
    var journal = JsonSerializer.Deserialize<MoveJournal>(File.ReadAllText(JournalPath))
      ?? throw new JsonException("The app-data move journal is invalid.");
    var dataFiles = journal.RegistrySettings ? DataFiles : LegacyDataFiles;
    if (!Guid.TryParseExact(journal.Id, "N", out _) || string.IsNullOrWhiteSpace(journal.Source)
      || string.IsNullOrWhiteSpace(journal.Target) || !Path.IsPathFullyQualified(journal.Source)
      || !Path.IsPathFullyQualified(journal.Target) || journal.Phase is not ("preparing" or "installing" or "complete" or "rolled-back")
      || StringComparer.OrdinalIgnoreCase.Equals(Path.GetFullPath(journal.Source), Path.GetFullPath(journal.Target))
      || journal.SourceFiles == null || journal.TargetFiles == null
      || journal.SourceFiles.Any(name => !dataFiles.Contains(name)) || journal.TargetFiles.Any(name => !dataFiles.Contains(name))) {
      throw new JsonException("The app-data move journal is invalid.");
    }
    var staging = Path.Combine(_controlDirectory, "move-" + journal.Id);
    if (!Directory.Exists(staging)) throw new IOException("The app-data move recovery files are missing.");
    var current = ReadLocation();
    if (StringComparer.OrdinalIgnoreCase.Equals(current, journal.Target)) {
      if (journal.Phase == "complete") {
        Cleanup(staging);
        return;
      }
      if (journal.Phase != "installing") throw new JsonException("The app-data move journal is inconsistent.");
      CompleteMove(journal, staging);
      return;
    }
    if (!StringComparer.OrdinalIgnoreCase.Equals(current, journal.Source) || journal.Phase == "complete") {
      throw new JsonException("The app-data move journal does not match the saved location.");
    }
    if (journal.Phase == "installing") {
      if (!Directory.Exists(journal.Target)) throw new DirectoryNotFoundException("The destination is unavailable for move recovery.");
      foreach (var name in dataFiles) {
        var backup = Path.Combine(staging, "backup-" + name);
        var target = Path.Combine(journal.Target, name);
        if (journal.TargetFiles.Contains(name)) {
          if (!File.Exists(backup)) throw new IOException($"The destination backup for {name} is missing.");
          CopyVerified(backup, target, true);
        } else if (File.Exists(target)) {
          var staged = Path.Combine(staging, name == "settings.json" ? name : "source-" + name);
          if (!File.Exists(staged) || !FilesMatch(staged, target)) {
            throw new IOException($"The destination {name} changed during recovery and was not deleted.");
          }
          File.Delete(target);
        }
      }
      journal.Phase = "rolled-back";
      WriteRecord(JournalPath, journal);
    }
    Cleanup(staging);
  }

  private void CompleteMove(MoveJournal journal, string staging) {
    if (!Directory.Exists(journal.Source)) throw new DirectoryNotFoundException("The previous app-data folder is unavailable for move cleanup.");
    var dataFiles = journal.RegistrySettings ? DataFiles : LegacyDataFiles;
    foreach (var name in dataFiles) {
      var staged = Path.Combine(staging, name == "settings.json" ? name : "source-" + name);
      var target = Path.Combine(journal.Target, name);
      if (File.Exists(staged) && (!File.Exists(target) || !FilesMatch(staged, target))) {
        throw new IOException($"The moved {name} is unavailable or has changed; source data was retained.");
      }
      if (!File.Exists(staged) && (!journal.RegistrySettings && name == "settings.json" || journal.SourceFiles.Contains(name))) {
        throw new IOException($"The staged {name} is missing; source data was retained.");
      }
      if (!File.Exists(staged) && File.Exists(target)) {
        throw new IOException($"An unexpected {name} appeared at the destination; source data was retained.");
      }
    }
    foreach (var name in dataFiles) {
      var source = Path.Combine(journal.Source, name);
      var snapshot = Path.Combine(staging, "source-" + name);
      if (File.Exists(source)) {
        if (!File.Exists(snapshot) || !FilesMatch(source, snapshot)) {
          throw new IOException($"The previous {name} changed during the move; it was not deleted.");
        }
        File.Delete(source);
      }
    }
    journal.Phase = "complete";
    WriteRecord(JournalPath, journal);
    Cleanup(staging);
  }

  private void Cleanup(string staging) {
    foreach (var name in LegacyDataFiles) {
      foreach (var prefix in new[] { "source-", "backup-" }) {
        var file = Path.Combine(staging, prefix + name);
        if (File.Exists(file)) File.Delete(file);
      }
    }
    var settings = Path.Combine(staging, "settings.json");
    if (File.Exists(settings)) File.Delete(settings);
    File.Delete(JournalPath);
    Directory.Delete(staging);
  }

  private static bool ControlFileExists(string path) {
    try {
      var attributes = File.GetAttributes(path);
      if ((attributes & FileAttributes.Directory) != 0) throw new IOException($"Expected a file: {path}");
      return true;
    } catch (FileNotFoundException) {
      return false;
    }
  }

  private static void WriteRecord<T>(string path, T value) {
    var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
    try {
      using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
        JsonSerializer.Serialize(stream, value);
        stream.Flush(true);
      }
      File.Move(temporary, path, true);
    } finally {
      if (File.Exists(temporary)) File.Delete(temporary);
    }
  }

  private static void CopyVerified(string source, string destination, bool overwrite) {
    if (!overwrite) {
      File.Copy(source, destination, false);
      FlushFile(destination);
      if (!FilesMatch(source, destination)) throw new IOException($"Could not verify copied file: {destination}");
      return;
    }
    InstallVerified(source, destination, true);
  }

  private static void InstallVerified(string source, string destination, bool overwrite) {
    var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
    try {
      CopyVerified(source, temporary, false);
      File.Move(temporary, destination, overwrite);
      if (!FilesMatch(source, destination)) throw new IOException($"Could not verify installed file: {destination}");
    } finally {
      if (File.Exists(temporary)) File.Delete(temporary);
    }
  }

  private static bool DirectoriesAlias(string first, string second) {
    var name = ".location-check-" + Guid.NewGuid().ToString("N") + ".tmp";
    var probe = Path.Combine(first, name);
    try {
      using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)) { }
      return File.Exists(Path.Combine(second, name));
    } finally {
      if (File.Exists(probe)) File.Delete(probe);
    }
  }

  private static void FlushFile(string path) {
    using var stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.Read);
    stream.Flush(true);
  }

  private static bool FilesMatch(string first, string second) {
    using var a = File.OpenRead(first);
    using var b = File.OpenRead(second);
    if (a.Length != b.Length) return false;
    int x;
    while ((x = a.ReadByte()) != -1) if (x != b.ReadByte()) return false;
    return true;
  }

  private static string ValidateDirectory(string path) {
    if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) || !Directory.Exists(path)) {
      throw new DirectoryNotFoundException("Choose an existing, absolute folder.");
    }
    return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
  }

  public void Dispose() => _instanceLock.Dispose();

  private sealed class LocationPointer { public string DirectoryPath { get; set; } = ""; }
  private sealed class MoveJournal {
    public string Id { get; set; } = "";
    public string Source { get; set; } = "";
    public string Target { get; set; } = "";
    public string Phase { get; set; } = "";
    public bool RegistrySettings { get; set; }
    public List<string> SourceFiles { get; set; } = null!;
    public List<string> TargetFiles { get; set; } = null!;
  }
}
