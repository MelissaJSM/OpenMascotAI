# Data, Updates, About

This page covers the **Data**, **Updates** and **About** tabs in the control panel's 'Manage' group: backing up and restoring conversations and memories, exporting conversations as text, deleting things, updating the server and information about the program.

## Data tab

![Data tab](../images/server/sql.png)

Chat history, memories and settings all live in one data file in the server folder (`data/lucia.db`). From the top: the 'Backup', 'Automatic backup' and 'Export conversation' cards, and a red 'Reset' card.

### Backup

| Button | What it does |
|---|---|
| [Create a backup file now] | Downloads the current state as `lucia-backup-<date>-<time>.db`. Always safe |
| [Restore from backup] | Choose a backup file and roll back to its contents. Only possible after stopping the server |

A backup file holds your conversations, memories and settings. External service API keys and the access code are not in it, so giving a backup to someone else does not leak your keys.

**[Restore from backup]** lets you choose a file, then the 'Restore from the backup?' dialog shows the file name and what changes. The red [Restore] rolls back. The dialog also says `The access code and external service API keys are not in the backup file - after restoring, check on the Devices tab that the access code is on.`, and the result line after restoring adds `The access code is not in the backup - check on the Devices tab that it is on.` The 'Allow other devices' setting in the backup comes back, but the access code stays whatever this computer has.

- While the server is on or starting, `Can't restore while the server is on - stop the server first` appears with [Pause the server]. Click [Pause the server], then try again.
- Before restoring, the current data is saved separately as `lucia-pre-restore-<date>-<time>.db` in `data`, so a wrong restore can be undone with that file. This copy is always made, whatever the automatic backup setting, and never deleted automatically, so clean them up yourself when they pile up. If it cannot be made (write permission, disk space), the restore stops. If the copy was made but the restore then failed (for example, another program was using the data file), your current data is untouched, so the copy just made is deleted rather than left behind.
- Choosing a file that is not a backup is refused with `This file is not an OpenMascotAI backup`.
- After restoring, the page reloads so every tab shows the restored settings. Click [Start] on Home to bring the server back.

**Before moving to another computer or reinstalling, use [Create a backup file now].** That one file brings your conversations and memories along. API keys are not in it, so enter them again on the new computer.

### Automatic backup

The 'Automatic backup' card copies the data file by itself: once a day when the control panel opens, right before deleting with the 'Reset' card below, right before deleting one conversation on the Memory tab or in the character app's chat history window, and right before deleting all conversations in that window. Each copy is `lucia-auto-<date>-<time>.db` in `data/backups` in the server folder. Copies made right before deleting end in `-clear-logs`, `-delete-session` or `-reset-settings`. If you delete several things within the same second, `-2`, `-3` and so on are added after that so an earlier copy is never overwritten.

![Automatic backup and Export conversation cards](../images/server/server-auto-backup-export.png)

| Field | Meaning |
|---|---|
| Back up automatically once a day | On at first. When off, no copy is made at any of the times above |
| Keep | How many of the once-a-day backups to keep, newest first. 1 to 60, 7 at first |

Copies made right before deleting are counted separately from 'Keep'. Those made within the last 30 days are kept, up to 30 of them; anything older, or beyond 30, is deleted oldest first. This way, deleting several conversations in a row does not push out the backup of the first one. The note on the card says the same: `Daily backups keep the newest copies up to the number set here; backups made right before deleting are kept for 30 days (up to 30).`

Both are saved as soon as you click or change them (the `Saves instantly` badge next to the title). You do not need to press [Apply settings]. The line under the card shows when the latest backup was made (the date and time if it was not today) and how many are kept, such as `Latest: today 17:29 · 5 kept`. Hover over that line to see the backup file names, and [Open folder] opens the backup folder.

To roll back, choose that file with [Restore from backup] above. An automatic backup holds the whole data file: chat history, memories, settings and even your registered voice. Conversations you delete are still in backups made before that, so to remove them completely, delete the backup files too.

### Export conversation

To keep conversations as readable text, use the 'Export conversation' card. Unlike a backup file, the result opens directly in Notepad or other programs, and it contains only conversations (no memories or settings).

| Format | Use it for |
|---|---|
| Plain text (.txt) | Plain text to read in Notepad. The format chosen at first |
| Formatted text (Markdown .md) | A document with a heading per date. Looks tidy in a Markdown viewer |
| JSON (for other programs) | Moving the conversation into another program |

