# LLM — local model

Where you choose and tune the model that produces conversation. This page covers running it on your own graphics card. To borrow an external service, see [API mode](api-mode.md).

![LLM tab](../images/server/llm.png)

## Choosing a model

The **Model** dropdown lists folders under `Models/LLM`. One folder is one model.

Once selected, the files found in that folder are shown just below.

| Label | What it is |
|---|---|
| Core | The main file that produces text |
| mmproj | The file used for looking at images. **Without it the server will not start** |
| MTP | The file used to produce answers faster. Optional |

You never name files yourself. They are found inside the folder.

| Button | What it does |
|---|---|
| Refresh | Reads the folder again, for when a model you just added does not show up |
| Open folder | Opens the selected model's folder in Explorer |

If the list is empty it says `(No model folders in Models/LLM - download one from the Library tab)`. For a model you obtained yourself, create a `Models/LLM/<name>/` folder and put the files inside. A `.gguf` file placed directly under `Models/LLM` is not picked up.

RealTalk shows screen images to the model, so it needs a **model with an mmproj** (a vision model). Every model downloaded from the Library tab has one.

## LoRA

A file that gives the character its manner of speech. Downloaded from the Library tab, it is stored inside the model folder and appears in this dropdown. Only `.gguf` files with `lora` in the name are listed.

Choosing `(None)` runs the plain model without LoRA. If the character sounds flat, check whether LoRA is switched off.

A LoRA must match the model it was made with. Forcing it onto a model of a different size makes the server fail to start, or talk nonsense.

### Merged model for tensor parallel

With **Multi-GPU split mode** set to **Tensor parallel** in Advanced settings, a llama.cpp limitation means a LoRA file cannot be applied at run time (the server dies right away if you try). Instead you build a **merged model**, the LoRA added into the weights ahead of time. Once a LoRA is selected, its merged-model status appears under the dropdown.

| Shown | Meaning |
|---|---|
| No merged model for tensor parallel (est. N GB) | None yet. Press **Build merged model** |
| Building merged model N% | In progress. Wait for it to finish, or **Cancel** |
| Merged model for tensor parallel ready (N GB) | Ready. Starting the server in tensor parallel uses this file automatically |
| The merged model differs from the current model/LoRA | The model or LoRA file changed. Press **Rebuild** |

The merged file is created inside the model folder as `merged/<model>+<LoRA>.merged.gguf`. It needs as much extra disk space as the model and takes around ten minutes for a 27B model. K-quant tensors (Q4, Q5, Q6) are raised to Q8_0 and can make the file somewhat larger; the estimated size is shown before you build. The server may stay running while it builds.

If tensor parallel is selected but the merged model is missing or differs from the current model/LoRA, the server does not start and the Monitoring tab shows a `[Diagnosis]` with the three ways out: build it, set LoRA to (None), or switch to layer split. Layer split needs no merged model and uses the LoRA file as before. When you no longer need it, remove it with **Delete merged model**.

## Advanced settings

Items you rarely touch are only visible once you expand **Advanced settings** at the bottom of the screen: Use MTP, Full SWA cache, cache quantization, GPU layers, multi-GPU split mode and sampling. Each card also has a one-line explanation of what its fields do.

## Use MTP

Guesses ahead and skips work when the guess is right, which raises speed. Only available when the model folder contains an MTP file. The default is **No**.

## Full SWA cache

Keeps the whole cache resident. Per-request latency drops and the first response to a long prompt arrives sooner, but **it uses considerably more graphics memory.** At a context of 20480 it measured 11GB more.

The default is **No**. Turning it on with a generous context saturated memory and made generation markedly slower instead. Leave it off unless memory is very plentiful.

## Parameters

| Item | What it is | Default |
|---|---|---|
| Context | How much conversation can be held at once, in tokens | 13312 |
| CPU threads | How many CPU cores to use | 1 |
| Cache quantization | How much the cache is compressed: `f16` / `q8_0` / `q4_0` | f16 |
| GPU layers | How many layers go on the graphics card. `-1` for all | -1 |

