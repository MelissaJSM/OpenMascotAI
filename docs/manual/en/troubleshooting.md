# Troubleshooting

Start from the symptom. Each entry lists the common causes first.

## The character does not answer

By far the most common cause is that the server is not running.

1. In the control panel's **Monitoring** tab, check the status lights are green. If red, press **Start**
2. In the client settings window's **Server** tab, check that **Server status** reads `OK`
3. Check the server IP and port. On the same machine they are `localhost` and `3545`
4. If the server is on another computer, check that **Allow other devices** is on in that computer's control panel, that 3545 and 3546 are open in its firewall ([Opening the firewall](firewall.md)), and, if the server has an access token turned on, that the client's Server tab has the same value under **Access token**
5. Hover over the server status light at the bottom of the screen to see the current state. `Server: access token rejected` points at the token; `Server: disconnected` means going through steps 1 to 4 again

If answers start and then break off, look at the **LLM log** in the Monitoring tab. When a conversation gets long enough to fill the context, the oldest turns are trimmed automatically so you can keep going.

## The server will not start

In the System log of the **Monitoring** tab, find the line that starts with `[진단] 원인:` (diagnosis: cause). The `[진단] 해결:` (diagnosis: fix) line below it tells you what to do.

| What the cause line says | What to do |
|---|---|
| `[필수 파일]` missing or suspected corrupt (`누락` / `손상 의심`) | Download that item in the Library tab |
| `mmproj GGUF not found` | Pick the model again in the LLM tab. If you added the model yourself, check it has an mmproj file |
| `LoRA file not found` | Set LoRA to `(None)` or download it again |
| `Couldn't prepare the llama-server binary` | Download llama.cpp again in the Library tab |
| `CUDA binary isn't installed` | Set Backend back to **Auto**, or download CUDA |
| `CUDA works with NVIDIA GPUs only` | Set Backend to **Auto** or **Vulkan** |
| `파이썬 패키지 누락` (a Python package is missing) | If TTS is on, install the [voice engine packages](getting-started/install-server.md). Otherwise run `python -m pip install -r requirements.txt` again in the server folder |
| `포트 충돌` (port conflict) | Another program is using a server port. The control panel does not close other programs; it shows that program's name and PID under **Recent diagnosis** in the Monitoring tab. Close it and start again |
| `포트 예약 충돌` (port reservation conflict) | Windows has reserved that port. Check the reserved ranges with `netsh interface ipv4 show excludedportrange protocol=tcp`; if a server port is inside one, restart the PC and try again |
| `llama.cpp 빌드가 서버가 넘긴 옵션을 모릅니다` (the llama.cpp build does not know an option) | Download llama.cpp again in the Library tab, or update the server |
| `A concept is being created` | Wait for the concept creation in the Character tab to finish, then try again |
| Memory related error, or it dies while loading | See [Fitting into VRAM](tuning/vram.md) |

In Auto mode, if CUDA fails it retries once with Vulkan. If you see `CUDA 기동 실패 — Vulkan으로 재시도합니다` (CUDA failed to start, retrying with Vulkan) and the light ends up green, that is normal.

Yellow warnings are usually harmless. New llama.cpp version notices and failed update checks can be ignored.

If you cannot close the program using the port, you can move the server's ports. There is no field for it on screen, so double-click the `main_server_port` (default 3545) and `audio_server_port` (default 3546) cells of the `serverSettings` table in the **DB browser** on the DB tab. The client looks for the voice file port one above the main port, so keep the two consecutive (for example 4545 and 4546). After changing them, close the control panel with **Quit**, run it again and start the server. The main port changes only when the control panel restarts (restarting just the server changes only the voice file port, and the two no longer match). Change the port in the client's Server tab to the same main port as well. The internal ports are the `llama_port` (3982), `asr_port` (3983) and `tts_port` (4595) cells.

## Apply settings is refused

`Couldn't save settings` is followed by the reason.

| Reason | What to do |
|---|---|
| `model ID is empty` | You are in API mode. In the LLM tab, run Test connection and then choose a model |
| `needs a base_url` | The Custom preset needs an address |
| `http:// addresses only work on this PC or your local network` | Enter an outside service's address with `https://`. For a server on your home network, enter its IP address instead of a name |
| `base_url can only point at ...` | That is not the chosen service's address. To use another address, switch the service to **Custom** |
| `Reference voice [...]: Only .wav files are supported` | Change the reference voice in the Voice/Emotion/Search tab to a `.wav` |
| `Reference voice [...]: File not found` | The file has moved. Find it again or press **Reset** |