Pick a start and an end date under 'Period' to export only that span. Both dates are included; leave one empty to go from the beginning or to the end, and both empty for everything. Pick one under 'Conversation' to export only that one; `All` mixes every conversation in time order. In the plain text and formatted text files, a heading such as `Conversation #3 — title` is inserted whenever the conversation changes, so you can tell them apart. [Export conversation] downloads a file named with the time of export, such as `openmascotai-chat-<date>-<time>.md`. The JSON format records which conversation each row came from.

Markers left in the chat history are rewritten in plain words.

| Marker in the history | In the file |
|---|---|
| Something the character said first after seeing the screen or a notification | `Spoke first after seeing the screen or a notification` |
| A tool Jarvis ran | `Tools run: name(args) done` |
| A reply cut off midway | `(reply interrupted)` |

Titles and labels in the file follow the control panel language. **An exported file contains your conversations as they are.** Be careful when sending it to someone or leaving it in a shared folder.

To continue, rename or delete past conversations one by one, use 'Conversations' on the Memory tab. [Go to Conversations] on the card takes you straight to it ([Memory - Conversations](memory.md#conversations)).

### Reset

The two buttons on the red 'Reset' card at the bottom are hard to undo. Check what gets deleted before pressing.

| Button | What is deleted | What remains |
|---|---|---|
| [Delete all chat history] | All chat history and the conversation list, and the memories taken from them | Memories you wrote, 'Notes to remember', server settings |
| [Reset server settings] | All server settings, including the chosen chat model, voice settings and the character's name and concept. 'Allow other devices' is turned off too | Chat history, memories, saved characters, external service API keys, the access code |

- Both **ask twice.** The first dialog says what is deleted, what remains and whether a backup is made first; the second ('Really delete all chat history?' and so on) says whether it can be undone.
- **With automatic backup on, a backup is made right before deleting.** After a wrong press you can bring that file back with [Restore from backup], and the result line names the backup file. If that backup cannot be made (disk space and so on), **nothing is deleted** and you are told why. Check the free disk space and try again.
- With automatic backup off, the card says `Automatic backup is off, so no backup is made before deleting`. Make a backup with [Create a backup file now] before pressing.
- After [Reset server settings] the page reloads so every tab shows the starting settings. If the server was running, it restarts. To use other devices again, allow them again on the [Devices](devices.md) tab.
- Deleting the chat history also refreshes the list on the Memory tab. While another data task (backup or restore) is running, `Another data task is running - press again when it finishes` appears.

### Data tab - with 'Show advanced' on

Turning on 'Show advanced' at the bottom left adds two cards.

**Data file** — shows the data file's 'Location' and whether it opens (`Opens normally`). If it cannot be opened, it says `Couldn't open the data file - if you have a backup file, restore it with [Restore from backup] above`.

**Developer tools - edit data tables directly** — a tool for looking at and editing the data file's tables directly. As its warning `A wrong edit can stop the server from starting. Make a backup first.` says, anything that can be changed on its own tab is safer to change there.

- Choose the table with the 'Table' list. 50 rows are shown at a time; page with [Previous] and [Next].
- Double-click a cell to edit it. Enter saves, Shift+Enter adds a line break, Esc cancels. Saving a cell in the server settings table (`serverSettings`) reloads the page to read the saved settings again, so with unapplied changes or unsaved input it first asks 'Save this cell?'. The server must restart for the change to take effect.
- [Delete selected row] works only in the chat history table (`logs`). Pick one row and click it; it asks 'Delete the chosen row?'. Delete all chat history or the server settings with the 'Reset' card above instead.

| Table | What it holds |
|---|---|
| logs | Chat history |
| serverSettings | Server settings |
| memoryFacts | Memories |
| sessions | The conversation list |
| apiUsage | External service usage |
| characterProfiles | Saved characters. Delete them on the Character tab |

## Updates tab

![Updates tab](../images/server/update.png)

The 'Server update' card shows the 'Current version' and 'Latest version'. [Check for updates] looks for a new version on GitHub. It also checks once by itself when the control panel opens, and if there is a new version a `New version v…` notice with an [Updates tab] button appears at the top of the sidebar (the close button X next to it hides it until you open the control panel again). 'What's new ↗' opens the GitHub page for that version in your browser.

If there is a new version, click [Update now]. The 'Update now?' dialog names the new version and says that, once downloaded, the server stops, the new version is applied and the control panel restarts. Conversations and speech in progress are cut off, so do not do it mid-conversation. If you have unapplied settings changes or unsaved input, a line saying they will be lost is added and the button turns red. To keep them, click [Cancel] and save them first.

While updating, an 'Updating' card shows a progress bar, the amount downloaded and the current stage. You can stop it with [Cancel] while it downloads; once applying starts it cannot be stopped.

An update replaces program files only. These folders are left alone.

| Folder | What it holds |
|---|---|
| `data/` | The data file, API keys |
| `Models/` | Chat and speech recognition models |
| `Lib/` | Engines and auxiliary models |

When a check or an update fails, the reason is given in plain words, with the original under '▸ Details'.

| Message | What to do |
|---|---|
| No new version has been released yet | It is not an error. Check again later |
| Couldn't connect to the internet | Check your connection, then click [Check for updates] again |
| Too many update checks | Try again a little later (within an hour at most) |
| Not enough disk space | Free up space on the drive with the server folder and try again |
| No permission to write to the server folder | Check the folder permissions or install somewhere else |
| The downloaded file is not valid | Try again |
| Something unexpected went wrong | Try again in a moment. If it keeps happening, turn on 'Show advanced' and check the server log on the Logs & diagnostics tab |

The character app is updated separately, with the update tab in its settings window. **The two are built to match version for version,** so do not run one updated and the other not for long. New versions of parts such as the chat engine are on the [Downloads](library.md) tab.

### Updates tab - with 'Show advanced' on

The 'Last applied update' card shows the result of the last update (`Succeeded`, `Failed` or `No records`), and [View record] shows the original record of applying it.

## About tab

![About tab](../images/server/about.png)

Shows the program name and version, a one-line introduction, four links (Manual, GitHub, Get the new version, Contact) and the developer credit. The 'License' card below summarises this program's licence (MIT), and opening '▸ Libraries and models used' lists the external libraries and models it uses.

Versions and licences per component are collected in [THIRD_PARTY_NOTICES.md](https://github.com/MelissaJSM/OpenMascotAI/blob/main/THIRD_PARTY_NOTICES.md) in the repository. The same file also ships inside the character app and server release zips.

## Moving over from an old version

If an older version's `config.json` is in the server folder, it is moved into the data file automatically on first run and the file is renamed `config.json.migrated`. From then on settings are stored only in the data file.

## Removing and reinstalling

Deleting the folders alone leaves the Windows startup entries, files in your user folder and the Python environment behind. If you plan to reinstall, first save your conversations and memories with [Create a backup file now] on the Data tab. API keys are not in that file, so you will need to get them from the service again.

1. On the 'General' tab of the character app settings window, turn off 'Start with Windows' and press **Confirm**. The `OpenMascotAI` entry is removed from Windows startup
2. On the 'Auto start' card on the control panel's Home, turn off 'Open the control panel when I sign in to Windows'. The `OpenMascotAI Server` entry is removed
3. Quit the character app with **Quit** in the tray menu and the control panel with [Quit], then delete both folders. The server folder's `data` holds your conversations, memories and backups, so move it somewhere first if you need it
4. Delete the character app files left in your user folder. `C:\Users\<user>\AppData\LocalLow\MelissaIndustry\OpenMascotAI\` holds the manual cache, KakaoTalk notification images, the run logs (`Player.log`, `Player-prev.log`), and the settings, characters, Jarvis data and the voice detection file (`Vad`) stored there when the program folder was not writable
5. Remove the Python environment. Run `conda env remove -n openmascotai` in Anaconda Prompt. If you installed Miniconda only for this server, you can also uninstall it from the app list in Windows Settings

If you deleted the folders first and could not do steps 1 and 2, disable both entries on the **Startup** tab of Task Manager (**Startup apps** on Windows 11), or delete the `OpenMascotAI` and `OpenMascotAI Server` values under `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run` in Registry Editor.

Screenshots you asked Jarvis to save (`Screenshots` in your Pictures folder) live outside these folders and stay. Delete them yourself if you no longer need them.

To reinstall, open the control panel from the freshly downloaded server folder and put the saved file back with [Restore from backup] on the Data tab. You can also move the old server folder over as it is, but the API keys and access code in `data/secrets.json` are encrypted with your Windows account and cannot be read from another account or computer, so enter them again.
