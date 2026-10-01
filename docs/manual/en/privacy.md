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
| While web search is on | DuckDuckGo | The search term the character wrote, and the address of any page it chose to read |
| While RealTalk lookup is on | DuckDuckGo | An unfamiliar name read off the screen |

**There is no usage statistics or error reporting.** There are no accounts either.

Web search sends only the search term. But the character writes that term from the conversation, so part of the conversation can be in it. To block it completely, set **Web search** in the TTS/Filter/RAG tab to `No` and turn off **Look up unfamiliar things** in the Other tab. Jarvis Mode always uses web search, so turn Jarvis off as well.

## In API mode

Once you switch to API mode, conversations are sent to the service you chose. Precisely, this is what goes out.

- The character settings (concept) and user info (name, gender, date of birth)
- Recent conversation history, memory items and any notes you wrote yourself
- Screen images, while RealTalk is on
- Tool results such as window titles and file names, and pictures and document text opened with file viewing, while Jarvis is on

How each service handles this data is governed by that service's terms. Switch back to local and nothing goes out again.

## Traffic inside the computer

The client and server talk over the network even on the same machine. If the firewall asks, allow it.

| Port | Who | Reachable from outside |
|---|---|---|
| 3545 | Where the server accepts the client | Only if allowed, from the same network |
| 3546 | Delivers voice files to the client | Only if allowed, from the same network |
| 3990 | The control panel | This computer only |
| 3982 · 3983 · 4595 | Internal traffic for the chat model, speech recognition and speech synthesis | This computer only |

**On a fresh install, 3545 and 3546 also accept only this computer.** To keep the server on one computer and show the character on another, allow other devices in the control panel; with an access token set, only devices that know the token can connect. Installs carried over from an earlier version keep their saved setting and stay open to the same network, so on public Wi-Fi turn the access token on or stop the server. The control panel only ever opens on this computer.

## Where things are stored

### Server folder

| Location | What |
|---|---|
| `data/lucia.db` | Conversations, memories, all settings and character profiles. The one file to back up |
| `data/backups/` | The automatic database backup made once a day. It contains your conversations too |
| `data/logs/server.log` | The System log, only when the diagnostic log file is on. Starts a new file at 1MB and keeps up to three older ones |
| `data/secrets.json` | API keys and the access token. Encrypted with your Windows account, so unreadable from another account or computer |
| `data/ui_prefs.json` | The control panel language |
| `data/greeting_state.json` | The date of the last first-of-the-day greeting, nothing else |
| `data/warm_cache.json` | The last Jarvis mode, allow settings and routine and alias names, kept so the first chat after starting the server is fast. No secrets and no conversation |
| `Models/` | Chat and speech recognition models |
| `Lib/` | Engines, auxiliary models and the built-in voice |
| `audio_files/` | Voice files just produced. Deleted automatically after 30 minutes |
| `temp_images/` | Images attached to a conversation. Deleted when the conversation ends |

Screens captured by RealTalk are **not stored** on the server. The model looks and they are discarded. What the character said about the screen stays in the conversation history.

A memory you leave by telling Jarvis "remember that" is stored in `data/lucia.db` as the same kind of item as automatically extracted memory. You can edit or delete it in the Memory tab.

No log files are written by default. The log window in the control panel exists only on screen and is gone once closed. Turn the diagnostic log file on and the System log is kept in `data/logs` above; the chat model log is left out, but pieces of conversation such as sentences sent to speech synthesis can still appear.

Character profiles remember only the file locations of reference voices and LoRA. The files themselves are not copied.

### Client

| Location | What |
|---|---|
| `settings.json` in the program folder | All settings. The lock password is stored only as a hash |
| `Characters\` in the program folder | Working copies of imported characters |
| `Jarvis\` next to the settings file | Jarvis memos, to-dos, timers, routines, aliases and the file name index |
| `C:\Users\<user>\AppData\LocalLow\MelissaIndustry\OpenMascotAI\` | The manual cache and screenshots of KakaoTalk notifications |
| `Screenshots\` in your Pictures folder | Screenshots you asked Jarvis to save |

If the program folder is not writable, settings and Jarvis data go to the `LocalLow` folder above as well.

The client keeps no conversation history. The log window fetches it from the server each time. Images you capture with the Pause key and attach to a conversation are not kept as files. With Alert detection set to `KakaoTalk+Windows`, screenshots of KakaoTalk popups accumulate in the folder above, so empty it now and then if that bothers you.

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
| Everything | Delete `data/` in the server folder and it is back to a fresh state |