**Context affects memory the most.** Reduce it first when memory is short. If you use Jarvis, though, do not cut it too far. The default 13312 is sized so that the Jarvis tool list enabled by default still leaves more than 3,000 tokens for chat history. Go below "Jarvis tool descriptions + 3,000 tokens" and a yellow warning under the field tells you that value.

The chat history budget is 70% of the context in normal chat, and in Jarvis mode 70% of what is left after the tool descriptions. The remainder goes to the character setup and memory. So at exactly the warning value, Jarvis gets at most 2,100 tokens of chat history, less with a lot of memory. In Jarvis mode the history is cut only when it goes over the budget, and then in one step down to 75% of it, so the amount in use moves between 75% and 100% of the budget. Trimming a little every turn would make it re-read the earlier part each time and start replying later. To keep long conversations going while using tools, give it more than the warning value.

Number fields have allowed ranges: context 2048 to 262144 tokens, GPU layers -1 to 999. Enter a value outside the range and the reason appears next to the field, and **Apply settings** will not save. If a value you saved earlier is out of range, you only get a warning and it is kept as long as you leave it unchanged. An empty field uses the default.

Changing **cache quantization** from `f16` to `q8_0` nearly halves cache memory with almost no loss in answer quality. `q4_0` saves more, but quality may drop slightly in long conversations.

**CPU threads** makes almost no difference when the whole model is on the graphics card. Only when you lower GPU layers to run part of it on the CPU should you raise it, to the number of physical cores. You can choose up to this PC's core count. If the saved value is larger, for example settings moved from another PC, it is still shown with a yellow warning next to it and is saved unchanged unless you change it.

## Sampling

How predictable or free the answers are.

| Item | What it is | Default |
|---|---|---|
| Temperature | Higher is freer, lower is more predictable | 0.8 |
| Top K / Top P / Min P | How wide the pool of candidate next words is | 40 / 0.9 / 0.05 |
| Repetition Penalty | How strongly repeating itself is discouraged | 1.05 |
| Presence / Frequency Penalty | How strongly words already used are avoided | 0 / 0 |

**The defaults are fine for most people.** If the character repeats itself, raise Repetition Penalty to about 1.1. If it says nonsense, lower Temperature to about 0.6. Change one thing at a time so you can tell what had an effect. **Reset to defaults** puts all seven fields back to the defaults in the table (save with **Apply settings**).

The allowed ranges match the API mode screen: Temperature 0 to 2, Top K 0 to 200, Top P and Min P 0 to 1, Repetition Penalty 0.5 to 2, Presence and Frequency Penalty -2 to 2.

## GPU

| Item | What it sets |
|---|---|
| Backend | Auto / Vulkan / CUDA |
| Multi-GPU split mode | Layer split / Tensor parallel (experimental) |
| Use / Ratio | Whether to use each card, and how the work is shared |

**Leave the backend on Auto.** On an NVIDIA card with the CUDA files downloaded from the Library tab it uses CUDA, otherwise Vulkan. In Auto mode, if CUDA fails to start it retries once with Vulkan, so the server never fails to come up for that reason alone.

If you force CUDA, startup is refused when a non-NVIDIA card is mixed in or the CUDA files are missing.

**Tensor parallel** can only be chosen on CUDA with two or more cards. Layer split hands whole layers to each card and computes them in turn; tensor parallel splits the weights and the KV cache across the cards and computes them at the same time. It can be faster, but the gain depends heavily on the link between the cards (PCIe or NVLink). It is still an experimental llama.cpp feature, so if the server fails to start, go back to layer split. An old llama.cpp build does not know this mode and refuses to start; download llama.cpp again from the Library tab. A **Row split** setting saved by an earlier version is read as tensor parallel. Vulkan does not support it and falls back to layer split automatically. If you use a LoRA, a **merged model** is required (see the LoRA section above); without one the server refuses to start and tells you to build it.

With several cards you can untick **Use** or share the load with **Ratio**. At least one card must stay on.

