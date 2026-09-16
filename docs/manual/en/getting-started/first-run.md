# First run

With both parts installed, it is time to talk.

## The order, briefly

1. Press **Start** in the control panel's **Monitoring** tab
2. Run `OpenMascotAI.exe`
3. Type into the box beside the character

If the server is off, the character cannot answer. The server always comes first.

## Set up the character

Deciding what the character calls you and how it speaks makes a large difference. Do it in the control panel's [Character](../server/character.md) tab.

![Character tab](../images/server/character.png)

Put your name under **User information** at the top — this is what the character will call you. Fill in **Character name** and **Character information** below, then press **Generate concept**. A description of the character is written from what you entered.

The result lands in **Character concept** at the bottom. That text is what actually reaches the model, so edit any sentence you do not like. When you are happy, press **Apply settings** at the bottom left to save.

Empty fields are simply skipped. A name and a personality are enough to start.

## Your first conversation

Type anything into the box beside the character.

![A conversation in progress](../images/client/chat.png)

The reply takes a few seconds. A small face appears above the character showing its current mood; expressions and motions follow the same mood.

The very first reply is unusually slow because the model is being loaded into memory. It speeds up after that.

## Turn on the voice

If replies arrive as text but no sound comes out, check two places.

- The control panel's **TTS / Filter / RAG** tab, in case **Use TTS** is set to `No`
- The client's **Sound** tab, in case the output device is wrong

Press **Sound test** in the Sound tab to hear whether the selected device works.

## Learn the tray menu

Everything you reach for often is in the tray icon's right-click menu.

![Tray menu](../images/client/tray-menu.png)

Four are worth knowing on day one.

| Item | What it does |
|---|---|
| Microphone | Lets you talk out loud |
| RealTalk | The character watches your screen and speaks up |
| Jarvis Mode | Lets you ask it to set reminders, launch apps and so on |
| Bring to center | Recovers the character when it goes off-screen |

You do not have to turn RealTalk and Jarvis on right away. Get used to plain conversation first, then add them one at a time.
