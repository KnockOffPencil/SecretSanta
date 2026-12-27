public interface IAssignmentService {
  List<Assignment> GenerateAssignments(
    List<Participant> participants,
    List<Assignment>? previousAssignments = null
  );
}
