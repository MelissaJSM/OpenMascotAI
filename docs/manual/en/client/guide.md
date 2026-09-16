# Client manual

A character that lives on your desktop and talks with you. It does not appear in the taskbar; it stays as a system tray icon.

This document covers everything on the character side. For server settings, see the control panel pages.

## What is on screen

![The character on the desktop](../images/client/desktop.png)

Four things.

- **The character** — sits on your desktop, always above other windows.
- **The input box** — beside the character. Type here to talk.
- **The speech bubble** — where replies appear. Close it with the `X` at the top right.
- **The emotion card** — the small face above the bubble, showing the character's current mood.

Down in the corner are the **status lights**, which show whether the server is connected and whether the microphone is on.

**Clicks pass through to the desktop** wherever there is no character or window. You can still click icons underneath the character.

## Handling the character

| To do this | Do that |
|---|---|
| Move it | Drag the character with the left mouse button |
| Resize it | Hold Ctrl and scroll the wheel over the character |
| Get a reaction | Click the character (when touch motions are on) |
| Recover it from off-screen | Tray menu, Bring to center |

You can also resize it with the **Character size** slider in the **Character** tab of the settings window.

To hide the character for a while, turn off **Show mascot** in the tray menu. The program keeps running.

## The system tray menu

Right-click the icon in the notification area at the right of the taskbar. Nearly every feature is here.

![Tray menu](../images/client/tray-menu.png)

**Open a window**

| Item | What it does |
|---|---|
| Settings | Opens the settings window |
| Log | Shows past conversations |
| Show mascot | Hides or shows the character |
| Bring to center | Moves the character back to the middle of the screen |

**Toggles** — a check mark shows the current state.

| Item | What it does |
|---|---|
| Microphone | Talk out loud |
| RealTalk | The character watches your screen and speaks up first |
| Thinking mode | Think longer before answering |
| Jarvis Mode | Ask it to set reminders, launch apps and so on |
| Show status lights on left | Moves the status lights to the bottom left |

**Everything else**

| Item | What it does |
|---|---|
| Lock | Locks the screen with a password |
| Guide / About me | This manual and developer information |
| Manage password | Changes the lock password |
| Reset settings | Returns settings to their original state |
| Update | Checks for a new version |
| Restart / Quit | Restarts or closes the program |

## Swapping the character

You can import Live2D and VRM models. It is done at the top of the **Character** tab in the settings window.

![Settings window, Character tab](../images/client/settings-character.png)

| Button | What it does |
|---|---|
| Import | Picks a model file and adds it to the list |
| Delete | Removes the selected character from the list |
| Open folder | Opens the character's folder in Explorer |
| Edit mapping | Decides where each expression and motion is used |

Pick a `.model3.json` for Live2D or a `.vrm` for VRM. After importing, choose it from the dropdown at the top and it changes immediately.

**Texture quality** is the resolution of the character artwork. Lower it if your graphics card struggles.

Further down the same tab are the movement settings.

| Item | What it does |
|---|---|
| Mouse tracking | The eyes follow your cursor |
| Idle motion | Natural movement while nothing is happening |
| Random speed | Varies the gap between idle motions |
| Playback interval | How often idle motions play |

## Emotion images

These are the small faces shown above the speech bubble and in the conversation log. Each character can have its own set of five.

The five are neutral, happy, sad, angry and thinking. **Change** picks a picture and **Reset** puts the built-in one back. Left empty, the built-in picture is used.

PNG and JPG both work. Pictures with a transparent background look best.

## Expression and motion mapping

After importing a character you need to say which expression file goes with which mood, and which motions may play. Press **Edit mapping** in the **Character** tab.

![Mapping window](../images/client/mapping.png)

**Expression slots** assign an expression file to each mood: happy, sad, angry and loading.

**Only checked motions play.** The tag in front of each line says where that motion came from.

| Tag | Meaning |
|---|---|
| Character | Shipped inside the imported character folder |
| Generated | Created by the generator |
| Built-in | The 3D default set inside the app |

The play button on the right previews a motion. The three buttons above change all the check marks at once.

| Button | What it does |
|---|---|
| Prefer character motions | Turns on only the motions from the character folder |
| Built-in motions only | Turns on only the built-in set |
| Turn on all | Turns everything on |

**Auto-assign from folder files** at the bottom re-assigns expressions and motions by matching file names. It discards connections you set by hand, so use it carefully.

Changes are saved immediately.

## Talking

Type into the box beside the character and press Enter, or press the play button on the right.

Replies are spoken **sentence by sentence as each one is finished**, so even a long answer starts playing quickly.

**Thinking mode** makes the character think longer before answering. Hard questions get better answers, but everything gets slower. Toggle it from the tray menu.

Close the bubble with the `X` at the top right. The conversation is still kept in the log.

## Talking out loud

Turn on **Microphone** in the tray menu to speak instead of typing. It detects when you stop talking and answers. You do not need to hold a button.

The details are in the **Voice** tab of the settings window.

![Settings window, Voice tab](../images/client/settings-voice.png)

**Listen only to me** makes the character respond to your voice alone. Useful when family members or videos keep setting it off.

| Item | What it does |
|---|---|
| Register my voice | Read five sentences so your voice is remembered |
| Delete registration | Responds to every voice again |
| Strictness | Higher filters out others better, but may miss you too |
| Auto-calibrate | Read one sentence to recalibrate for your current setup |

Once registered, another person's voice only flashes the status light orange and is then ignored. Press **Auto-calibrate** after changing microphone or room.

## Sound

