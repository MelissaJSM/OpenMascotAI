# Running on low-spec hardware

How to use this on a computer without a generous graphics card.

## Decide first

Start by finding out whether your machine can run the chat model at all. Choose the model you want on the control panel's Chat model tab and read the 'Graphics memory' estimate.

| Situation | What to do |
|---|---|
| Fits within capacity | Use it as is |
| Slightly over | Trim it using [Fitting into VRAM](vram.md) |
| Far over | Download a smaller model, or go to an [external service](../server/api-mode.md) |

The smallest model (Gemma4 E2B) runs even on a 6GB-class card. With no graphics card at all, or only integrated graphics, an external service is effectively the only route.

## The Low spec button

Choosing [External service (API)] at the top of the Chat model tab reveals two buttons on the same card.

| Button | What it does |
|---|---|
| [Low spec] | Moves the voice from the graphics card to the CPU (left alone if already off), emotion analysis to the CPU and turns speech recognition off, in one go |
| [Restore] | Puts back the settings from before [Low spec] was pressed |

**Press [Apply settings] to take effect.** The result notice then says what changed, and before you apply you can undo it with the other button. [Restore] works from the values the browser remembered before [Low spec] was pressed. With nothing remembered, it puts the voice and emotion analysis back on the graphics card and turns speech recognition on.

The two buttons **only appear when an external service is chosen.** When conversations run on this computer, change each setting yourself as below.

## Doing it by hand

You can also set each one yourself without the buttons.

| Where | What to change |
|---|---|
| 'Voice' card on the Voice & listening tab | 'Runs on' to the CPU, or 'Use voice' to `No` |
| 'Emotion analysis' card on the Voice & listening tab ('Show advanced') | 'Emotion analysis device' to the CPU |
| 'Listening' card on the Voice & listening tab | 'Use speech recognition' to `No` |
| 'Performance & memory' on the Chat model tab ('Show advanced') | Reduce the context and set cache quantization to `q8_0` |

## What you give up

| Change | Cost |
|---|---|
| Voice on the CPU | Each sentence takes several seconds longer to become sound |
| Voice off | No voice. Text only |
| Emotion analysis on CPU | Almost nothing. The model is small |
| Speech recognition off | You cannot talk out loud. Typing still works |
| Smaller context | Less conversation remembered. Jarvis uses tools poorly |
| Smaller model | Simpler speech, and Jarvis tool calls become unreliable |
| External service | Conversations leave your machine and cost money |

**Moving emotion analysis to the CPU costs the least.** It frees 0.6GB for almost nothing, so start there. A fresh install is already on the CPU.

## When CPU and RAM matter too

With the voice made on the CPU, a laptop with few cores answers noticeably late. In that case you are better off turning the voice off and chatting in text.

You can also load only some of the chat model's layers onto the GPU and run the rest on the CPU (GPU layers in 'Performance & memory' on the Chat model tab), but generation slows down so much that it is not recommended for conversation.

## Lightening the character side

The client that draws the character uses the graphics card and CPU too. Trim it in the **Graphics** tab of the settings window.

| Item | Worth knowing |
|---|---|
| Frame limit | 60fps on a fresh install. If a laptop battery drains fast, lower this first |
| Preset | `VeryLow` through `Ultra` all turn VSync off. Choosing `VeryLow`, `Low` or `Medium` sets the frame limit to 30, 45 or 60fps. `Custom` starts with VSync on, so the frame limit field is hidden |
| Anti-aliasing | The default `High` and below use none; only `VeryHigh` and `Ultra` use MSAA 8x. If a VRM (3D) character's edges look jagged, choose `VeryHigh` |
| Dynamic resolution | Shown only when anti-aliasing is MSAA. It has no effect with the graphics API in use (D3D11), and the field says so as well |

## If that is still not enough

Download a smaller chat model from the Downloads tab. Forcing a large model into saturated memory is often slower than running a small one comfortably.
