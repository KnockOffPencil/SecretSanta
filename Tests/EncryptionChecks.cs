using System.Text;
using System.Text.Json;

internal static class EncryptionChecks {
  public static async Task RunAsync() {
    var root = Path.Combine(Path.GetTempPath(), "SecretSantaEncryption-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root);
    try {
      var participantsPath = Path.Combine(root, "participants.json");
      var eventsPath = Path.Combine(root, "events.json");
      var participant = new Participant { FullName = "Alice Confidential", Email = "alice@example.com" };
      await File.WriteAllTextAsync(participantsPath, JsonSerializer.Serialize(new[] { participant }));

      var repository = new JsonSecretSantaRepository(root);
      var migrated = (await repository.GetParticipantsAsync()).Single();
      Check(migrated.FullName == participant.FullName, "legacy plaintext participant data is imported");
      var encryptedParticipants = await File.ReadAllBytesAsync(participantsPath);
      Check(!Encoding.UTF8.GetString(encryptedParticipants).Contains(participant.FullName, StringComparison.Ordinal),
        "participant file does not contain plaintext");
      Check((await new JsonSecretSantaRepository(root).GetParticipantsAsync()).Single().Email == participant.Email,
        "encrypted participant file decrypts after restart");

      var secretSantaEvent = new SecretSantaEvent {
        Status = EventStatus.Generated,
        Year = 2026,
        Participants = [new EventParticipant { ParticipantId = participant.Id, FullNameSnapshot = participant.FullName }]
      };
      await repository.SaveEventAsync(secretSantaEvent);
      var encryptedEvents = await File.ReadAllBytesAsync(eventsPath);
      Check(!Encoding.UTF8.GetString(encryptedEvents).Contains(participant.FullName, StringComparison.Ordinal),
        "event file does not contain participant plaintext");
      Check((await new JsonSecretSantaRepository(root).GetEventsAsync()).Single().Participants.First().FullNameSnapshot
        == participant.FullName, "encrypted event file decrypts after restart");

      encryptedParticipants[encryptedParticipants.Length / 2] ^= 0xff;
      await File.WriteAllBytesAsync(participantsPath, encryptedParticipants);
      try {
        await repository.GetParticipantsAsync();
        throw new Exception("Expected damaged protected data to fail.");
      } catch (JsonException) { }
    } finally {
      Directory.Delete(root, true);
    }
  }

  private static void Check(bool condition, string message) {
    if (!condition) throw new InvalidOperationException(message);
  }
}
