# Fitting into VRAM

Read this when you are told memory is short and you do not know what to cut first.

## What uses the memory

Three parts.

| Part | What it is |
|---|---|
| Model weights | The chat model file itself. The biggest by far |
| KV cache | The space that holds the conversation. Scales with context |
| Auxiliary models | Speech synthesis, emotion analysis, speech recognition |

**Estimated VRAM** in the LLM tab is the sum of these three.

```
Estimated 36.6 / 47.4GB (LLM 32.3 · TTS 1.9 · Emotion 0.6 · ASR 1.9)
```

## What the auxiliary models take

Measured figures. They vary a little by card and configuration.

| Auxiliary model | Roughly | How to reduce it |
|---|---|---|
| Speech synthesis (TTS) | About 1.9GB | CPU mode or No, in the TTS / Filter / RAG tab |
| Emotion analysis | About 0.6GB | CPU mode, in the same tab |
| Speech recognition (ASR) | About 1.9GB | Off, in the Speech recognition tab |
| Speaker recognition | 0 | Always runs on the CPU |

Moving all three to the CPU or turning them off **recovers about 4.4GB** for the chat model.

## Reading the estimate

| Reading | Meaning |
|---|---|
| Under 90% of capacity | Comfortable |
| 90% or more | Warning. Another program could push you over |
| Over 100% | The server will not start |

**It is an approximation from weights and cache only.** Drivers and other programs are not counted, so leave roughly 10% spare. Leave more if you also game or edit video.

## What to cut, in order

Most effective first. Work down the list.

1. **Reduce the context** — `Context` in the LLM tab. The fastest win. But do not go below 16k if you use Jarvis
2. **Lower the cache quantization** — from `f16` to something smaller. Answer quality barely changes
3. **Move auxiliary models to the CPU** — see the table above. A slightly slower voice buys you several GB
4. **Use a smaller chat model** — take one size down in the Library tab
5. **Switch to API mode** — conversation moves to an external service, with the privacy and cost that implies

## Why not to turn on Full SWA cache

The LLM tab has a setting called `Full SWA cache`. Turning it on reduces per-request latency, which sounds tempting, but **it is off by default and is best left that way.**

With a generous context it needs more than 10GB extra. In measurements, memory saturated and generation became markedly slower instead. Consider it only when memory is plentiful.

## On a low-spec machine

When trimming is not enough, change the setup itself. See [Running on low-spec hardware](low-spec.md).
