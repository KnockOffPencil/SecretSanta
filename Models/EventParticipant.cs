public class EventParticipant {
  public Guid Id { get; set; } = Guid.NewGuid();

  public Guid EventId { get; set; }

  public SecretSantaEvent Event { get; set; } = null!;

  public Guid ParticipantId { get; set; }

  public Participant Participant { get; set; } = null!;
}