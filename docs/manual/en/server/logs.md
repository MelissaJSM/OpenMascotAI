# Logs & diagnostics

**This tab is only visible while 'Show advanced' is on.** It then appears in the 'Advanced' group at the bottom of the sidebar. Use it to look at the server's records in detail, collect material for a support request, or test whether web search works. Day to day, [Home](monitoring.md) is all you need: when the server has a problem, the 'Something went wrong' card on Home tells you the cause and what to do first.

![Logs & diagnostics tab](../images/server/logs.png)

From the top: the 'Server state', 'Diagnostics', 'Server log', 'Chat model log', 'GPU usage', 'API usage' (only while conversations run on an external service) and 'Web search test' cards.

## Server state

Six lamps show each part of the server. Each lamp also has its state in words, and hovering explains what it shows. The parts row on the Home status card is a plain-word summary of these.

| Lamp | What it shows |
|---|---|
| In | The server. It takes requests from the character app |
| Character app connection | `connected` while a character app is attached to the server, `none` otherwise. The number of attached character apps appears next to it |
| LLM | The chat model. The chat engine in use (Vulkan or CUDA) appears next to it in small print |
| TTS | The voice |
| Speech recognition | Speech recognition |
| Audio | The voice file server. It sends the voice it made to the character app |

| Colour | Word | Meaning |
|---|---|---|
| Green | running, connected | Ready |
| Yellow | starting, restarting | Coming up |
| Grey | off, disabled, none | Off, or turned off on purpose |
| Red | error | Something went wrong |

While the server is on, the line under the lamps shows the loaded model file and the context size (`Model: … · context N tokens`). If 'In' or 'Audio' turns red, Home shows `The server is on, but something isn't working`.

## Diagnostics

[Copy diagnostics] and [Save diagnostics bundle]. They do the same as the buttons on the 'Something went wrong' card on Home, so use them here when there is no problem card. What goes in and what is masked is described on Home under [Copy diagnostics](monitoring.md#copy-diagnostics) and [Save diagnostics bundle](monitoring.md#save-diagnostics-bundle).

## Server log

The server's own record (formerly 'System log'). Each pane keeps up to 2000 lines, then the oldest lines drop off. Unless the 'Diagnostic log file' is on, nothing is saved to a file, so copy the text out before asking for help.

| Tool | What it does |
|---|---|
| Diagnostic log file | Also writes the server log to `data/logs/server.log` in the server folder. Off at first, saved as soon as you click it (`Saves instantly`) |
| Warnings and errors only | Hides everything except yellow warnings and red errors |
| [Copy] | Copies the lines currently shown to the clipboard |
| [Clear] | Empties the pane |

The diagnostic log file moves on to a new file when it reaches 1 MB and keeps up to three older files. The chat model log is left out, but bits of conversation, such as sentences turned into voice, can still appear. While it is on, the diagnostics bundle includes its last 300 lines. Drag the bottom right corner of a pane to make it taller.

Lines often seen when the control panel starts are below. The lines are the original text, so they contain technical terms.

| Line | Meaning and what to do |
|---|---|
| `[필수 파일] 점검: 6/6 정상` (required files 6/6 OK) | All the required files are there. A PC that also has the NVIDIA-only chat engine shows 7/7 |
| `[필수 파일] 점검: N/N 정상 (API 모드 기준)` | With an external service, only the files that mode needs are counted. Items it does not use show only an info line ending in `API 모드에서 지금은 쓰지 않습니다` (not used in API mode now); get them when you turn that feature on |
| `[필수 파일] …: 누락` (missing) | Download that item on the Downloads tab |
| `[필수 파일] …: 손상 의심` (possibly damaged) | Download that item again on the Downloads tab to repair it |
| `중단된 흔적` (traces of an interrupted download) on a `[필수 파일]` line | A partial download or half-extracted folder is left over. Download that item again on the Downloads tab to resume or re-extract it |
| `[업데이트] llama.cpp … 새 버전 … 출시` (new version released) | A new chat engine version is out. It is not urgent; download it on the Downloads tab when you like |
| `[업데이트] 서버 업데이트 확인 실패 — 아직 올라온 새 버전이 없습니다` | No new version has been released yet. It is not an error |
| `[업데이트] 서버 업데이트 확인 실패 — 인터넷에 연결하지 못했습니다` | No internet connection. If you are working offline, leave it |
| `[자동 시작] … 서버를 자동으로 시작하지 않았습니다` (did not start the server automatically) | 'Start the server with the control panel' is on but something is not ready. Check what is missing on Home and click [Start] |

Lines the server itself writes stay in Korean whatever the panel language, because they are its original record. Notes the control panel adds follow the panel language.

Yellow lines are mostly notices. **Red lines are real errors.** When the server will not start, `[진단]` (diagnosis) lines record the same cause and fix as the 'Something went wrong' card on Home. Common causes are in [Troubleshooting](../troubleshooting.md#the-server-will-not-start).

## Chat model log

The chat model's own record (formerly 'LLM log'), with [Copy] and [Clear]. **It contains your conversations,** so check it carefully before sending it to anyone. It is not included in the diagnostics bundle or the diagnostic log file. It helps to see why an answer stopped partway.

## GPU usage

Each graphics card shows its name (memory in MB), load, memory use and a bar, updated every second. Comparing before and after you start the chat model shows how much it really uses. For a card whose load cannot be measured, the load stays empty, and integrated graphics get `(integrated)` after the name. Home shows only one usage line and bar per card.

If the server will not start because memory runs out, see [Fitting into VRAM](../tuning/vram.md).

## API usage

A card that appears only while conversations run on an external service. Pick [Today] or [This month] to see input, output, cache read and cache write tokens, calls and the estimated cost per model. Cache writes only occur with services that charge for creating a cache, such as Anthropic, and are included in the estimated cost. Click a model row (or press Enter on it) to expand it by purpose: chat, Jarvis, RealTalk, notifications, memory extraction and so on.

With prices entered in 'Pricing (optional)' on the Chat model tab, the estimated cost is shown; without them it says `No price set`. The line under the card is the current state of the RealTalk cost guard (`RealTalk OK · last hour N/20 calls · today N/∞ tokens` or `RealTalk paused`). It refreshes every 30 seconds. Home shows only today's and this month's totals on one line.

## Web search test

[Test RAG] runs one web search and shows how many results came back and how long it took, as in `Result: OK - results: N, Nms (first result: …)`. Use it to check whether search is blocked, as on some company networks. The first run takes a few seconds. If it shows `Result: FAIL`, check your internet connection and any company network blocking, then try again. When the internet is down and the search engine cannot be reached, it reads `Result: FAIL - Couldn't reach the search engine - check your internet connection or firewall`, which is reported separately from a search that worked but found nothing.

Web search itself is turned on and off on the 'Chat features' card of the [Chat model](llm.md#chat-features) tab.
