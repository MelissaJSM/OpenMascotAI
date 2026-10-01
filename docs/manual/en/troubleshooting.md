# Troubleshooting

Start from the symptom. Each entry lists the common causes first.

## The character does not answer

By far the most common cause is that the server is not running.

1. In the control panel's **Monitoring** tab, check the status lights are green. If red, press **Start**
2. In the client settings window's **Server** tab, check that **Server status** reads `OK`
3. Check the server IP and port. On the same machine they are `localhost` and `3545`
4. If the server is on another computer, check that 3545 and 3546 are open in that computer's firewall
5. The status lights at the bottom of the screen show the connection state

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
| `포트 충돌` (port conflict) | Another program is using the server port. Close it or reboot |
| `Concept generation is in progress` | Wait for the generation in the Character tab to finish |
| Memory related error, or it dies while loading | See [Fitting into VRAM](tuning/vram.md) |

In Auto mode, if CUDA fails it retries once with Vulkan. If you see `CUDA 기동 실패 — Vulkan으로 재시도합니다` (CUDA failed to start, retrying with Vulkan) and the light ends up green, that is normal.

Yellow warnings are usually harmless. New llama.cpp version notices and failed update checks can be ignored.

## Apply settings is refused

`Couldn't save settings` is followed by the reason.

| Reason | What to do |
|---|---|
| `model ID is empty` | You are in API mode. In the LLM tab, run Test connection and then choose a model |
| `needs a base_url` | The Custom preset needs an address |
| `Reference voice [...]: Only .wav files are supported` | Change the reference voice in the TTS tab to a `.wav` |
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

## No sound

1. In the control panel's **TTS/Filter/RAG** tab, check **Use TTS** is not `No`. **On a fresh install it is `No`**
2. Did you press Apply settings so the server restarted. Is the TTS light in the Monitoring tab green
3. In the client settings window's **Sound** tab, check the output device. Confirm with **Sound test**
4. Check the selected device is not showing `(disconnected)`

The very first voice can be unusually slow. Speech synthesis takes a few seconds to load the first time. If TTS is in CPU mode, every sentence taking a few seconds is normal.

## The microphone is ignored

1. Is **Microphone** on in the tray menu
2. Is the right microphone device selected in the client's **Sound** tab
3. Is it set to `Yes` in the control panel's **Speech recognition** tab. **On a fresh install it is `No`**
4. If you enrolled your voice in the client's **Voice** tab, is the strictness too high

With an enrolled voice, other people are ignored on purpose. If your own voice gets no reaction, press **Auto-calibrate**. You need this after changing microphone or room.

If it hears you but the character receives garbled text instead of answering, speech recognition got it wrong. Move the microphone closer or try the 1.7B model.

## The character went off-screen

Use **Bring to center** in the tray menu. This happens after unplugging a monitor or changing resolution.

The character is also invisible when **Show mascot** is unchecked. Check both.

## There is no tray icon

If the tray registration fails, the program stays on the taskbar. You can still open the menu by right-clicking the character, but the character cannot be hidden then, because there would be no tray menu to bring it back. Restarting usually brings the tray icon back.

Windows may also have collapsed the notification area. Click the arrow on the taskbar to expand it.

## Clicks on the character do nothing

Clicks anywhere without the character or a window pass through to the desktop, which is normal. If the character itself does not react when clicked, check whether the lock screen is up or a settings window is open.

## I forgot my password

Resetting the settings in the client settings window's **Reset** tab is the only way in. Client settings, including the password, are erased.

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
3. Is **Context** in the LLM tab 16k or more
4. Is there a confirmation window you missed. Risky tools only run once approved

Long conversations make tool use unreliable, especially with a short context. In API mode, small models are weak at tool calls, so try one size up.

## RealTalk is quiet

1. Is **RealTalk** on in the tray menu
2. Is **Talk frequency** in the settings window's **Other** tab set to `Silent`
3. Have 180 seconds passed since the last utterance. Have you hit the cap of 8 per hour
4. In API mode, has the RealTalk cost guard tripped in the Monitoring tab

## If none of this helps

Including the following makes the cause much easier to find.

- The System log and LLM log from the control panel's **Monitoring** tab (copied out)
- What you were trying to do when it happened, and since when
- The server and client versions (each shown in its Update tab)
- The graphics card name and memory (shown under GPU usage in the Monitoring tab)

Contact details are in the **About Me** tab of the control panel.
