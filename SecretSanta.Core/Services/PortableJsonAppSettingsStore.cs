using System.Text.Json;

public sealed class PortableJsonAppSettingsStore : IAppSettingsStore {
  private readonly string _path;
  private readonly IDataProtectionService _protection;
  private readonly byte[] _protectedFilePrefix;

  public PortableJsonAppSettingsStore(
    string dataDirectory,
    IDataProtectionService protection
  ) {
    ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
    ArgumentNullException.ThrowIfNull(protection);
    ArgumentException.ThrowIfNullOrWhiteSpace(protection.FilePrefix);
    _path = Path.Combine(Path.GetFullPath(dataDirectory), "settings.json");
    _protection = protection;
    _protectedFilePrefix = System.Text.Encoding.UTF8.GetBytes(protection.FilePrefix);
  }

  public static string DefaultDataDirectory() {
    return Path.Combine(
      Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
      "SecretSanta");
  }

  public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default) {
    try {
      var bytes = await File.ReadAllBytesAsync(_path, cancellationToken);
      var encrypted = bytes.AsSpan().StartsWith(_protectedFilePrefix);
      var json = encrypted
        ? await _protection.UnprotectAsync(bytes[_protectedFilePrefix.Length..], cancellationToken)
        : bytes;
      var settings = JsonSerializer.Deserialize<AppSettings>(json);
      if (settings == null || settings.EventExportDirectories == null
        || settings.EventExportDirectories.Values.Any(path => path == null)) {
        throw new JsonException("The event export directory settings are invalid.");
      }
      if (!encrypted) {
        await SaveAsync(settings, cancellationToken);
      }
      return settings;
    } catch (FileNotFoundException) {
      return new AppSettings();
    } catch (DirectoryNotFoundException) {
      return new AppSettings();
    }
  }

  public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default) {
    ArgumentNullException.ThrowIfNull(settings);
    Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
    var temporaryPath = $"{_path}.{Guid.NewGuid():N}.tmp";
    try {
      await using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
        var json = JsonSerializer.SerializeToUtf8Bytes(settings);
        var encrypted = await _protection.ProtectAsync(json, cancellationToken);
        await stream.WriteAsync(_protectedFilePrefix, cancellationToken);
        await stream.WriteAsync(encrypted, cancellationToken);
        stream.Flush(true);
      }
      File.Move(temporaryPath, _path, overwrite: true);
    } finally {
      if (File.Exists(temporaryPath)) {
        File.Delete(temporaryPath);
      }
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
    if (!string.IsNullOrWhiteSpace(savedDirectory)
      && Path.IsPathFullyQualified(savedDirectory)
      && Directory.Exists(savedDirectory)) {
      return savedDirectory;
    }
    return DefaultExportDirectory();
  }
}
