# Privacy and network

One page on **what this program sends out and what it stores where.** With the default settings, your conversations never leave this computer. Web search, though, is on from the start, so the search words the character writes do go out to search engines (below).

## What goes out

With the default settings (conversations processed on this computer), this is everything that reaches the internet.

| When | Where | What |
|---|---|---|
| When the control panel opens | GitHub | A request asking whether a new version exists. Version number only |
| When the character app starts | GitHub, Hugging Face | New version check (GitHub). Downloads the voice detection file from Hugging Face if it is missing or damaged. Opening the Help tab also downloads the manual text (GitHub) |
| Downloads from the control panel's Downloads tab | GitHub, Hugging Face | Engine and model files |
| While web search is on (on from the start) | Several search engines. For a text search the search library (ddgs) picks two of Brave, DuckDuckGo, Google, Mojeek, Startpage and Yahoo at random each time and asks them first, and if the results fall short, asks the remaining ones. It does not ask Wikipedia or Grokipedia separately | The search term the character wrote (if you sent a picture, it may contain text or features read from that picture; the picture file itself does not go out). The server connects to the search engines directly, so they see this computer's public IP |
| When the character reads a web page | That page's site | The page request. The server connects to the site directly, so the site sees this computer's public IP |
| While RealTalk lookup is on | The same search engines as web search | An unfamiliar name read off the screen. On a game, video or coding screen, one Korean word (`게임`, `영상` or `프로그래밍`, meaning game, video or programming) is added after it |

**There is no usage statistics or error reporting.** There are no accounts either.

Web search sends only the search term to the search engines. But the character writes that term from the conversation, so part of the conversation can be in it. When the character decides to read one of the result pages, the server connects to that site. The server only reads pages at public internet addresses, never addresses on this computer or your home network. To block it completely, set 'Use web search' on the 'Chat features' card of the control panel's Chat model tab to `No` and turn off 'Look up unfamiliar things' in the 'RealTalk' card on the character app's 'General' tab (with 'Show advanced' on). Jarvis Mode always uses web search, so turn Jarvis off as well.

## When conversations run on an external service

Once you switch to an external service (API) on the control panel's Chat model tab, conversations are sent to the service you chose. Precisely, this is what goes out.

- The character settings (concept) and user info (name, gender, date of birth)
- Recent conversation history, memory items and any notes you wrote yourself
- Pictures attached to a conversation, and while RealTalk is on, screen images plus the program name and title of the window in front
- The app name and text of notifications, and KakaoTalk popup images, while reading alerts aloud is on
- Web search results and the text of pages the character read
- Tool results such as window titles and file names, and pictures and document text opened with file viewing, while Jarvis is on
- The conversation being mined for memories. Memory extraction runs on the same service
- The first greeting of the day and the content of notifications sent by other programs (`/notify`)
- The 'Concept material' fields on the Character tab when you click [Create concept]

How each service handles this data is governed by that service's terms. Switch back to this computer and conversations stop going out (only web search words go out while web search is on).

With an external service the character app shows an `Outbound` tag next to the status lights at the bottom of the screen, so you do not forget that conversations are leaving the machine. Hover over the server status light to see which service they go to and whether web search is on.

## Traffic inside the computer

The character app and the server talk over the network even on the same machine. Traffic inside one computer needs no firewall permission. If the firewall asks after you allow other devices, allow it. Windows often classifies a home network as public, so allowing private networks only can leave you blocked ([Opening the firewall](firewall.md)).

| Port | Who | Reachable from outside |
|---|---|---|
| 3545 | Where the server accepts the character app | Only if allowed, from the same network |
| 3546 | Delivers voice files to the character app | Only if allowed, from the same network |
| 3990–4009 | The control panel, on the first free port from 3990 | This computer only |
| 3982 · 3983 · 4595 | Internal traffic for the chat model, speech recognition and the voice | This computer only |

**On a fresh install, 3545 and 3546 also accept only this computer.** To keep the server on one computer and show the character on another, allow other devices on the control panel's Devices tab; with an access code set, only devices that know the code can connect. If you allow them without an access code, the Devices tab warns that anyone on the same network can connect. Installs carried over from an earlier version keep their saved setting and stay open to the same network, so on public Wi-Fi turn the access code on or stop the server. The control panel only ever opens on this computer.

