# Home

The first screen you see when the control panel opens. This is where you start and stop the server, check how it is doing and see what to do next. The server log is not on Home. If you need the detailed log, see [Logs & diagnostics](logs.md).

![Home](../images/server/monitoring.png)

## Finding your way around the control panel

The menu on the left is grouped by what you want to do. Each tab name links to its page in this manual.

| Group | Tabs | What they are for |
|---|---|---|
| (top) | Home | Starting and stopping the server, its current state, first-time setup |
| Character | [Character](character.md) · [Memory](memory.md) | Who the character is and what it remembers about you |
| Chat | [Chat model](llm.md) · [Voice & listening](tts-filter-rag.md) | Where and with which model conversations run, the voice and speech recognition |
| Manage | [Downloads](library.md) · [Devices](devices.md) · [Data, Updates, About](maintenance.md) | Getting files, connections from other devices, backups, new versions |
| Advanced | [Logs & diagnostics](logs.md) | Only visible while 'Show advanced' is on |

The buttons at the bottom left are the same on every tab. They are described under [Things you use on every tab](#things-you-use-on-every-tab).

## First-time setup

On first use, a 'First-time setup' card sits at the top of Home. It lists what to do before you can start the server, from the top down.

![First-time setup card](../images/server/server-home-setup.png)

| Step | What to do |
|---|---|
| ① Download the required files | Shows how many are downloaded and what is missing. Click [Go to Downloads], then [Download all] on the Downloads tab. It counts only what your current settings need (not the 'optional' item or the files for features that are off) |
| ② Choose a chat model | Download a chat model on the Downloads tab, then choose it on the Chat model tab and click [Apply settings]. While no chat model is downloaded, the button reads [Go download a chat model] and takes you straight to 'Qwen3.8 27B' on the Downloads tab |
| ③ Set up your character | A new install already has the default character Hiyori, so this is done from the start. To change it, edit the Character name and Character concept on the Character tab, then click [Apply settings] |
| ④ Turn on the voice | Optional. Turn the voice on in the Voice & listening tab and click [Apply settings], and the character speaks out loud |
| ⑤ Start the server | Once steps 1 and 2 are done, the [Start] button on this line becomes available |
| ⑥ Open the character app | On this computer, run OpenMascotAI. On another computer, allow access on the Devices tab. The step is done once any character app connects |

Each step has a button that takes you to the right tab ([Go to Downloads], [Go to Chat model] and so on), and a small label next to the name says where it stands. The button on ⑥ is [Set up other devices]. You only need it when the character app runs on another computer or device; on this computer, just run the character app.

| Label | Meaning |
|---|---|
| done | The step is finished |
| up next | Do this step now |
| waiting | Do this after the earlier steps |
| optional | You may skip it (④) |

- If no chat model can be downloaded yet, ② shows `You can add a model you downloaded yourself or use an external service` and a [See how ↗] link. It leads to [Chat model](llm.md#adding-a-model-yourself) in this manual.
- If a chat model is downloaded but not chosen yet, ② says `A chat model is downloaded - choose it on the Chat model tab and click [Apply settings]`.
- ① does not count all seven lines under Required files on the Downloads tab. It leaves out the chat engine marked 'optional' (NVIDIA only) and the files used only by a voice or speech recognition that is turned off (the voice engine and audio converter; the speech recognition model and the my-voice recognition model). Once you turn the feature on and click [Apply settings], they are counted again.
- If conversations are set to run on an external service (API), ① counts only the files that mode needs (`only what the external service needs`) and ② checks that a service, API key and model are set.
- The character concept in ③ can only be created on this computer while the server is off, so it is easiest to do it before starting the server.

While anything in ① to ③ is missing, the card stays at the top of Home. Once the five steps other than ④ are done, it folds away by itself. You can close it early with [Close] at the top right, and the 'Show first-time setup again' link at the bottom of Home opens it again at any time. Even if you closed it, it comes back the next time you open the control panel while anything in ① to ③ is missing. If ① to ③ are already done, it does not come back by itself even with ⑤ or ⑥ left, so press 'Show first-time setup again' to see it.

When everything is done and the card has folded away but the voice or speech recognition is still off, a line such as `First-time setup is done. Voice and speech recognition are still off - to have your character speak out loud and understand what you say, turn them on on the Voice & listening tab and click [Apply settings]` appears at the bottom of Home with a [Go to Voice & listening] button. It shows only right after you finish and is gone once the page reloads.

If you click [Start] before everything is ready, a 'Start the server even though it isn't ready?' dialog first tells you what is missing. [Start anyway] starts it as it is. If it then fails to start, Home shows why and what to do.

## Status card

One sentence and the coloured dot in front of it say how the server is doing.

| Dot | Sentence | What to do |
|---|---|---|
| Grey | `The server is off` | Click [Start] |
| Yellow | `Starting… loading the chat model (usually under a minute)` | Wait. It is also yellow while the voice and speech recognition get ready |
| Green | `Ready - you can talk to your character` | Talk to the character in the character app |
| Red | `The server couldn't start` · `The server stopped because of a problem` | Read the 'Something went wrong' card right below |
| Red | `The server is on, but something isn't working` | Look for 'problem' in the parts row below |

The button on the right changes with the state.

| Button | When |
|---|---|
| [Start] | The server is off. Starts it |
| [Stop] | The server is on or starting. Stops it |
| [Restart] | Only shown while the server is on. Stops and starts it again |
| [Try again] | Shown after the server failed to start |

The parts row under the sentence shows each part of the server in plain words.

| Part | State words |
|---|---|
| Chat model · Voice · Speech recognition | off · starting · ready · problem · disabled |
| Character app | none connected · connected · N connected |

If you turned the voice or speech recognition off, it says `disabled`. That is not a problem.

The info line below shows the model in use and where it runs, for example `Chat model: (folder name) · Character style (LoRA): (name) · Runs on: this computer`. With an external service it says `Runs on: external service (service name)`.

- **Connected character apps** — lists the character apps connected to the server by the computer name each one sends. An app on this computer gets `(this computer)` after its name, and devices that send no name show as `This computer`, `Glasses` or their address. Hover over a name to see the device type and how long ago it connected (and the address for other devices). The line is hidden while nothing is connected.
- **Graphics memory** — each graphics card gets a line such as `5.2 / 24.0 GB used` and a bar. Integrated graphics get `(integrated)` after the name. Comparing before and after you start the chat model shows how much it really uses.
- **External service cost** — shown only while conversations run on an external service. With prices entered it reads `External service cost: $… today · $… this month`, otherwise `External service use: N calls today · N this month`. Where to enter prices is in [Chat model - external service](api-mode.md#usage-and-cost).

When conversations run on an external service and the chat model shows `problem`, a reason line with [Go to Chat model] appears under the parts row.

| Reason | What to do |
|---|---|
| `No API key is saved` | Enter the key on the Chat model tab and press [Apply settings] |
| `The API key was rejected` | Enter the key again on the Chat model tab and press [Apply settings] |
| `The service address is empty` | Enter the address on the Chat model tab and press [Apply settings] |
| `Couldn't connect to the external service` | Check your internet connection and the settings on the Chat model tab |

## When something goes wrong

If the server fails to start or stops along the way, a 'Something went wrong' card appears right under the status card.

![Something went wrong card](../images/server/server-home-problem.png)

- The first line is the cause and the second line is what to do.
- A button takes you to the place to fix it. [Go to Chat model], for example, opens that tab at the right field. If the fix is an advanced field, the button reads like `Go to Chat model (turns on 'Show advanced')` and turns 'Show advanced' on as well. If the fix is in this manual, an [Open the manual ↗] link appears instead.
- Open '▸ Details' at the bottom for the technical note and the server log lines behind it. They are useful to include when asking for help.
- [Close] hides the card until a new problem comes up. Starting the server again or clicking [Stop] also clears it.

Common causes and fixes are collected in [Troubleshooting](../troubleshooting.md#the-server-will-not-start).

## Copy diagnostics

When asking for help, click [Copy diagnostics] on the 'Something went wrong' card and paste the result. It copies the version, OS, graphics cards, server state, the current problem, required files, data status, port conflicts and recent diagnosis lines in one go. API keys and conversation text are not included, and the user-folder name in paths (`C:\Users\<name>`, `/home/<name>`) is replaced with `<user>`.

When there is no problem card, turn on 'Show advanced' and use the same two buttons on the 'Diagnostics' card of the [Logs & diagnostics](logs.md) tab.

## Save diagnostics bundle

When copied text is not enough, for example when you need to show why the server will not start, click [Save diagnostics bundle] next to it. It saves what a support request needs as one zip file (`openmascotai-diagnostics-<date>-<time>.zip`). Before saving, a 'Diagnostics bundle preview' window shows what goes into the bundle, file by file, with masked spots highlighted in yellow. Nothing is saved until you click [Save] in that window.

![Diagnostics bundle preview window](../images/server/server-diag-bundle.png)

| File | What it holds |
|---|---|
| README.txt | What is included and what is left out |
| system.json | Version, OS, graphics cards, chat engine type and installed builds, service states, data status, port conflicts |
| settings.json | Every setting, with personal details and secrets masked |
| essential_files.json | Required-file check results |
| diagnosis.txt | Recent diagnosis lines |
| panel_log_tail.txt | The last 300 lines of the server log |
| server_log_tail.txt | Only when the diagnostic log file is on: its last 300 lines |

The values of API keys and the access code, chat history and memories, the chat model log, reference voice files and the data file are not included. Conversation text in the logs becomes `<대화 가림>`, personal settings such as names, birthday and concept become `<설정됨>`, secret-looking text becomes `<비밀값>` and the user-folder name in paths becomes `<사용자>`. The full list is in [Privacy and network](../privacy.md). Open the file once and check it before sending.

Save right after viewing the preview. New log lines may be added in between, and they are masked by the same rules.

## When the data file has a problem

If the data file (the file holding your conversations, memories and settings) is damaged or the settings cannot be read, a red 'There's a problem with the data file' card appears at the top of Home. Click [Go to Data], then choose a backup file with [Restore from backup] to roll back. The daily automatic backups are in the `data/backups` folder inside the server folder. See [Data, Updates, About](maintenance.md#backup) for details.

## Auto start

The two boxes on the 'Auto start' card (formerly 'How it starts') near the bottom of Home make the server and the control panel start by themselves. Both are off at first and are saved as soon as you click them (the `Saves instantly` badge next to the title). You do not need to press [Apply settings].

![Auto start card](../images/server/server-home-start.png)

| Box | What it does |
|---|---|
| Start the server with the control panel | When the control panel opens, starts the server too if the required files and chat model are ready. If something is missing it does not start; check what is missing on Home and click [Start] |
| Open the control panel when I sign in to Windows | Registers the control panel as a Windows startup program. Turning it off removes the entry |

With both on, signing in to the computer is enough to bring the server up. The character app starts separately. As the note under the card says, turn on 'Start with Windows' on the 'General' tab of the character app settings to open it when you sign in to Windows.

At sign-in the control panel runs with the windowless Python (pythonw.exe), so only the panel window appears. On the rare install where the Python folder has no pythonw.exe, it is registered with python.exe instead, a black console window appears too, and closing that window also closes the control panel.

If you signed in and the control panel did not appear, open `data/logs/panel-launch.log` in the server folder. A start-up failure that never reaches the screen because there is no console (for example, no free port) is recorded there with its time and reason.

The startup entry records the folder the control panel is in now. If you moved the server folder or an update changed how it starts, `The registered launch command differs from this install` appears. Click [Register again] next to it to fix the entry.

## Things you use on every tab

The group at the bottom left is visible on every tab and stays docked at the bottom even in a short window. From the top:

### Open manual for this tab

'Open manual for this tab ↗' opens this manual's page for the current tab in a new window. The About tab has its own 'Manual' link instead.

### Show advanced

The control panel has two layers. At first only what you need is shown. Turning on 'Show advanced' reveals the fine-tuning fields, advanced cards and the 'Logs & diagnostics' tab. Only what is visible changes; no setting changes. It is saved as soon as you click it (`Saves instantly`) and stays as you left it the next time you open the control panel.

While it is off, if any advanced field on a tab differs from its starting value, a line such as `Changed in advanced settings: 2 (Chat length, Creativity)` with a [Show] button appears at the bottom of that tab. [Show] turns 'Show advanced' on and takes you to the field. Advanced field labels carry the same plain name in brackets, for example `Context (Chat length)`.

### Language

'한국어 / English' switches the control panel language. The server is not restarted; only the page reloads. If you have unapplied changes or unsaved input, it first asks whether to drop them ('Change the language?' - [Change language]). This is separate from the character app's display language.

### Result notice

Just above [Apply settings] a one-line notice shows the result of what you just did: green for success, yellow for a warning, red for a failure. Successes and warnings fade after a while; failures stay until you click the close button (X) on the right. With 'Show advanced' on, clicking the text takes you to the Logs & diagnostics tab with the detailed lines.

### Apply settings

The control panel has one rule: **after changing settings, save them with [Apply settings].** You can change several tabs and press it once at the end.

| Second line on the button | Meaning |
|---|---|
| Pending changes (restart) | Saving restarts the running server |
| Pending changes (no restart) | Saved without restarting the server |
| Pending changes | The server is off. The saved settings take effect when it next starts |

- When nothing has changed, [Apply settings] cannot be pressed. To restart just the server, click [Restart] on Home.
- Tabs with changes get a dot (•) after their name. Hover over the button to see which tabs changed.
- If a change needs a restart, a 'Save the settings and restart the server?' dialog comes first. [Save and restart] cuts off conversations and speech in progress, and reloading the chat model takes tens of seconds.
- If the need for a restart only turns out after saving, it asks 'Restart the server now?'. If you chose [Later], click [Restart] on Home when it suits you.
- Fields only the control panel uses, such as 'Concept material' on the Character tab and 'Pricing (optional)' for external services, carry a `No restart` badge. Changing only those does not restart the server.
- If a number field holds a value outside its allowed range, nothing is saved and you are taken to that field with the reason. If it is an advanced field, you are asked whether to turn on 'Show advanced' and go there.
- If the data file cannot be written, you get `Couldn't save the settings: Couldn't write to the data file - click [Apply settings] again in a moment. If it keeps happening, check that there is free disk space`. The settings stay as they were and the server is not restarted.

Apart from [Apply settings], fields saved the moment you click them carry a `Saves instantly` badge: 'Show advanced', the two boxes in 'Auto start' on Home, 'Diagnostic log file' on the Logs & diagnostics tab and the two 'Automatic backup' fields on the Data tab. Buttons that act right away, such as creating or turning off the access code, backups, deletions and downloads, do exactly what their names say.

### Unsaved input

The text in 'Notes to remember' on the Memory tab, a memory you are editing in the memory list and a profile name you are typing on the Character tab are not settings but input saved by their own [Save] buttons. While such input is unsaved, that tab also gets a dot (•). Hover over the dot to see whether it means unapplied changes or unsaved input.

If you try to leave that tab, it asks 'Leave the unsaved input and go to another tab?'. What you typed stays on that tab when you switch, but it is lost if the page reloads or the program closes.

### Discard changes

Shown under [Apply settings] only while there are unapplied changes. In 'Discard the unapplied changes?', [Discard changes] goes back to the last saved settings. Discarded changes cannot be recovered.

### Quit

Closes the server and the control panel together. The button has a red outline and no fill. If the server is on, a download is running, a merged model or a concept is being made, or there are unapplied changes or unsaved input, the 'Quit the program?' dialog lists what will be cut off or lost and asks first. Closing the window with the X at the top right asks in the same cases.

### Confirmation dialogs

Anything hard to undo, such as deleting, overwriting or restarting, is confirmed first by a dialog inside the control panel. The title says what you are about to do, the body says what changes or is deleted and whether it can be undone, and the buttons are [Cancel] and the action itself. Actions that cannot be undone have a red button. Pressing Esc or clicking outside the dialog cancels. Big ones, such as deleting all chat history, ask twice.

### When the connection drops

If `Lost the connection to the control panel - reconnecting...` appears at the top of the screen, the control panel window has briefly lost touch with the control panel program. It reconnects by itself. If it keeps happening, close the control panel with [Quit] and open it again.
