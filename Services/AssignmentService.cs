public class AssignmentService : IAssignmentService {
  private readonly Random _random = Random.Shared;
  private List<Participant> _participants = new();
  private List<Assignment> _previousAssignments = new();
  private List<Assignment> _assignments = new();

  private List<Participant> GetEligibleReceivers(
    Participant giver,
    List<Participant> participants,
    List<Assignment>? previousAssignments = null
  ) {
    var eligibleReceivers = participants
      .Where(participant => participant.Id != giver.Id)
      .ToList();

    if (previousAssignments != null) {
      eligibleReceivers = eligibleReceivers
        .Where(receiver => !previousAssignments.Any(assignment =>
          assignment != null
          && AssignmentGiverId(assignment) == giver.Id
          && AssignmentReceiverId(assignment) == receiver.Id))
        .ToList();
    }

    return eligibleReceivers;
  }

  public List<Assignment> GenerateAssignments(
    List<Participant> participants,
    List<Assignment>? previousAssignments = null
  ) {
    ArgumentNullException.ThrowIfNull(participants);

    var activeParticipants = participants
      .Where(participant => participant != null && participant.IsActive)
      .ToList();

    if (activeParticipants.Count < 2) {
      throw new ArgumentException(
        "At least two active participants are required.",
        nameof(participants));
    }

    if (participants.Any(participant => participant == null)) {
      throw new ArgumentException(
        "Participants cannot contain null entries.",
        nameof(participants));
    }

    var activeIds = activeParticipants
      .Select(participant => participant.Id)
      .ToList();
    if (activeIds.Distinct().Count() != activeIds.Count) {
      throw new ArgumentException(
        "Participant IDs must be unique.",
        nameof(participants));
    }

    _participants = activeParticipants;
    _previousAssignments = previousAssignments?.ToList() ?? new List<Assignment>();
    _assignments = new List<Assignment>();

    if (!TryAssign() || !ValidateAssignments()) {
      throw new InvalidOperationException(
        "A valid set of assignments could not be generated.");
    }

    return _assignments
      .Select(assignment => new Assignment {
        GiverId = assignment.GiverId,
        Giver = assignment.Giver,
        ReceiverId = assignment.ReceiverId,
        Receiver = assignment.Receiver
      })
      .ToList();
  }

  private bool TryAssign() {
    if (_participants.Count < 2) {
      return false;
    }

    var unassignedGivers = _participants
      .OrderBy(_ => _random.Next())
      .ToList();
    var unassignedReceiverIds = _participants
      .Select(participant => participant.Id)
      .ToHashSet();

    return TryAssignGivers(unassignedGivers, unassignedReceiverIds, 0);
  }

  private bool TryAssignGivers(
    List<Participant> givers,
    HashSet<Guid> availableReceiverIds,
    int giverIndex
  ) {
    if (giverIndex == givers.Count) {
      return true;
    }

    var giver = givers[giverIndex];
    var eligibleReceiverIds = GetEligibleReceivers(
        giver,
        _participants,
        _previousAssignments)
      .Select(participant => participant.Id)
      .Where(availableReceiverIds.Contains)
      .OrderBy(_ => _random.Next())
      .ToList();

    foreach (var receiverId in eligibleReceiverIds) {
      var receiver = _participants.Single(participant => participant.Id == receiverId);
      availableReceiverIds.Remove(receiverId);
      _assignments.Add(new Assignment {
        GiverId = giver.Id,
        Giver = giver,
        ReceiverId = receiver.Id,
        Receiver = receiver
      });

      if (TryAssignGivers(givers, availableReceiverIds, giverIndex + 1)) {
        return true;
      }

      _assignments.RemoveAt(_assignments.Count - 1);
      availableReceiverIds.Add(receiverId);
    }

    return false;
  }

  private bool ValidateAssignments() {
    if (_assignments.Count != _participants.Count) {
      return false;
    }

    var giverIds = _assignments
      .Select(assignment => assignment.GiverId)
      .ToList();
    var receiverIds = _assignments
      .Select(assignment => assignment.ReceiverId)
      .ToList();

    if (giverIds.Distinct().Count() != _participants.Count
      || receiverIds.Distinct().Count() != _participants.Count) {
      return false;
    }

    foreach (var assignment in _assignments) {
      if (assignment.GiverId == assignment.ReceiverId) {
        return false;
      }

      if (!_participants.Any(participant => participant.Id == assignment.GiverId)
        || !_participants.Any(participant => participant.Id == assignment.ReceiverId)) {
        return false;
      }

      if (_previousAssignments.Any(previous =>
        previous != null
        && AssignmentGiverId(previous) == assignment.GiverId
        && AssignmentReceiverId(previous) == assignment.ReceiverId)) {
        return false;
      }
    }

    return true;
  }

  private static Guid AssignmentGiverId(Assignment assignment) {
    return assignment.Giver?.Id ?? assignment.GiverId;
  }

  private static Guid AssignmentReceiverId(Assignment assignment) {
    return assignment.Receiver?.Id ?? assignment.ReceiverId;
  }
}
