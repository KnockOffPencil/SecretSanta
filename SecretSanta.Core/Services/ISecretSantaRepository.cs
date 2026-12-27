public interface ISecretSantaRepository {
  Task<List<Participant>> GetParticipantsAsync(
    CancellationToken cancellationToken = default);

  Task SaveParticipantAsync(
    Participant participant,
    CancellationToken cancellationToken = default);

  Task DeleteParticipantAsync(
    Guid participantId,
    CancellationToken cancellationToken = default);

  Task<List<SecretSantaEvent>> GetEventsAsync(
    CancellationToken cancellationToken = default);

  Task SaveEventAsync(
    SecretSantaEvent secretSantaEvent,
    CancellationToken cancellationToken = default);

  Task ReplaceUnfinalizedEventsAsync(
    SecretSantaEvent secretSantaEvent,
    CancellationToken cancellationToken = default);

  Task DeleteEventAsync(Guid eventId, CancellationToken cancellationToken = default);

  Task<List<Assignment>> GetPreviousAssignmentsAsync(
    IEnumerable<Guid> participantIds,
    CancellationToken cancellationToken = default);
}