Integrated graphics get `(integrated)` after the name. On a fresh install where GPU settings have never been saved, integrated graphics start with **Use** unticked whenever a dedicated card is also present, so the model is not split onto the slow integrated chip. On a PC with integrated graphics only, a note under the card suggests API mode.

## Estimated VRAM

Below the GPU card is the memory this configuration is expected to need.

```
Estimated 36.6 / 47.4GB (LLM 32.3 · TTS 1.9 · Emotion 0.6 · ASR 1.9)
```

It adds up not just the chat model but the shares taken by speech synthesis, emotion analysis and speech recognition too. It is recalculated as soon as you choose a model or change the context.

| Display | Meaning |
|---|---|
| Nothing shown | Under 90% of capacity. You have headroom |
| `may run short` | 90% or more. It may fall short if other programs use memory |
| `likely to fail to start` | Over 100%. Starting as-is usually fails |

**It is only a warning and does not block starting.** It is an approximation from weights and cache only, so what drivers and other programs use is not included. Assume the real figure is a little higher than shown and leave headroom.

For ways to bring it down, see [Fitting into VRAM](../tuning/vram.md).

## Jarvis tools

In Jarvis mode the server sends the chat model a list of tools it may use. Most of them, such as launching apps or arranging windows, run on the client; web search, memory management and document reading are done by the server itself. Tool kinds you switch off in the client's Jarvis tab are left out of the list, which leaves that much more room for chat history.

**Chat history is picked to fit the current request.** Jarvis sees its past tool use in the same shape as real calls and decides what to do next from it. So it is not shown history that uses a tool missing from the current list (such as tools used on another device), attempts that only failed because the device could not do them, answers that said "done" without any tool, answers that said "done" after only looking something up, the server line `요청하신 작업을 처리했어요.` left when nothing was changed, answers that ended with `(실제로 실행되지 않았어요)`, or things the character said first (notifications and observation). Refusals such as "there is no such tool" or "this device can't do that" are left out only while that tool is available now. It sees up to 16 exchanges; when there are more, it drops back to 12 at once and grows to 16 again. The history in the log window stays as it is.

**If the character says "done" without a tool, it is asked once more.** When a request gets an answer like "I set it" or "I'll set it" with no tool call, or "there is no such tool" while the tool is available, that answer is not spoken; the character is called once more and told to use a tool. On that second call a local model may use only 160 tokens so it cannot ramble on; in thinking mode the thinking shares this limit, so the limit is lifted and the reply is cut off once it repeats the same sentence (when replies are sent all at once rather than sentence by sentence, repeats cannot be watched, so the limit is 1,184 tokens). When that second call does use a tool, only one sentence about that job is said before the tool runs, leaving out claims like "done", questions and broken tag fragments, and a default line is used when nothing is left; a sentence of the final answer that is the same as that line is not said again, unless it is all the final answer says. This is decided from the first sentence of the answer (together with the next one when the first is very short). When you only say "do it again" without saying what, the request just before it is used. This works even when that exchange is one of those hidden from Jarvis above (an answer that only said it could not do it, for example): the request is taken from the log. If that request is not in the history Jarvis is shown, the earlier request is pointed out from the first call. If the character still reaches for a tool unrelated to it, the tool is not run and the character is called once more to use a tool; the same happens when it only makes a promise that names nothing, such as "I'll try again". For a request to repeat what was said ("say that again", "what?", "what did you just do?"), action tools such as setting a timer are not run (lookups still are) and only the words are given; with nothing to say, the previous answer is repeated as it was. If the first sentence is like that, none of the answer is spoken however long it goes on; otherwise it is spoken from the first sentence right away. If the second call picks a tool that does not fit the request, it is not run: a tool that does something else (muting the sound when you asked for dark mode, or only showing a notification when you asked for a timer), a tool that does the opposite (closing Notepad when you asked to open it, or cancelling a scheduled shutdown when you asked to shut down), or a tool that only lists things when you asked for an action (listing timers when you asked to set one). If it still ends without a tool, if the tool did not fit and was not run, or if it only looked something up and still says "done", the answer ends with `(실제로 실행되지 않았어요)` ("it was not actually done"). The same happens when an answer that started normally was already being spoken and says "done" further on. Say the same thing once more in that case.

