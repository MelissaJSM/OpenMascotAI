# Troubleshooting

Start from the symptom.

## The character does not answer

By far the most common cause is that the server is not running.

1. In the control panel's **Monitoring** tab, check the status lights are green. If red, press **Start**
2. In the client's **Server** tab, check that **Server status** reads `Normal`
3. Check the server IP and port. On the same machine they are `localhost` and `3545`
4. The status lights at the bottom of the screen show the connection state

If answers start and then break off, look at the **LLM log** in the Monitoring tab.

## The server will not start

Look for red lines in the System log of the **Monitoring** tab.

| What the log says | What to do |
|---|---|
| Required file check failed | Download the required files in the Library tab |
| Cannot select the saved model folder | Pick the model again in the LLM tab |
| Memory related error | See [Fitting into VRAM](tuning/vram.md) |
| Port already in use | Another program is holding 3545 |

Yellow warnings are usually harmless. New llama.cpp version notices and failed update checks can be ignored.

## No models to choose from

If the Model dropdown in the LLM tab is empty, check the folder layout.

```
Models/
  LLM/
    model-name/
      model.gguf
```

A `.gguf` file directly under `Models/LLM` will not be found. **It must be wrapped in a folder.**

If it is still missing after that, press **Refresh**.

## It says memory is insufficient

Most likely **Estimated VRAM** in the LLM tab exceeded your capacity. [Fitting into VRAM](tuning/vram.md) lists what to cut and in what order.

In a hurry, halve the context first. It is the fastest win.

## No sound

1. In the control panel's **TTS / Filter / RAG** tab, check **Use TTS** is not `No`
2. In the client's **Sound** tab, check the output device. Confirm with **Sound test**
3. Check the selected device is not showing `(not connected)`

The very first voice can be unusually slow while speech synthesis loads.

## The microphone is ignored

1. Is **Microphone** on in the tray menu
2. Is the right microphone selected in the client's **Sound** tab
3. Is it on in the control panel's **Speech recognition** tab
4. If you registered your voice in the **Voice** tab, is the strictness too high

With a registered voice, other people are ignored on purpose. If your own voice gets no reaction, press **Auto-calibrate**. You need this after changing microphone or room.

## The character went off-screen

Use **Bring to center** in the tray menu. This happens after unplugging a monitor or changing resolution.

The character is also invisible when **Show mascot** is off. Check both.

## There is no tray icon

If the tray registration fails, settings and log icons appear beside the character instead. Restarting usually brings it back.

Windows may also have collapsed the notification area. Click the arrow on the taskbar to expand it.

## I forgot my password

Resetting the settings in the client's **Reset** tab is the only way in. Client settings, including the password, are erased.

**Conversations and memories live on the server and are not affected.**

## The character speaks oddly

| Symptom | Where to look |
|---|---|
| Stiff and secretarial | Server Character tab — is LoRA off, did you write prohibitions |
| Repeats itself | LLM tab — raise Repetition Penalty a little |
| Says nonsense | LLM tab — lower Temperature |
| Calls me the wrong thing | Server Character tab — check user name and forms of address |

## Jarvis does not follow instructions

1. Is **Jarvis Mode** on in the tray menu
2. Is that category of tool enabled in the **Jarvis** tab
3. Is **Context** in the LLM tab 16k or more

Long conversations make tool use unreliable, especially with a short context.

## If none of this helps

Including the following makes the cause much easier to find.

- The System log and LLM log from the **Monitoring** tab
- What you were trying to do when it happened
- The server and client versions (the About Me tab and the Update tab)

Contact details are in the **About Me** tab of the control panel.
