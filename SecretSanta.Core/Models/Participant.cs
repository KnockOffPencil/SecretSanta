using System.Text.Json.Serialization;

public class Participant {
  public Guid Id { get; set; } = Guid.NewGuid();

  public string FullName { get; set; } = string.Empty;

  public string Email { get; set; } = string.Empty;

  public bool IsActive { get; set; } = true;

  [JsonIgnore]
  public ICollection<Assignment> GivenAssignments { get; set; }
    = new List<Assignment>();

  [JsonIgnore]
  public ICollection<Assignment> ReceivedAssignments { get; set; }
    = new List<Assignment>();

  [JsonIgnore]
	public ICollection<EventParticipant> EventParticipations { get; set; }
		= new List<EventParticipant>();
}
