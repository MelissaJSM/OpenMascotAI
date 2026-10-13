# Monitoring

The first screen you see when the control panel opens. This is where you start and stop the server and check that it is running.

![Monitoring tab](../images/server/monitoring.png)

## Getting started card

On first use a **Getting started** card sits at the top. It lists what to do before you turn the server on.

| Step | What to do |
|---|---|
| ① Required files | Shows how many are downloaded. Get the missing ones in the Library tab. In API mode it counts only the emotion analysis model and the files of the features you turned on (TTS, speech recognition) |
| ② Chat model | Pick the model you downloaded in the LLM tab, then **Apply settings** |
| ③ Character | Set a name and concept in the Character tab, then **Apply settings** |
| ④ Start | Press **Start** once everything is ready |

Each step has a button that takes you to the right tab, and finished steps get a check mark. The card disappears once the server has come up, and you can close it early with **Close** at the top right.

If you press **Start** before everything is ready, it first tells you what is missing and asks whether to start anyway.

## When the database cannot be opened

If the database file is damaged or the settings cannot be read, a red card appears at the top. Press **Go to the DB tab** and choose a backup with **Import DB (restore)** to roll back. The daily automatic backups are in the `data/backups` folder inside the server folder. See [Data and updates](maintenance.md) for details.

## Start and restart

**Start** brings the server up. Loading the chat model into memory takes a while, so wait for the status lights to turn green. Once it is up, the same button becomes **Stop**.

**Restart** can only be pressed while the server is on. If the **Apply settings** button at the bottom left says `Pending changes (restart)` after you change a setting, pressing Apply does the restart as well. You do not need to press Restart separately.

If you changed only values that the control panel itself uses, such as API prices or the character info fields on the Character tab, the button says `Pending changes (applies now)` and applying does not bring the server back up. Conversations are not cut off.

| Button label | Meaning |
|---|---|
| Start | Off. Press to bring it up |
| Stop | On. Press to shut it down |
| Restarting... | Going down and coming back up. Wait |

## Auto start

Two boxes under the buttons let the server and the control panel come up on their own. Both are off at first and are saved as soon as you click them. You do not need to press **Apply settings**.

| Box | What it does |
|---|---|
| Start the server with the control panel | Brings the server up whenever the control panel opens. If the required files or the chat model are not ready, it does not start and leaves the reason in the System log. In API mode it checks only the files that mode needs, like the Getting started card |
| Open the control panel when I sign in to Windows | Registers the control panel as a Windows startup program. Turning it off removes the entry |

With both on, signing in to the computer is all it takes to bring the server up.

At sign-in the control panel runs through the windowless Python (pythonw.exe), so only the panel window opens. In the rare install whose Python folder has no pythonw.exe, it is registered with python.exe instead: a black console window opens along with the panel, and closing that window also closes the control panel.

The startup entry records the folder the control panel is in now. If you move the server folder somewhere else, or turned this box on in an older version that opened a console window, a note says `The registered launch command differs from this install`; press **Register again** next to it to switch to the current entry.

## The six status lights

The small squares on the row under the buttons show the state of each part. The state is also written next to each square, and hovering over a light tells you what it shows.

| Light | What it shows |
|---|---|
| In | The main server, which takes requests from the character app |
| Client connection | `connected` while the character app is attached to the main server, otherwise `none` |
| LLM | The chat model. The backend in use (Vulkan / CUDA) is printed in small text beside it |
| TTS | Speech synthesis |
| Speech recognition | The part that turns spoken input into text |
| Audio | The sound file server |

The colour and the word tell you the same state.

| Colour | Word | Meaning |
|---|---|---|
| Green | running, connected | Ready |
| Yellow | starting | Starting up |
| Grey | off, disabled, none | Off, or a feature you have turned off |
| Red | error | Something went wrong |

If you turn TTS or speech recognition off in settings, that light shows `disabled` in grey. That is not a problem.

While the server is on, the number of attached character apps appears in brackets next to **Client connection**, and the line under the lights shows the loaded model file and the context size. Below it, a **Connected:** line lists the attached devices by computer name. A device on this computer gets `(this computer)` after its name, and a device that sends no name shows its address (the glasses show as `Glasses`). The line is hidden while nothing is attached. Hover a name to see the kind, the address and how long ago it connected.

## Recent diagnosis

When the server will not come up, the log gets a `[진단] 원인:` (cause) line and a `[진단] 해결:` (fix) line. Those two lines are pinned in a **Recent diagnosis** card under the status card, so they stay easy to find while the log keeps scrolling. If another program is using a server port, its name and PID appear here too; close that program and start again. **Close** hides the card until a new diagnosis arrives.

## Copy diagnostics

When asking for help, press **Copy diagnostics** in the status card and paste the result. It copies the version, OS, graphics cards, service states, llama.cpp builds, required files, database state, port conflicts and recent `[진단]` lines in one go. API keys and conversation text are not included, and the user-folder name in paths (`C:\Users\<name>`, `/home/<name>`) is replaced with `<user>`.

## Save diagnostics bundle

