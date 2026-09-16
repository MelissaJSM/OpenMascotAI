# Monitoring

The first screen you see when the control panel opens. This is where you start and stop the server and check that it is running.

![Monitoring tab](../images/server/monitoring.png)

## Start and restart

**Start** brings the server up. Loading the chat model into memory takes a while, so wait for the status squares to turn green.

After changing settings you may need **Restart**. When the **Apply settings** button at the bottom left says `Changed (restart)`, that setting only takes effect after a restart.

## The five status lights

The small squares on the top row show the state of each part.

| Light | What it covers |
|---|---|
| In | Incoming connections from the client |
| Out | Responses going back to the client |
| LLM | The chat model |
| TTS | Speech synthesis |
| Audio | Audio processing |

The colour tells you the state.

| Colour | Meaning |
|---|---|
| Green | Ready |
| Yellow | Starting up |
| Blue | Working right now |
| Grey | Idle |
| Red | Stopped, or something went wrong |

The execution backend currently in use is printed in small text beside the LLM light.

## Local and API

The **Local / API** switch at the top right decides where conversations are processed.

- **Local** — handled by your own graphics card. Nothing leaves the machine.
- **API** — sent to an external AI service. Use this when graphics memory is short.

Before switching to API you must set a service and key in the LLM tab. Switching is refused if no model has been chosen.

## The two log panes

**System log** is the server's own record and **LLM log** is what the chat model writes. **Clear** empties each pane.

Yellow warnings are usually not a problem.

| A line you will often see | What it means |
|---|---|
| A new llama.cpp version is available | Download it in the Library tab. Not urgent |
| Server update check failed | No internet, or no release published yet |
| Cannot select the saved model folder | The model folder is missing or moved. Pick it again in the LLM tab |

Red lines are real errors. Start here when the server will not come up.

## GPU usage

Memory use per graphics card is shown at the bottom. Comparing it before and after loading the model tells you how much the chat model takes.

If the server will not start because memory ran out, see [Fitting into VRAM](../tuning/vram.md).

## Low spec and Restore

Two buttons that only appear in API mode.

| Button | What it does |
|---|---|
| Low spec | Moves TTS and emotion analysis to the CPU and turns speech recognition off, in one go |
| Restore | Puts back the settings from before Low spec was pressed |

Both need **Apply settings** to take effect.

## Apply settings and Quit

The two buttons at the bottom left are visible from every tab.

- **Apply settings** — saves changes made anywhere in the panel. If something is unsaved, the button says `Changed`.
- **Quit** — closes the server and the control panel together.

You can move between tabs, change several things, and press **Apply settings** once at the end.