**Things this device cannot do get a plain "this device can't".** When a client sends the list of tools it can run (the glasses, for example) and none of them fits the request, the character is not pushed into using a tool. If it still says "done", the answer is replaced with a line such as `이 기기에서는 다크 모드 전환은 할 수 없어요. PC에서 말하면 돼요.` ("this device can't switch dark mode; ask on the PC"). The same answer is given when the character calls an unrelated tool that this device does have (muting the sound when you asked for dark mode); that tool is not run. A tool that the request does mention is run: for "turn the sound down and close Chrome" the sound goes down and the answer says Chrome cannot be closed here.

**When the character says nothing after using tools, the server says a short line instead.** If something you asked for was done, it says `요청하신 작업을 처리했어요.` ("I took care of it"). If it only looked something up, it says what it found, such as `확인한 결과예요. 음량 50%` ("here is what I found: volume 50%"). Results that come back in English have their names turned into Korean and only the numbers read out. When there is nothing to read, or the result is something it does not read aloud (clipboard, file or web content), it says `확인은 했는데 결과를 정리하지 못했어요.` ("I checked but could not put the result together"). If nothing worked, it says so with the reason, such as `요청하신 작업을 하지 못했어요. 확인 창에서 취소됐어요.` ("I couldn't do it; it was cancelled in the confirmation window").

**Jarvis turns use temperature 0.7.** A lower temperature suits picking tools and values, so this is used only for Jarvis turns that carry tools, separately from Temperature in the Sampling table above. Plain chat still uses the value in the table.

| Tool | What it does |
|---|---|
| Memory management | Adds to or deletes from the memory list when you say "remember that" or "forget that". The rules are in [Memory](memory.md) |
| File viewing | Shows the character a picture (png, jpg) or reads the text of a PDF or DOCX document |
| Scheduled routine | Runs a saved routine together with an alarm or reminder when it goes off |

**Documents are read by the server itself.** So they are read only when the client is on the same computer as the server; a client connecting from another device can only show pictures. Text is read 1,800 characters at a time; for a long document, ask the character to read on. Only the first 20,000 characters of a document are read, and only the first 300 pages of a PDF. PDFs need `pypdf` installed on the server; without it, the character says it cannot read PDFs. A PDF made of scanned images has no text and cannot be read.

**Pictures are uploaded by the client to the server.** This is the same path as pictures attached to a chat, so the limit is 20MB. An older client without this feature answers that it does not support attaching files. Even a picture attached to a chat cannot be seen if it is not PNG or JPG (webp and so on); the character asks you to send it again as PNG or JPG.

**A routine containing a step that asks for confirmation is not scheduled.** A scheduled routine may run when nobody is there. The server and the client each look at the routine, and if either one finds a step that needs confirmation, scheduling is refused with the reason.

- A step set to ask for confirmation, such as emptying the Recycle Bin
- An alias registration step. It always asks, whatever the confirmation settings
- A step that opens an app by an alias or Start menu name when the client does not send its own verdict. The server cannot tell what that name really opens. Apps and documents written as a full path are judged by the server itself

Older clients that do not tell the server what a routine contains cannot schedule routines. A scheduled routine is run by the client when the alarm goes off.

Viewing clipboard history, reading text on screen (OCR) and turning on Night light always failed on Windows, so those tools were removed from the list. For Night light, ask the character to open its settings page.

## Common problems

| Symptom | Where to look |
|---|---|
| The model list is empty | Is the structure `Models/LLM/<folder>/`? The files need to be wrapped in a folder |
| Startup fails with `mmproj GGUF not found` | Put an mmproj file in the model folder, or use a model downloaded from the Library tab |
| `LoRA file not found` | The file was moved. Set LoRA to `(None)` and download it again |
| The first answer is unusually slow | That is the model being loaded into memory for the first time. It is faster from the second answer on |
| Jarvis does not use tools | If there is a Jarvis warning under the Context field, raise it well above that value |