Where the character's voice comes out, and which microphone is used, are set in the **Sound** tab.

![Settings window, Sound tab](../images/client/settings-sound.png)

The output device **changes the moment you pick it.** Use **Sound test** to confirm you chose the right one. A device that is not plugged in shows as `(not connected)`, and playback falls back to the system default until it returns.

## Jarvis

This lets you ask the character to do things on your computer. Turn it on with **Jarvis Mode** in the tray menu, or in the **Jarvis** tab of the settings window.

![Settings window, Jarvis tab](../images/client/settings-jarvis.png)

Once on, it understands requests like these.

- "Open Notepad" / "Snap the Chrome window to the left"
- "Set the volume to 30" / "Switch audio to my headset"
- "Find the report on my desktop" / "Zip this folder"
- "Ten minute timer" / "Remind me to drink water at 9am every day"
- "What is on my screen right now?" / "Summarise this page"
- "Undo what you just did"

**Allowed tools** lets you switch off whole categories. A category that is off is never attempted.

| Group | What is in it |
|---|---|
| Everyday actions | Launching and closing apps, arranging windows, finding and zipping files, opening and searching the web, media playback |
| Status and control | Volume, power, lock, battery, screen brightness, network, looking at your screen |
| Notes and reminders | Timers, alarms, reminders, notes, to-do lists, clipboard |
| Use with care | Input assistance — typing and pressing shortcuts on your behalf |

Jarvis Mode **applies immediately without saving settings.** Long conversations make tool use less reliable, so keep the server context at 16k or more.

## RealTalk

RealTalk looks at your screen periodically and speaks up **first** when something is worth mentioning. Turn it on with **RealTalk** in the tray menu; the details are in the **Other** tab of the settings window.

![Settings window, Other tab](../images/client/settings-etc.png)

| Item | What it sets |
|---|---|
| Analysis resolution | How sharply it sees your screen |
| Send interval | How often it looks |
| Capture display | Which monitor it watches |
| How talkative | How often it speaks up |
| Look up what it does not know | Whether to search the web for unfamiliar names |

**Use High or better for analysis resolution.** At Low or Medium it cannot read text on screen and says irrelevant things.

**How talkative** has four levels. `Silent` never speaks up but keeps watching, and uses what it saw in later conversation.

The default **capture display** is whichever screen the character is on. If the monitor you picked is disconnected, it watches the character's screen instead. Window titles from other monitors are never sent to the server.

With **Look up what it does not know** on, unfamiliar names read off your screen are sent to an external search engine. Turn it off if that bothers you.

## The log window

Past conversations are shown as speech bubbles. Open it with **Log** in the tray menu.

![Log window](../images/client/log.png)

**Conversation only** hides internal entries such as RealTalk's screen observations, leaving just what you and the character said.

Right-click a row to open a menu at the cursor, where you can delete that single line. **Delete all** at the top right empties the whole log.

Conversations are stored on the server, so they survive reinstalling the client.

## Graphics

How smoothly the character moves and which monitor it appears on. Settings window, **Graphics** tab.

![Settings window, Graphics tab](../images/client/settings-graphics.png)

| Item | What it sets |
|---|---|
| Preset | Changes everything below in one go |
| VSync / Frame limit | How often the screen is redrawn |
| Anti-aliasing / Quality | How smooth the edges are |
| Texture quality / Rendering quality | How detailed the artwork is |
| Input box display | When the input box is shown |
| Monitor | Which screen the character lives on |

On a laptop, lowering the **frame limit** saves the most battery.

When you switch monitors the character moves itself into the new screen. If it still does not appear, use **Bring to center** in the tray menu.

## Other settings

The **Other** tab holds a few things besides RealTalk.

| Item | What it does |
|---|---|
| Notification detection | Feeds Windows notifications and messenger popups into the conversation |
| User emotion analysis | Reads the mood of what you wrote |
| Include character and UI | Whether screen captures include the character and windows |
| Run at startup | Starts with Windows |
| Display language | The language of the program's own text |

## Lock and password

Lock the screen from the tray menu with **Lock** when you step away.

![Lock screen](../images/client/lock-screen.png)

Only your password unlocks it. Change it from **Manage password** in the tray menu or the **Password** tab.

If you forget it, resetting the settings is the only way in. Use the **Reset** tab. Conversations live on the server, so they are not lost.

## Updates

![Settings window, Update tab](../images/client/settings-update.png)

With **Check for updates at startup** on, every launch looks for a newer version on GitHub. To check by hand press **Check latest version**, then **Update now** to download and apply it. The program restarts afterwards.

The server updates separately, from the **Update** tab of the control panel. Client and server are meant to run at matching versions, so do not leave one behind for long.

## Resetting settings

Press **Reset** in the **Reset** tab, confirm, and settings return to their original state. The program restarts automatically.

![Settings window, Reset tab](../images/client/settings-reset.png)

What goes and what stays is easy to mix up.

| Erased | Kept |
|---|---|
| All client settings | Conversations (they live on the server) |
| Character position and size, password | What the character remembers about you |
| The list of imported characters | Server settings |

To erase conversations and memories too, use the **DB** tab of the control panel.

## Troubleshooting

| Symptom | Look here first |
|---|---|
| No reply | Is the server running, is Server status `Normal` |
| No sound | Output device in the Sound tab, is TTS on in the server |
| Microphone ignored | Microphone device in the Sound tab, Listen only to me strictness |
| Character not visible | Tray menu, Show mascot and Bring to center |
| No tray icon | Restart the program |

If the tray registration fails, settings and log icons appear beside the character instead. Restarting usually brings it back.
