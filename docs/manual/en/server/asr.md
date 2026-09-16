# Speech recognition

Turns microphone audio into text. When you turn the microphone on in the client and speak, the audio arrives here.

![Speech recognition tab](../images/server/asr.png)

## On and off

With **Use speech recognition** set to `No` you cannot talk out loud. If you only ever type, leaving it off is kinder to your graphics memory.

The current state (`stopped` and so on) is printed in small text beside the heading.

## Choosing a model

| Model | Size | Note |
|---|---|---|
| Qwen3-ASR-0.6B | About 1GB | Default, included in the required files |
| 1.7B | Larger | Downloaded separately from this tab |

**The default model is accurate enough for most people.** Consider the larger one only for unusual speech or a noisy room.

Download the larger model with the **Download** button under **1.7B model download**.

## GPU

With several cards, choose which one handles speech recognition.

## When nothing happens

If speaking produces no reaction, check in this order.

1. Is **Microphone** on in the client's tray menu
2. Is the right microphone selected in the client's **Sound** tab
3. Is **Use speech recognition** on here
4. If you registered your voice in the client's **Voice** tab, is the strictness too high

With a registered voice, other people are ignored on purpose. If your own voice is being ignored, press **Auto-calibrate** in the client.
