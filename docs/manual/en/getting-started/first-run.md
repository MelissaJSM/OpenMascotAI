# First run

With both parts installed, it is time to talk.

## The order, briefly

1. Check the character on the control panel's **Character** tab (a new install already has the default character Hiyori, so you can keep it; to change it, do so before starting the server)
2. Click [Start] on the control panel's **Home**
3. Run `OpenMascotAI.exe`
4. Type into the box beside the character

This is the same order as the 'First-time setup' card on Home: ③ Set up your character, then ⑤ Start the server, then ⑥ Open the character app.

If the server is off, the character cannot answer. The server always comes first. If you start the character app while the server is off, the start screen tells you so and shows what to do ([Start screen](../client/guide.md#start-screen)).

## Set up the character

Deciding what the character calls you and how it speaks, before you start talking, makes conversations far more natural. Do it in the control panel's [Character](../server/character.md) tab.

![Character tab](../images/server/character.png)

A new install already has the default character **Hiyori**: 'Character name' is `히요리` and 'Character concept' holds Hiyori's description, so step ③ of 'First-time setup' on Home is done from the start, and the character app shows Hiyori (a free Live2D sample model). You can start talking right away. Hiyori's description is written in Korean and has her call you '오빠' (big brother); to change how she addresses you, edit that part of the 'Character concept' text. To make your own character instead, change the name and concept as below, and change the looks in the 'Character' tab of the character app's settings window ([Swapping the character](../client/guide.md#swapping-the-character)).

On the 'Names' card at the top, put what the character should call you in 'My name' and the character's name in 'Character name'. Fill in fields such as personality and speech style on the 'Concept material' card below, then click [Create concept]. A description of the character is written from what you entered. When conversations run on this computer, a concept can only be created **while the server is off**, so it is easiest to do this before you start the server. If the server is on, [Pause the server] appears.

The result lands in 'Character concept' below. That text is what the conversation actually uses, so edit any sentence you do not like. When you are happy, press [Apply settings] at the bottom left to save. Step ③ of 'First-time setup' on Home is done once the character name and concept are filled in.

Empty fields are simply left out. A personality is enough to start. One line in 'Things to avoid' such as "Do not talk like an assistant" changes the tone a great deal.

## Your first conversation

Type anything into the box beside the character. The input box appears when you move the mouse close to the character. To keep it visible all the time, set 'Input box' in the 'Speech bubble & input' card on the 'Character' tab of the settings window to `Always`.

![A conversation in progress](../images/client/chat.png)

The reply takes a few seconds. A small face appears above the speech bubble showing the character's current mood; expressions and motions follow the same mood.

The very first reply can be unusually slow because the model is being loaded into memory. It speeds up from the second one.

On the day's first connection to the server, the character greets you first in a sentence or two, and mentions today's plans if they are in its memory. If you would rather it did not, turn off 'Greet first on the day's first connection' on the 'General' tab of the settings window.

## Turn on the voice

**There is no voice at first.** The voice is off when installed. First make sure you installed the [voice engine packages](install-server.md#install-the-voice-engine-packages) from the server installation. Then check two places.

1. On the 'Voice' card of the control panel's **Voice & listening** tab, set 'Use voice' to `Yes` and press [Apply settings]. If the server is on, it restarts
2. On the character app's 'Sound & mic' tab, check that 'Output device' is right and press [Play] under 'Sound test'

If graphics memory is tight, choose 'CPU - slow, doesn't use graphics memory' under 'Runs on'. It is slower but uses no graphics memory.

To talk out loud, also set 'Use speech recognition' on the 'Listening' card of the same tab to `Yes` and press [Apply settings]. This too is off at first. Then turn on 'Microphone' in the tray menu.

## Learn the tray menu

Everything you reach for often is in the tray icon menu. Right-clicking the character opens the same menu.

![Tray menu](../images/client/context-menu.png)

Four are worth knowing on day one.

| Item | What it does |
|---|---|
| Microphone | Turns talking out loud on and off |
| RealTalk | The character watches your screen and speaks up first |
| Jarvis Mode | Lets you ask it to set reminders, launch apps and so on |
| Bring to center | Recovers the character when it goes off-screen |

You do not have to turn RealTalk and Jarvis on right away. Get used to plain conversation first, then add them one at a time.

The menu also has 'New conversation' for changing the subject, 'Mute voice' for turning just the voice off, 'Screen capture' for attaching a shot of the whole screen, and 'Pause talking first for 30 min' / 'Pause talking first for 1 hour' for a short break from the character talking first. The [Character app manual](../client/guide.md) covers them all.

## What to read next

- To swap the character or adjust expressions and motions, the [Character app manual](../client/guide.md)
- For what you can ask Jarvis to do, the [Jarvis command reference](../client/jarvis.md)
- If you see a message about running out of memory, [Fitting into VRAM](../tuning/vram.md)
- If you wonder what leaves your machine, [Privacy and network](../privacy.md)
