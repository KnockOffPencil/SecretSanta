# SecretSanta Desktop - Project Design

## 1. Project Overview

### Purpose

Describe what the application does and why it exists.

### Goals

- What problems should the application solve?
- Who will use it?
- What are the primary capabilities?

### Scope

Define what the application will and will not do.

## 2. Technology Stack

- Language: C#
- Framework: .NET 11
- Application Type: Desktop
- UI Framework: WinForms (Windows), Avalonia (cross-platform)
- Data Storage: JSON files encrypted with Windows DPAPI or Linux AES-GCM.

## 3. Core Features

Describe each major feature.

### Feature 1: Secret Santa Assignment

- Every participant must be assigned exactly one recipient.
- Every participant must receive exactly one giver.
- Participants cannot be assigned themselves.
- Assignments must be randomized.
- Optionally prevent repeated giver-recipient pairings.
- Historical restrictions are evaluated against the most recent finalized
  event in which both participants participated.
- Participants without shared history have no restriction.
- Generated events are saved and must be finalized before export or use as history.
- Successfully generating an event replaces all unfinished events in one storage
  update; a failed generation leaves existing events intact.
- A selected event may be deleted after confirmation, including finalized history;
  exported files are not deleted.
- If valid assignments cannot be generated, notify the organizer
  without exposing assignment details.

### Feature 2: Assignment Export

- Export one text file per giver.
- Name each file using the giver's full name.
- Include giver, receiver, and event year in each file.
- Organize exports under the chosen output folder by year and event ID.
- Save the output folder from the Settings dialog; default to the user's Documents
  folder or profile when the saved folder is unavailable.
- Remember each event's last known export folder in user settings. Allow opening
  it only for a selected finalized event when that folder exists.
- Use participant names captured at event creation; names must be distinct and
  valid Windows file names for export.
- Confirm before overwriting assignment files in an existing event folder;
  cancelling leaves files unchanged and keeps the event folder accessible.
- Preserve unrelated files and report partial export failures.
- Do not display assignments within the application.
- Assignment confidentiality relies on organizer discretion.
- For a finalized event, prepare separate mailto drafts for each giver using their
  current participant email, event-time name, and four-digit event year in the subject.
  Validate all recipients first.
  The organizer must manually attach the matching file, verify recipients, and send;
  mailto does not attach files or guarantee the email client creates a draft.

### Feature 3: Event History

- Save completed events locally.
- Preserve participant and assignment history.
- Use historical assignments to enforce optional restrictions.
- Historical records must remain valid even when participant
  information changes.

## Feature 4: Adding Participats

- Participants must be added or imported into the program.
- Participants must be selected to participate in the event after importation.
- The participant table sorts by clicking a column header; repeat clicks reverse
  the order without changing the selected participant or unsaved input.
- Participants can be deleted from the program.

## 4. Application Architecture

### Components

- `SecretSanta.Core`: platform-neutral models, repository/settings contracts,
  assignment generation, event workflows, assignment export, email draft
  generation, and portable JSON storage.
- `SecretSanta_Windows`: WinForms UI plus Windows-specific encrypted JSON storage,
  registry settings, storage-location migration, process launching, and single
  instance behavior.
- `SecretSanta_avalonia`: Avalonia UI for Linux and other supported desktop
  platforms. It consumes `SecretSanta.Core` and owns its platform-specific storage
  and operating-system integrations.

### Responsibilities

Business rules and workflows belong in `SecretSanta.Core`. Frontends own
interaction and platform integration but do not duplicate domain models or event
rules. Windows-specific APIs must remain outside `SecretSanta.Core`.

### Dependencies

- Both desktop frontends reference `SecretSanta.Core`.
- `SecretSanta.Core` does not reference either frontend or Windows-only APIs.
- Frontends implement `ISecretSantaRepository` and `IAppSettingsStore` for their
  supported persistence mechanism.

## 5. Data Design

### Entities

List the objects the application manages.

### Relationships

Explain how those objects relate.

### Persistence

- Serialize participant and event libraries as JSON, encrypt the JSON with
  Windows DPAPI for the current user, and save only the encrypted bytes in the
  configurable app-data folder. Decrypt and deserialize files when reading them.
  Migrate valid legacy plaintext JSON files to encrypted storage on first read.
  Store the app-data folder, output folder, and per-event export folders under
  `HKCU\Software\KnockOffPencil\SecretSanta` using versioned registry snapshots.
- Recover legacy interrupted moves before importing the old location pointer and
  settings JSON once; retain those files as unchanged backups.
- Move participant and event files when the app-data folder changes, confirming
  destination file replacement and preserving exported assignment files. Recover
  interrupted moves and report an unavailable configured folder instead of silently
  using empty data. Keep transient move recovery records under LocalAppData.
- Avalonia stores participant, event, and settings JSON in the current user's
  platform-specific local application-data directory under `SecretSanta`.
  Files are encrypted with AES-256-GCM using a key stored through the
  freedesktop.org Secret Service API. A configured and unlockable default
  keyring is required; the application does not fall back to plaintext storage.
- `IDataProtectionService` is the shared boundary. The WinForms frontend provides
  `WindowsDataProtectionService` using current-user DPAPI; Avalonia provides
  `LinuxDataProtectionService` using Secret Service and AES-GCM.

## 6. User Interface

### Main Window

Describe the main application window.

### Navigation

- Participants and events are displayed in the same main window.
- **Next: Events** opens events using the checked participants;
  **Back: Participants** returns with no participant row selected. Unsaved input is
  retained; unchanged fields for a previously selected participant are cleared.
- The back and next buttons have matching styling and bottom-right placement.
  A neutral Settings button beside each opens output-folder and app-data-folder
  controls in a dialog; Save applies changes and Cancel leaves settings unchanged.
- Navigation and closing are blocked while an event operation is in progress.

### User Workflows

Describe the steps users take to complete tasks.

## 7. Business Rules

Document rules that govern application behavior.

Examples:

- Participants cannot be assigned to themselves.
- Assignments must satisfy configured restrictions.
- Each participant receives exactly one recipient.

## 8. Error Handling

Describe how the application handles:

- Invalid input
- Missing information
- Assignment failures
- Storage failures

## 9. Future Enhancements

List features intentionally postponed.

## 10. Development Status

### Completed

-

### In Progress

-

### Planned

-
