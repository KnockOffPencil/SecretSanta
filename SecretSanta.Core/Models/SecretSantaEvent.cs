public class SecretSantaEvent {
  public Guid Id { get; set; } = Guid.NewGuid();

  public int Year { get; set; }

  public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

  public bool ExcludePreviousAssignments { get; set; }

  public string? ExportDirectory { get; set; }

  public ICollection<Assignment> Assignments { get; set; }
    = new List<Assignment>();

  public ICollection<EventParticipant> Participants { get; set; }
		= new List<EventParticipant>();

	public EventStatus Status { get; set; } = EventStatus.Draft;
}