When copied text is not enough, for example when you need to show why the server will not start, press **Save diagnostics bundle** next to it. It saves what a support request needs as one zip file (`openmascotai-diagnostics-<date>-<time>.zip`). Before saving, it shows what will go into the bundle, file by file.

| File | What it holds |
|---|---|
| system.json | Version, OS, graphics cards, llama.cpp builds and backend, service states, DB state, port conflicts |
| settings.json | Every setting, with personal details and secrets masked |
| essential_files.json | Required-file check results |
| diagnosis.txt | Recent `[진단]` lines |
| panel_log_tail.txt | The last 300 lines of the System log |
| server_log_tail.txt | Only when the diagnostic log file is on: its last 300 lines |

API key and access token values, chat history and memories, the LLM log and reference voice files are not included. Conversation text in the logs becomes `<대화 가림>`, personal settings such as names, birthday and concept become `<설정됨>`, and the user-folder name in paths becomes `<사용자>`. The full list is in [Privacy and network](../privacy.md). Open the file once and check it before sending.

Save right after viewing the preview. New log lines may be added in between, and they are masked by the same rules.

## Local and API

The **Local / API** switch at the top right decides where conversations are processed.

- **Local** — handled by your own graphics card. Conversations never leave the machine.
- **API** — sent to an external AI service. Use this when graphics memory is short.

Pressing it opens a confirmation dialog that tells you what changes and what stays. If no model is set yet, as on your first switch to API, you are taken to the [LLM tab](api-mode.md) with a short guide instead of the dialog. Choose a service, key and model there, then press **Apply settings** to switch. To give up, press **Local** again.

If the button has `(not applied)` after it, the choice is not saved yet. Press **Apply settings** to make it take effect.

## The two log panes

**System log** is the server's own record and **LLM log** is what the chat model writes. Each pane keeps up to 2000 lines, then the oldest lines drop off. Unless the **Diagnostic log file** is on, nothing is saved to a file, so copy the text out before asking for help.

| Tool | What it does |
|---|---|
| Diagnostic log file | Also writes the System log to `data/logs/server.log` in the server folder. Off at first, saved as soon as you click it |
| Warnings and errors only | Hides everything in the System log except yellow warnings and red errors |
| Copy | Copies the lines currently shown to the clipboard |
| Clear | Empties the pane |

The diagnostic log file moves on to a new file when it reaches 1 MB and keeps up to three older files. The chat model log is left out, but bits of conversation, such as sentences turned into speech, can still appear. While it is on, the diagnostics bundle includes its last 300 lines.

Drag the bottom right corner of a log pane to make it taller.

Lines you will often see right after startup. The server writes these in Korean whichever panel language you use.

| Line | Meaning |
|---|---|
| `[필수 파일] 점검: 6/6 정상` | Required files check: all present. On a PC that has llama.cpp (CUDA) it reads 7/7 |
| `[필수 파일] 점검: N/N 정상 (API 모드 기준)` | In API mode it counts only the emotion analysis model and the files of the features you turned on. Missing items that mode does not use appear only as an information line, `... 누락 — API 모드에서 지금은 쓰지 않습니다` (missing, not used in API mode for now); download them when you turn that feature on |
| `[필수 파일] ...: 누락` | That file is missing. Download it in the Library tab |
| A `[필수 파일]` line with `중단된 흔적` | A partial download (`.part`) or a half-extracted folder (`.tmp`) is left over. Download that item again in the Library tab and it continues or extracts afresh |
| `[업데이트] llama.cpp ... 새 버전 ... 출시` | A new llama.cpp version is out. Download it in the Library tab. Not urgent |
| `서버 업데이트 확인 실패 — 아직 받을 수 있는 서버 릴리스가 없습니다` | Server update check: no release published yet. Not an error |
| `서버 업데이트 확인 실패 — GitHub에 연결하지 못했습니다` | Server update check: no internet. Ignore it if you run offline |
| `[Model list] Can't select the saved model folder` | The model folder is missing or moved. Pick it again in the LLM tab |

Yellow lines are mostly informational. **Red lines are real errors.** When the server will not come up, look for the two lines that start with `[진단] 원인:` (diagnosis: cause) and `[진단] 해결:` (diagnosis: fix). The common diagnoses are collected in [Troubleshooting](../troubleshooting.md).

## GPU usage

Memory use and load per graphics card are shown at the bottom and refresh every second. Comparing them before and after loading the model tells you how much the chat model really takes. Cards whose load cannot be measured show `Load —`, and integrated graphics get `(integrated)` after the name.

If the server will not start because memory ran out, see [Fitting into VRAM](../tuning/vram.md).

## API usage

A card that only appears in API mode. Choose **Today** or **This month** to see input, output, cache read and cache write tokens and the number of calls per model. Cache writes only appear with services that charge separately for creating a cache, such as Anthropic, and they are included in the estimated cost. Click a model row (or press Enter on it) to expand it by purpose: chat, Jarvis, RealTalk, notifications, memory extraction and so on.

If you have entered prices in the LLM tab, an estimated cost is shown alongside; otherwise it says `No price set`. The line under the card is the current state of the RealTalk cost guard. It refreshes every 30 seconds.

## Low VRAM and Restore

