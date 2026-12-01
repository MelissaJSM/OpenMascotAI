# Running on low-spec hardware

How to use this on a computer without a generous graphics card.

## Decide first

Start by finding out whether your machine can run the chat model at all. Choose the model you want on the control panel's Chat model tab and read the 'Graphics memory' estimate.

| Situation | What to do |
|---|---|
| Fits within capacity | Use it as is |
| Slightly over | Trim it using [Fitting into VRAM](vram.md) |
| Far over | Download a smaller size, [add a smaller model yourself](../server/llm.md#adding-a-model-yourself), or go to an [external service](../server/api-mode.md) |

The chat model on the Downloads tab (Qwen3.8 27B) needs around 12GB of graphics memory at 1-bit, 16GB at 2-bit, 20GB at 3-bit and 24GB at 4-bit. Smaller sizes give worse replies, so pick the largest your memory allows. On a card smaller than 12GB, add a smaller model yourself and check it with the estimate above first. With no graphics card at all, or only integrated graphics, an external service is effectively the only route.

## The Low spec button

Choosing [External service (API)] at the top of the Chat model tab reveals two buttons on the same card.

| Button | What it does |
|---|---|
| [Low spec] | Moves the voice from the graphics card to the CPU (left alone if already off), emotion analysis to the CPU and turns speech recognition off, in one go |
| [Undo Low spec] | Puts back the settings from before [Low spec] was pressed |

A note under the buttons says the same in one line ([Low spec] frees graphics memory, [Undo Low spec] puts back the settings from before it).

**Press [Apply settings] to take effect.** The result notice then says what changed, and before you apply you can undo it with the other button. [Undo Low spec] works from the values the browser remembered before [Low spec] was pressed. With nothing remembered, it puts the voice and emotion analysis back on the graphics card and turns speech recognition on.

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

The character app that draws the character uses the graphics card and CPU too. Trim it on the 'Graphics' tab of the settings window. In the basic view the only setting that affects the load is 'Display quality'; details such as the max frame rate appear with 'Show advanced' on.

| Item | Worth knowing |
|---|---|
| Max frame rate | 60fps on a fresh install. If a laptop battery drains fast, lower this first. With 'Show advanced' on, it is in the 'Frame rate' card |
| Display quality | `Lowest` through `Highest` all turn vertical sync off. Choosing `Lowest`, `Low` or `Normal` sets the max frame rate to 30, 45 or 60fps. `Custom` starts with vertical sync on, so the max frame rate field is hidden |
| Smooth jagged edges (anti-aliasing) | The default `High` and below use none; only `Very high` and `Highest` use MSAA 8x. If a VRM (3D) character's edges look jagged, choose `Very high` |

## If that is still not enough

Download a smaller chat model from the Downloads tab. Forcing a large model into saturated memory is often slower than running a small one comfortably.