## No models to choose from

If the Model dropdown in the LLM tab is empty, check the folder layout.

```
Models/
  LLM/
    model-name/
      model.gguf
      mmproj-....gguf
```

A `.gguf` file directly under `Models/LLM` will not be found. **It must be wrapped in a folder.** If it is still missing after that, press **Refresh**.

## It says memory is insufficient

Most likely **Estimated VRAM** in the LLM tab is close to or over your capacity. [Fitting into VRAM](tuning/vram.md) lists what to cut and in what order.

In a hurry, halve the context first. It is the fastest win. If it fails even though the estimate shows room, another program (a game, or hardware acceleration in a browser) is using the memory. Look at GPU usage in the Monitoring tab before starting the server.

## The server dies after switching to tensor parallel

If `LLM server exited abnormally (exit code=3221226505)` appears after setting the split mode in the LLM tab's Advanced settings to **Tensor parallel**, llama.cpp hit an internal assertion and stopped. The line that caused it is in the **LLM** log on the Monitoring tab as `GGML_ASSERT(...) failed`, and the `[Diagnosis]` lines interpret it.

1. If that line mentions `ggml-backend-meta.cpp` and `GGML_BACKEND_SPLIT_AXIS_UNKNOWN`, tensor parallel could not handle the LoRA file. In the LLM tab, under Model, press **Build merged model** and start again (see "Merged model for tensor parallel" in Server → LLM settings). From this version on, the server refuses to start without the merged model and says so in a `[Diagnosis]`.
2. If it dies on the same line even with the merged model, llama.cpp cannot yet run that model and option combination in tensor parallel. Switch the split mode back to **Layer split**.
3. If the line starts with `CUDA error:`, check the graphics driver and free memory; if it keeps happening, switch to layer split or Vulkan.

## The same graphics card is listed twice

If the GPU pickers (LLM, voice, emotion and speech-recognition tabs) and the Monitoring tab show one card as two entries, two graphics driver packages are installed and each is registered with Vulkan. Every package enumerates all cards again, so each card shows up twice. It happens after a fresh Windows install where the driver was installed twice (Windows Update put one in first, then you installed over it), or when you have several cards and Windows Update picked a different package for each. You do not actually have two cards.

The server drops the later entry it has confirmed to be the same card and shows it once. When it does, a yellow line containing `같은 장치입니다` (same device) appears in the System log of the Monitoring tab. You can leave it like that; if you want to clean it up, follow these steps.

1. Run `vulkaninfo --summary` in a command prompt. If the same card appears as both `GPU0` and `GPU1` with the same `deviceUUID`, this is the case. A reboot does not change it
2. Type `set VK_LOADER_DEBUG=driver` in the same window and run `vulkaninfo --summary` again. The `Found ICD manifest file` lines show the two registration paths
3. If both paths are different driver folders under `DriverStore\FileRepository`, two packages are installed. If the two folders hold different driver versions, an old install is left behind: reinstall the graphics driver with the **clean install** option (NVIDIA installer: Custom → Perform a clean installation). If the versions are the same, your cards differ in model or vendor and the installer picked a different setup file (INF) for each, so a reinstall gives the same result. Leave it. The server filters it
4. If one path is an old registration under `HKEY_LOCAL_MACHINE\SOFTWARE\Khronos\Vulkan\Drivers` in the registry, delete the value with that path as its name and restart the control panel

## No sound

1. In the control panel's **Voice/Emotion/Search** tab, check **Use TTS** is not `No`. **On a fresh install it is `No`**
2. Did you press Apply settings so the server restarted. Is the TTS light in the Monitoring tab green
3. In the client settings window's **Sound** tab, check the output device. Confirm with **Sound test**
4. Check the selected device is not showing `(disconnected)`
5. Is **Quiet mode** on in the tray menu? While it is on, replies come as text only

The very first voice can be unusually slow. Speech synthesis takes a few seconds to load the first time. If TTS is in CPU mode, every sentence taking a few seconds is normal.

## The microphone is ignored

