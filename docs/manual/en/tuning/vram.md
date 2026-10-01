# Fitting into VRAM

Read this when you are told memory is short and you do not know what to cut first.

## What uses the memory

Three parts.

| Part | What it is |
|---|---|
| Model weights | The chat model file itself. The biggest by far, and almost the same as the file size |
| KV cache | The space that holds the conversation. Scales with context length |
| Auxiliary models | Speech synthesis, emotion analysis, speech recognition |

**Estimated VRAM** in the LLM tab is the sum of these three.

```
Estimated 36.6 / 47.4GB (LLM 32.3 · TTS 1.9 · Emotion 0.6 · ASR 1.9)
```

## What the auxiliary models take

Measured figures. They vary a little by card and configuration.

| Auxiliary model | Roughly | How to reduce it |
|---|---|---|
| Speech synthesis (TTS) | About 1.9GB | CPU mode or No, in the Voice/Emotion/Search tab |
| Emotion analysis | About 0.6GB | CPU mode, in the same tab |
| Speech recognition (ASR) 0.6B | About 1.9GB | Off, in the Speech recognition tab |
| Speech recognition (ASR) 1.7B | About 3.2GB | Go back to 0.6B |
| Speaker recognition | 0 | Always runs on the CPU |

Moving all three to the CPU or turning them off **recovers about 4.4GB** for the chat model.

A fresh install has TTS off, emotion analysis on the CPU and speech recognition off, so the auxiliary share is close to zero. Turn them on one at a time and watch how Estimated VRAM moves before you decide.

## Reading the Estimated VRAM card

| Reading | Meaning |
|---|---|
| No mark | Under 90% of capacity. Comfortable |
| `may run short` | 90% or more. Another program could push you over |
| `likely to fail to start` | Over 100%. Starting as it is usually fails |

**It is a warning. It does not stop you starting.** The number is an approximation from weights and cache only, so drivers and other programs are not counted. Leave roughly 10% spare. Leave more if you also game or edit video.

Actual usage is shown under **GPU usage** in the Monitoring tab once the server is running. If the estimate and the real figure differ a lot, another program is using the memory.

## What to cut, in order

Most effective first. Work down the list.

1. **Reduce the context** — `Context` in the LLM tab. The fastest win. But if you use Jarvis, stop before the Jarvis warning appears under the field (the default is 13312)
2. **Lower the cache quantization** — from `f16` to `q8_0`. The cache halves and answer quality barely changes
3. **Move auxiliary models to the CPU** — see the table above. A slightly slower voice buys you several GB
4. **Use a smaller chat model** — take one size down in the Library tab
5. **Switch to API mode** — only the conversation moves to an external service. It leaves your machine and costs money

Estimated VRAM updates as soon as you change something, so you can read the number before pressing Apply settings.

## With two cards

In the GPU card of the LLM tab you can split the chat model across two cards, and TTS, emotion analysis and speech recognition can each be pointed at a different card in their own tabs. The usual arrangement is the chat model on the big card and the auxiliary models on the small one. Estimated VRAM is worked out per card.

## Why not to turn on Full SWA cache

The LLM tab has a setting called `Full SWA cache`. Turning it on reduces per-request latency, which sounds tempting, but **it is off by default and is best left that way.**

With a generous context it needs more than 10GB extra. In measurements, memory saturated and generation became markedly slower instead. Consider it only when memory is plentiful.

## On a low-spec machine

When trimming is not enough, change the setup itself. See [Running on low-spec hardware](low-spec.md).
