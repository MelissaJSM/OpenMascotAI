# Running on low-spec hardware

How to use this on a computer without a generous graphics card.

## Decide first

Start by finding out whether your machine can run the chat model at all. Select the model you want in the LLM tab and read **Estimated VRAM**.

| Situation | What to do |
|---|---|
| Fits within capacity | Use it as is |
| Slightly over | Trim it using [Fitting into VRAM](vram.md) |
| Far over | Go straight to [API mode](../server/api-mode.md) |

## The Low spec button

Switching to API mode reveals two buttons in the Monitoring tab.

| Button | What it does |
|---|---|
| Low spec | Moves speech synthesis and emotion analysis to the CPU and turns speech recognition off, in one go |
| Restore | Puts back the settings from before Low spec was pressed |

**Both need Apply settings to take effect.** Speech synthesis that is already off is left alone.

With nothing remembered, **Restore** falls back to speech synthesis on GPU, emotion analysis on GPU and speech recognition on.

The two buttons **only appear in API mode.** In local mode, change each setting in its own tab.

## Doing it by hand

| Where | What to change |
|---|---|
| TTS / Filter / RAG tab | Use TTS to `CPU mode` or `No` |
| TTS / Filter / RAG tab | Emotion analysis to `CPU mode` |
| Speech recognition tab | Use speech recognition to `No` |
| LLM tab | Reduce context, lower cache quantization |

## What you give up

| Change | Cost |
|---|---|
| Speech synthesis on CPU | The voice takes longer to arrive |
| Speech synthesis off | No voice. Text only |
| Emotion analysis on CPU | Almost nothing. The model is small |
| Speech recognition off | You cannot talk out loud |
| Smaller context | Less conversation remembered. Jarvis uses tools poorly |
| API mode | Conversations leave your machine and cost money |

**Moving emotion analysis to the CPU costs the least.** It frees 0.6GB for almost nothing, so start there.

## If that is still not enough

Download a smaller chat model from the Library tab. Forcing a large model into saturated memory is often slower than running a small one comfortably.
