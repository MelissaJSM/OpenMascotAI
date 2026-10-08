# Data and updates

Where you back up chat history and move the server to a new version. This page covers the control panel's **DB** tab, **Update** tab and **About Me** tab together.

## Data backup (DB tab)

![DB tab](../images/server/sql.png)

Chat history, settings and memory all live in one database file. Its location is shown in **DB file path** at the top of the screen: `data/lucia.db` in the server folder.

| Button | What it does | Caution |
|---|---|---|
| Export DB (backup) | Downloads the current state as `lucia-backup-<date>-<time>.db` | Safe at any time |
| Import DB (restore) | Reverts to a backup file | Only after stopping the main server |

When restoring, the existing database is backed up automatically as `lucia-pre-restore-<date>-<time>.db` directly inside the `data` folder, so there is a way back even from a wrong restore. This backup is always made, whatever the automatic backup setting below, and it is never deleted automatically, so tidy them up yourself when they pile up. If this backup cannot be made (write permission, disk space), the restore stops. Choosing a file that is not a backup is refused.

**Export before moving to another computer or reinstalling.** This one file carries your conversations and memories with you. API keys are not in this file, so enter them again on the new computer.

## Automatic backup

The **Automatic backup** card on the same tab copies the database on its own. Once a day when the control panel opens, right before all chat history is deleted (**Reset chat logs** on this tab, or deleting everything from the client's log window), right before a single conversation session is deleted (**Delete** on the Memory tab's **Conversation sessions** card, or **Delete this conversation** in the client's log window), and right before **Reset server settings**, it makes `lucia-auto-<date>-<time>.db` in `data/backups` in the server folder. The ones made right before a deletion end in `-clear-logs`, `-delete-session` or `-reset-settings`.

| Field | Meaning |
|---|---|
| Back up automatically once a day | On at first. Turned off, no automatic backup is made at any of these times |
| Keep | How many of the newest automatic backups to keep. 1 to 60, 7 at first. Backups made right before a deletion count too |

Both are saved as soon as you click or change them. You do not need to press **Apply settings**. The line under the card shows the folder and the name of the latest backup.

To go back, choose that file with **Import DB (restore)** above. An automatic backup holds the whole database: chat history, memories, settings and your voice enrollment. Conversations you delete stay in the backups made before, so delete those files too if you want them gone for good.

## Export conversation

To keep your conversations as readable text, press **Export conversation** on the same tab. Unlike a database backup, the result opens directly in Notepad or other programs.

| Format | Use it for |
|---|---|
| Markdown (.md) | A document with a heading per date. Looks tidy in a Markdown viewer |
| Text (.txt) | Plain text to read in Notepad |
| JSON (.json) | Moving the conversation into another program |

Pick a start date and an end date under **Range** to export only that period. Both dates are included; leave one empty to go from the beginning or to the end, and both empty for everything. The file name carries the time of export, as in `openmascotai-chat-<date>-<time>.md`.

Pick one session under **Conversation** to export only that conversation. **All** mixes every conversation in time order. The JSON format carries a `session_id` on every row so you can tell which conversation it came from.

Markers left in the chat history are rewritten in plain words.

| Marker in the history | In the file |
|---|---|
| Something the character said first after seeing the screen or a notification | `Spoke first after seeing the screen or a notification` |
| A tool Jarvis ran | `Tools run: name(args) done` |
| A reply cut off midway | `(reply interrupted)` |

Titles and labels in the file follow the control panel language. Memory items and settings are not included.

**An exported file contains your conversations as they are.** Be careful when sending it to someone or leaving it in a shared folder.

## DB browser

Lower on the same tab you can look directly at the database contents. Choose the table to view with the **Table** dropdown. 50 rows are shown at a time; page with **Previous / Next**.

| Table | What it holds |
|---|---|
| logs | Chat history |
| serverSettings | Server settings |
| memoryFacts | Memory items |
| apiUsage | API mode usage |
| characterProfiles | Character profiles. Delete them on the Character tab |

Double-click a cell to edit it. Enter saves, Shift+Enter adds a line break, Esc cancels. Editing the settings table directly is not recommended; changing things in their own tabs is safer.

**Row deletion works only in the `logs` table.** Treat the other tables as read-only.

## The three resets

The red buttons cannot be undone, so check what gets deleted before pressing. **Reset chat logs** and **Reset server settings** ask twice; **Delete selected row** asks once. With automatic backup on, the first two make a backup right before deleting, so after a wrong press you can bring that file back with **Import DB (restore)**.

| Button | What is deleted | What remains |
|---|---|---|
| Delete selected row | The one log row you chose | Everything else |
| Reset chat logs | All chat history and the memories extracted from it | Manual memories, notes, settings |
| Reset server settings | All server settings | Chat history, memories |

**Clearing chat logs also deletes the memories automatically extracted from them.** Notes you wrote and items you edited by hand remain.

**Reset server settings** returns everything to defaults: model choice, GPU, TTS, even the character concept. If the server was running it restarts automatically. If automatic backup is off, back up with **Export DB (backup)** before pressing. API keys are not part of settings and remain.

## Server update (Update tab)

![Update tab](../images/server/update.png)

Press **Check for updates** to look for a new release on GitHub. It also checks once automatically when the control panel opens, and a banner appears at the top left if there is a new version. Press **What's new** next to the latest version to open that release's GitHub page in your default browser and see what changed.

If there is one, **Update now** downloads and applies it. While it is applied **the server stops briefly** and the control panel restarts. Do not do it mid-conversation.

An update replaces program files only. These folders are left alone.

| Folder | What it holds |
|---|---|
| `data/` | Database, API keys |
| `Models/` | Chat and speech recognition models |
| `Lib/` | Engines and auxiliary models |

When a check or an update fails, the reason is given in plain words.

| Message | Meaning |
|---|---|
| No server release is available yet | Nothing has been released yet. It is not an error |
| Couldn't reach GitHub | The internet is off or blocked |
| GitHub request limit reached | Check again a little later (it resets within an hour) |
| Not enough disk space | Free up space on the drive with the server folder and try again |
| No permission to write to the server folder | Check the folder permissions or install somewhere else |

Hover over it to see the original error text; the same line is also written to the System log on the monitoring tab. The result of the last update can be seen with **View log**.

The client is updated separately. Use the **Update** tab in the client's settings window. **The two are built to match version for version,** so do not run one updated and the other not for long.

## Moving over from an old version

If an older version's `config.json` is in the server folder, it is moved into the database automatically on first run and the file is renamed `config.json.migrated`. From then on settings are stored only in the database.

## About Me

![About Me tab](../images/server/about.png)

Lists the external libraries and models this program uses, with each one's licence. The manual, GitHub and Releases links and the developer's contact are here too.

Versions and licences per component, and the items that still need checking, are collected in [THIRD_PARTY_NOTICES.md](https://github.com/MelissaJSM/OpenMascotAI/blob/main/THIRD_PARTY_NOTICES.md) in the repository. The same file also ships inside the client and server release zips.

## Removing and reinstalling

Deleting the folders alone leaves the Windows startup entries, files in your user folder and the Python environment behind. If you plan to reinstall, first save your conversations and memories with **Export DB (backup)** on the DB tab. API keys are not in that file, so you will need to get them from the service again.

1. In the client settings window's **Other** tab, turn off **Run on startup** and press **Confirm**. The `OpenMascotAI` entry is removed from Windows startup
2. In the control panel's Monitoring tab, turn off **Open the control panel when I sign in to Windows**. The `OpenMascotAI Server` entry is removed
3. Quit the client with **Quit** in the tray menu and the control panel with **Quit**, then delete both folders. The server folder's `data` holds your conversations, memories and backups, so move it somewhere first if you need it
4. Delete the client files left in your user folder. `C:\Users\<user>\AppData\LocalLow\MelissaIndustry\OpenMascotAI\` holds the manual cache, KakaoTalk notification images, the run logs (`Player.log`, `Player-prev.log`), and the settings, characters, Jarvis data and voice detection model (`Vad`) stored there when the program folder was not writable
5. Remove the Python environment. Run `conda env remove -n openmascotai` in Anaconda Prompt. If you installed Miniconda only for this server, you can also uninstall it from the app list in Windows Settings

If you deleted the folders first and could not do steps 1 and 2, disable both entries on the **Startup** tab of Task Manager (**Startup apps** on Windows 11), or delete the `OpenMascotAI` and `OpenMascotAI Server` values under `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run` in Registry Editor.

Screenshots you asked Jarvis to save (`Screenshots` in your Pictures folder) live outside these folders and stay. Delete them yourself if you no longer need them.

To reinstall, open the control panel from the freshly downloaded server folder and put the exported file back with **Import DB (restore)** on the DB tab. You can also move the old server folder over as it is, but the API keys and access token in `data/secrets.json` are encrypted with your Windows account and cannot be read from another account or computer, so enter them again.
