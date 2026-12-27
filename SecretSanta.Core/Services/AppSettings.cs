public sealed class AppSettings {
  public string? LastExportDirectory { get; set; }
  public Dictionary<Guid, string> EventExportDirectories { get; set; } = new();
}

public interface IAppSettingsStore {
  Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default);
  Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default);
}
