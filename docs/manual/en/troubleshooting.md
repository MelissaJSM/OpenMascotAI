# Troubleshooting

Start from the symptom. Each entry lists the common causes first.

## The character does not answer

By far the most common cause is that the server is not running. If the start screen showed a cause and what to do when you started the character app, follow that first ([Start screen](client/guide.md#start-screen)).

1. Check that the status card on the control panel's **Home** says `Ready`. If it says `The server is off`, click [Start]; if the sentence is red, follow the 'Something went wrong' card below it
2. On the 'Server connection' tab of the character app's settings window, check that 'Server status' starts with `Connected`
3. Check 'Server address'. On the same machine, leave it empty. The port is `3545`; if you changed it, enter it under 'Port' on the same tab
4. If the server is on another computer, check that 'Allow other devices' is turned on in the **Devices** tab of that computer's control panel, that 3545 and 3546 are open in its firewall ([Opening the firewall](firewall.md)), and, if the server has an access code turned on, that the character app's 'Server connection' tab has that code under 'Access code'
5. Hover over the server status light at the bottom of the screen to see the current state. `Server: the access code is wrong` points at the access code; if it starts with `Server: disconnected`, read the reason after the dash and go through steps 1 to 4 again

If the bubble shows `Couldn't make a reply:` and a reason, the server failed while making the reply. The reason says in plain words what happened and what to do (the original error is kept in the server log on the control panel's Logs & diagnostics tab).

| Reason in the bubble | What to do |
|---|---|
| The external service's usage limit was reached | Try again in a moment; if it keeps happening, check the balance and usage limits of your service account |
| The external service couldn't find the chosen model | Choose the model again on the control panel's Chat model tab and press [Apply settings] |
| Couldn't connect to the external service | Check the internet connection and try again |
| The external service didn't answer in time · The chat model didn't answer in time | Send it again in a moment |
| Couldn't reach the external service | Try again in a moment |
| Couldn't connect to the chat engine | Click [Restart] on the control panel's Home |
| The chat engine couldn't handle the request · Something went wrong on the server | Send it again; if it keeps happening, click [Restart] on the control panel's Home |

If answers start and then break off, turn on 'Show advanced' in the control panel and look at the 'Chat model log' on the Logs & diagnostics tab. When a conversation gets long enough to fill the context, the oldest turns are trimmed automatically so you can keep going.

## The server will not start

On the control panel's **Home**, the 'Something went wrong' card right under the status card gives the cause (first line) and what to do (second line). The button on the card (such as [Go to Chat model]) takes you to the place to fix it; when the fix is an advanced field, the button turns 'Show advanced' on too. The technical original is under the card's '▸ Details'.

![Something went wrong card](images/server/server-home-problem.png)

| Cause shown on the card | What to do |
|---|---|
| A required file is missing | Download what is missing under Required files on the Downloads tab. If everything is there, open '▸ Details' to see which file it is |
| Files the chosen chat model needs are missing | Choose the chat model and character style (LoRA) again on the Chat model tab, press [Apply settings] and start the server again. For a model you added yourself, check that the folder has the picture file (mmproj) |
| The chat model file could not be loaded | Choose the model again on the Chat model tab and press [Apply settings]. If the file is damaged, download it again on the Downloads tab |
| Not enough graphics memory | Choose a smaller chat model or switch to an external service (API). See [Fitting into VRAM](tuning/vram.md) |
| The chat engine could not be prepared | Download the chat engine again on the Downloads tab. If you already have it, turn on 'Show advanced', set the Backend under 'Graphics card details' on the Chat model tab to 'Auto' and press [Apply settings] |
| The chat engine did not recognize a setting the server passed to it | Download the chat engine again on the Downloads tab, or update the server |
| Some files of the chat engine (NVIDIA only) are missing | Download the chat engine (NVIDIA only) again on the Downloads tab |
| The NVIDIA graphics driver is older than the chat engine needs | Update the graphics driver and start the server again. If you can't right now, change the Backend under 'Graphics card details' and press [Apply settings] |
| The chat engine could not get the graphics card ready | Update the graphics driver and start the server again. If it keeps happening, check which cards are ticked 'Use' under 'Graphics card details' |
| A component the voice engine needs is not installed | Install the [voice engine packages](getting-started/install-server.md#install-the-voice-engine-packages), then start the server again |
| A component the server needs is not installed | Run `python -m pip install -r requirements.txt` again in the server folder, then start the server again |
| The speech recognition model file is missing | Download the speech recognition model under Required files on the Downloads tab. If you chose the accurate model, get it under 'Speech recognition details' on the Voice & listening tab; if you do not use speech recognition, turn it off |
| The engine used for speech recognition could not be prepared | Download the chat engine on the Downloads tab (speech recognition runs on it too). If you don't use speech recognition, turn it off on the Voice & listening tab |
| One of the server programs could not be started | Download the required files again on the Downloads tab, then start the server again. Antivirus software may also have blocked it |
| Another program (name) is already using a network channel (port) the server needs | Close that program and start the server again. The control panel does not close other programs for you. If you cannot close it, see [Moving the ports](#moving-the-ports) below |
| Windows has reserved a network channel (port) the server needs | Restart the PC and start the server again. If it keeps happening, see [Moving the ports](#moving-the-ports) below |
| The server could not free a network channel (port) it needs | Restart the PC and start the server again |
| To use a character style (LoRA) with several graphics cards computing together (tensor parallel), you need a merged model | See [The server dies after switching to tensor parallel](#the-server-dies-after-switching-to-tensor-parallel) below |
| The cause could not be found automatically | Start the server again. If it keeps happening, use [Save diagnostics bundle] and contact us |

If [Start] shows `A concept is being created - try again when it's done`, wait for concept creation on the Character tab to finish, then click it again.

With the Backend on Auto, if CUDA fails to start it retries once with Vulkan. If the server log on the Logs & diagnostics tab shows `CUDA 기동 실패 — Vulkan으로 재시도합니다` (CUDA failed to start, retrying with Vulkan) and Home ends up at `Ready`, that is normal.

Yellow warnings in the server log are usually harmless. New chat engine version notices and failed update checks can be left alone.

If the program behind the voice or speech recognition stops after the server is up, the server is not taken down; only that program is started again by itself (up to twice per server start). Until it is back only that feature pauses, and text chat keeps working. If it stops a third time, the server stops as before and the 'Something went wrong' card appears.

### Moving the ports

If you cannot close the program using the port, you can move the server's ports. There is no field for it on screen, so you edit the data table directly.

1. Make a backup with [Create a backup file now] first
2. Turn on 'Show advanced' and, in 'Developer tools - edit data tables directly' on the Data tab, double-click the `main_server_port` (starting value 3545) and `audio_server_port` (starting value 3546) cells of the `serverSettings` table
3. The character app looks for the voice file port one above the main port, so keep the two consecutive (for example 4545 and 4546)
4. After changing them, close the control panel with [Quit], run it again and start the server. The main port changes only when the control panel restarts (restarting just the server changes only the voice file port, and the two no longer match)
5. Change 'Port' on the character app's 'Server connection' tab to the same main port as well

The internal ports are the `llama_port` (3982), `asr_port` (3983) and `tts_port` (4595) cells.

## Apply settings is refused

The result notice at the bottom left shows `Couldn't save the settings:` or `Settings were not applied -` followed by the reason. If a field needs fixing, you are taken to it.

| Reason | What to do |
|---|---|
| `Click [Check connection], then choose a model for the external service` | On the external service screen of the Chat model tab, click [Check connection], choose a 'Model' and press [Apply settings] again |
| `API settings: the Custom preset needs a base_url` | The 'Custom' service needs the 'Address' field filled in |
| `API settings: http:// addresses only work on this PC or your local network` | Enter an outside service's address with `https://`. For a server on your home network, enter its IP address instead of a name |
| `API settings: the … base_url can only point at …` | That is not the chosen service's address. To use another address, switch the service to 'Custom' |
| A voice file reason such as `'Happy' voice file: Not a wav file` | The same reason appears under that row of '▸ Change the character's voice' on the Voice & listening tab. Choose a wav file again or click [Reset to default] on that row |
| A number field name and its allowed range | Bring that field's value into range. If it is an advanced field, you are asked whether to turn on 'Show advanced' and go there |
| `Couldn't write to the data file - click [Apply settings] again in a moment. If it keeps happening, check that there is free disk space` | The settings were not changed and the server was not restarted. Press it again in a moment; if it keeps happening, check the free space on the drive with the server folder |

## No models to choose from

If the 'Chat model' list on the Chat model tab is empty, check the folder layout. [Open model folder] opens the model folder.

```
Models/
  LLM/
    model-name/
      model.gguf
      mmproj-....gguf
```

A `.gguf` file directly under `Models/LLM` will not be found. **It must be wrapped in a folder.** If it is still missing after that, press [Refresh list].

## It says memory is insufficient

Most likely the graphics memory estimate on the Chat model tab says `may not be enough` or `likely won't start`. [Fitting into VRAM](tuning/vram.md) lists what to cut and in what order.

In a hurry, halve the context first. It is the fastest win. If it fails even though the estimate shows room, another program (a game, or hardware acceleration in a browser) is using the memory. Look at 'Graphics memory' on the Home status card before starting the server.

## The server dies after switching to tensor parallel

If the server stops after you set the split mode under 'Graphics card details' on the Chat model tab (shown with 'Show advanced' on) to **Tensor parallel**, the 'Something went wrong' card on Home shows `The chat engine stopped because of an internal error`, `The chat engine was shut down by an internal error`, or a cause saying tensor parallel could not handle it. The chat engine hit an internal assertion and stopped. The line behind it (`GGML_ASSERT(...) failed` and so on) is under the card's '▸ Details' and in the chat model log on the Logs & diagnostics tab.

1. If that line mentions `ggml-backend-meta.cpp` and `GGML_BACKEND_SPLIT_AXIS_UNKNOWN`, tensor parallel could not handle the character style (LoRA) file. Click [Build merged model] under 'Graphics card details' and start the server again once it is built ([Merged model](server/llm.md#merged-model)). Without a merged model the server does not start and says so on the 'Something went wrong' card first.
2. If it stops on the same line even with the merged model, the chat engine cannot yet run that model and option combination in tensor parallel. Switch the split mode back to **Layer split** and press [Apply settings].
3. If the line starts with `CUDA error:`, check the graphics driver and free memory; if it keeps happening, switch to layer split or Vulkan and press [Apply settings].

## The same graphics card is listed twice

If the graphics card pickers ('Graphics card details' on the Chat model tab, the advanced cards on the Voice & listening tab) and the Home and Logs & diagnostics tabs show one card as two entries, two graphics driver packages are installed and each is registered with Vulkan. Every package enumerates all cards again, so each card shows up twice. It happens after a fresh Windows install where the driver was installed twice (Windows Update put one in first, then you installed over it), or when you have several cards and Windows Update picked a different package for each. You do not actually have two cards.

The server drops the later entry it has confirmed to be the same card and shows it once. When it does, a yellow line containing `같은 장치입니다` (same device) appears in the server log on the Logs & diagnostics tab. You can leave it like that; if you want to clean it up, follow these steps.

1. Run `vulkaninfo --summary` in a command prompt. If the same card appears as both `GPU0` and `GPU1` with the same `deviceUUID`, this is the case. A reboot does not change it
2. Type `set VK_LOADER_DEBUG=driver` in the same window and run `vulkaninfo --summary` again. The `Found ICD manifest file` lines show the two registration paths
3. If both paths are different driver folders under `DriverStore\FileRepository`, two packages are installed. If the two folders hold different driver versions, an old install is left behind: reinstall the graphics driver with the **clean install** option (NVIDIA installer: Custom → Perform a clean installation). If the versions are the same, your cards differ in model or vendor and the installer picked a different setup file (INF) for each, so a reinstall gives the same result. Leave it. The server filters it
4. If one path is an old registration under `HKEY_LOCAL_MACHINE\SOFTWARE\Khronos\Vulkan\Drivers` in the registry, delete the value with that path as its name and restart the control panel

## No sound

1. On the control panel's **Voice & listening** tab, check that 'Use voice' is `Yes`. **On a fresh install it is `No`**
2. Did you press [Apply settings] so the server restarted? Does 'Voice' in the Home parts row say `ready`?
3. On the 'Sound & mic' tab of the character app's settings window, check 'Output device'. Confirm with [Play] under 'Sound test'
4. Check the selected device is not showing `(disconnected)`
5. Is 'Mute voice' on in the tray menu? While it is on, replies come as text only

The very first voice can be unusually slow. The voice takes a few seconds to get ready the first time. If 'Runs on' is the CPU, every sentence taking a few seconds is normal.

## The microphone is ignored

1. Is **Microphone** on in the tray menu
2. Is the right 'Microphone device' selected on the character app's 'Sound & mic' tab
3. Is 'Use speech recognition' on the 'Listening' card of the control panel's **Voice & listening** tab set to `Yes`? **On a fresh install it is `No`**
4. If you enrolled your voice on the character app's 'Sound & mic' tab, is 'Strictness' too high

With an enrolled voice, other people are ignored on purpose. If your own voice gets no reaction, press [Calibrate] under 'Auto-calibrate'. You need this after changing microphone or room.

Voice input understands Korean only. Speech in another language is ignored without any reaction. For English conversation, type in the input box.

If it hears you but the character receives garbled text instead of answering, speech recognition got it wrong. Move the microphone closer or try the [accurate model](server/asr.md#with-show-advanced-on).

## The character went off-screen

Use **Bring to center** in the tray menu. This happens after unplugging a monitor or changing resolution.

The character is also invisible when 'Show character' in the tray menu is unchecked. Check both.

## There is no tray icon

If the tray registration fails, the program stays on the taskbar. You can still open the menu by right-clicking the character, but the character cannot be hidden then, because there would be no tray menu to bring it back. Restarting usually brings the tray icon back.

Windows may also have collapsed the notification area. Click the arrow on the taskbar to expand it.

## The control panel opens in a browser instead of a window

This happens when the computer has no WebView2 Runtime. The control panel still works, but closing the browser tab does not stop it, so press [Quit] when you are done. For the dedicated window, install the Microsoft Edge WebView2 Runtime and run it again.

## A warning appears when the character app starts

The **Windows protected your PC** window appears because the program is not code-signed. Press **More info**, then **Run anyway**.

## Clicks on the character do nothing

Clicks anywhere without the character or a window pass through to the desktop, which is normal. If the character itself does not react when clicked, check whether the lock screen is up or a settings window is open.

## I forgot my password

If you never changed it, the password is `3545`.

If you forgot a password you set, press [Forgot your password?] on the lock screen, then [Reset]. The character app settings go back to their initial state, the lock is removed and the program starts again from the start screen. The password returns to `3545` as well. The display language and the currently selected character stay; the rest of the character app settings, such as the server address, graphics and sound & mic, and Jarvis's 'Don't ask again' list are cleared.

**Conversations and memories live on the server and are not affected.**

## The character speaks oddly

| Symptom | Where to look |
|---|---|
| Stiff and secretarial | Write it in 'Things to avoid' on the control panel's Character tab, create the concept again with [Create concept] and press [Apply settings]. Is the character style (LoRA) on the Chat model tab `None` |
| Repeats itself | 'Sampling' on the Chat model tab ('Show advanced') — set Repetition Penalty to about 1.1 |
| Says nonsense | 'Sampling' on the Chat model tab ('Show advanced') — set Temperature to about 0.6 |
| Calls me the wrong thing | 'My name' and 'Relationship / name for me' on the control panel's Character tab. Did you press [Apply settings] |
| Does not remember earlier things | Is 'Use memory' on the control panel's Memory tab `Yes`. Write important things into 'Notes to remember' yourself |

## Jarvis does not follow instructions

1. Is **Jarvis Mode** on in the tray menu
2. Is that category of tool enabled under 'Allowed tools' on the 'Jarvis' tab of the settings window ('Show advanced')
3. Is there a Jarvis warning under the Context field in 'Performance & memory' on the control panel's Chat model tab ('Show advanced')? There is none at the starting value 13312
4. Is there a confirmation window you missed. Risky tools only run once approved

Long conversations make tool use unreliable, especially with a short context. With an external service, small models are weak at tool calls, so try one size up.

## RealTalk is quiet

1. Is **RealTalk** on in the tray menu
2. Is 'Talk frequency' on the 'General' tab of the settings window set to `Silent`
3. Is it during do-not-disturb hours, is a do-not-disturb program in front, or is 'Pause talking first for 30 min' / 'Pause talking first for 1 hour' running from the tray? Hover over the RealTalk status light to see why
4. A screen that has barely changed is not sent to the model, and a window that keeps changing, like a video or a game, is looked at only once every 120 seconds. The character decides whether to speak, so it can stay quiet even after looking
5. With an external service, turn on 'Show advanced' in the control panel and check the line under the 'API usage' card on the Logs & diagnostics tab: has the RealTalk cost guard tripped?

## If none of this helps

Including the following makes the cause much easier to find.

- The text from [Copy diagnostics], or the zip from [Save diagnostics bundle], on the 'Something went wrong' card on the control panel's Home. Without a problem card, turn on 'Show advanced' and use the 'Diagnostics' card on the Logs & diagnostics tab. API keys and conversation text are masked ([Privacy and network](privacy.md))
- The server log and chat model log from the Logs & diagnostics tab (copied out). The chat model log contains your conversation, so check it before sending
- What you were trying to do when it happened, and since when
- The server and character app versions (each shown on its own update tab)
- The graphics card name and memory (shown under 'Graphics memory' on the Home status card)

Contact details are under 'Contact' on the **About** tab of the control panel.
