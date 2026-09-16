# Monitoring

The first screen you see when the control panel opens. This is where you start and stop the server and check that it is running.

![Monitoring tab](../images/server/monitoring.png)

## Start and restart

**Start** brings the server up. Loading the chat model into memory takes a while, so wait for the status lights to turn green. Once it is up, the same button becomes **Stop**.

**Restart** can only be pressed while the server is on. If the **Apply settings** button at the bottom left says `Pending changes (restart)` after you change a setting, pressing Apply does the restart as well. You do not need to press Restart separately.

| Button label | Meaning |
|---|---|
| Start | Off. Press to bring it up |
| Stop | On. Press to shut it down |
| Restarting... | Going down and coming back up. Wait |

## The five status lights

The small squares on the top row show the state of each part.

| Light | What it shows |
|---|---|
| In | Connections coming in from the client |
| Out | Responses going back to the client |
| LLM | The chat model. The backend in use (Vulkan / CUDA) is printed in small text beside it |
| TTS | Speech synthesis |
| Audio | The sound file server |

The colour tells you the state.

| Colour | Meaning |
|---|---|
| Green | Ready |
| Yellow | Starting up |
| Blue | Working right now |
| Grey | Idle, or a feature you have turned off |
| Red | Off, or something went wrong |

If you turn TTS or speech recognition off in settings, that light stays grey. That is not a problem.

## Local and API

The **Local / API** switch at the top right decides where conversations are processed.

- **Local** — handled by your own graphics card. Conversations never leave the machine.
- **API** — sent to an external AI service. Use this when graphics memory is short.

Pressing it opens a confirmation dialog that tells you what changes and what stays. To switch to API you must first set a service, key and model in the [LLM tab](api-mode.md). If the model is empty, saving is refused and only the screen stays on API; press **Local** again to bring the screen back.

If the button has `(not applied)` after it, the choice is not saved yet. Press **Apply settings** to make it take effect.

## The two log panes

**System log** is the server's own record and **LLM log** is what the chat model writes. **Clear** empties each pane. Each pane keeps up to 2000 lines, then the oldest lines drop off. Nothing is saved to a file, so copy the text out before asking for help.

Lines you will often see right after startup. The server writes these in Korean whichever panel language you use.

| Line | Meaning |
|---|---|
| `[필수 파일] 점검: 7/7 정상` | Required files check: all 7 are present |
| `[필수 파일] ...: 누락` | That file is missing. Download it in the Library tab |
| `[업데이트] llama.cpp ... 새 버전 ... 출시` | A new llama.cpp version is out. Download it in the Library tab. Not urgent |
| `서버 업데이트 확인 실패 — 오프라인이면 무시하세요` | Server update check failed. No internet, or no release published yet |
| `[Model list] Can't select the saved model folder` | The model folder is missing or moved. Pick it again in the LLM tab |

Yellow lines are mostly informational. **Red lines are real errors.** When the server will not come up, look for the two lines that start with `[진단] 원인:` (diagnosis: cause) and `[진단] 해결:` (diagnosis: fix). The common diagnoses are collected in [Troubleshooting](../troubleshooting.md).

## GPU usage

Memory use per graphics card is shown at the bottom and refreshes every second. Comparing it before and after loading the model tells you how much the chat model really takes.

If the server will not start because memory ran out, see [Fitting into VRAM](../tuning/vram.md).

## API usage

A card that only appears in API mode. Choose **Today** or **This month** to see input, output and cached tokens and the number of calls per model. Click a model row to expand it by purpose: chat, Jarvis, RealTalk, notifications, memory extraction and so on.

If you have entered prices in the LLM tab, an estimated cost is shown alongside; otherwise it says `No price set`. The line under the card is the current state of the RealTalk cost guard. It refreshes every 30 seconds.

## Low VRAM and Restore

Two buttons that only appear in API mode.

| Button | What it does |
|---|---|
| Low VRAM | Moves TTS to CPU (unchanged if it is off), emotion analysis to CPU, and turns speech recognition off, in one go |
| Restore | Puts back the settings from before Low VRAM was pressed |

Both need **Apply settings** to take effect. See [Running on low-spec hardware](../tuning/low-spec.md) for details.

## Apply settings and Quit

The two buttons at the bottom left are visible from every tab.

- **Apply settings** — saves changes made in every tab. If something is unsaved, the button says `Pending changes`. If the server is running, a confirmation dialog appears; confirm and it saves and restarts. Any conversation and speech in progress is cut off.
- **Quit** — closes the server and the control panel together.

You can move between tabs, change several things, and press **Apply settings** once at the end. If you try to close the window with unsaved changes, you get a warning.

## Language

The **한국어 / English** switch at the bottom left changes the control panel's language. The screen redraws without restarting the server; if there are unsaved changes it asks first. This is separate from the client's display language.
