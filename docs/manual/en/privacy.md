# Privacy and network

One page on **what this program sends out and what it stores where.** With the default settings, your conversations never leave this computer.

## What goes out

With the default settings (local mode), this is everything that reaches the internet.

| When | Where | What |
|---|---|---|
| When the control panel opens | GitHub | A request asking whether a new version exists. Version number only |
| When the client starts | GitHub | New version check. Opening the guide window also downloads the manual text |
| Downloads from the Library tab | GitHub, Hugging Face | Engine and model files. The client's voice detection model also comes from Hugging Face |
| The MyIP button in the Server tab | ipify.org | Asks for this computer's public IP. Only when pressed |
| While web search is on | Several search engines. For a text search the search library (ddgs) always asks Wikipedia and Grokipedia first, and if the results fall short, asks Brave, DuckDuckGo, Google, Mojeek, Startpage and Yahoo in random order until it has enough | The search term the character wrote (if you sent a picture, it may contain text or features read from that picture; the picture file itself does not go out) |
| When the character reads a web page | That page's site | The page request. The server connects to the site directly, so the site sees this computer's public IP |
| While RealTalk lookup is on | The same search engines as web search | An unfamiliar name read off the screen |

**There is no usage statistics or error reporting.** There are no accounts either.

Web search sends only the search term to the search engines. But the character writes that term from the conversation, so part of the conversation can be in it. When the character decides to read one of the result pages, the server connects to that site. The server only reads pages at public internet addresses, never addresses on this computer or your home network. To block it completely, set **Web search** in the Voice/Emotion/Search tab to `No` and turn off **Look up unfamiliar things** in the Other tab. Jarvis Mode always uses web search, so turn Jarvis off as well.

## In API mode

Once you switch to API mode, conversations are sent to the service you chose. Precisely, this is what goes out.

- The character settings (concept) and user info (name, gender, date of birth)
- Recent conversation history, memory items and any notes you wrote yourself
- Pictures attached to a conversation, and while RealTalk is on, screen images plus the program name and title of the window in front
- The app name and text of notifications, and KakaoTalk popup images, while alert detection is on
- Web search results and the text of pages the character read
- Tool results such as window titles and file names, and pictures and document text opened with file viewing, while Jarvis is on
- The conversation being mined for memories. Memory extraction runs on the same service
- The first greeting of the day and the content of notifications sent by other programs (`/notify`)
- The Character tab's character info fields when you press **Generate concept**

How each service handles this data is governed by that service's terms. Switch back to local and nothing goes out again.

In API mode the client shows an `Outbound` badge next to the status lights at the bottom of the screen, so you do not forget that conversations are leaving the machine. Hover over the server status light to see which service they go to and whether web search is on.

## Traffic inside the computer

The client and server talk over the network even on the same machine. Traffic inside one computer needs no firewall permission. If the firewall asks after you allow other devices, allow it. Windows often classifies a home network as public, so allowing private networks only can leave you blocked ([Opening the firewall](firewall.md)).

| Port | Who | Reachable from outside |
|---|---|---|
| 3545 | Where the server accepts the client | Only if allowed, from the same network |
| 3546 | Delivers voice files to the client | Only if allowed, from the same network |
| 3990–4009 | The control panel, on the first free port from 3990 | This computer only |
| 3982 · 3983 · 4595 | Internal traffic for the chat model, speech recognition and speech synthesis | This computer only |

**On a fresh install, 3545 and 3546 also accept only this computer.** To keep the server on one computer and show the character on another, allow other devices in the control panel; with an access token set, only devices that know the token can connect. Installs carried over from an earlier version keep their saved setting and stay open to the same network, so on public Wi-Fi turn the access token on or stop the server. The control panel only ever opens on this computer.

When it connects, the client sends the server a device identifier together with the **computer name**. The computer name exists so the **Connected:** line on the control panel's Monitoring tab can show which device is attached; the server keeps it only while the connection is alive. One exception: with the access token set, a device that tries to connect without a valid token is refused, and the refusal line in the System log keeps the computer name that device sent. The last 300 System log lines go into a diagnostics bundle, so open the file once before sending it.

A few more things are blocked.

- **Requests sent by web pages.** If another site you opened in a browser sends a write request to the main server (3545) or tries to connect over WebSocket, it is refused. Such a request that states its origin (Origin) is accepted only from this computer's control panel. The control panel answers only when opened through this computer's address (`127.0.0.1`, `localhost`).
- **Calling the internal services directly.** The chat model, speech recognition and speech synthesis (3982, 3983, 4595) answer only to requests carrying a secret made anew each time the server starts.
- **Guessing the access token.** Ten wrong tokens from one address within a minute and every attempt from it is refused for a while. Connections from this computer are accepted without a token.
- **Uploading large files.** The server accepts pictures up to 20MB (jpg, png, webp) and audio up to 10MB (wav).

## Where things are stored

### Server folder

