using System.Text.Json.Serialization;

public class Assignment {
  public Guid Id { get; set; } = Guid.NewGuid();

  public Guid EventId { get; set; }

  [JsonIgnore]
  public SecretSantaEvent Event { get; set; } = null!;

  public Guid GiverId { get; set; }

  [JsonIgnore]
  public Participant Giver { get; set; } = null!;

  public Guid ReceiverId { get; set; }

  [JsonIgnore]
  public Participant Receiver { get; set; } = null!;
}
