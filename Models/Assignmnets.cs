public class Assignment {
  public Guid Id { get; set; } = Guid.NewGuid();

  public Guid EventId { get; set; }

  public SecretSantaEvent Event { get; set; } = null!;

  public Guid GiverId { get; set; }

  public Participant Giver { get; set; } = null!;

  public Guid ReceiverId { get; set; }

  public Participant Receiver { get; set; } = null!;
}