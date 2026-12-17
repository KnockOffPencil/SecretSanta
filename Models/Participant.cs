public class Participant {
  public Guid Id { get; set; } = Guid.NewGuid();

  public string FullName { get; set; } = string.Empty;

  public string Email { get; set; } = string.Empty;

  public bool IsActive { get; set; } = true;

  public ICollection<Assignment> GivenAssignments { get; set; }
    = new List<Assignment>();

  public ICollection<Assignment> ReceivedAssignments { get; set; }
    = new List<Assignment>();

	public ICollection<EventParticipant> EventParticipations { get; set; }
		= new List<EventParticipant>();
}