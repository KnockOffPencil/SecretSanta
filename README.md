# Secret Santa

A desktop tool for managing Secret Santa participants and events.

The repository is split into:

- `SecretSanta.Core`: shared domain models and workflows.
- `SecretSanta_Windows`: the established WinForms application.
- `SecretSanta_avalonia`: the cross-platform Avalonia frontend.

## Data protection

The Windows frontend protects participant, event, and settings files with
current-user DPAPI. The Avalonia Linux frontend encrypts the same files with
AES-256-GCM and stores its encryption key in the desktop's freedesktop.org
Secret Service keyring.

Before using the Linux frontend, configure an unlockable default keyring through
a Secret Service provider such as GNOME Keyring or KWallet. A keyring without
password protection does not protect the key against another process or person
that can access the unlocked desktop session. The application does not fall back
to plaintext when Secret Service is unavailable or locked.

On the main screen, enter a name and choose **Add participant**. Click a column
header to sort participants, and click it again to reverse the order. Select a row to
edit it and choose **Save changes**. Choose **New participant** to clear the
selection and fields before adding another person. Use **Next: Events** after
selecting participants for the event. Events appear in the same window; use
**Back: Participants** to return with no participant row selected. Unsaved text
is retained; unchanged fields from a previously selected participant are cleared.

## Events and export

Select participants using the **Active** checkboxes, then open **Events**.
Choose a year and optionally exclude pairings from the most recent finalized event
shared by each pair of participants. Generate and save the event, select it in the
list, and finalize it. A successful generation replaces all unfinished events;
failed generation leaves them unchanged. **Delete event** removes the selected
event after confirmation, including finalized history, but leaves exported files
untouched. Assignments are not displayed in the application.

Export a finalized event to a chosen folder. Files are created in a year/event-ID
subfolder, one UTF-8 text file per giver, named with their event-time full name.
Names must be unique (ignoring case) and valid Windows file names. If the event
folder exists, choose **OK** to overwrite matching assignment files or **Cancel**
to leave them unchanged. Other files in the folder are left alone. If export fails
partway through, some files may already have been replaced; retry the export or
choose another destination. Event-time names are preserved even if the participant
is later renamed or deleted; older events without saved names cannot be exported.
Use **Settings** on either screen to choose an existing **Output folder** and
save it before exporting. Export creates year/event-ID subfolders beneath it. **Open event folder** opens the
selected finalized event's last known export folder when it still exists. Folder
locations are stored per event in the current user's registry; cancelling an
overwrite also remembers the existing event folder. Previously saved event-folder
locations are recognized. The output folder is remembered when saved in Settings.
If the saved folder is missing, the app defaults to the Windows
Documents folder (including a redirected Documents folder), or the user profile
folder if Documents is unavailable.
The organizer is responsible for keeping the files private.

For a selected finalized event, **New emails to participants** requests one draft
per giver in the default email application. It uses each giver's current saved
email address and their event-time name, with the four-digit event year in the
subject; missing participants or invalid addresses must be corrected first. The
drafts do not include attachments: manually attach the
matching giver's file, verify every recipient and attachment, and send each email.
The email application determines whether mailto links create drafts successfully.

## Storage errors

Participant and event JSON files are stored under `%LOCALAPPDATA%\SecretSanta`
by default. Settings can move these two files to another existing folder; conflicts
require confirmation. Exported assignment files do not move. The app-data folder,
output folder, and per-event export folders are stored under
`HKEY_CURRENT_USER\Software\KnockOffPencil\SecretSanta`. The current registry
snapshot is selected by `CurrentVersion` under that key. A lock file and temporary
move-recovery records remain under the default LocalAppData folder.

On first launch after upgrading, the app recovers any interrupted legacy move and
imports the old `location.json` and `settings.json` if present. Those files are
left untouched as backups and are not updated afterward. If the configured folder
is unavailable on launch, reconnect it and retry; the app will not silently create
an empty data set elsewhere. If loading fails, resolve the storage, registry, or
JSON problem and use **Retry loading**.
Do not replace a damaged data file without first preserving a backup. Participant
changes are applied to the list only after they have been saved successfully.

## Verification

Build both desktop frontends from the repository root:

```powershell
dotnet build .\SecretSanta_Windows\SecretSanta.csproj
dotnet build .\SecretSanta_avalonia\SecretSanta_avalonia.csproj
```

Run the storage recovery, WinForms, event workflow, and export integration checks
on Windows with:

```powershell
dotnet run --project .\SecretSanta_Windows\Tests\SecretSanta.SmokeTests.csproj -c Release
```

## Publishing

Run the following command to publish a self-contained Windows x64 release build:

```powershell
dotnet publish .\SecretSanta_Windows\SecretSanta.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

Outputs the exe to following path:

> `.\SecretSanta_Windows\bin\Release\net11.0-windows\win-x64\publish`

Sign the exe with your code-signing certificate. The exe can be zipped and distributed
