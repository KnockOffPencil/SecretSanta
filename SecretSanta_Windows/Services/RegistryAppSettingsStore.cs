using Microsoft.Win32;

public sealed class RegistryAppSettingsStore : IAppSettingsStore {
  public const string DefaultKeyPath = @"Software\KnockOffPencil\SecretSanta";
  private readonly string _keyPath;

  public RegistryAppSettingsStore(string keyPath = DefaultKeyPath) {
    ArgumentException.ThrowIfNullOrWhiteSpace(keyPath);
    _keyPath = keyPath;
  }

  internal bool IsInitialized => Access(() => {
    using var root = Registry.CurrentUser.OpenSubKey(_keyPath);
    return root?.GetValue("CurrentVersion") != null;
  });

  private static T Access<T>(Func<T> operation) {
    try { return operation(); }
    catch (System.Security.SecurityException exception) { throw new IOException("Registry settings access was denied.", exception); }
  }

  internal (string Directory, AppSettings Settings) Read() => Access(ReadCore);

  private (string Directory, AppSettings Settings) ReadCore() {
    using var root = Registry.CurrentUser.OpenSubKey(_keyPath) ?? throw new IOException("Registry settings are missing.");
    var version = root.GetValue("CurrentVersion") as string;
    if (!Guid.TryParseExact(version, "N", out _)) throw new IOException("The registry settings version is invalid.");
    using var data = root.OpenSubKey(@"Versions\" + version) ?? throw new IOException("The registry settings version is missing.");
    var directory = data.GetValue("AppDataDirectory") as string;
    if (string.IsNullOrWhiteSpace(directory) || !Path.IsPathFullyQualified(directory)) throw new IOException("The registry app-data folder is invalid.");
    var outputValue = data.GetValue("LastExportDirectory");
    if (outputValue != null && outputValue is not string) throw new IOException("The registry output folder is invalid.");
    var settings = new AppSettings { LastExportDirectory = (string?)outputValue };
    using var events = data.OpenSubKey("EventExportDirectories") ?? throw new IOException("The registry event-folder mappings are missing.");
    foreach (var name in events.GetValueNames()) {
      if (!Guid.TryParse(name, out var id) || events.GetValue(name) is not string path || !settings.EventExportDirectories.TryAdd(id, path)) {
        throw new IOException("The registry event-folder mapping is invalid.");
      }
    }
    return (directory, settings);
  }

  internal void Write(string directory, AppSettings settings) => Access(() => { WriteCore(directory, settings); return true; });

  private void WriteCore(string directory, AppSettings settings) {
    ArgumentNullException.ThrowIfNull(settings);
    if (!Path.IsPathFullyQualified(directory) || settings.EventExportDirectories == null || settings.EventExportDirectories.Values.Any(value => value == null)) {
      throw new IOException("The app settings are invalid.");
    }
    using var root = Registry.CurrentUser.CreateSubKey(_keyPath, true) ?? throw new IOException("Cannot create registry settings.");
    var version = Guid.NewGuid().ToString("N");
    using (var data = root.CreateSubKey(@"Versions\" + version, true) ?? throw new IOException("Cannot create registry settings version.")) {
      data.SetValue("AppDataDirectory", directory, RegistryValueKind.String);
      if (settings.LastExportDirectory != null) data.SetValue("LastExportDirectory", settings.LastExportDirectory, RegistryValueKind.String);
      using var events = data.CreateSubKey("EventExportDirectories", true) ?? throw new IOException("Cannot create event-folder settings.");
      foreach (var item in settings.EventExportDirectories) events.SetValue(item.Key.ToString(), item.Value, RegistryValueKind.String);
      events.Flush();
      data.Flush();
    }
    root.SetValue("CurrentVersion", version, RegistryValueKind.String);
    root.Flush();
    using var versions = root.OpenSubKey("Versions", true) ?? throw new IOException("Registry settings versions are missing.");
    foreach (var oldVersion in versions.GetSubKeyNames()) {
      if (Guid.TryParseExact(oldVersion, "N", out _) && !string.Equals(oldVersion, version, StringComparison.OrdinalIgnoreCase)) {
        versions.DeleteSubKeyTree(oldVersion);
      }
    }
  }

  public Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default) {
    cancellationToken.ThrowIfCancellationRequested();
    return Task.FromResult(Read().Settings);
  }

  public Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default) {
    cancellationToken.ThrowIfCancellationRequested();
    var directory = Read().Directory;
    Write(directory, settings);
    return Task.CompletedTask;
  }
}
