# Fitting into VRAM

Read this when you are told memory is short and you do not know what to cut first.

## What uses the memory

Three parts.

| Part | What it is |
|---|---|
| Model weights | The chat model file itself. The biggest by far, and almost the same as the file size |
| KV cache | The space that holds the conversation. Scales with context length |
| Auxiliary models | The voice, emotion analysis, speech recognition |

The 'Graphics memory' estimate on the 'Chat model' card of the control panel's Chat model tab is the sum of these three.

```
Estimated 36.6 / 47.4GB — enough room
Chat model 32.3 · Voice 1.9 · Emotion analysis 0.6 · Speech recognition 1.9GB
```

## What the auxiliary models take

Measured figures. They vary a little by card and configuration.

| Auxiliary model | Roughly | How to reduce it |
|---|---|---|
| Voice | About 1.9GB | On the Voice & listening tab, set 'Runs on' to the CPU, or 'Use voice' to `No` |
| Emotion analysis | About 0.6GB | The CPU, on the 'Emotion analysis' card of the same tab ('Show advanced') |
| Speech recognition, standard model | About 1.9GB | Off, on the 'Listening' card of the same tab |
| Speech recognition, accurate model | About 3.2GB | Go back to the standard model in 'Speech recognition details' ('Show advanced') |
| My-voice recognition | 0 | Always runs on the CPU |

Moving all three to the CPU or turning them off **recovers about 4.4GB** for the chat model.

A fresh install has the voice off, emotion analysis on the CPU and speech recognition off, so the auxiliary share is close to zero. Turn them on one at a time and watch how the estimate moves before you decide.

## Reading the graphics memory estimate

| Word at the end | Meaning |
|---|---|
| `enough room` | Under 90% of capacity |
| `may not be enough` | 90% or more. Another program could push you over |
| `likely won't start` | 100% or more. Starting as it is usually fails |

**It is a warning. It does not stop you starting.** The number is an approximation from weights and cache only, so drivers and other programs are not counted. Leave roughly 10% spare. Leave more if you also game or edit video.

Actual usage is shown under 'Graphics memory' on the Home status card once the server is running (for the load as well, turn on 'Show advanced' and look at 'GPU usage' on the Logs & diagnostics tab). If the estimate and the real figure differ a lot, another program is using the memory.

## What to cut, in order

Most effective first. Work down the list.

1. **Reduce the context** — the Context field in 'Performance & memory' on the Chat model tab ('Show advanced'). The fastest win. But if you use Jarvis, stop before the Jarvis warning appears under the field (the starting value is 13312)
2. **Lower the cache quantization** — from `f16` to `q8_0`. The cache halves and answer quality barely changes
3. **Move auxiliary models to the CPU** — see the table above. A slightly slower voice buys you several GB
4. **Use a smaller chat model** — take one size down on the Downloads tab
5. **Switch to an external service** — only the conversation moves to an [external service](../server/api-mode.md). It leaves your machine and costs money

The graphics memory estimate updates as soon as you change something, so you can read the number before pressing [Apply settings].

## With two cards

In 'Graphics card details' on the Chat model tab ('Show advanced') you can split the chat model across two cards, and the voice, emotion analysis and speech recognition can each be pointed at a different card on the advanced cards of the Voice & listening tab. The usual arrangement is the chat model on the big card and the auxiliary models on the small one. The estimate is worked out per card.

## Why not to turn on Full SWA cache

'Performance & memory' on the Chat model tab ('Show advanced') has a setting called `Full SWA cache`. Turning it on reduces per-request latency, which sounds tempting, but **it is off by default and is best left that way.**

With a generous context it needs more than 10GB extra. In measurements, memory saturated and generation became markedly slower instead. Consider it only when memory is plentiful.

## On a low-spec machine

When trimming is not enough, change the setup itself. See [Running on low-spec hardware](low-spec.md).
