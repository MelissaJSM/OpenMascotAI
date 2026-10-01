# Running on low-spec hardware

How to use this on a computer without a generous graphics card.

## Decide first

Start by finding out whether your machine can run the chat model at all. Select the model you want in the LLM tab and read **Estimated VRAM**.

| Situation | What to do |
|---|---|
| Fits within capacity | Use it as is |
| Slightly over | Trim it using [Fitting into VRAM](vram.md) |
| Far over | Download a smaller model, or go to [API mode](../server/api-mode.md) |

The smallest model (Gemma4 E2B) runs even on a 6GB-class card. With no graphics card at all, or only integrated graphics, API mode is effectively the only route.

## The Low VRAM button

Switching to API mode reveals two buttons in the Monitoring tab.

| Button | What it does |
|---|---|
| Low VRAM | Moves speech synthesis to the CPU (left alone if already off), emotion analysis to the CPU and turns speech recognition off, in one go |
| Restore | Puts back the settings from before Low VRAM was pressed |

**Press Apply settings to take effect.** Restore works from the values the browser remembered before Low VRAM was pressed. With nothing remembered, it falls back to speech synthesis on GPU, emotion analysis on GPU and speech recognition on.

The two buttons **only appear in API mode.** In local mode, change each setting in its own tab.

## Doing it by hand

You can also set each one yourself without the buttons.

| Where | What to change |
|---|---|
| Voice/Emotion/Search tab | Use TTS to `CPU mode` or `No` |
| Voice/Emotion/Search tab | Emotion analysis to `CPU mode` |
| Speech recognition tab | Use speech recognition to `No` |
| LLM tab | Reduce the context and set cache quantization to `q8_0` |

## What you give up

| Change | Cost |
|---|---|
| Speech synthesis on CPU | Each sentence takes several seconds longer to become sound |
| Speech synthesis off | No voice. Text only |
| Emotion analysis on CPU | Almost nothing. The model is small |
| Speech recognition off | You cannot talk out loud. Typing still works |
| Smaller context | Less conversation remembered. Jarvis uses tools poorly |
| Smaller model | Simpler speech, and Jarvis tool calls become unreliable |
| API mode | Conversations leave your machine and cost money |

**Moving emotion analysis to the CPU costs the least.** It frees 0.6GB for almost nothing, so start there. A fresh install is already on the CPU.

## When CPU and RAM matter too

With speech synthesis on the CPU, a laptop with few cores answers noticeably late. In that case you are better off turning TTS off and chatting in text.

You can also load only some of the chat model's layers onto the GPU and run the rest on the CPU (GPU layers in the LLM tab), but generation slows down so much that it is not recommended for conversation.

## Lightening the character side

The client that draws the character uses the graphics card and CPU too. Trim it in the **Graphics** tab of the settings window.

| Item | Worth knowing |
|---|---|
| Frame limit | 60fps on a fresh install. If a laptop battery drains fast, lower this first |
| Preset | `VeryLow` through `Ultra` all turn VSync off. Choosing `VeryLow`, `Low` or `Medium` sets the frame limit to 30, 45 or 60fps. `Custom` starts with VSync on, so the frame limit field is hidden |
| Anti-aliasing | The default `High` and below use none; only `VeryHigh` and `Ultra` use MSAA 8x. If a VRM (3D) character's edges look jagged, choose `VeryHigh` |
| Dynamic resolution | Shown only when anti-aliasing is MSAA. It has no effect with the graphics API in use (D3D11), and the field says so as well |

## If that is still not enough

Download a smaller chat model from the Library tab. Forcing a large model into saturated memory is often slower than running a small one comfortably.
