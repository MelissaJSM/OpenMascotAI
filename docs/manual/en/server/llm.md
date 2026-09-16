# LLM — local model

Where you choose and tune the model that produces conversation. This page covers running it on your own graphics card. To borrow an external service, see [API mode](api-mode.md).

![LLM tab](../images/server/llm.png)

## Choosing a model

The **Model** dropdown lists folders under `Models/LLM`. One folder is one model.

Once selected, the files found in that folder are shown just below.

| Label | What it is |
|---|---|
| Core | The main file that produces text |
| mmproj | Used for looking at images |
| MTP | Used to produce answers faster |

You never name files yourself. They are found inside the folder.

| Button | What it does |
|---|---|
| Refresh | Reads the folder again, for a model you just added |
| Open folder | Opens the selected model's folder in Explorer |

## LoRA

A file that gives the character its manner of speech. Downloaded from the Library tab, it is stored inside the model folder and appears in this dropdown.

Choosing `(none)` runs the plain model. If the character sounds flat, check whether LoRA is switched off.

## Use MTP

Guesses ahead and skips work when the guess is right, which raises speed. Only available when the model folder contains an MTP file.

## Full SWA cache

Keeps the whole cache resident. Per-request latency drops and the first response to a long prompt arrives sooner, but **it uses considerably more graphics memory.**

It is off by default. In measurements, turning it on with a generous context saturated memory and made generation markedly slower instead. Leave it off unless memory is plentiful.

## Parameters

| Item | What it is |
|---|---|
| Context | How much conversation can be held at once |
| CPU threads | How many CPU cores to use |
| Cache quantization | How much the cache is compressed |
| GPU layers | How many layers go on the graphics card (-1 for all) |

**Context affects memory the most.** Reduce it first when memory is short. If you use Jarvis, keep it at 16k or above — tools stop working reliably below that.

Lowering **cache quantization** from `f16` saves memory with almost no loss in answer quality.

## Sampling

How predictable or free the answers are: Temperature, Top K, Top P, Min P, Repetition Penalty and others.

**The defaults are fine for most people.** If the character repeats itself, raise Repetition Penalty a little. If it says nonsense, lower Temperature.

## GPU

| Item | What it sets |
|---|---|
| Backend | Auto / Vulkan / CUDA |
| Multi-GPU split mode | How work is divided across several cards |
| Use / Ratio | Whether to use each card, and how much |

**Leave the backend on Auto.** It reads your driver and picks. On an NVIDIA card with the CUDA files downloaded it uses CUDA, otherwise Vulkan.

**Row split** requires two or more cards.

## Estimated VRAM

Below the GPU card is the memory this configuration is expected to need.

```
Estimated 36.6 / 47.4GB (LLM 32.3 · TTS 1.9 · Emotion 0.6 · ASR 1.9)
```

It adds up not just the chat model but speech synthesis, emotion analysis and speech recognition too. Above 90% of capacity you get a warning; above 100% the server will not start.

It is an approximation from weights and cache only. Drivers and other programs are not included, so leave some headroom.

For ways to bring it down, see [Fitting into VRAM](../tuning/vram.md).
