# First run

With both parts installed, it is time to talk.

## The order, briefly

1. Press **Start** in the control panel's **Monitoring** tab
2. Run `OpenMascotAI.exe`
3. Type into the box beside the character

If the server is off, the character cannot answer. The server always comes first.

## Set up the character

Deciding what the character calls you and how it speaks, before you start talking, makes conversations far more natural. Do it in the control panel's [Character](../server/character.md) tab.

![Character tab](../images/server/character.png)

Put your name under **User info** at the top — this is what the character will call you. Fill in **Character name** and **Character info** below, then press **Generate concept**. A description of the character is written from what you entered. In local mode, generation only works **while the server is stopped**, so it is easiest to do this before you start the server.

The result lands in **Character concept** at the bottom. That text is what actually reaches the model, so edit any sentence you do not like. When you are happy, press **Apply settings** at the bottom left to save.

Empty fields are simply skipped. A name and a personality are enough to start. One line in **Taboos** such as "Do not talk like an assistant" changes the tone a great deal.

## Your first conversation

Type anything into the box beside the character.

![A conversation in progress](../images/client/chat.png)

The reply takes a few seconds. A small face appears above the speech bubble showing the character's current mood; expressions and motions follow the same mood.

The very first reply can be unusually slow because the model is being loaded into memory. It speeds up from the second one.

On the day's first connection to the server, the character greets you first in a sentence or two, and mentions today's plans if they are in its memory. If you would rather it did not, turn off **First greeting of the day** in the settings window's **Other** tab.

## Turn on the voice

**There is no voice at first.** Speech synthesis is off when installed. First make sure you installed the [voice engine packages](install-server.md#install-the-voice-engine-packages) from the server installation. Then check two places.

1. In the control panel's **Voice/Emotion/Search** tab, set **Use TTS** to `GPU mode` and press **Apply settings**. The server restarts
2. In the client's **Sound** tab, check that the output device is right and press **Sound test**

If graphics memory is tight, `CPU mode` works instead of `GPU mode`. It is slower but uses no graphics memory.

To talk out loud, also set **Use speech recognition** to `Yes` in the control panel's **Speech recognition** tab. This too is off at first. Then turn on **Microphone** in the tray menu.

## Learn the tray menu

Everything you reach for often is in the tray icon menu. Right-clicking the character opens the same menu.

![Tray menu](../images/client/tray-menu.png)

Four are worth knowing on day one.

| Item | What it does |
|---|---|
| Microphone | Turns talking out loud on and off |
| RealTalk | The character watches your screen and speaks up first |
| Jarvis Mode | Lets you ask it to set reminders, launch apps and so on |
| Bring to center | Recovers the character when it goes off-screen |

You do not have to turn RealTalk and Jarvis on right away. Get used to plain conversation first, then add them one at a time.

The menu also has **New conversation** for changing the subject, **Quiet mode** for turning just the voice off, **Screen capture** for attaching a shot of the whole screen, and **Quiet for 30 min** / **Quiet for 1 hour** for a short break from the character speaking first. The [Client manual](../client/guide.md) covers them all.

## What to read next

- To swap the character or adjust expressions and motions, the [Client manual](../client/guide.md)
- For what you can ask Jarvis to do, the [Jarvis command reference](../client/jarvis.md)
- If you see a message about running out of memory, [Fitting into VRAM](../tuning/vram.md)
- If you wonder what leaves your machine, [Privacy and network](../privacy.md)
