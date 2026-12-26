using System.Net.Mail;

public sealed class EventEmailService {
  public IReadOnlyList<string> CreateDraftLinks(SecretSantaEvent secretSantaEvent, IReadOnlyCollection<Participant> participants) {
    ArgumentNullException.ThrowIfNull(secretSantaEvent);
    ArgumentNullException.ThrowIfNull(participants);
    if (secretSantaEvent.Status != EventStatus.Finalized) {
      throw new InvalidOperationException("Select a finalized event to create email drafts.");
    }
    if (secretSantaEvent.Year < 1 || secretSantaEvent.Year > 9999) {
      throw new InvalidOperationException("The event year is invalid.");
    }

    var givers = secretSantaEvent.Participants.ToList();
    if (givers.Count == 0 || givers.Select(giver => giver.ParticipantId).Distinct().Count() != givers.Count
      || secretSantaEvent.Assignments.Count != givers.Count
      || secretSantaEvent.Assignments.Select(assignment => assignment.GiverId).Distinct().Count() != givers.Count
      || secretSantaEvent.Assignments.Any(assignment => !givers.Any(giver => giver.ParticipantId == assignment.GiverId))) {
      throw new InvalidOperationException("The event has incomplete participant or assignment records.");
    }

    var links = new List<string>();
    foreach (var giver in givers) {
      var matches = participants.Where(participant => participant.Id == giver.ParticipantId).ToList();
      if (matches.Count != 1 || string.IsNullOrWhiteSpace(giver.FullNameSnapshot)) {
        throw new InvalidOperationException("An event participant or their saved name is missing. Restore their participant record before creating drafts.");
      }
      var email = matches[0].Email?.Trim();
      if (string.IsNullOrWhiteSpace(email) || email.Contains('\r') || email.Contains('\n')
        || !MailAddress.TryCreate(email, out var address) || address.Address != email || !string.IsNullOrEmpty(address.DisplayName)) {
        throw new InvalidOperationException($"Enter a valid email address for {giver.FullNameSnapshot} before creating drafts.");
      }
      var at = email.LastIndexOf('@');
      if (at <= 0 || at == email.Length - 1) {
        throw new InvalidOperationException($"Enter a valid email address for {giver.FullNameSnapshot} before creating drafts.");
      }
      var recipient = Uri.EscapeDataString(email[..at]) + "@" + Uri.EscapeDataString(email[(at + 1)..]);
      var year = (secretSantaEvent.Year % 100).ToString("D4", System.Globalization.CultureInfo.InvariantCulture);
      var subject = Uri.EscapeDataString($"Secret Santa {year} giver: {giver.FullNameSnapshot}");
      var body = Uri.EscapeDataString("Please see your attached assignment.");
      links.Add($"mailto:{recipient}?subject={subject}&body={body}");
    }
    return links;
  }
}