| Location | What |
|---|---|
| `data/lucia.db` | Conversations and the list of conversation sessions (titles and times), memories, all settings, character profiles and your voice enrollment (voice features). The one file to back up |
| `data/backups/` | Automatic database backups. Made once a day and right before all chat history is deleted, a conversation session is deleted or server settings are reset; the newest 7 (adjustable) are kept. Each holds everything in the file above |
| `data/lucia-pre-restore-*.db` | A copy of the database taken right before a DB restore. Never deleted automatically |
| `data/logs/server.log` | The System log, only when the diagnostic log file is on. Off at first. Starts a new file at 1MB and keeps up to three older ones |
| `data/secrets.json` | API keys and the access token. Encrypted with your Windows account, so unreadable from another account or computer |
| `data/ui_prefs.json` | The control panel language, whether automatic backup, the diagnostic log file and server auto-start are on, and how many automatic backups to keep |
| `data/greeting_state.json` | The date of the last first-of-the-day greeting, nothing else |
| `data/warm_cache.json` | The last Jarvis mode, allow settings and routine and alias names, kept so the first chat after starting the server is fast. No secrets and no conversation |
| `Models/` | Chat and speech recognition models |
| `Lib/` | Engines, auxiliary models and the built-in voice |
| `.verified-hashes.json` inside `Models` and `Lib` | A record of hash checks on downloaded files (file name, size, modified time, hash), kept so the same file is not hashed again |
| `audio_files/` | Voice files just produced. Deleted automatically after 30 minutes |
| `temp_images/` | Pictures attached to a conversation, screen images sent by RealTalk or alert detection, and screens Jarvis captured or picture files it showed. Deleted once the model has seen them; leftovers are deleted after two hours and when the server starts |
| `_update/`, `update-last.log` | Files of a server update in progress and the backup taken before overwriting, plus the record of the last update. `_update/` is cleared on the next start |

Screens captured by RealTalk are kept briefly in the server's `temp_images/` and **deleted once the model has looked at them.** No image goes into the conversation history; only what the character said about the screen stays there.

A memory you leave by telling Jarvis "remember that" is stored in `data/lucia.db` as the same kind of item as automatically extracted memory. You can edit or delete it in the Memory tab.

No log files are written by default. The log window in the control panel exists only on screen and is gone once closed. Turn the diagnostic log file on and the System log is kept in `data/logs` above; the chat model log is left out, but pieces of conversation such as sentences sent to speech synthesis can still appear.

Character profiles remember only the file locations of reference voices and LoRA. The files themselves are not copied.

### Client

| Location | What |
|---|---|
| `settings.json` in the program folder | All settings. The lock password is stored only as a hash. The server access token (`server.accessToken`) is stored as plain, unencrypted text |
| `Characters\` in the program folder | Working copies of imported characters |
| `Jarvis\` next to the settings file | Jarvis memos, to-dos, timers, routines, aliases and the file name index |
| `C:\Users\<user>\AppData\LocalLow\MelissaIndustry\OpenMascotAI\` | The manual cache, screenshots of KakaoTalk notifications, and the client's run logs (`Player.log`, `Player-prev.log`) |
| `Screenshots\` in your Pictures folder | Screenshots you asked Jarvis to save |

If the program folder is not writable, settings, imported characters, Jarvis data and the voice detection model go to the `LocalLow` folder above as well.

If you have entered an access token, do not hand `settings.json` to anyone. The settings window masks the token, but the file holds it as is.

The client keeps no conversation history. The log window fetches it from the server each time. Images you capture with the capture shortcuts (Pause and Shift+Pause by default, changeable under **Shortcuts** in the Other tab) and attach to a conversation are shrunk to 1920 pixels on the long side before being sent to the server, and are not kept as files on the client. With Alert detection set to `KakaoTalk+Windows`, screenshots of KakaoTalk popups are kept in `Captures` in the folder above. Popups for alerts that cannot be delivered are not kept as files, and images older than an hour are deleted when the client starts.

## Exports and the diagnostics bundle

Both only save a file on your computer; neither sends anything anywhere. You decide who gets the saved file.

An **Export conversation** file (DB tab) contains the conversations of the chosen period exactly as they are. Treat it like a diary. Memory items and settings are not included.

The **diagnostics bundle** (Monitoring tab) is meant for support requests, so it masks what should be masked before saving.

| Included | Not included |
|---|---|
| Version, OS, graphics card names and memory | API key and access token values. Only whether they are set |
| llama.cpp builds, service states, required-file check | Chat history, memories, the database |
| Setting names and values (model paths, ports and so on) | Names, birthday, concept, reference transcripts. Shown only as `<설정됨>` |
| The last 300 System log lines and recent diagnosis lines | The LLM log, conversation text in logs. Shown as `<대화 가림>` |
| The last 300 lines of the diagnostic log file, if it is on | Reference voice files, graphics card unique IDs |

The user-folder name in paths becomes `<사용자>`, and text that looks like a secret becomes `<비밀값>`. Lines written by the speech synthesis engine are all masked except fixed ones such as startup and device messages, because the engine prints the very sentences it turns into speech. Masking follows fixed rules, so open the file once before sending to check nothing slipped through.

## When you want to delete something

| What to delete | Where |
|---|---|
| One line of conversation | Right-click in the client log window, or Delete selected row in the DB tab |
| All conversations | Reset chat logs in the DB tab. Extracted memories are deleted with them |
| Memories | The two reset buttons in the Memory tab. For one item, Delete in the list, or ask Jarvis to forget it |
| API keys | Delete on the LLM tab's API screen |
| Character profiles | Delete in the profile list on the Character tab |
| Jarvis memos and to-dos | Ask Jarvis to delete them, or delete the files in the `Jarvis` folder yourself |
| Your voice enrollment | **Delete enrollment** in the **Voice** tab of the client settings window |
| Everything | Delete `data/` in the server folder and it is back to a fresh state |

Conversations and memories you delete remain in the automatic backups made before (`data/backups/`) and in pre-restore copies (`data/lucia-pre-restore-*.db`). Delete those files too if you want them gone for good. How to remove the program itself is in [Data and updates](server/maintenance.md).