Two buttons that only appear in API mode.

| Button | What it does |
|---|---|
| Low VRAM | Moves TTS to CPU (unchanged if it is off), emotion analysis to CPU, and turns speech recognition off, in one go |
| Restore | Puts back the settings from before Low VRAM was pressed |

Both need **Apply settings** to take effect. See [Running on low-spec hardware](../tuning/low-spec.md) for details.

## Connecting from other devices

On a fresh install the server accepts **only clients on this computer**. To keep the server on one computer and show the character on another computer or device, turn on **Allow other devices** at the bottom of the Monitoring tab and press **Apply settings**. The server restarts, and other devices on the same network can connect. Installs that already allowed other devices in an earlier version stay open as they were.

When it is on, the **Main server address** and **Voice file server address** fields below hold `0.0.0.0`, which means accepting on every network of this computer. To accept on one network only, you can type this computer's IP address on that network instead. Turning it off sets both fields back to `127.0.0.1` and locks them. In the client on the other device, enter this computer's IP address and the port shown next to the field.

If the firewall on the server computer blocks the ports, other devices cannot get in even with the toggle on. Press **How to open the firewall** on the right of the card to open [Opening the firewall](../firewall.md) in a new window; it covers ports 3545 and 3546 on Windows, Windows Server and Ubuntu. Read it especially where no permission window appears, such as on Windows Server.

When you leave other devices allowed, use an **access token** as well. With a token on, another device can connect only if it knows the token. Clients on this computer keep connecting without it.

| To | How |
|---|---|
| Turn it on | Press **Create** under Access token. The token is shown once, right there. **Copy** it, then press **Close**. A saved token cannot be shown again; only its last four characters are visible |
| Change it | Press **Create new**. The old token stops working right away |
| Turn it off | Press **Turn off** and confirm |
| Where it goes | The access token field in the Server tab of the client used on the other device |

From your own programs, add an `Authorization: Bearer <token>` header to HTTP requests, and add `token=<token>` to WebSocket and voice file addresses. Without the token, or with a wrong one, HTTP requests and voice files are refused with 401 and WebSocket connections with 403. After 10 wrong attempts from the same address within a minute, even the right token is refused for a while, and HTTP requests and voice files get 429 during that time. Turning the token on or off does not need a restart. Turning it on or changing it does not drop devices that are already connected; the token is checked when they connect again.

## Letting other programs make the character speak

Another program on this computer can send the character a notification to react to, for example when a build finishes or when home automation fires. The server must be running with a client connected.

Send a POST request to `http://127.0.0.1:3545/notify` with a UTF-8 JSON body.

```json
{"text": "The build finished", "app": "Build server"}
```

| Field | Meaning |
|---|---|
| `text` | What to tell the character. Required, up to 2000 characters |
| `app` | Name of the sending program. If left out, it is treated as an external notification |

The character reacts in a sentence or two, as it does to a notification, and what it says is kept in the chat history. A notification that arrives while the character is still playing an answer may be held back or dropped by the client, and if you talk to the character the notification gives way. A client in quiet mode gets it without voice. The client's do not disturb (set hours, programs, Quiet for 30 min / 1 hour) does not hold these notifications back, so pause the sending program when you do not want to be disturbed. With several clients connected, each one makes and speaks its own reaction, and each is kept in the chat history.

| Response | Meaning |
|---|---|
| 202 | Accepted. The number of connected clients comes back as `queued` |
| 409 | No client is connected |
| 429 | More than 30 in a minute. Try again shortly |

A malformed body gets 400. By default only requests from this computer are accepted. To send from another device, turn the access token on and add the `Authorization: Bearer <token>` header.

## Apply settings and Quit

The buttons at the bottom left are visible from every tab and stay pinned to the bottom even when the window is short.

- **Apply settings** — saves changes made in every tab. If something is unsaved, the button says `Pending changes` and each changed tab gets a dot (•) after its name. If the server is running and the change needs a restart, a confirmation dialog appears; confirm and it saves and restarts. Any conversation and speech in progress is cut off. If you changed only values the control panel itself uses, such as API prices or the character info fields, it saves right away without a restart. Such field groups have an `Applies now` mark next to their title. If a change that needs the server to restart is still waiting even so (for example after loading a profile and putting the restart off), it saves first and then asks whether to restart now. If a number field holds a value outside its allowed range, nothing is saved; you are taken to that field and the reason is shown next to it.
- **Discard changes** — only shown while something is unsaved. Confirm and it goes back to the last saved settings.
- **Quit** — closes the server and the control panel together. If the server is running, a download is in progress or something is unsaved, it lists what would be lost and asks first.

You can move between tabs, change several things, and press **Apply settings** once at the end. Closing the window asks first in the same cases.

Right above **Apply settings**, a one-line notice shows the result of what you just did: green for success, yellow for a warning, red for a failure. Successes and warnings fade after a moment; failures stay until you close them. Click the text to jump to the monitoring tab, where the full log line is. This way you see results from other tabs too.

## Language

The **한국어 / English** switch at the bottom left changes the control panel's language. The screen redraws without restarting the server; if there are unsaved changes it asks first. This is separate from the client's display language.
