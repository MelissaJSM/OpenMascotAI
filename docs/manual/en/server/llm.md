# Chat model - this computer

The tab where you set the 'chat model' that writes the character's side of the conversation. This page covers running it on this computer's graphics card. To borrow an external AI service instead, see [Chat model - external service](api-mode.md).

![Chat model tab](../images/server/llm.png)

## Where should conversations be processed?

The card at the top of the tab decides where conversations are processed.

| Button | Meaning |
|---|---|
| [This computer (graphics card)] | Runs on your own graphics card. Your chats stay on it (only web search words go out while web search is on) |
| [External service (API)] | When graphics memory is short, chats run on a service such as OpenAI, Anthropic or Google. You pay for what you use |

Clicking only changes the screen; nothing is saved yet. The chosen button gets ` (not applied)` after it, and it is saved when you press [Apply settings] at the bottom left. At that point a 'Save so chats run on this computer?' (or external service) dialog explains what changes. The button is [Save and restart] while the server is on and [Save] while it is off.

## Chat model card

| Field | What it does |
|---|---|
| Chat model | Picks the model to use. One model folder is one model |
| [Refresh list] | Reads the model folder again. Use it when a model you just added does not show up |
| [Open model folder] | Opens the chosen model's folder in Explorer. With no model chosen, it opens the place where the model folders live (`Models/LLM`) |
| Character style (LoRA) | Picks a file that gives the character its way of talking |

When the list is empty it says `(No chat models yet - get one on the Downloads tab, or put one in the folder that [Open model folder] opens)`. Download one that fits your graphics memory under 'Chat models' on the [Downloads](library.md) tab. A folder missing files it needs shows `(can't be chosen - files are missing)` and cannot be picked. Turn on 'Show advanced' to see what is missing in the line under the list.

### Character style (LoRA)

A file that gives the character its way of talking. When you download one under 'Character style (LoRA)' on the Downloads tab, it is saved in the chosen chat model's folder and shows up in this list.

- Downloaded ones show the character's name (such as `히요리`); files you added yourself show their file name without the extension. Hover to see the original file name.
- `None (original style)` makes the model talk in its own original style. If the character sounds bland, check that this is not what is chosen.
- A character style (LoRA) must match the chat model it was made for. Attached to a model of another size, the server either does not start or says strange things.

### Graphics memory estimate

The lower part of the card shows how much graphics memory the current settings are expected to use.

```
Estimated 36.6 / 47.4GB — enough room
Chat model 32.3 · Voice 1.9 · Emotion analysis 0.6 · Speech recognition 1.9GB
```

It adds up not only the chat model but also the voice, emotion analysis and speech recognition. It is recalculated as soon as you pick a model or change the voice or speech recognition settings on the other tab. With several graphics cards, each card gets its own line with its name.

| Word at the end | Meaning |
|---|---|
| enough room | Under 90% of capacity |
| may not be enough | 90% or more. It may run short if other programs use memory |
| likely won't start | 100% or more. Starting like this usually fails |

**It is only a warning and does not block starting.** As the line `Approximate; memory used by other programs isn't included.` says, assume the real figure is a little higher and leave headroom. Ways to bring it down are in [Fitting into VRAM](../tuning/vram.md).

When it says `may not be enough` or `likely won't start`, one line with the cheapest fix appears under the estimate. If the voice and speech recognition are using graphics memory, it tells you to cut those first, as in `If it is not enough, first try the Voice & listening tab: switch the voice's 'Runs on' to CPU (about 1.9GB - speech comes a few seconds later) or turn speech recognition off (about 1.9GB - you can't talk by voice, only by text).`, and when conversations run on this computer it ends with `If it is still not enough, choose a smaller chat model.`

On a computer with only integrated graphics, a note starting with `Only integrated graphics found` appears. Choosing [External service (API)] at the top of the tab is usually the better option then.

## Chat features

The 'Chat features' card at the bottom of the tab is shown for both this computer and the external service.

**Use web search** — whether the character may look things up on the internet by itself. It is `Yes` at first. With `No`, it answers only from what it knows. Press [Apply settings] after changing it.

**Jarvis mode always uses search, whatever this setting says.** It has to, so it can take requests like "search for this".

