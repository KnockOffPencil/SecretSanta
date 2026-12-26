# Release Notes

## Version 1.0.0 - Initial C# Release

Secret Santa 1.0 is the first release of the desktop application implemented in
C# and Windows Forms. It provides the complete participant, event, assignment,
export, and email-draft workflow in a single Windows application.

### Highlights

- Manage a persistent participant library with full names, email addresses, and
  active/inactive event selection.
- Add, edit, and delete participants, with sortable participant columns and
  confirmation before deletion.
- Generate randomized, one-to-one Secret Santa assignments with no self-giving
  and exactly one recipient per giver.
- Optionally prevent pairings found in the most recent finalized event shared by
  each pair of participants.
- Save generated events, replace unfinished events safely, and finalize events
  before export or use as assignment history.
- Delete generated or finalized events after confirmation without deleting
  previously exported files.
- Export finalized assignments as separate UTF-8 text files, one for each giver,
  organized by event year and event ID.
- Protect existing exports with overwrite confirmation while preserving unrelated
  files in an event folder.
- Reopen a finalized event's last known export folder when it is still available.
- Prepare separate `mailto:` drafts for finalized events using each participant's
  current email address and event-time name.
- Move between participant and event workflows without closing the main window.

### Storage and Privacy

- Store participant and event libraries as encrypted, Windows DPAPI-protected
  data bound to the current Windows user.
- Automatically migrate valid legacy plaintext participant and event JSON data to
  encrypted storage on first read.
- Keep app-data, output-folder, and per-event export-folder preferences in a
  versioned `HKCU` registry snapshot.
- Change the app-data folder from Settings with file-conflict confirmation,
  verified moves, and interrupted-move recovery.
- Preserve event-time participant names and assignment records so later
  participant edits or deletions do not alter historical events.
- Keep assignments out of the application UI; they are available through exported
  files only.

### Reliability and Usability

- Detect unavailable configured storage instead of silently loading an empty data
  set, with explicit retry and correction messages.
- Preserve legacy location and settings files as backups during one-time
  migration.
- Retain existing events when generation or persistence fails.
- Report partial export failures and allow users to retry.
- Prevent navigation and closing while event or storage operations are in
  progress.
- Enforce a single running application instance and activate the existing window
  when the application is launched again.
- Remember the chosen output folder, with Documents and the user profile as
  fallbacks when necessary.

### Platform and Distribution

- Targets Windows with .NET 11 and Windows Forms.
- Supports a self-contained, single-file Windows x64 publish with no separate
  .NET runtime required.
- Includes application integration points for Windows Explorer, the default
  email application, DPAPI, and per-user registry settings.

### Important Usage Notes

- Assignment files must be kept private by the organizer.
- Email preparation creates drafts only; the organizer must manually attach the
  matching assignment file, verify each recipient and attachment, and send every
  message.
- The operating system's default email application controls whether `mailto:`
  links create usable drafts.
- Exported files are not removed when an event is deleted.
- Names captured at event creation must be distinct, case-insensitively, and
  valid Windows file names to export an event.