When it connects, the character app sends the server a device identifier together with the **computer name**. The computer name exists so the 'Connected character apps' line on the control panel's Home and 'Connected devices' on the Devices tab can show which device is attached; the server keeps it only while the connection is alive. One exception: with the access code set, a device that tries to connect without a valid code is refused, and the refusal line in the server log (the advanced 'Logs & diagnostics' tab) keeps the computer name that device sent. The last 300 server log lines go into a diagnostics bundle, so open the file once before sending it.

A few more things are blocked.

- **Requests sent by web pages.** If another site you opened in a browser sends a write request to the main server (3545) or tries to connect over WebSocket, it is refused. Such a request that states its origin (Origin) is accepted only from this computer's control panel. The control panel answers only when opened through this computer's address (`127.0.0.1`, `localhost`).
- **Calling the internal services directly.** The chat model, speech recognition and the voice (3982, 3983, 4595) answer only to requests carrying a secret made anew each time the server starts.
- **Guessing the access code.** Ten wrong codes from one address within a minute and every attempt from it is refused for a while. Connections from this computer are accepted without a code.
- **Uploading large files.** The server accepts pictures up to 20MB (jpg, png, webp) and audio up to 10MB (wav).

## Where things are stored

### Server folder

| Location | What |
|---|---|
| `data/lucia.db` | Conversations and the list of conversation sessions (titles and times), memories, all settings, character profiles and your voice enrollment (voice features). The one file to back up |
| `data/backups/` | Automatic backups of the data file. Made once a day and right before deleting all chat history, deleting one conversation or resetting the server settings. Of the once-a-day backups the newest 7 (adjustable) are kept; of the ones made right before deleting, those from the last 30 days are kept, up to 30. Each holds everything in the file above |
| `data/lucia-pre-restore-*.db` | A copy of the data file taken right before [Restore from backup]. Never deleted automatically (a copy made for a restore that then failed is not kept) |
| `data/logs/server.log` | The server log, only when the diagnostic log file is on. Off at first. Starts a new file at 1MB and keeps up to three older ones |
| `data/logs/panel-launch.log` | Created only when the control panel fails to start. Holds the time, the reason (such as no free port) and the original error. No conversation text; starts over once it passes 256KB |
| `data/secrets.json` | API keys and the access code. Encrypted with your Windows account, so unreadable from another account or computer |
| `data/ui_prefs.json` | The control panel language, 'Show advanced', whether automatic backup, the diagnostic log file and server auto-start are on, and how many automatic backups to keep |
| `data/greeting_state.json` | The date of the last first-of-the-day greeting, nothing else |
| `data/warm_cache.json` | The last Jarvis mode, allow settings and routine and alias names, kept so the first chat after starting the server is fast. No secrets and no conversation |
| `Models/` | Chat and speech recognition models |
| `Lib/` | Engines, auxiliary models and the built-in voice |
| `.verified-hashes.json` inside `Models` and `Lib` | A record of hash checks on downloaded files (file name, size, modified time, hash), kept so the same file is not hashed again |
| `audio_files/` | Voice files just produced. Deleted automatically after 30 minutes |
| `temp_images/` | Pictures attached to a conversation, screen images sent by RealTalk or alerts read aloud, and screens Jarvis captured or picture files it showed. Deleted once the model has seen them; leftovers are deleted after two hours and when the server starts |
| `_update/`, `update-last.log` | Files of a server update in progress and the backup taken before overwriting, plus the record of the last update. `_update/` is cleared on the next start |

Screens captured by RealTalk are kept briefly in the server's `temp_images/` and **deleted once the model has looked at them.** No image goes into the conversation history; only what the character said about the screen stays there.

A memory you leave by telling Jarvis "remember that" is stored in `data/lucia.db` as the same kind of item as automatically extracted memory. You can edit or delete it in the Memory tab.

No log files are written by default. The log panes in the control panel (Logs & diagnostics tab) exist only on screen and are gone once closed. Turn the diagnostic log file on and the server log is kept in `data/logs` above; the chat model log is left out, but pieces of conversation such as sentences turned into voice can still appear.

Saved characters (profiles) remember only the file locations of voice files and the character style (LoRA). The files themselves are not copied.

### Character app

