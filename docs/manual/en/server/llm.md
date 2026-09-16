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

**Context affects memory the most.** Reduce it first when memory is short. If you use Jarvis, though, 16k or above is recommended; tools stop working reliably below that. 70% of the context is the chat history budget; the rest goes to the character setup, memory and tool descriptions.

Changing **cache quantization** from `f16` to `q8_0` nearly halves cache memory with almost no loss in answer quality. `q4_0` saves more, but quality may drop slightly in long conversations.

**CPU threads** makes almost no difference when the whole model is on the graphics card. Only when you lower GPU layers to run part of it on the CPU should you raise it, to the number of physical cores.

## Sampling

How predictable or free the answers are.

| Item | What it is | Default |
|---|---|---|
| Temperature | Higher is freer, lower is more predictable | 0.8 |
| Top K / Top P / Min P | How wide the pool of candidate next words is | 40 / 0.9 / 0.05 |
| Repetition Penalty | How strongly repeating itself is discouraged | 1.05 |
| Presence / Frequency Penalty | How strongly words already used are avoided | 0 / 0 |

**The defaults are fine for most people.** If the character repeats itself, raise Repetition Penalty to about 1.1. If it says nonsense, lower Temperature to about 0.6. Change one thing at a time so you can tell what had an effect.

## GPU

| Item | What it sets |
|---|---|
| Backend | Auto / Vulkan / CUDA |
| Multi-GPU split mode | Layer split / Row split |
| Use / Ratio | Whether to use each card, and how the work is shared |

**Leave the backend on Auto.** On an NVIDIA card with the CUDA files downloaded from the Library tab it uses CUDA, otherwise Vulkan. In Auto mode, if CUDA fails to start it retries once with Vulkan, so the server never fails to come up for that reason alone.

If you force CUDA, startup is refused when a non-NVIDIA card is mixed in or the CUDA files are missing.

**Row split** can only be chosen on CUDA with two or more cards. With two cards it is usually faster than layer split. Vulkan does not support it and falls back to layer split automatically.

With several cards you can untick **Use** or share the load with **Ratio**. At least one card must stay on.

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

## Common problems

| Symptom | Where to look |
|---|---|
| The model list is empty | Is the structure `Models/LLM/<folder>/`? The files need to be wrapped in a folder |
| Startup fails with `mmproj GGUF not found` | Put an mmproj file in the model folder, or use a model downloaded from the Library tab |
| `LoRA file not found` | The file was moved. Set LoRA to `(None)` and download it again |
| The first answer is unusually slow | That is the model being loaded into memory for the first time. It is faster from the second answer on |
| Jarvis does not use tools | If the context is under 16k, raise it |
