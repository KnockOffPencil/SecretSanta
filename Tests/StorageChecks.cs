using System.Text.Json;

internal static class StorageChecks {
  private static readonly string RegistryRoot = @"Software\KnockOffPencil\SecretSantaTests\" + Guid.NewGuid().ToString("N");
  private static string RegistryFor(string control) => RegistryRoot + "\\" + Path.GetFileName(control);

  public static async Task RunAsync() {
    var root = Path.Combine(Path.GetTempPath(), "SecretSantaStorage-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root);
    try {
      var control = Path.Combine(root, "control");
      var target = Path.Combine(root, "target");
      var alternate = Path.Combine(root, "alternate");
      Directory.CreateDirectory(target);
      Directory.CreateDirectory(alternate);
      var eventId = Guid.NewGuid();
      using (var location = new StorageLocation(control, RegistryFor(control))) {
        var repository = new JsonSecretSantaRepository(location);
        var settings = location.Settings;
        await repository.SaveParticipantAsync(new Participant { FullName = "Alice" });
        await repository.SaveEventAsync(new SecretSantaEvent { Id = eventId, Status = EventStatus.Finalized });
        await settings.SaveAsync(new AppSettings { LastExportDirectory = root, EventExportDirectories = { [eventId] = target } });
        File.WriteAllText(Path.Combine(target, "participants.json"), "destination data");
        Check(location.Conflicts(target).SequenceEqual(["participants.json"]), "detect conflict");
        await Expect<IOException>(() => location.SaveAsync(target, new AppSettings(), []));
        Check(File.ReadAllText(Path.Combine(target, "participants.json")) == "destination data", "conflict preserves destination");
        Check((await repository.GetParticipantsAsync()).Single().FullName == "Alice", "conflict preserves source");
        var updated = await settings.LoadAsync();
        updated.LastExportDirectory = alternate;
        await location.SaveAsync(target, updated, location.Conflicts(target));
        Check(location.DirectoryPath == target && (await repository.GetParticipantsAsync()).Single().FullName == "Alice", "repository switches after move");
        Check((await repository.GetEventsAsync()).Single().Id == eventId && (await settings.LoadAsync()).EventExportDirectories[eventId] == target,
          "events and mappings move with settings");
        Check((await settings.LoadAsync()).LastExportDirectory == alternate, "new output folder saved in moved settings");
        Check(!File.Exists(Path.Combine(control, "participants.json")) && !File.Exists(Path.Combine(control, "events.json"))
          && !File.Exists(Path.Combine(control, "settings.json")), "source data files removed");
        await Expect<IOException>(() => Task.Run(() => { using var other = new StorageLocation(control, RegistryFor(control)); }));
      }
      using (var location = new StorageLocation(control, RegistryFor(control))) {
        Check(location.DirectoryPath == target, "location survives restart");
        var store = location.Settings;
        var updated = await store.LoadAsync();
        updated.LastExportDirectory = root;
        await location.SaveAsync(target, updated, []);
        Check((await store.LoadAsync()).LastExportDirectory == root, "output-only save");
        Directory.Move(target, target + "-offline");
        try {
          try { location.GetAvailableDirectory(); throw new Exception("Expected missing directory error."); }
          catch (DirectoryNotFoundException) { }
          await Expect<DirectoryNotFoundException>(() => new JsonSecretSantaRepository(location).GetParticipantsAsync());
          await store.SaveAsync(updated);
          Check(!Directory.Exists(target), "disconnected app-data folder is not recreated");
        } finally { Directory.Move(target + "-offline", target); }
      }
      Directory.Move(target, target + "-offline");
      try {
        try { using var missing = new StorageLocation(control, RegistryFor(control)); throw new Exception("Expected missing folder on restart."); }
        catch (DirectoryNotFoundException) { }
      } finally { Directory.Move(target + "-offline", target); }
      using (var location = new StorageLocation(control, RegistryFor(control))) {
        Check(location.DirectoryPath == target, "retry reconnects configured folder");
      }
      var invalidControl = Path.Combine(root, "invalid");
      Directory.CreateDirectory(invalidControl);
      File.WriteAllText(Path.Combine(invalidControl, "location.json"), "not json");
      try { using var invalid = new StorageLocation(invalidControl, RegistryFor(invalidControl)); throw new Exception("Expected invalid pointer error."); }
      catch (JsonException) { }
      File.Delete(Path.Combine(invalidControl, "location.json"));
      Directory.CreateDirectory(Path.Combine(invalidControl, "location.json"));
      try { using var invalid = new StorageLocation(invalidControl, RegistryFor(invalidControl)); throw new Exception("Expected pointer file error."); }
      catch (IOException) { }
      Directory.Delete(Path.Combine(invalidControl, "location.json"));
      var invalidId = Guid.NewGuid().ToString("N");
      Directory.CreateDirectory(Path.Combine(invalidControl, "move-" + invalidId));
      File.WriteAllText(Path.Combine(invalidControl, "move-journal.json"), JsonSerializer.Serialize(new {
        Id = invalidId, Source = invalidControl, Target = target, Phase = "installing"
      }));
      try { using var invalid = new StorageLocation(invalidControl, RegistryFor(invalidControl)); throw new Exception("Expected invalid journal error."); }
      catch (JsonException) { }
      Check(File.Exists(Path.Combine(target, "participants.json")), "invalid journal cannot delete destination data");
      CheckRecovery(root, false);
      CheckRecovery(root, true);
      CheckCleanupRecovery(root, false);
      CheckCleanupRecovery(root, true);
      CheckRegistryRecovery(root, false);
      CheckRegistryRecovery(root, true);
      await CheckMigrationAsync(root);
      await CheckLockedDestinationAsync(root);
    } finally {
      Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(RegistryRoot, false);
      Directory.Delete(root, true);
    }
  }

  private static async Task CheckMigrationAsync(string root) {
    var control = Path.Combine(root, "migration-control");
    var target = Path.Combine(root, "migration-data");
    Directory.CreateDirectory(control);
    Directory.CreateDirectory(target);
    var first = Guid.NewGuid();
    var second = Guid.NewGuid();
    var pointer = Path.Combine(control, "location.json");
    var legacy = Path.Combine(target, "settings.json");
    File.WriteAllText(pointer, JsonSerializer.Serialize(new { DirectoryPath = target }));
    File.WriteAllText(legacy, JsonSerializer.Serialize(new AppSettings {
      LastExportDirectory = root, EventExportDirectories = { [first] = target, [second] = control }
    }));
    using (var location = new StorageLocation(control, RegistryFor(control))) {
      var settings = await location.Settings.LoadAsync();
      Check(location.DirectoryPath == target && settings.LastExportDirectory == root
        && settings.EventExportDirectories.Count == 2 && settings.EventExportDirectories[first] == target
        && settings.EventExportDirectories[second] == control, "legacy location and mappings imported");
      settings.EventExportDirectories.Remove(first);
      await location.Settings.SaveAsync(settings);
    }
    File.WriteAllText(legacy, "not json");
    File.WriteAllText(pointer, "not json");
    using (var location = new StorageLocation(control, RegistryFor(control))) {
      Check(location.DirectoryPath == target && !(await location.Settings.LoadAsync()).EventExportDirectories.ContainsKey(first),
        "registry remains authoritative after migration");
    }
    using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RegistryFor(control), true)!) {
      using var versions = key.OpenSubKey("Versions")!;
      Check(versions.GetSubKeyNames().Length == 1, "obsolete versions are removed after save");
      var version = (string)key.GetValue("CurrentVersion")!;
      using var events = key.OpenSubKey(@"Versions\" + version + @"\EventExportDirectories", true)!;
      events.SetValue(second.ToString(), 42);
    }
    try { using var invalid = new StorageLocation(control, RegistryFor(control)); throw new Exception("Expected invalid mapping error."); }
    catch (IOException) { }
    using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RegistryFor(control), true)!) {
      key.SetValue("CurrentVersion", "invalid");
    }
    try { using var invalid = new StorageLocation(control, RegistryFor(control)); throw new Exception("Expected invalid registry error."); }
    catch (IOException) { }

    var badControl = Path.Combine(root, "bad-legacy");
    Directory.CreateDirectory(badControl);
    File.WriteAllText(Path.Combine(badControl, "settings.json"), "not json");
    try { using var invalid = new StorageLocation(badControl, RegistryFor(badControl)); throw new Exception("Expected invalid legacy settings error."); }
    catch (JsonException) { }
    Check(Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RegistryFor(badControl)) == null, "invalid legacy settings are not imported");
  }

  private static void CheckRegistryRecovery(string root, bool committed) {
    var control = Path.Combine(root, committed ? "registry-committed" : "registry-rollback");
    var target = Path.Combine(root, committed ? "registry-target-committed" : "registry-target-rollback");
    Directory.CreateDirectory(target);
    using (var location = new StorageLocation(control, RegistryFor(control))) { }
    var id = Guid.NewGuid().ToString("N");
    var staging = Path.Combine(control, "move-" + id);
    Directory.CreateDirectory(staging);
    File.WriteAllText(Path.Combine(control, "participants.json"), "source");
    File.WriteAllText(Path.Combine(staging, "source-participants.json"), "source");
    File.WriteAllText(Path.Combine(staging, "backup-participants.json"), "old destination");
    File.WriteAllText(Path.Combine(target, "participants.json"), "source");
    File.WriteAllText(Path.Combine(control, "move-journal.json"), JsonSerializer.Serialize(new {
      Id = id, Source = control, Target = target, Phase = "installing", RegistrySettings = true,
      SourceFiles = new[] { "participants.json" }, TargetFiles = new[] { "participants.json" }
    }));
    if (committed) {
      using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RegistryFor(control))!;
      var version = (string)key.GetValue("CurrentVersion")!;
      using var data = key.OpenSubKey(@"Versions\" + version, true)!;
      data.SetValue("AppDataDirectory", target);
    }
    using var recovered = new StorageLocation(control, RegistryFor(control));
    Check(recovered.DirectoryPath == (committed ? target : control)
      && File.ReadAllText(Path.Combine(target, "participants.json")) == (committed ? "source" : "old destination")
      && File.Exists(Path.Combine(control, "participants.json")) != committed
      && !File.Exists(Path.Combine(control, "move-journal.json")), "registry move recovery uses committed location");
  }

  private static async Task CheckLockedDestinationAsync(string root) {
    var control = Path.Combine(root, "locked-control");
    var destination = Path.Combine(root, "locked-target");
    Directory.CreateDirectory(destination);
    var target = Path.Combine(destination, "participants.json");
    File.WriteAllText(target, "prior destination");
    using (var location = new StorageLocation(control, RegistryFor(control))) {
      var repository = new JsonSecretSantaRepository(location);
      await repository.SaveParticipantAsync(new Participant { FullName = "Retained" });
      await using (var locked = new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.Read)) {
        try {
          await location.SaveAsync(destination, new AppSettings(), location.Conflicts(destination));
          throw new Exception("Expected a locked destination error.");
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
        Check(File.Exists(Path.Combine(control, "participants.json")), "failed move retains source");
        Check(File.Exists(Path.Combine(control, "move-journal.json")), "failed rollback retains recovery journal");
        try { location.GetAvailableDirectory(); throw new Exception("Expected recovery-required error."); }
        catch (IOException) { }
      }
    }
    using var recovered = new StorageLocation(control, RegistryFor(control));
    Check(recovered.DirectoryPath == control && File.ReadAllText(target) == "prior destination",
      "retry restores locked destination and original location");
    Check((await new JsonSecretSantaRepository(recovered).GetParticipantsAsync()).Single().FullName == "Retained",
      "retry preserves participant data");
  }

  private static void CheckRecovery(string root, bool committed) {
    var control = Path.Combine(root, committed ? "committed-control" : "rollback-control");
    var target = Path.Combine(root, committed ? "committed-target" : "rollback-target");
    Directory.CreateDirectory(control);
    Directory.CreateDirectory(target);
    var id = Guid.NewGuid().ToString("N");
    var staging = Path.Combine(control, "move-" + id);
    Directory.CreateDirectory(staging);
    File.WriteAllText(Path.Combine(control, "participants.json"), "source");
    File.WriteAllText(Path.Combine(staging, "source-participants.json"), "source");
    File.WriteAllText(Path.Combine(staging, "backup-participants.json"), "old destination");
    var oldSettings = JsonSerializer.Serialize(new AppSettings { LastExportDirectory = control });
    var newSettings = JsonSerializer.Serialize(new AppSettings { LastExportDirectory = target });
    File.WriteAllText(Path.Combine(control, "settings.json"), oldSettings);
    File.WriteAllText(Path.Combine(staging, "source-settings.json"), oldSettings);
    File.WriteAllText(Path.Combine(staging, "settings.json"), newSettings);
    File.WriteAllText(Path.Combine(target, "participants.json"), "source");
    File.WriteAllText(Path.Combine(target, "settings.json"), newSettings);
    File.WriteAllText(Path.Combine(control, "move-journal.json"), JsonSerializer.Serialize(new {
      Id = id, Source = control, Target = target, Phase = "installing",
      SourceFiles = new[] { "participants.json", "settings.json" }, TargetFiles = new[] { "participants.json" }
    }));
    if (committed) File.WriteAllText(Path.Combine(control, "location.json"), JsonSerializer.Serialize(new { DirectoryPath = target }));
    using var location = new StorageLocation(control, RegistryFor(control));
    Check(location.Settings.LoadAsync().GetAwaiter().GetResult().LastExportDirectory == (committed ? target : control),
      "legacy recovery imports settings from the committed location");
    if (committed) {
      Check(location.DirectoryPath == target && !File.Exists(Path.Combine(control, "participants.json")),
        "committed move finishes source cleanup");
      Check(File.ReadAllText(Path.Combine(target, "participants.json")) == "source", "committed destination preserved");
    } else {
      Check(location.DirectoryPath == control && File.ReadAllText(Path.Combine(control, "participants.json")) == "source",
        "uncommitted source preserved");
      Check(File.ReadAllText(Path.Combine(target, "participants.json")) == "old destination"
        && !File.Exists(Path.Combine(target, "settings.json")), "uncommitted destination restored");
    }
    Check(!File.Exists(Path.Combine(control, "move-journal.json")), "recovery clears journal");
  }

  private static void CheckCleanupRecovery(string root, bool committed) {
    var control = Path.Combine(root, committed ? "cleanup-committed" : "cleanup-rollback");
    var target = Path.Combine(root, committed ? "cleanup-target-committed" : "cleanup-target-rollback");
    Directory.CreateDirectory(control);
    Directory.CreateDirectory(target);
    var id = Guid.NewGuid().ToString("N");
    Directory.CreateDirectory(Path.Combine(control, "move-" + id));
    File.WriteAllText(Path.Combine(target, "participants.json"), committed ? "source" : "old destination");
    File.WriteAllText(Path.Combine(control, "move-journal.json"), JsonSerializer.Serialize(new {
      Id = id, Source = control, Target = target, Phase = committed ? "complete" : "rolled-back",
      SourceFiles = new[] { "participants.json" }, TargetFiles = new[] { "participants.json" }
    }));
    if (committed) File.WriteAllText(Path.Combine(control, "location.json"), JsonSerializer.Serialize(new { DirectoryPath = target }));
    using var location = new StorageLocation(control, RegistryFor(control));
    Check(location.DirectoryPath == (committed ? target : control)
      && File.ReadAllText(Path.Combine(target, "participants.json")) == (committed ? "source" : "old destination")
      && !File.Exists(Path.Combine(control, "move-journal.json")), "interrupted cleanup is restartable");
  }

  private static void Check(bool condition, string message) {
    if (!condition) throw new InvalidOperationException(message);
  }

  private static async Task Expect<T>(Func<Task> action) where T : Exception {
    try { await action(); } catch (T) { return; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}.");
  }
}
