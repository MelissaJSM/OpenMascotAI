# Listening - speech recognition

The 'Listening' card at the bottom of the Voice & listening tab. When you turn on the microphone in the character app and speak, the sound comes to the server and is turned into text. For the voice side, see [Voice & listening](tts-filter-rag.md).

## Turning it on and off

**'Use speech recognition' must be `Yes` to talk to the character by voice. On a fresh install it is `No`.** Set it to `Yes` and press [Apply settings]. If the server is on, it restarts. If you only chat by text, leaving it off is better for graphics memory.

'Status' on the right of the card shows the current state, in the same words as the parts row of the Home status card.

| Status | Meaning |
|---|---|
| disabled | 'Use speech recognition' is `No` |
| off | It is turned on, but the server is off. Click [Start] on Home |
| starting | Speech recognition is getting ready |
| ready | You can talk to the character |
| problem | Speech recognition could not start. See the 'Something went wrong' card on Home |

As the note under the card says, turn on 'Microphone' in the character app's tray menu to talk to the character. To have it respond only to your voice, register your voice under 'Respond to my voice only' on the 'Sound & mic' tab of the character app settings. The server makes that judgement, but the setting lives in the character app. The 'My-voice recognition model' it uses comes from the required files on the Downloads tab.

## How recognition works

When you stop speaking, the character app cuts out just that part and sends it. You do not need to hold a button. Very long sentences are recognised more accurately if you break them up.

**Only Korean is accepted.** If you speak another language, the server rejects it and the character app moves on without responding. To chat in English, type in the input box.

## With 'Show advanced' on

Turning on 'Show advanced' at the bottom left adds a 'Speech recognition details' card under the 'Listening' card.

| Field | What it does |
|---|---|
| Model size | Standard model (about 1GB) / Accurate model (about 2.5GB) |
| [Get the accurate model] | Downloads the accurate model. Its download status appears next to it |
| Graphics card for speech recognition | With several graphics cards, choose which one does the work |

**The standard model is good enough for Korean.** It is the 'Speech recognition model' among the required files on the Downloads tab. Consider the accurate model only if your pronunciation is unusual or your surroundings are noisy. It uses that much more graphics memory.

The accurate model is not on the Downloads tab; get it with [Get the accurate model] on this card. You can download it even while speech recognition is off. It cannot be chosen in the list before it is downloaded. If the accurate model was chosen earlier but is not downloaded, a warning starting with `The accurate speech recognition model isn't installed yet` appears on the 'Listening' card. Turned on like that, the server will not start, so download the accurate model or set 'Model size' back to the standard model and press [Apply settings].

## When it does not work

If nothing happens when you speak, check these in order.

1. Is 'Microphone' on in the character app's tray menu?
2. Is the right 'Microphone device' chosen on the 'Sound & mic' tab of the character app settings window?
3. Is 'Use speech recognition' here `Yes`, did you press [Apply settings], and does 'Status' say `ready`? If it says `off`, click [Start] on Home
4. If you registered your voice under 'Respond to my voice only', is the strictness set too high?

With a registered voice, other people's voices are ignored on purpose. If your own voice is being ignored, run the automatic calibration once under 'Respond to my voice only' in the character app.

If speech is recognised but turned into the wrong words, move the microphone closer to your mouth, or download the accurate model, choose it under 'Model size' and press [Apply settings].
