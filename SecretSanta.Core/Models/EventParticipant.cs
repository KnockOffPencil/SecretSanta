using System.Text.Json.Serialization;

public class EventParticipant {
  public Guid Id { get; set; } = Guid.NewGuid();

  public Guid EventId { get; set; }

  [JsonIgnore]
  public SecretSantaEvent Event { get; set; } = null!;

  public Guid ParticipantId { get; set; }

  public string FullNameSnapshot { get; set; } = string.Empty;

  [JsonIgnore]
  public Participant Participant { get; set; } = null!;
}