| Location | What |
|---|---|
| `settings.json` in the program folder | All settings. The lock password is stored only as a hash. The server access code (`server.accessToken`) is stored as plain, unencrypted text |
| `Characters\` in the program folder | Working copies of imported characters |
| `Jarvis\` next to the settings file | Jarvis memos, to-dos, timers, routines, aliases and the file name index |
| `C:\Users\<user>\AppData\LocalLow\MelissaIndustry\OpenMascotAI\` | The manual cache, screenshots of KakaoTalk notifications, and the character app's run logs (`Player.log`, `Player-prev.log`) |
| `Screenshots\` in your Pictures folder | Screenshots you asked Jarvis to save |

If the program folder is not writable, settings, imported characters, Jarvis data and the voice detection file go to the `LocalLow` folder above as well.

If you have entered an access code, do not hand `settings.json` to anyone. The settings window masks the code, but the file holds it as is.

The character app keeps no conversation history. The chat history window fetches it from the server each time. Images you capture with the capture shortcuts (Pause and Shift+Pause by default, changeable under 'Shortcuts' on the 'General' tab) and attach to a conversation are shrunk to 1920 pixels on the long side before being sent to the server, and are not kept as files by the character app. With 'Alerts to read' set to `KakaoTalk + Windows notifications`, screenshots of KakaoTalk popups are kept in `Captures` in the folder above. Popups for alerts that cannot be delivered are not kept as files, and images older than an hour are deleted when the character app starts.

## Exports and the diagnostics bundle

Both only save a file on your computer; neither sends anything anywhere. You decide who gets the saved file.

An **Export conversation** file (the control panel's Data tab) contains the conversations of the chosen period exactly as they are. Treat it like a diary. Memory items and settings are not included.

The **diagnostics bundle** ([Save diagnostics bundle] on the 'Something went wrong' card on the control panel's Home, or on the Logs & diagnostics tab) is meant for support requests, so it masks what should be masked before saving.

| Included | Not included |
|---|---|
| Version, OS, graphics card names and memory | API key and access code values. Only whether they are set |
| llama.cpp builds, service states, required-file check | Chat history, memories, the data file |
| Setting names and values (model paths, ports and so on) | Names, birthday, concept, reference transcripts. Shown only as `<설정됨>` |
| The last 300 server log lines and recent diagnosis lines | The chat model log, conversation text in logs. Shown as `<대화 가림>` |
| The last 300 lines of the diagnostic log file, if it is on | Reference voice files, graphics card unique IDs |

The user-folder name in paths becomes `<사용자>`, and text that looks like a secret becomes `<비밀값>`. Lines written by the voice engine are all masked except fixed ones such as startup and device messages, because the engine prints the very sentences it turns into speech. Masking follows fixed rules, so open the file once before sending to check nothing slipped through.

## When you want to delete something

| What to delete | Where |
|---|---|
| One entry of a conversation | Right-click a speech bubble in the character app's chat history window and choose 'Delete this entry', or [Delete selected row] in 'Developer tools - edit data tables directly' on the Data tab ('Show advanced'). Either way, the memories taken from it are deleted too |
| One conversation | [Delete] in 'Conversations' on the Memory tab, or right-click a row in the list on the left of the character app's chat history window and choose 'Delete this conversation'. The memories taken from it are deleted too |
| All conversations | [Delete all chat history] on the 'Reset' card of the Data tab, or [Delete all] in the character app's chat history window. The memories taken from them are deleted too |
| Memories | The two buttons on the 'Reset' card of the Memory tab. For one, [Delete] in the 'Memory list', or ask Jarvis to forget it |
| API keys | [Delete] on the external service screen of the Chat model tab |
| Saved characters | [Delete] in 'Saved characters (profiles)' on the Character tab |
| Jarvis memos and to-dos | Ask Jarvis to delete them, or delete the files in the `Jarvis` folder yourself |
| Your voice enrollment | [Delete] under 'Delete enrollment' on the 'Sound & mic' tab of the character app's settings window |
| Everything | Delete `data/` in the server folder and it is back to a fresh state |

Conversations and memories you delete remain in the automatic backups made before (`data/backups/`) and in pre-restore copies (`data/lucia-pre-restore-*.db`). Delete those files too if you want them gone for good. How to remove the program itself is in [Data, Updates, About](server/maintenance.md#removing-and-reinstalling).