Searches go to several search engines chosen by the search library. A text search picks two of Brave, DuckDuckGo, Google, Mojeek, Startpage and Yahoo at random each time and asks them first, and if that is not enough it asks the remaining ones. It does not ask Wikipedia or Grokipedia separately, and Wikipedia pages that come back mixed into the results are moved behind the other results. All that leaves the machine is the search words going to the search engines and requests for the pages the character decides to read going to those sites. The conversation itself is not sent, but the search words can contain part of it. If that bothers you, turn it off. What goes out is listed in [Privacy and network](../privacy.md).

If you attach a photo and ask what it is, the character builds search words from the text, logos and brand names it sees in the photo and checks them on the web. The photo itself goes nowhere; only the search words do. This is not a reverse image search, so a photo with no text or logo may only get a description of what it shows. If you ask for an opinion ("what do you think of this photo?"), it does not search.

To test whether search works, turn on 'Show advanced' and use the 'Web search test' on the [Logs & diagnostics](logs.md#web-search-test) tab.

## Adding a model yourself

If the Downloads tab has no chat model to offer, or you want another model, add it yourself. Open the model folder (`Models/LLM`) with [Open model folder] and **make one folder per model** to put it in.

```
Models/
  LLM/
    my_model/
      model.gguf
      mmproj-....gguf      (the file used to see pictures; it must be there)
```

Files placed directly in `Models/LLM` do not show up. After adding, press [Refresh list], choose the folder under 'Chat model' and press [Apply settings].

RealTalk (speaking up first after looking at the screen) shows the screen to the model, so it needs a model with the picture file (mmproj). Every model on the Downloads tab has one.

If your graphics card is not up to it, conversations can also run on an [external service](api-mode.md).

## With 'Show advanced' on

Turning on 'Show advanced' at the bottom left adds three cards to this screen ('Performance & memory', 'Graphics card details' and 'Sampling') and a model file summary line. The plain name in brackets after a label is the name used in the hidden-values notice. While the switch is off, if any of these fields differ from their starting values, `Changed in advanced settings: N` appears at the bottom of the tab.

### Model file summary

Under the 'Chat model' list, the files found in the chosen folder are shown in the order `Core: (file name) · mmproj · MTP`. Files that are there get a check mark; missing ones show `none`. If some folders cannot be chosen, `Folders that can't be chosen:` lists them with the reason.

| Shown | Meaning |
|---|---|
| Core | The main file that writes the replies |
| mmproj | The file used to see pictures. **Without it the server will not start** |
| MTP | A file that makes replies come out faster. Optional |

### Performance & memory

| Field | Meaning | Starting value |
|---|---|---|
| Context (Chat length) | How much conversation can be held at once (tokens). 2048 to 262144 | 13312 |
| CPU threads | CPU cores used for processing. Up to this computer's core count | 1 |
| Cache quantization (Chat cache compression) | How much to compress the chat cache. `f16` / `q8_0` / `q4_0` | f16 |
| GPU layers (Layers on the graphics card) | How many layers go on the graphics card. `-1` means all. -1 to 999 | -1 |
| Fast generation (MTP) | Guesses ahead to speed up replies. Only available when the model folder has an MTP file | No |
| Full SWA cache (--swa-full) (Shorter wait before replies) | Cuts the delay added to each request but uses much more graphics memory | No |

**Context has the biggest effect on memory.** If you are short, cut it first. If you use Jarvis, though, do not cut it too far. The starting value 13312 is set so that the default Jarvis tool list fits with more than 3,000 tokens left for chat history. If you lower it below 'Jarvis tool descriptions + 3,000 tokens', a yellow warning starting with `Jarvis needs at least N tokens` appears under the field.

The chat history budget is 70% of the context in normal chat, and in Jarvis mode 70% of what is left after the tool descriptions. The rest goes to the character settings and memories. So if you set it exactly to the warning value, Jarvis gets at most 2,100 tokens of history, less when there are many memories. In Jarvis mode the history is trimmed only when it goes over budget, and then all at once down to 75%, so the amount in use moves between 75% and 100% of the budget. Trimming a little on every exchange would make the model re-read the start every time and delay replies. For long conversations that use tools, give it well above the warning value.

Number fields have allowed ranges. A value outside the range gets a reason next to the field and [Apply settings] does not save it. If an old saved value is out of range, it only warns until you change it and saves it as it is. An empty field uses the starting value.

Changing **Cache quantization** from `f16` to `q8_0` nearly halves cache memory while answers stay about the same. `q4_0` saves more but quality may drop slightly in long conversations.

**CPU threads** barely matter when the whole model is on the graphics card. Raise it to your physical core count only when you lower GPU layers and run part of the model on the CPU. If a saved value is higher than this computer's core count, as with settings moved from another PC, it is kept and a yellow warning appears next to it. If you leave it alone, it is saved as it is.

**Full SWA cache** makes the first reply to a long prompt faster, but in measurements it used 11GB more with the Context field above set to 10240. Turned on with a generous context, memory filled up and generation actually slowed down a lot. Leave it off unless you have plenty of memory to spare.

### Graphics card details

| Field | What it decides |
|---|---|
| Backend (Chat engine type) | Auto / Vulkan / CUDA |
| 'Use' tick and 'Ratio' per card | Whether to use each card and how much of the work it gets. Each line ends with that card's estimate |
| Multi-GPU split mode (Splitting across graphics cards) | Layer split / Tensor parallel (experimental) |

While the server is on, the engine in use appears next to the card title, such as `Running: Vulkan`.

**Leaving the backend on Auto is recommended.** It uses CUDA when the cards are NVIDIA and you have downloaded the 'Chat engine (NVIDIA only, optional)' on the Downloads tab, and Vulkan otherwise. If CUDA fails to start in Auto, it retries once with Vulkan, so the server never fails to come up for that reason alone. If you force CUDA, starting is refused when a non-NVIDIA card is among those in use or that engine is not downloaded; in the latter case a note next to the field tells you to get it on the Downloads tab.

With several cards you can untick 'Use' or share the work with 'Ratio'. At least one card must stay ticked. Integrated graphics get `(integrated)` after the name. On a fresh install where the graphics card settings were never saved and a dedicated card is present, integrated graphics start with 'Use' unticked, so the model is not split onto the slow integrated part. Two cards with the same name get `#1` and `#2`.

**Tensor parallel** can only be chosen with CUDA and two or more cards. When it cannot be chosen, the reason appears next to it, such as `Tensor parallel: CUDA not installed`. Layer split puts different layers on different cards and computes them in turn; tensor parallel splits the model across the cards and computes on all of them at once. That can be faster, but it depends heavily on the link between the cards. It is still experimental, so if the server will not start, use layer split. An older chat engine does not know this mode and refuses to start; download the chat engine again on the Downloads tab in that case. An old 'row split' setting is read as tensor parallel. Vulkan does not support it and falls back to layer split by itself.

### Merged model

With tensor parallel, a limitation of the chat engine means a character style (LoRA) file cannot be loaded on top at run time (starting that way makes the server stop at once). Instead, a **merged model** with the character style built into the model is made and used. When a character style (LoRA) is chosen and the split mode is tensor parallel, a merged model line appears on the 'Graphics card details' card.

| Shown | Meaning and what to do |
|---|---|
| No merged model for tensor parallel (est. N GB) | Not made yet. Click [Build merged model] |
| Building merged model N% | Being made. Wait for it to finish or click [Cancel] |
| Merged model for tensor parallel ready (N GB) | Ready. Starting the server with tensor parallel uses this file automatically |
| The merged model differs from the current model/LoRA | The model or character style file changed. Even with the same file name and size, changed contents (a character style rebuilt under the same name) are noticed. For a merged model built with an earlier version, only the name and size are compared. Click [Rebuild] |
| The merged model file cannot be read | Delete it and build it again |

The merged file is created in `merged/` inside the model folder. It needs as much extra disk space as the model and takes around 10 minutes for a 27B model. The expected size is shown before you build it. The server can stay on while it is being built. However, if the server is using that merged model right now, [Rebuild] does not start and immediately says `The merged model file is in use, so it cannot be rebuilt - if the server is running, click [Stop] on Home, then build it again`.

If tensor parallel is set but there is no merged model, or it does not match the current model and character style, a yellow warning appears next to the split mode. Clicking [Start] anyway does not start the server; the 'Something went wrong' card on Home offers three ways out (build it · set the character style to `None` · layer split). Layer split does not need a merged model and loads the character style file as it is.

Delete a merged model you no longer need with [Delete merged model]. If a merged file is left after switching to layer split, the line stays visible so you can delete it. Clicking it opens 'Delete the merged model?', which shows the file and its size. The original chat model and character style files stay, but using it again means building it again (around 10 minutes for 27B). If the server is using the file, `The server is using the merged model, so it could not be deleted` appears. Click [Stop] on Home, then delete it again.

### Sampling

Decides how predictable or free the replies are.

| Field | Meaning | Starting value |
|---|---|---|
| Temperature (Creativity) | Higher is freer, lower is more predictable. 0 to 2 | 0.8 |
| Top K · Top P · Min P (Word choices · range · minimum chance) | How widely the next word candidates are considered | 40 · 0.9 · 0.05 |
| Repetition Penalty (Less repetition) | How strongly to avoid repeating itself. 0.5 to 2 | 1.05 |
| Presence · Frequency Penalty (More new topics · Fewer repeated words) | How strongly to avoid words already used. -2 to 2 | 0 · 0 |

**Most of the time the starting values are fine.** If the character keeps repeating itself, raise Repetition Penalty to around 1.1; if it says strange things, lower Temperature to around 0.6. Change one thing at a time so you can tell what helped. [Reset to defaults] puts all seven fields back to the starting values in the table (save with [Apply settings]).

## What the chat model does in Jarvis mode

In Jarvis mode (getting the computer to do things) the server sends the chat model a list of tools it may use. Most of them, such as launching apps or arranging windows, run on the character app; web search, memory management and document reading are done by the server itself. Tool kinds you switch off in the character app's Jarvis tab are left out of the list, which leaves that much more room for chat history. This section is a reference for behaviour that does not appear on screen.

**Chat history is picked to fit the current request.** Jarvis sees its past tool use in the same shape as real calls and decides what to do next from it. So it is not shown history that uses a tool missing from the current list (such as tools used on another device), attempts that only failed because the device could not do them, answers that said "done" without any tool, answers that said "done" after only looking something up, the server line `요청하신 작업을 처리했어요.` left when nothing was changed, answers that ended with `(실제로 실행되지 않았어요)`, or things the character said first (notifications and observation). Refusals such as "there is no such tool" or "this device can't do that" are left out only while that tool is available now. It sees up to 16 exchanges; when there are more, it drops back to 12 at once and grows to 16 again. The chat history window of the character app keeps everything as it is.

**If the character says "done" without a tool, it is asked once more.** When a request gets an answer like "I set it" or "I'll set it" with no tool call, or "there is no such tool" while the tool is available, that answer is not spoken; the character is called once more and told to use a tool. On that second call a chat model on this computer may use only 160 tokens so it cannot ramble on; in thinking mode the thinking shares this limit, so the limit is lifted and the reply is cut off once it repeats the same sentence (when replies are sent all at once rather than sentence by sentence, repeats cannot be watched, so the limit is 1,184 tokens).

When that second call does use a tool, only one sentence about that job is said before the tool runs, leaving out claims like "done", questions and broken tag fragments, and a default line is used when nothing is left; a sentence of the final answer that is the same as that line is not said again, unless it is all the final answer says. This is decided from the first sentence of the answer (together with the next one when the first is very short).

When you only say "do it again" without saying what, the request just before it is used. This works even when that exchange is one of those hidden from Jarvis above (an answer that only said it could not do it, for example): the request is taken from the log. If that request is not in the history Jarvis is shown, the earlier request is pointed out from the first call. If the character still reaches for a tool unrelated to it, the tool is not run and the character is called once more to use a tool; the same happens when it only makes a promise that names nothing, such as "I'll try again".

For a request to repeat what was said ("say that again", "what?", "what did you just do?"), action tools such as setting a timer are not run (lookups still are) and only the words are given; with nothing to say, the previous answer is repeated as it was. If the first sentence is like that, none of the answer is spoken however long it goes on; otherwise it is spoken from the first sentence right away.

If the second call picks a tool that does not fit the request, it is not run. These are such tools.

- A tool that does something else (muting the sound when you asked for dark mode, or only showing a notification when you asked for a timer)
- A tool that does the opposite (closing Notepad when you asked to open it, or cancelling a scheduled shutdown when you asked to shut down)
- A tool that only lists things when you asked for an action (listing timers when you asked to set one)

If it still ends without a tool, if the tool did not fit and was not run, or if it only looked something up and still says "done", the answer ends with `(실제로 실행되지 않았어요)` ("it was not actually done"). The same happens when an answer that started normally was already being spoken and says "done" further on. Say the same thing once more in that case.

**Things this device cannot do get a plain "this device can't".** When a character app sends the list of tools it can run (the glasses, for example) and none of them fits the request, the character is not pushed into using a tool. If it still says "done", the answer is replaced with a line such as `이 기기에서는 다크 모드 전환은 할 수 없어요. PC에서 말하면 돼요.` ("this device can't switch dark mode; ask on the PC"). The same answer is given when the character calls an unrelated tool that this device does have (muting the sound when you asked for dark mode); that tool is not run. A tool that the request does mention is run: for "turn the sound down and close Chrome" the sound goes down and the answer says Chrome cannot be closed here.

**When the character says nothing after using tools, the server says a short line instead.** If something you asked for was done, it says `요청하신 작업을 처리했어요.` ("I took care of it"). If it only looked something up, it says what it found, such as `확인한 결과예요. 음량 50%` ("here is what I found: volume 50%"). Results that come back in English have their names turned into Korean and only the numbers read out. When there is nothing to read, or the result is something it does not read aloud (clipboard, file or web content), it says `확인은 했는데 결과를 정리하지 못했어요.` ("I checked but could not put the result together"). If nothing worked, it says so with the reason, such as `요청하신 작업을 하지 못했어요. 확인 창에서 취소됐어요.` ("I couldn't do it; it was cancelled in the confirmation window").

**Jarvis turns use temperature 0.7.** A lower temperature suits picking tools and values, so this is used only for Jarvis turns that carry tools, separately from Temperature in the Sampling table above. Plain chat still uses the value in the table.

| Tool | What it does |
|---|---|
| Memory management | Adds to or deletes from the memory list when you say "remember that" or "forget that". The rules are in [Memory](memory.md) |
| File viewing | Shows the character a picture (png, jpg) or reads the text of a PDF or DOCX document |
| Scheduled routine | Runs a saved routine together with an alarm or reminder when it goes off |

**Documents are read by the server itself.** So they are read only when the character app is on the same computer as the server; a character app connecting from another device can only show pictures. Text is read 1,800 characters at a time; for a long document, ask the character to read on. Only the first 20,000 characters of a document are read, and only the first 300 pages of a PDF. PDFs need `pypdf` installed on the server; without it, the character says it cannot read PDFs. A PDF made of scanned images has no text and cannot be read.

**Pictures are uploaded by the character app to the server.** This is the same path as pictures attached to a chat, so the limit is 20MB. An older character app without this feature answers that it does not support attaching files. Even a picture attached to a chat cannot be seen if it is not PNG or JPG (webp and so on); the character asks you to send it again as PNG or JPG.

**A routine containing a step that asks for confirmation is not scheduled.** A scheduled routine may run when nobody is there. The server and the character app each look at the routine, and if either one finds a step that needs confirmation, scheduling is refused with the reason.

- A step set to ask for confirmation, such as emptying the Recycle Bin
- An alias registration step. It always asks, whatever the confirmation settings
- A step that opens an app by an alias or Start menu name when the character app does not send its own verdict. The server cannot tell what that name really opens. Apps and documents written as a full path are judged by the server itself

Older character apps that do not tell the server what a routine contains cannot schedule routines. A scheduled routine is run by the character app when the alarm goes off.

Viewing clipboard history, reading text on screen (OCR) and turning on Night light always failed on Windows, so those tools were removed from the list. For Night light, ask the character to open its settings page.

## Common problems

| Symptom | What to do |
|---|---|
| The chat model list is empty | Download a chat model on the Downloads tab, or add one as a folder as in [Adding a model yourself](#adding-a-model-yourself), then press [Refresh list] |
| A model shows `(can't be chosen - files are missing)` | Turn on 'Show advanced', check the missing file in the line under the list, and put that file (usually mmproj) in the folder or use a model from the Downloads tab |
| The first answer is unusually slow | That is the model being loaded into memory for the first time. It is faster from the second answer on, so give it a moment |
| The character sounds bland | Check whether 'Character style (LoRA)' is `None (original style)`, pick the style made for the same size as the chat model, then press [Apply settings] |
| The graphics memory estimate says `likely won't start` | Choose a smaller chat model or cut usage as in [Fitting into VRAM](../tuning/vram.md), then press [Apply settings] |
| Jarvis does not use tools | Turn on 'Show advanced'; if a Jarvis warning appears under Context in 'Performance & memory', raise it well above that value and press [Apply settings] |
| The server will not start | Follow the steps on the 'Something went wrong' card on Home. Common causes are in [Troubleshooting](../troubleshooting.md#the-server-will-not-start) |
