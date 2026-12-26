public sealed class AppSettings {
  public string? LastExportDirectory { get; set; }
  public Dictionary<Guid, string> EventExportDirectories { get; set; } = new();
}

public interface IAppSettingsStore {
  Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default);
  Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default);
}

public sealed class JsonAppSettingsStore : IAppSettingsStore {
  private readonly Func<string> _directory;
  private readonly bool _requireDirectory;
  private string _path => Path.Combine(_directory(), "settings.json");

  public JsonAppSettingsStore() : this(Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SecretSanta")) {
  }

  public JsonAppSettingsStore(string directory) {
    ArgumentException.ThrowIfNullOrWhiteSpace(directory);
    _directory = () => directory;
  }

  public JsonAppSettingsStore(StorageLocation location) {
    ArgumentNullException.ThrowIfNull(location);
    _directory = () => location.GetAvailableDirectory();
    _requireDirectory = true;
  }

  public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default) {
    var settings = await JsonSecretSantaRepository.ReadAsync<AppSettings>(_path, cancellationToken, _requireDirectory);
    if (settings.EventExportDirectories == null || settings.EventExportDirectories.Values.Any(path => path == null)) {
      throw new System.Text.Json.JsonException("The event export directory settings are invalid.");
    }
    return settings;
  }

  public Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default) {
    ArgumentNullException.ThrowIfNull(settings);
    return JsonSecretSantaRepository.WriteAsync(_path, settings, cancellationToken, _requireDirectory);
  }

  internal static AppSettings LoadForMigration(string directory) {
    try {
      using var stream = File.OpenRead(Path.Combine(directory, "settings.json"));
      var settings = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(stream)
        ?? throw new System.Text.Json.JsonException("The settings file is invalid.");
      if (settings.EventExportDirectories == null || settings.EventExportDirectories.Values.Any(path => path == null)) {
        throw new System.Text.Json.JsonException("The event export directory settings are invalid.");
      }
      return settings;
    } catch (FileNotFoundException) {
      return new AppSettings();
    }
  }

  public static string DefaultExportDirectory() {
    var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    if (Directory.Exists(documents)) {
      return documents;
    }
    var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    if (Directory.Exists(profile)) {
      return profile;
    }
    throw new DirectoryNotFoundException("Neither the Documents nor the user profile folder is available.");
  }

  public static string ResolveExportDirectory(string? savedDirectory) {
    if (!string.IsNullOrWhiteSpace(savedDirectory) && Path.IsPathFullyQualified(savedDirectory)
      && Directory.Exists(savedDirectory)) {
      return savedDirectory;
    }
    return DefaultExportDirectory();
  }
}
