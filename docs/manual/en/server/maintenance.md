# Data and updates

Where you back up chat history and move the server to a new version. This page covers the control panel's **DB** tab, **Update** tab and **About Me** tab together.

## Data backup (DB tab)

![DB tab](../images/server/sql.png)

Chat history, settings and memory all live in one database file. Its location is shown in **DB file path** at the top of the screen: `data/lucia.db` in the server folder.

| Button | What it does | Caution |
|---|---|---|
| Export DB (backup) | Downloads the current state as `lucia-backup-<date>-<time>.db` | Safe at any time |
| Import DB (restore) | Reverts to a backup file | Only after stopping the main server |

When restoring, the existing database is backed up automatically as `lucia-pre-restore-<date>-<time>.db` inside the `data` folder, so there is a way back even from a wrong restore. Choosing a file that is not a backup is refused.

**Export before moving to another computer or reinstalling.** This one file carries your conversations and memories with you. API keys are not in this file, so enter them again on the new computer.

## Automatic backup

The **Automatic backup** card on the same tab copies the database on its own. Once a day when the control panel opens, and right before **Reset chat logs** and **Reset server settings**, it makes `lucia-auto-<date>-<time>.db` in `data/backups` in the server folder.

| Field | Meaning |
|---|---|
| Back up automatically once a day | On at first. Turned off, no automatic backup is made at any of these times |
| Keep | How many of the newest automatic backups to keep. 1 to 60, 7 at first |

Both are saved as soon as you click or change them. You do not need to press **Apply settings**. The line under the card shows the folder and the name of the latest backup.

To go back, choose that file with **Import DB (restore)** above. Automatic backups contain your chat history too.

## Export conversation

To keep your conversations as readable text, press **Export conversation** on the same tab. Unlike a database backup, the result opens directly in Notepad or other programs.

| Format | Use it for |
|---|---|
| Markdown (.md) | A document with a heading per date. Looks tidy in a Markdown viewer |
| Text (.txt) | Plain text to read in Notepad |
| JSON (.json) | Moving the conversation into another program |

Pick a start date and an end date under **Range** to export only that period. Both dates are included; leave one empty to go from the beginning or to the end, and both empty for everything. The file name carries the time of export, as in `openmascotai-chat-<date>-<time>.md`.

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

The red buttons cannot be undone, so check what gets deleted before pressing. The confirmation dialog appears twice.

| Button | What is deleted | What remains |
|---|---|---|
| Delete selected row | The one log row you chose | Everything else |
| Reset chat logs | All chat history and the memories extracted from it | Manual memories, notes, settings |
| Reset server settings | All server settings | Chat history, memories |

**Clearing chat logs also deletes the memories automatically extracted from them.** Notes you wrote and items you edited by hand remain.

**Reset server settings** returns everything to defaults: model choice, GPU, TTS, even the character concept. If the server was running it restarts automatically. Back up with **Export DB** before pressing. API keys are not part of settings and remain.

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
