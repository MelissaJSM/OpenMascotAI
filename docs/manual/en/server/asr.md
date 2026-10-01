# Speech recognition

The part that turns your voice from the microphone into text. When you turn the microphone on in the client and speak, the sound comes here to be processed.

![Speech recognition tab](../images/server/asr.png)

## Turning it on and off

**Use speech recognition** must be `Yes` for you to talk by voice. **On a fresh install it is `No`.** If you only chat by text, leaving it off is kinder to graphics memory.

The current state (`running`, `off` and so on) is shown in small text beside the title, in the same words as the Monitoring tab lights. If it says `off` even though it is on, restart the server.

## Choosing a model

| Model | Size | Note |
|---|---|---|
| Qwen3-ASR-0.6B | About 1GB | Default. Included in Required files |
| Qwen3-ASR-1.7B | About 2.5GB | Downloaded separately at the bottom of this tab |

**The default model is enough for Korean recognition.** Consider the large model only for unusual pronunciation or a noisy environment. The large model uses correspondingly more graphics memory.

To get the large model, press **Download** in the **1.7B model download (optional)** card below, then pick it in the dropdown above once it has arrived.

## GPU selection

With several graphics cards, choose which one handles it. Leave it unset and it is automatic.

## How recognition works

When you stop speaking, the client cuts out just that stretch and sends it. There is no button to hold down. Very long sentences are recognised more accurately if you break them up.

**Only Korean is accepted.** Speech in another language is rejected by the server and the client moves on without any reaction. To chat in English, type in the input box.

If you register your voice in the client's **Voice** tab, other people's voices are filtered out before they get this far. That decision is made by the server, not the client, but the setting lives on the client side.

## When it does not work

If nothing happens when you speak, check in order.

1. Is **Microphone** turned on in the client's tray menu?
2. Is the microphone device right in the **Sound** tab of the client's settings window?
3. Is **Use speech recognition** set to `Yes` here, and did you press Apply settings?
4. If you registered your voice in the client's **Voice** tab, is the strictness too high?

If you have registered your voice, other people's voices are ignored on purpose. If your own voice is ignored too, try pressing **Auto-calibrate** once.

If it recognises you but writes the wrong words, bring the microphone closer to your mouth, or try the 1.7B model.
