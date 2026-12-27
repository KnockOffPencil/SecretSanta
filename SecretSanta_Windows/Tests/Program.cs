if (args.Contains("--encryption-only")) {
  await EncryptionChecks.RunAsync();
  Console.WriteLine("DPAPI storage encryption checks passed.");
  return;
}
if (args.Contains("--navigation-only")) {
  UiChecks.RunNavigation();
  Console.WriteLine("Same-window navigation checks passed.");
  return;
}
if (args.Contains("--sorting-only")) {
  UiChecks.RunSorting();
  Console.WriteLine("Participant sorting checks passed.");
  return;
}
if (args.Contains("--settings-only")) {
  await StorageChecks.RunAsync();
  UiChecks.RunSettings();
  Console.WriteLine("Settings and storage checks passed.");
  return;
}
if (args.Contains("--export-ui-only")) {
  await UiChecks.RunExportAsync();
  Console.WriteLine("Event export UI checks passed.");
  return;
}
if (args.Contains("--event-ui-only")) {
  UiChecks.RunEventWorkflow();
  Console.WriteLine("Event workflow checks passed.");
  return;
}

await StorageChecks.RunAsync();
var root = Path.Combine(Path.GetTempPath(), "SecretSantaTests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try {
  var portableDirectory = Path.Combine(root, "portable");
  var portableProtection = new WindowsDataProtectionService();
  var portableRepository = new PortableJsonSecretSantaRepository(portableDirectory, portableProtection);
  var portableSettings = new PortableJsonAppSettingsStore(portableDirectory, portableProtection);
  var portablePeople = new[] {
    new Participant { FullName = "Portable Alice" },
    new Participant { FullName = "Portable Bob" }
  };
  foreach (var participant in portablePeople) {
    await portableRepository.SaveParticipantAsync(participant);
  }
  var encryptedPortableData = await File.ReadAllBytesAsync(Path.Combine(portableDirectory, "participants.json"));
  Check(encryptedPortableData.AsSpan().StartsWith(
      System.Text.Encoding.UTF8.GetBytes(portableProtection.FilePrefix)),
    "portable repository protects data at rest");
  Check(!System.Text.Encoding.UTF8.GetString(encryptedPortableData).Contains("Portable Alice"),
    "protected data does not contain participant names");
  var portableEvent = await new EventService(portableRepository, new AssignmentService())
    .CreateAsync(DateTime.Today.Year, portablePeople, false);
  Check((await new PortableJsonSecretSantaRepository(portableDirectory, portableProtection).GetParticipantsAsync()).Count == 2,
    "portable participants survive reload");
  Check((await new PortableJsonSecretSantaRepository(portableDirectory, portableProtection).GetEventsAsync()).Single().Id == portableEvent.Id,
    "portable events survive reload");
  await portableSettings.SaveAsync(new AppSettings { LastExportDirectory = root });
  var encryptedPortableSettings = await File.ReadAllBytesAsync(Path.Combine(portableDirectory, "settings.json"));
  Check(encryptedPortableSettings.AsSpan().StartsWith(
      System.Text.Encoding.UTF8.GetBytes(portableProtection.FilePrefix)),
    "portable settings are protected at rest");
  Check((await new PortableJsonAppSettingsStore(portableDirectory, portableProtection).LoadAsync()).LastExportDirectory == root,
    "portable settings survive reload");

  var repository = new JsonSecretSantaRepository(Path.Combine(root, "data"));
  var service = new EventService(repository, new AssignmentService());
  var exporter = new AssignmentExportService();
  var participants = new[] {
    new Participant { FullName = "Alice" },
    new Participant { FullName = "Bob" },
    new Participant { FullName = "Carol" }
  };
  foreach (var participant in participants) {
    await repository.SaveParticipantAsync(participant);
  }

  var settingsDirectory = Path.Combine(root, "settings");
  var settingsStore = new JsonAppSettingsStore(settingsDirectory);
  Check((await settingsStore.LoadAsync()).LastExportDirectory == null, "missing settings defaults to empty");
  var defaultFolder = JsonAppSettingsStore.DefaultExportDirectory();
  Check(JsonAppSettingsStore.ResolveExportDirectory(null) == defaultFolder, "missing setting defaults to profile folder");
  Check(JsonAppSettingsStore.ResolveExportDirectory(Path.Combine(root, "missing")) == defaultFolder,
    "missing saved folder defaults to profile folder");
  Check(JsonAppSettingsStore.ResolveExportDirectory("relative") == defaultFolder, "relative path is not a valid saved folder");
  var firstEventId = Guid.NewGuid();
  var secondEventId = Guid.NewGuid();
  await settingsStore.SaveAsync(new AppSettings {
    LastExportDirectory = root,
    EventExportDirectories = { [firstEventId] = root, [secondEventId] = settingsDirectory }
  });
  var reloadedSettings = await new JsonAppSettingsStore(settingsDirectory).LoadAsync();
  Check(JsonAppSettingsStore.ResolveExportDirectory(reloadedSettings.LastExportDirectory) == root,
    "saved output folder survives reload");
  Check(reloadedSettings.EventExportDirectories.Count == 2 && reloadedSettings.EventExportDirectories[firstEventId] == root
    && reloadedSettings.EventExportDirectories[secondEventId] == settingsDirectory, "event folders survive reload");
  await File.WriteAllTextAsync(Path.Combine(settingsDirectory, "settings.json"), "{\"LastExportDirectory\":null}");
  Check((await settingsStore.LoadAsync()).EventExportDirectories.Count == 0, "older settings initialize event folders");
  await File.WriteAllTextAsync(Path.Combine(settingsDirectory, "settings.json"), "{\"EventExportDirectories\":null}");
  await Expect<System.Text.Json.JsonException>(() => settingsStore.LoadAsync());
  await File.WriteAllTextAsync(Path.Combine(settingsDirectory, "settings.json"), $"{{\"EventExportDirectories\":{{\"{firstEventId}\":null}}}}");
  await Expect<System.Text.Json.JsonException>(() => settingsStore.LoadAsync());
  await File.WriteAllTextAsync(Path.Combine(settingsDirectory, "settings.json"), "not json");
  await Expect<System.Text.Json.JsonException>(() => settingsStore.LoadAsync());

  var brokenDirectory = Path.Combine(root, "broken");
  var brokenRepository = new JsonSecretSantaRepository(brokenDirectory);
  Check((await brokenRepository.GetParticipantsAsync()).Count == 0, "missing storage starts empty");
  Directory.CreateDirectory(brokenDirectory);
  var brokenParticipants = Path.Combine(brokenDirectory, "participants.json");
  await File.WriteAllTextAsync(brokenParticipants, "null");
  await Expect<System.Text.Json.JsonException>(() => brokenRepository.GetParticipantsAsync());
  await Expect<System.Text.Json.JsonException>(() => brokenRepository.SaveParticipantAsync(participants[0]));
  Check(await File.ReadAllTextAsync(brokenParticipants) == "null", "null data is not overwritten");
  await File.WriteAllTextAsync(brokenParticipants, "[");
  await Expect<System.Text.Json.JsonException>(() => brokenRepository.GetParticipantsAsync());
  Check(await File.ReadAllTextAsync(brokenParticipants) == "[", "malformed data is preserved");
  await File.WriteAllTextAsync(brokenParticipants, "[null]");
  await Expect<System.Text.Json.JsonException>(() => brokenRepository.GetParticipantsAsync());
  var brokenEvents = Path.Combine(brokenDirectory, "events.json");
  await File.WriteAllTextAsync(brokenEvents, "[{\"Participants\":null}]");
  await Expect<System.Text.Json.JsonException>(() => brokenRepository.GetEventsAsync());
  await Expect<System.Text.Json.JsonException>(() => brokenRepository.SaveEventAsync(new SecretSantaEvent()));
  Check(await File.ReadAllTextAsync(brokenEvents) == "[{\"Participants\":null}]", "invalid event data is preserved");
  await File.WriteAllTextAsync(brokenParticipants, "[]");
  await brokenRepository.SaveParticipantAsync(participants[0]);
  Check((await brokenRepository.GetParticipantsAsync()).Count == 1, "storage retry after correction");
  var original = await File.ReadAllTextAsync(brokenParticipants);
  await using (var lockedFile = new FileStream(brokenParticipants, FileMode.Open, FileAccess.Read, FileShare.Read)) {
    await Expect<UnauthorizedAccessException>(() => brokenRepository.SaveParticipantAsync(participants[1]));
  }
  Check(await File.ReadAllTextAsync(brokenParticipants) == original, "failed replacement preserves existing data");
  Check(Directory.GetFiles(brokenDirectory, "*.tmp").Length == 0, "failed write cleans up temporary file");
  await brokenRepository.SaveParticipantAsync(participants[1]);
  Check((await brokenRepository.GetParticipantsAsync()).Count == 2, "save retry after failed replacement");

  await Expect<ArgumentException>(() => service.CreateAsync(2026, participants.Take(1).ToArray(), false));
  await Expect<ArgumentException>(() => service.CreateAsync(2026, [participants[0], participants[0]], false));
  Check((await repository.GetEventsAsync()).Count == 0, "invalid events must not be saved");

  var draft = new SecretSantaEvent { Status = EventStatus.Draft };
  var oldGenerated = new SecretSantaEvent { Status = EventStatus.Generated };
  var retained = new SecretSantaEvent { Status = EventStatus.Finalized };
  await repository.SaveEventAsync(draft);
  await repository.SaveEventAsync(oldGenerated);
  await repository.SaveEventAsync(retained);
  await Expect<ArgumentException>(() => service.CreateAsync(2026, participants.Take(1).ToArray(), false));
  Check((await repository.GetEventsAsync()).Count == 3, "failed generation preserves unfinished events");
  var eventsPath = Path.Combine(root, "data", "events.json");
  var eventsBeforeFailure = await File.ReadAllTextAsync(eventsPath);
  await using (var lockedEvents = new FileStream(eventsPath, FileMode.Open, FileAccess.Read, FileShare.Read)) {
    await Expect<UnauthorizedAccessException>(() => service.CreateAsync(2026, participants, false));
  }
  Check(await File.ReadAllTextAsync(eventsPath) == eventsBeforeFailure, "failed replacement preserves all events");
  var replacement = await service.CreateAsync(2026, participants, false);
  var afterReplacement = await new JsonSecretSantaRepository(Path.Combine(root, "data")).GetEventsAsync();
  Check(afterReplacement.Count == 2 && afterReplacement.Any(item => item.Id == retained.Id)
    && afterReplacement.Any(item => item.Id == replacement.Id), "generation atomically replaces all unfinished events");
  await repository.DeleteEventAsync(replacement.Id);
  await repository.DeleteEventAsync(retained.Id);
  await Expect<InvalidOperationException>(() => repository.DeleteEventAsync(retained.Id));
  Check((await repository.GetEventsAsync()).Count == 0, "deletion persists and reports missing events");

  var created = await service.CreateAsync(2026, participants, false);
  Check(created.Status == EventStatus.Generated, "created event status");
  Check(created.Assignments.Count == 3 && created.Assignments.All(item => item.EventId == created.Id), "assignment IDs");
  Check(created.Assignments.All(item => item.GiverId != item.ReceiverId), "no self assignment");
  Check(created.Assignments.Select(item => item.ReceiverId).Distinct().Count() == 3, "unique recipients");
  Check((await repository.GetPreviousAssignmentsAsync(participants.Select(p => p.Id))).Count == 0,
    "generated events are not history");
  await Expect<InvalidOperationException>(() => exporter.ExportAsync(created, Path.Combine(root, "exports")));
  await Expect<OperationCanceledException>(() => service.FinalizeAsync(created, new CancellationToken(true)));
  Check(created.Status == EventStatus.Generated, "failed finalization leaves event generated");
  await service.FinalizeAsync(created);
  await Expect<InvalidOperationException>(() => service.FinalizeAsync(created));

  var reloaded = (await new JsonSecretSantaRepository(Path.Combine(root, "data")).GetEventsAsync()).Single();
  Check(reloaded.Status == EventStatus.Finalized && reloaded.Participants.All(p => p.FullNameSnapshot.Length > 0),
    "finalized event and snapshots persist");
  var previous = await repository.GetPreviousAssignmentsAsync(participants.Select(p => p.Id));
  Check(previous.Count == 3, "finalized assignments are history");
  var second = await service.CreateAsync(2027, participants, true);
  Check(second.Assignments.All(item => !previous.Any(old => old.GiverId == item.GiverId && old.ReceiverId == item.ReceiverId)),
    "historical pairings excluded");
  await service.FinalizeAsync(second);
  var latest = await repository.GetPreviousAssignmentsAsync(participants.Select(p => p.Id));
  Check(latest.Count == 3 && latest.All(item => second.Assignments.Any(newer => newer.GiverId == item.GiverId
    && newer.ReceiverId == item.ReceiverId)), "most recent shared event determines restrictions");

  var two = new[] { new Participant { FullName = "Dan" }, new Participant { FullName = "Eve" } };
  var priorTwo = await service.CreateAsync(2025, two, false);
  await service.FinalizeAsync(priorTwo);
  var beforeFailure = (await repository.GetEventsAsync()).Count;
  await Expect<InvalidOperationException>(() => service.CreateAsync(2028, two, true));
  Check((await repository.GetEventsAsync()).Count == beforeFailure, "impossible event not saved");

  var historyRepository = new JsonSecretSantaRepository(Path.Combine(root, "history"));
  var historyPeople = Enumerable.Range(0, 5).Select(i => new Participant { FullName = $"Person {i}" }).ToArray();
  await historyRepository.SaveEventAsync(HistoricalEvent(historyPeople, [0, 1], [1, 0], 1));
  await historyRepository.SaveEventAsync(HistoricalEvent(historyPeople, [0, 1, 2, 3], [2, 3, 0, 1], 2));
  await historyRepository.SaveEventAsync(HistoricalEvent(historyPeople, [0, 2], [2, 0], 3));
  var pairHistory = await historyRepository.GetPreviousAssignmentsAsync(historyPeople.Select(p => p.Id));
  Check(!pairHistory.Any(a => a.GiverId == historyPeople[0].Id && a.ReceiverId == historyPeople[1].Id),
    "older pairing is not excluded when latest shared event did not pair them");
  Check(pairHistory.Any(a => a.GiverId == historyPeople[1].Id && a.ReceiverId == historyPeople[3].Id),
    "pairs use their own most recent shared event");
  Check(pairHistory.All(a => a.GiverId != historyPeople[4].Id && a.ReceiverId != historyPeople[4].Id),
    "participants without shared history have no restrictions");

  participants[0].FullName = "Changed";
  await repository.SaveParticipantAsync(participants[0]);
  await repository.DeleteParticipantAsync(participants[1].Id);
  var output = await exporter.ExportAsync(reloaded, Path.Combine(root, "exports"));
  Check(output == Path.Combine(root, "exports", "2026", reloaded.Id.ToString()), "year/event directory");
  await Expect<OperationCanceledException>(() => service.RememberExportDirectoryAsync(reloaded, output, new CancellationToken(true)));
  Check(reloaded.ExportDirectory == null, "failed folder persistence leaves event unchanged");
  await service.RememberExportDirectoryAsync(reloaded, output);
  var persistedEvent = (await new JsonSecretSantaRepository(Path.Combine(root, "data")).GetEventsAsync())
    .Single(item => item.Id == reloaded.Id);
  Check(persistedEvent.ExportDirectory == output, "export location survives repository reload");
  Check(Directory.GetFiles(output).Length == reloaded.Assignments.Count, "exactly one file per giver");
  foreach (var assignment in reloaded.Assignments) {
    var giver = reloaded.Participants.Single(p => p.ParticipantId == assignment.GiverId).FullNameSnapshot;
    var receiver = reloaded.Participants.Single(p => p.ParticipantId == assignment.ReceiverId).FullNameSnapshot;
    var content = await File.ReadAllTextAsync(Path.Combine(output, giver + ".txt"));
    Check(content == $"Giver: {giver}{Environment.NewLine}Receiver: {receiver}{Environment.NewLine}Year: 2026{Environment.NewLine}",
      "export content and snapshot names");
  }
  var emailService = new EventEmailService();
  var emailPeople = reloaded.Participants.Select(item => new Participant {
    Id = item.ParticipantId, Email = item.FullNameSnapshot.ToLowerInvariant() + "+test@example.com"
  }).ToList();
  var links = emailService.CreateDraftLinks(reloaded, emailPeople);
  Check(links.Count == emailPeople.Count && links.All(link => link.Contains("%2Btest@example.com?subject=")),
    "email links encode each recipient separately");
  var oldName = reloaded.Participants.First().FullNameSnapshot;
  reloaded.Participants.First().FullNameSnapshot = "Giver & Name?";
  Check(emailService.CreateDraftLinks(reloaded, emailPeople).Any(link => link.Contains("giver%3A%20Giver%20%26%20Name%3F")),
    "email subject escapes special characters");
  reloaded.Participants.First().FullNameSnapshot = oldName;
  var oldYear = reloaded.Year;
  reloaded.Year = 26;
  Check(emailService.CreateDraftLinks(reloaded, emailPeople).All(link => link.Contains("subject=Secret%20Santa%200026%20")),
    "email subject uses four-digit event year with leading zeroes");
  reloaded.Year = oldYear;
  emailPeople[0].Email = "bad@example.com\r\nBcc: other@example.com";
  try {
    emailService.CreateDraftLinks(reloaded, emailPeople);
    throw new Exception("Expected invalid email to fail.");
  } catch (InvalidOperationException) { }
  emailPeople.RemoveAt(0);
  try {
    emailService.CreateDraftLinks(reloaded, emailPeople);
    throw new Exception("Expected missing participant to fail.");
  } catch (InvalidOperationException) { }
  var file = Path.Combine(output, "Alice.txt");
  await File.WriteAllTextAsync(file, "do not overwrite");
  await Expect<IOException>(() => exporter.ExportAsync(reloaded, Path.Combine(root, "exports")));
  Check(await File.ReadAllTextAsync(file) == "do not overwrite", "existing file preserved");
  var firstExportPrompts = 0;
  var firstExport = await exporter.ExportWithConfirmationAsync(reloaded, Path.Combine(root, "fresh"), _ => {
    firstExportPrompts++;
    return true;
  });
  Check(firstExport.Exported && firstExportPrompts == 0, "new folder exports without overwrite prompt");
  var uiRepository = new JsonSecretSantaRepository(Path.Combine(root, "ui-data"));
  persistedEvent.ExportDirectory = null;
  await uiRepository.SaveEventAsync(persistedEvent);
  foreach (var eventParticipant in persistedEvent.Participants) {
    await uiRepository.SaveParticipantAsync(new Participant {
      Id = eventParticipant.ParticipantId, FullName = eventParticipant.FullNameSnapshot,
      Email = eventParticipant.FullNameSnapshot.ToLowerInvariant() + "@example.com"
    });
  }
  UiChecks.Run(persistedEvent, output, uiRepository);
  reloaded.Participants.First().FullNameSnapshot = "../unsafe";
  await Expect<InvalidOperationException>(() => exporter.ExportAsync(reloaded, Path.Combine(root, "other")));
  reloaded.Participants.First().FullNameSnapshot = reloaded.Participants.Last().FullNameSnapshot;
  await Expect<InvalidOperationException>(() => exporter.ExportAsync(reloaded, Path.Combine(root, "other")));
  Console.WriteLine("All storage, UI, event workflow and export checks passed.");
} finally {
  Directory.Delete(root, true);
}

static SecretSantaEvent HistoricalEvent(Participant[] participants, int[] givers, int[] receivers, int day) {
  return new SecretSantaEvent {
    Year = 2026,
    CreatedAt = new DateTime(2026, 1, day, 0, 0, 0, DateTimeKind.Utc),
    Status = EventStatus.Finalized,
    Participants = givers.Select(index => new EventParticipant { ParticipantId = participants[index].Id }).ToList(),
    Assignments = givers.Select((giver, index) => new Assignment {
      GiverId = participants[giver].Id,
      ReceiverId = participants[receivers[index]].Id
    }).ToList()
  };
}

static void Check(bool condition, string message) {
  if (!condition) {
    throw new Exception("Failed: " + message);
  }
}

static async Task Expect<T>(Func<Task> action) where T : Exception {
  try {
    await action();
  } catch (T) {
    return;
  }
  throw new Exception("Expected " + typeof(T).Name);
}