1. Is **Microphone** on in the tray menu
2. Is the right microphone device selected in the client's **Sound** tab
3. Is it set to `Yes` in the control panel's **Speech recognition** tab. **On a fresh install it is `No`**
4. If you enrolled your voice in the client's **Voice** tab, is the strictness too high

With an enrolled voice, other people are ignored on purpose. If your own voice gets no reaction, press **Auto-calibrate**. You need this after changing microphone or room.

Voice input understands Korean only. Speech in another language is ignored without any reaction. For English conversation, type in the input box.

If it hears you but the character receives garbled text instead of answering, speech recognition got it wrong. Move the microphone closer or try the 1.7B model.

## The character went off-screen

Use **Bring to center** in the tray menu. This happens after unplugging a monitor or changing resolution.

The character is also invisible when **Show mascot** is unchecked. Check both.

## There is no tray icon

If the tray registration fails, the program stays on the taskbar. You can still open the menu by right-clicking the character, but the character cannot be hidden then, because there would be no tray menu to bring it back. Restarting usually brings the tray icon back.

Windows may also have collapsed the notification area. Click the arrow on the taskbar to expand it.

## The control panel opens in a browser instead of a window

This happens when the computer has no WebView2 Runtime. The control panel still works, but closing the browser tab does not stop it, so press **Quit** when you are done. For the dedicated window, install the Microsoft Edge WebView2 Runtime and run it again.

## A warning appears when the client starts

The **Windows protected your PC** window appears because the program is not code-signed. Press **More info**, then **Run anyway**.

## Clicks on the character do nothing

Clicks anywhere without the character or a window pass through to the desktop, which is normal. If the character itself does not react when clicked, check whether the lock screen is up or a settings window is open.

## I forgot my password

If you never changed it, the password is `3545`.

If you forgot a password you set, press **Forgot your password?** on the lock screen, then **Reset**. The client settings go back to their initial state, the lock is removed and the program starts again from the opening screen. The password returns to `3545` as well. The display language and the currently selected character stay; the rest of the client settings, such as the server address, graphics and voice, and Jarvis's "don't ask again" list are cleared.

**Conversations and memories live on the server and are not affected.**

## The character speaks oddly

| Symptom | Where to look |
|---|---|
| Stiff and secretarial | Add it to Taboos in the server Character tab and generate again. Is LoRA off in the LLM tab |
| Repeats itself | LLM tab — set Repetition Penalty to about 1.1 |
| Says nonsense | LLM tab — set Temperature to about 0.6 |
| Calls me the wrong thing | User name and how to address you in the server Character tab. Did you press Apply settings |
| Does not remember earlier things | Is long-term memory on in the server Memory tab. Write important things into Notes yourself |

## Jarvis does not follow instructions

1. Is **Jarvis Mode** on in the tray menu
2. Is that category of tool enabled in the settings window's **Jarvis** tab
3. Is there a Jarvis warning under the **Context** field in the LLM tab? There is none at the default 13312
4. Is there a confirmation window you missed. Risky tools only run once approved

Long conversations make tool use unreliable, especially with a short context. In API mode, small models are weak at tool calls, so try one size up.

## RealTalk is quiet

1. Is **RealTalk** on in the tray menu
2. Is **Talk frequency** in the settings window's **Other** tab set to `Silent`
3. Is it during do-not-disturb hours, is a do-not-disturb program in front, or is **Quiet for 30 min** / **Quiet for 1 hour** running from the tray? Hover over the RealTalk status light to see why
4. A screen that has barely changed is not sent to the model, and a window that keeps changing, like a video or a game, is looked at only once every 120 seconds. The character decides whether to speak, so it can stay quiet even after looking
5. In API mode, has the RealTalk cost guard tripped in the Monitoring tab

## If none of this helps

Including the following makes the cause much easier to find.

- The text from **Copy diagnostics**, or the zip from **Save diagnostics bundle**, in the control panel's **Monitoring** tab. API keys and conversation text are masked ([Privacy and network](privacy.md))
- The System log and LLM log from the same tab (copied out). The LLM log contains your conversation, so check it before sending
- What you were trying to do when it happened, and since when
- The server and client versions (each shown in its Update tab)
- The graphics card name and memory (shown under GPU usage in the Monitoring tab)

Contact details are in the **About Me** tab of the control panel.
