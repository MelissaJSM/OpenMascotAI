# Client manual

A character that lives on your desktop and talks with you. It does not appear in the taskbar; it stays as a system tray icon.

This document covers everything on the character side. For server settings, see the control panel pages starting with [Home](../server/monitoring.md). What you can ask Jarvis to do is collected separately in the [Jarvis command reference](jarvis.md).

## What is on screen

![The character on the desktop](../images/client/desktop.png)

Four things.

- **The character** — sits on your desktop, always above other windows.
- **The input box** — beside the character's head. When the speech bubble appears, it moves down below the bubble. Type here to talk.
- **The speech bubble** — where replies appear, beside the character's face right above the input box. Close it with the `X` at the top right.
- **The emotion card** — the small face above the bubble, showing the character's current mood. It disappears by itself once the reply is finished.

Down in the corner are the **status lights**, small icons showing whether the server is connected and whether the microphone, RealTalk and Thinking mode are on. **Show status lights on left** in the tray menu moves them to the other side.

Rest the mouse on an icon for a moment and a label such as `Server: disconnected` tells you what it is and its state. The server light is purple when connected, orange while connecting or while the server is still getting ready, and red when disconnected. It is also red when the server does not accept the access token, with `Server: access token rejected`. If too many wrong attempts made the server block the connection for a while, the label shows the time until the next try, such as `Server: too many attempts · retrying in 42s`. Hovering over the tray icon shows the server connection state too.

The server light's label carries a few more lines. With quiet mode on it adds `Voice: off (quiet mode)`, and when the server reports it, whether your conversation leaves this computer, such as `Outbound: API mode (openai) · web search on`. While the server runs in API mode, a small **Outbound** tag sits next to the status lights. Clicks pass through it as well.

**Clicks pass through to the desktop** wherever there is no character or window. You can still click an icon even when the character is sitting on top of it.

On first run the character tells you once: `Right-click the character to open the menu. You can also open Settings from the tray icon`.

## Handling the character

| To do this | Do that |
|---|---|
| Move it | Drag the character with the left mouse button |
| Resize it | Hold Ctrl and scroll the wheel over the character |
| Get a reaction | Click the character |
| Open the menu | Right-click the character |
| Recover it from off-screen | Tray menu, Bring to center |

The size ranges from 0.3x to 3x, and you can also set it with the **Size** slider in the **Character** tab of the settings window. Position and size are remembered per character. Resizing the character does not resize the input box or the speech bubble. To put both back to their defaults, right-click the character or open the tray menu and choose **Reset position and size**. It is also in the right-click menu of the log window's speech bubbles.

Clicking the character triggers a reaction for the part you touched. Head, body, arms and legs each react differently, and touching a sensitive spot repeatedly makes it shy, then cover up, then angry if you keep going. It calms down after about ten seconds. Turn these reactions off with **Touch motion** in the **Character** tab of the settings window. While the character is waiting for a reply or speaking, click reactions and idle motions pause so they do not overlap the talking.

Right-clicking the character opens the same menu as the tray icon, right where you clicked.

![Character right-click menu](../images/client/context-menu.png)

To hide the character for a while, uncheck **Show mascot** in the tray menu. Check it again to bring the character back. The program keeps running. While hidden you cannot click the character, so use the tray menu to bring it back.

## The system tray menu

Click the icon in the notification area at the right of the taskbar. Either mouse button works. Nearly every feature of the program is here.

![Tray menu](../images/client/tray-menu.png)

**Open a window**

| Item | What it does |
|---|---|
| Settings | Opens the settings window. If it is already open, brings it to the front |
| Log | Shows past conversations |
| Guide | Opens this manual |

**Conversation**

| Item | What it does |
|---|---|
| New conversation | After a confirmation, opens a new conversation. The current one stays in the list on the left of the log window, and you can go back to it any time |
| Screen capture | Captures the whole screen to attach to your next message. Same as the **Screen capture** shortcut |

**Listening, speaking and speaking up first** — a check mark shows the current state.

| Item | What it does |
|---|---|
| Microphone | Talk out loud |
| Quiet mode | Answers come as text and expressions only, without voice |
| RealTalk | The character watches your screen and speaks up first |
| Quiet for 30 min / Quiet for 1 hour | For that long, the character does not speak up first from RealTalk or alerts. While on, the time left is shown; press the same item again to stop |

**AI modes**

| Item | What it does |
|---|---|
| Thinking mode | Think longer before answering |
| Jarvis Mode | Ask it to set reminders, launch apps and so on |

**Character and screen**

| Item | What it does |
|---|---|
| Show mascot | Uncheck to hide the character, check to show it again |
| Bring to center | Moves the character back to the middle of the screen. Size is unchanged |
| Reset position and size | Returns the character's position and size to the defaults |
| Show status lights on left | Moves the status lights to the bottom left |

**Management**

| Item | What it does |
|---|---|
| Lock | Locks the screen with a password |
| Manage password | Changes the lock password |
| Update | Checks for a new version |
| About me | Developer information |
| Reset settings | Returns settings to their original state. It cannot be undone, so it sits at the bottom of the group |
| Restart / Quit | Restarts or closes the program |

While locked, only **Show mascot, Restart and Quit** can be pressed.

## The settings window

Open it with **Settings** in the tray menu. Fourteen tabs run down the left; the selected tab's contents appear on the right.

**Changes are only saved when you press Confirm at the bottom.** While there are unsaved changes, the Confirm button is highlighted and `Unsaved changes` appears next to it. Cancel throws the changes away and closes. If you close with the `X` at the top right or with Esc while there are unsaved changes, it asks once: **Save & close / Discard / Keep editing**. **Settings** in the tray menu only brings an open window to the front; it does not close it.

Cards marked **Applies instantly** next to their title save the moment you change them, and Cancel does not undo them: character selection, import, delete and texture quality, emotion images, character size, lock, and password change. Within the same character card, the lighting and rotation sliders of a 3D character show right away but are saved with Confirm. Items such as the output device take effect the moment you pick them, but they still need Confirm to be saved. Turning on Jarvis Mode and the mapping window also save immediately.

On the **Server** tab the Confirm button is locked and the reason is shown next to it. The server address is saved with **Apply** inside that tab. The Guide, About me, Debug and Reset tabs have nothing to save, so they have no Confirm or Cancel at the bottom.

| Tab | What it sets |
|---|---|
| Character | Character files, size, speech bubble & input, reactions, emotion images |
| Graphics | Which monitor, quality, frame rate |
| Jarvis | Jarvis Mode, allowed tools, confirmation rules, limits |
| Voice | Respond to my voice only, the voice detection model |
| Sound | Output device, volume, microphone |
| Server | Server address, access token, connection status, server GPU |
| Other | Display language, window scale, at startup, RealTalk, notification settings, do not disturb, user emotion analysis, shortcuts |
| Lock / Password | Screen lock and changing the password |
| Update / Reset | Checking for a new version, resetting settings |
| Debug / Guide / About me | Diagnostics, this manual, developer information |

On every tab the cards run from top to bottom in the order **things you must set first -> things you toggle often -> things you set once and forget**. Buttons that are hard to undo (delete character, reboot server) sit at the bottom.

While the settings window is open, text in the input box is not sent (it stays in the box) and no emotion card appears.

## Swapping the character

You can import Live2D and VRM models. It is done in the **Character** card of the **Character** tab in the settings window.

![Settings window, Character tab](../images/client/settings-character.png)

| Button | What it does |
|---|---|
| Import | Picks a model file and adds it to the list |
| Delete | Removes the selected character from the list. Its working folder is deleted entirely |
| Open folder | Opens the character's folder in Explorer |
| Edit mapping | Decides where each expression and motion is used |

Pick a `.model3.json` for Live2D or a `.vrm` for VRM. Importing copies a working copy into `Characters` under the program folder, so you can move or delete the original afterwards. Once imported, choose it from the dropdown and it changes immediately. A Live2D model with no motions of its own gets a generated set of idle, touch and emotion motions.

**Texture quality** is the resolution of the character artwork. Choose from `Original` / `Compressed (BC3)` / `Downscale to 4096` / `Downscale to 2048`, and lower it if your graphics card struggles.

With a VRM (3D) character selected, extra sliders appear for **Light brightness, Vertical rotation and Horizontal rotation**. **Reset** on each row puts it back.

## Speech bubble and input

The same **Character** tab continues with the **Character size** card and the **Speech bubble & input** card.

| Item | What it does |
|---|---|
| Size | Character size. Same as Ctrl+wheel, applied immediately |
| Speech bubble | `All` / `Notifications only` / `Off`. Off means voice only, no bubble |
| Input box | `Always show input box`, `Show input box when near` (only when the mouse is close to the character) or `Hide input box (voice only)` (the input box disappears and Enter no longer sends; for voice-only conversation) |
| Font size | Text size in the speech bubble |

## Character reaction settings

Below the speech bubble & input card on the same tab.

![Lower half of the Character tab](../images/client/settings-character-2.png)

| Item | What it does |
|---|---|
| Mouse tracking | The eyes follow your cursor |
| Idle motion | Natural movement while nothing is happening |
| Random interval | Picks the gap between idle motions at random between min and max |
| Min interval / Max interval / Playback interval | Gap between idle motions, in minutes (1 to 60). Random shows the first two, otherwise only Playback interval |
| Touch motion | Whether clicking gets a reaction |
| Emotion card | Whether the emotion card is shown above the speech bubble |

## Emotion images

These are the small faces shown on the emotion card above the speech bubble and as the profile picture in the conversation log. Each character can have its own set of five, changed in the **Emotion images** card at the very bottom of the **Character** tab.

| Slot | When it appears |
|---|---|
| Neutral | Normal state, surprise |
| Happy | Happy, affectionate |
| Sad | Sad, afraid |
| Angry | Angry |
| Thinking | While a reply is being written |

**Change** on each row picks a picture and **Default** puts the built-in one back. Left empty, the built-in picture is used. PNG and JPG both work, and pictures with a transparent background look best. The conversation log uses the `Neutral` picture in place of `Thinking`.

To turn the emotion card off altogether, turn off **Emotion card** in the **Character reaction settings** card.

## Expression and motion mapping

After importing a character you need to say which expression file goes with which mood, and which motions may play. Open it with the **Edit mapping** button in the **Character** tab of the settings window.

![Mapping window](../images/client/mapping.png)

**Expression slots** assign an expression file to each mood. There are four: happy, sad, angry and loading.

**The motion list** plays only what is checked. The tag in front of each line says where that motion came from.

| Tag | Meaning |
|---|---|
| Character | Shipped inside the imported character folder |
| Auto-generated | Created when the character was imported |
| Built-in | The 3D default set inside the app |

The play button on the right previews a motion. The three buttons above change all the check marks at once.

| Button | What it does |
|---|---|
| Character motions first | Turns on only the motions from the character folder |
| Default motions only | Turns on only the built-in set |
| Enable all | Turns everything on |

**Auto-assign from folder files** at the bottom of the window re-assigns expressions and motions by matching the file names in the folder. It discards connections you set by hand, so use it carefully.

Changes made in this window are saved immediately.

## Graphics

How smoothly the character moves and which monitor it appears on. Settings window, **Graphics** tab.

![Settings window, Graphics tab](../images/client/settings-graphics.png)

**Monitor** is at the top (the first thing to set when you have several screens), followed by **Preset**. Choosing anything from `VeryLow` to `Ultra` sets and locks the items below in one go. To adjust them yourself, choose `Custom`. The default is `High`.

| Item | What it sets |
|---|---|
| Anti-aliasing / Quality | How smooth the edges are. None / FXAA / SMAA / TAA / MSAA |
| Texture quality / Rendering path | How detailed the artwork is and how it is drawn |
| VSync / Frame limit | How often the screen is redrawn. Frame limit only applies with VSync off |
| Monitor | Which screen the character lives on |

The **Frame limit** row only shows while VSync is `Off`. Every preset from `VeryLow` to `Ultra` has VSync off, so you can change it with any preset. `Custom` starts with VSync `On`, so the row is hidden at first and appears once you set VSync to `Off`. On a laptop, lowering it is the single most effective way to save battery.

If you were on the `VeryLow`, `Low` or `Medium` preset before updating, the frame limit is set once to that preset's value (30, 45 or 60fps) the first time the new version starts. A frame limit you changed yourself stays as it was.

When you switch monitors the character moves itself into the new screen. If it still does not appear, use **Bring to center** in the tray menu. Whether the input box is always shown, shown only when you are near, or hidden is set in the [Speech bubble & input](#speech-bubble-and-input) card of the **Character** tab.

## Talking

Type into the box beside the character and press **Enter**, or press the **play button** on the right. There are no line breaks.

An empty box shows a faint `Type a message · Enter to send`. If the server is not connected or the settings window is open, your text is not sent and stays in the box, and a bubble tells you why.

After sending you can keep typing without clicking the box again. Press **Up** in the box to bring back what you just sent (the last 20, kept until the program closes) and **Down** to return to what you were typing. **Esc** closes whatever is on top: first the guide viewer or a notice or confirmation popup (a popup closes as if you pressed Cancel), then the topmost window (settings, log or mapping), or the speech bubble when no window is open. It never clears what you have typed. When the box is empty and you have not typed for more than 10 seconds, RealTalk keeps watching the screen as usual even if the box still has focus.

![A conversation in progress](../images/client/chat.png)

Replies are spoken **sentence by sentence as each one is finished**. Even a long answer starts with its first sentence right away, so the wait feels shorter.

| To do this | Do that |
|---|---|
| Cut a reply short | The `X` at the top right of the bubble, or Esc when no window is open. It also works on the `Thinking…` bubble that appears right after you send. The voice stops too |
| Say something else without waiting | Just send it. The reply in progress is cut off |
| Make it think harder | **Thinking mode** in the tray menu |
| Change the subject and start fresh | **New conversation** in the tray menu or the character's right-click menu, or **+ New chat** on the left of the log window |
| Chat in text only, without voice | **Quiet mode** in the tray menu |

Choosing **New conversation** opens a card that says `The current conversation stays in the list and a new one starts. You can return to it any time from the log window.` Press **New conversation** on the card and a new conversation opens; from the next message on, the character starts fresh instead of being pulled along by the earlier one. Everything said so far stays in the list on the left of the log window, and clicking it there takes you back to that conversation to continue it. Memories taken from any conversation are shared by all of them, so the new conversation uses them too. Pressing it again in a new conversation where nothing has been said yet does not create another one; a bubble says `This is already a new conversation.` Pressed while the character is answering, it takes effect once that answer ends, and a bubble tells you the result. It cannot be pressed while locked. If the client is connected to an older server without this feature, a notice says after a while that the server did not answer. If a server that has the feature is just busy, a notice first says the answer is late, and the result follows when it arrives.

With **Quiet mode** on, the server makes no voice and sends only text and expressions. Use it at night or during a meeting. While it is on, RealTalk, alert detection and the first greeting of the day also come as text only, and any voice the server still sends is not played. The setting is saved, so it stays on after the program restarts.

With **Thinking mode** on, the character works things out to itself before answering. Hard questions get better answers, but the first words arrive later. The thinking itself is not shown on screen. The status lights show whether it is on, and it turns off when the program closes.

The bubble closes by itself when the reply ends. If the mouse is resting on the bubble it stays open, and closes 2 seconds after you move away. The conversation is still kept in the log window.

When a long reply overflows the bubble, it scrolls down to follow the sentence being spoken. While you scroll up to read earlier lines, it stays where you put it.

If the server could not make a reply, a bubble shows the reason for a few seconds, starting with `Couldn't make a reply: …`. Details are in the chat model log on the control panel's [Logs & diagnostics](../server/logs.md) tab, shown when 'Show advanced' is on.

## Asking about your screen

You can clip part of your screen and attach it to the conversation. Use it for questions like "What is this?".

| Key (default) | What it does |
|---|---|
| Pause | Region capture. The screen dims and you drag out an area. Esc cancels |
| Shift + Pause | Screen capture. The whole screen at once |

You can change these keys under [Shortcuts](#shortcuts) below. If your keyboard has no Pause key, change the keys or use **Screen capture** in the tray menu (it captures after the menu has closed).

![Capture thumbnail strip](../images/client/capture-gallery.png)

Clipped pictures stack up in a **thumbnail strip** beside the character. Click a thumbnail to see it large, or the `X` to drop it. **Every picture in the strip is sent along with your next message**, and the strip is then emptied. The pictures are not saved as files. If you ask what something in a clipped picture is, the character can look it up on the web using the text and logos it sees in the picture (when web search is on in the server; the picture itself never leaves the machine, only the search term does).

These keys do nothing while the program is locked. Jarvis's "What is on my screen right now?" is separate: there, Jarvis takes its own screenshot.

## Shortcuts

Set the global shortcuts in the **Shortcuts** card of the **Other** tab in the settings window. They work even when this program is not in front.

| Action | Default key | What it does |
|---|---|---|
| Screen capture | Shift + Pause | Captures the whole screen |
| Region capture | Pause | Captures an area you drag out |
| Microphone on/off | None | Same as **Microphone** in the tray |
| Stop speaking | None | Stops the answer being spoken. Same as the speech bubble's `X` |
| Open input box | None | Brings the character window to the front so you can type in the input box right away |

Click a row's button and it changes to `Press keys…`. Press the combination you want to use; Esc cancels, and Backspace or Delete clears it (turns that shortcut off). Keys you normally type, such as letters and digits, must be pressed with two or more of Ctrl, Alt and Shift, or with Win, so they do not steal typing and other programs' shortcuts. Pause, ScrollLock and F13 to F24 work on their own. F12 and Win+L are used by Windows and cannot be chosen, and a combination already used by another action is refused. The reason appears in the hint line under the card.

Changed keys apply when you press **Confirm** at the bottom. If Windows or another program (a screen capture tool, say) already uses the combination, that row shows `Windows or another app is using this combination`, and hovering over the server status light shows how many shortcuts could not be registered. If some keys cannot be registered when the program starts, it tells you once.

While locked, the capture, microphone and open input box shortcuts do nothing. With the input box set to `Hide`, open input box only tells you so.

## Talking out loud

Turn on **Microphone** in the tray menu to speak instead of typing. It detects when you stop talking and answers. You do not need to hold a button. The server's [speech recognition](../server/asr.md) must be on.

The details are in the **Voice** tab of the settings window.

![Settings window, Voice tab](../images/client/settings-voice.png)

**Respond to my voice only** makes the character react to your registered voice alone. Useful when family members or videos keep setting it off. The server needs the speaker recognition model; if it is missing, the status line says so.

| Item | What it does |
|---|---|
| Enroll my voice | Read five sentences so your voice is remembered |
| Delete enrollment | Clears the enrollment and responds to every voice again |
| Strictness | Higher filters out others better, but may miss you too. Default 0.45 |
| Auto-calibrate | Read one sentence in your current setup to recalibrate |

Once enrolled, another person's voice only flashes the status light orange and is then ignored. **Last result** below shows the similarity score, which helps when choosing a strictness. Press **Auto-calibrate** once after changing microphone or room.

**VAD notice** further down the same tab is where you fetch the small model that detects when speech starts and stops. It downloads automatically on first run, but if it is reported missing, press **Download** here.

With **Enable wake word** on, the character only responds to speech that includes its name. The name is the server's character name, and the current name is shown under the toggle. Spacing does not matter, and if the name has several words, saying any one word of two or more characters is enough. For example, a character named `Momose Hiyori` also answers to just `Hiyori`. A name used to address the character at the start or end of a sentence is removed and the rest is sent. Saying only the name, with nothing else, is ignored.

## Sound

Where the character's voice comes out, and which microphone is used, are set in the **Sound** tab of the settings window.

![Settings window, Sound tab](../images/client/settings-sound.png)

| Item | What it does |
|---|---|
| Output device | Where the voice plays. `System default device` or a specific one |
| Volume | The character's voice level. Independent of the Windows volume |
| Sound test | A short beep on the selected device at the selected volume |
| Microphone | The device it listens with. `System default microphone` or a specific one |

The output device **changes the moment you pick it.** Use **Sound test** to confirm you chose the right one. A device that is not plugged in shows as `(disconnected)`, and playback falls back to the system default device in the meantime. The microphone list is re-read every time the settings window opens.

## Server connection

The **Server** tab of the settings window. If the server is on the same computer, leave the defaults (`localhost`, `3545`). From the top: **Server connection**, **Server status**, **Server GPU**, and the **Reboot server** card at the very bottom.

![Settings window, Server tab](../images/client/settings-server.png)

| Item | What it does |
|---|---|
| Server IP / Server port | The server address. Press **Apply** after changing it |
| Access token | When a server on another computer has its access code turned on, paste the code made on the control panel's Devices tab. Leave it empty for a server on this computer. Press **Apply** afterwards |
| MyIP | Looks up this computer's public IP on the internet and fills it in. For reference when connecting to a server outside your home |
| Server status | `OK` means connected. If the server sends your conversation outside this computer, that is added after it |
| Reboot server | The bottom card. After a confirmation, restarts the main server on the server side |

The **Access token** field hides what you type; **Show** next to it reveals it for a moment, and it is hidden again when you leave the tab. The token is saved in this computer's settings file and never appears in the log or the Debug tab. If the server does not accept the token, the server status changes to `Access token rejected`, the server light turns red, and a bubble tells you once. In the meantime the client waits more than a minute before trying again, so it does not keep knocking with a wrong token. Fix the token and press **Apply** to reconnect right away. If too many wrong attempts already made the server block the connection for a while, it accepts even the right token only after that time, so wait as long as the server light's label says and the client connects by itself. How to turn the server's access code on and off is on the control panel's [Devices](../server/devices.md) page.

The server status also tells you whether your conversation leaves this computer. In API mode it reads like `OK · API mode (openai)` with the preset name, and `· web search on` follows when ordinary chat uses web search. If neither applies, nothing is added. It only appears with a server version that reports this.

The **Server GPU** card shows which card the server is using and for what: memory use and load, and which card the chat model, speech synthesis and speech recognition are each loaded on. Before connecting it reads `Shown after connecting`.

## Jarvis

This lets you ask the character to do things on your computer. Turn it on with **Jarvis Mode** in the tray menu, or in the **Jarvis** tab of the settings window. The full list of what it can do, and how to phrase requests, is in the [Jarvis command reference](jarvis.md).

![Settings window, Jarvis tab](../images/client/settings-jarvis.png)

The **Jarvis Mode** switch is at the top of the tab, with examples of what you can say right below it, then **Ask again**, **Allowed tools**, the reservation/memo lists and the history. Once on, it understands requests like these.

- "Open Notepad" / "Snap the Chrome window to the left"
- "Set the volume to 30" / "Switch the sound to my headset"
- "Find the report on my desktop" / "Zip this folder"
- "Ten minute timer" / "Remind me to drink water at 9am every day"
- "What is on my screen right now?" / "Summarise this page"
- "Undo what you just did" / "Save what you just did as my work mode"

Jarvis Mode **applies immediately without saving settings.** The server's default context (13,312) is enough. If you lower it so far that the tool list and the conversation history no longer fit, a warning appears under the Context field on the 'Performance & memory' card of the control panel's Chat model tab (shown when 'Show advanced' is on).

**Allowed tools** lets you switch off whole categories. A category that is off is never even attempted.

| Group | What is in it |
|---|---|
| Everyday controls | Apps and processes, windows, files and folders, web, media, the mascot itself |
| Status & adjustments | System, display, network, screen view |
| Memos & reminders | Timers, alarms and reminders, memos and to-dos, clipboard, memory |
| Use with care | Input assist (typing and shortcuts for you), shell (PowerShell, cmd) |

**Shell is off by default.** When it is on, it asks before running anything, and that question follows the PowerShell and commands item under **Ask again** below. Turn that item off and it runs without asking.

**Memory** lets the character write to or erase its long-term memory when you say things like "My birthday is March 2, remember that" or "Forget that". It is on by default, and because the server handles it directly, no confirmation appears. What gets erased, and how, is explained in [Remembering and forgetting by voice](../server/memory.md#remembering-and-forgetting-by-voice) in the server manual.

**Ask again** shows a confirmation before anything that is hard to undo. Power and network, Recycle Bin, force-closing, overwriting files, keyboard input, and changing character or mode can each be turned off. Shell commands and quitting or restarting the app are switched on and off separately from this setting (on by default). Registering a custom alias and saving or deleting a routine always ask, whatever the settings; only items you chose **Don't ask again** for are not asked again.

![Lower half of the Jarvis tab](../images/client/settings-jarvis-2.png)

The confirmation shows **Yes / No / Yes, don't ask again**, with the remaining time counting down in the title. When time runs out, it counts as not done. You can also answer "yes" or "no" in the input box or out loud. **Don't ask again** applies only to that app, path or script, and the remembered list can be cleared under **Remembered permissions** in the same tab.

![Jarvis confirmation window](../images/client/jarvis-confirm.png)

| Other items | What it does |
|---|---|
| Confirmation timeout | How long the confirmation waits. 15 to 120 seconds |
| Max tool calls per turn | How many things one request may do in a row. Default 4 |
| Tool timeout | How long one tool is allowed to take |
| Show execution log in the log window | Records what it did in the log window |
| File index | Scans file names ahead of time so "Find the report" is fast |
| Custom aliases | Opens the file that links your words like "work mail" to a particular address or app |

**Showing a picture file.** Mention a picture file, as in "Look at cat.png on my desktop", and the client uploads that file to the server so the character can see it and answer. Only png and jpg (jpeg) pictures work, up to 20 MB. **Files and folders** must be allowed, and no confirmation appears. Files in network locations (`\\server\share`, mapped network drives) and files that are named like pictures but are not pictures inside are not shown. PDF and DOCX documents are read by the server itself, which only works when the client runs on the same computer as the server.

**Running a routine with an alarm.** Say something like "Run my work mode at 9 tomorrow morning" and the saved routine runs when the alarm goes off. Because it may run while nobody is around, a routine that contains a step needing confirmation (Recycle Bin, power, shell and so on) is not scheduled. If, after scheduling, a setting change makes some step need confirmation, the routine has been deleted, or Jarvis Mode is off, the routine does not run at that time and a speech bubble tells you so. If you are in the middle of a conversation with the character, the routine waits until it ends; if the conversation or another task is still going after 5 minutes, the routine does not run and you are told. An alarm that came due while the app was closed and is more than 10 minutes late also does not run its routine, and you are told. In every case the alarm itself still goes off as usual.

**Reminders & notes** lists the timers, alarms and reminders, to-dos, memos and routines made with Jarvis, by kind. An empty list says so, and a long one scrolls inside its section. Each item has **Delete**; press it and it changes to `Delete?`, then press it again within 3 seconds to remove the item. Memos are not gone at once: they move to the trash file (`Notes/notes_trash.json` in the `Jarvis` folder next to the settings file). When you add or remove things by talking to Jarvis, the list follows right away.

An alarm or reminder with a routine attached shows the routine at the end of its line, like `Routine 'work mode'`. If a routine you saved earlier contains a tool that no longer exists (clipboard history, reading screen text with OCR, turning on night light), its line says `includes discontinued tools`. Running it skips just those steps, and such a routine cannot be attached to an alarm, so save the routine again without them. For night light, ask Jarvis to open the settings page instead.

## RealTalk

RealTalk looks at your screen periodically and speaks up **first** when something fits the moment. Turn it on with **RealTalk** in the tray menu; the details are gathered in the **RealTalk** card of the **Other** tab. What each setting means, and how to tune it, is covered in [Tuning RealTalk](../tuning/realtalk.md).

![Settings window, Other tab](../images/client/settings-etc.png)

| Item | What it sets |
|---|---|
| Analysis resolution | How sharply it sees your screen. Low / Medium / High / Ultra |
| Send interval | How often it looks. 1 to 60 seconds, default 10 |
| Capture display | Which monitor it watches |
| Talk frequency | Quiet / Normal / Active / Silent |
| Look up unfamiliar things | Whether to search the web once for names it does not know |
| Include the character and UI in captures | Whether captures include the character and windows |

**Use High or better for analysis resolution.** At Low or Medium it cannot read text on screen and says irrelevant things.

**Silent** never speaks up but keeps watching, and uses what it saw in later conversation. The default **capture display** is whichever screen the character is on, and window titles from other monitors are never sent to the server.

With **Look up unfamiliar things** on, unfamiliar names read off your screen are sent to an external search engine. Turn it off if you would rather keep your screen contents private.

During [do not disturb](#do-not-disturb) hours, while a do-not-disturb program is in front, and during **Quiet for 30 min** or **Quiet for 1 hour** from the tray, it neither captures your screen nor sends anything to the server.

## Alert detection

When a Windows notification or messenger popup appears, the character sees it and speaks up. Choose the mode under **Alert detection** in the **Notification settings** card of the **Other** tab.

| Value | What it watches |
|---|---|
| None | Nothing. The default |
| Windows | The app name and body of notifications in the Windows notification center |
| KakaoTalk+Windows | The above, plus KakaoTalk popups captured as images and read |

Notifications that Jarvis raised itself are ignored so they do not feed back.

The rest of the same **Notification settings** card chooses which alerts to hear.

| Item | What it does |
|---|---|
| Only hear alerts from | Hears alerts only from the apps listed. Empty means all apps |
| Never hear alerts from | Never hears alerts from the apps listed. Checked before the list above |
| Minimum gap between alerts from one app (s) | An alert from the same app within this many seconds is not heard. 0 means no limit (the default) |
| Collect alerts that arrive while busy and hear them at once | Alerts that arrive while the character is answering, during do not disturb or while locked are kept, and once things are idle the character tells you about them in one go as "n missed alerts". On by default |

In the lists, enter app names (the name shown in the notification, such as KakaoTalk or Slack, or the exe name) or words from the alert title, separated by commas. Case does not matter. Up to 10 alerts are kept (beyond that the oldest are dropped, but they are still counted), and ones older than two hours are dropped. KakaoTalk popups have no title, so they are filtered by app name only, and only the last popup image is sent along. With collecting off, alerts that arrive while busy or locked are dropped as before. Alerts that arrive while not connected to the server are not collected, and the collected alerts are dropped when the connection is lost. Jarvis timer and alarm announcements skip the alert filter and do not disturb.

Notifications that another program sent to the server (see the control panel's [Devices](../server/devices.md#making-the-character-speak-from-another-program) page) and the first greeting of the day are not dropped when they arrive while the character is answering; they play after that answer ends. Up to two wait their turn; beyond that the oldest is dropped, and anything older than five minutes is dropped too. Ones you cut off by talking in the meantime are not played. The missed alerts summary is sent after these waiting messages have finished.

## Do not disturb

In the **Do not disturb** card of the **Other** tab in the settings window, set when the character should not speak up first. It applies to both RealTalk screen watching and speaking about alerts; messages you send yourself, the first greeting of the day, and Jarvis timers and alarms still work. Notifications that another program sent to the server (`POST /notify`, see the control panel's [Devices](../server/devices.md#making-the-character-speak-from-another-program) page) are not blocked by do not disturb.

| Item | What it does |
|---|---|
| Don't start talking during set hours | When on, the character stays quiet during the hours below. Off by default |
| Time | Start and end times (for example 23:00 ~ 07:00). The range may cross midnight, and the character speaks again from the end time. An invalid entry goes back to the previous value |
| While these programs are in front | Stays quiet while a window of a listed program is in front. Enter exe names separated by commas (for example game.exe, obs64). Case and `.exe` do not matter |

**Quiet for 30 min** and **Quiet for 1 hour** in the tray pause right away for that long. While on, the menu shows the time left; press the same item again to stop, or the other one to start over with that length. The remaining time carries over if you restart the program. Hover over the RealTalk status light to see whether the character is pausing now and why.

Alerts that arrive during the pause are kept if collecting is on in the [Notification settings](#alert-detection) card, and the character tells you about them in one go afterwards.

## Other settings

The **Other** tab runs, from the top: **Language** -> **Window scale** -> **At startup** -> **RealTalk** -> **Notification settings** -> **Do not disturb** -> **User emotion analysis** -> **Shortcuts**. RealTalk, notifications, do not disturb and shortcuts have their own sections; the rest are below.

| Item | What it does |
|---|---|
| Display language | The language of the program's own text (Korean / English). Changing it restarts the program |
| Window scale | The size of the settings, log and mapping windows and the right-click menus (100% / 125% / 150%). Default 100% |
| Run on startup | Starts with Windows |
| Turn on as last used at startup | Turns the microphone, RealTalk and think mode back on as you left them, as soon as the next start connects to the server. Off by default |
| Greet first on the day's first connection | The first greeting of the day, mentioning today's plans if its memory has any. On by default |
| User emotion analysis | Reads the mood of what you wrote and reacts to it. Off by default |

The **first greeting of the day** happens once a day. After a greeting the date is remembered, so starting or reconnecting again the same day does not repeat it. If you talk right after connecting and the greeting gives way, or the connection drops mid-greeting, it greets you on the next connection that day. While locked, it waits until you unlock. An older server without this feature does not greet.

The display language only changes the client's screens. The language the character speaks follows the character settings on the server, and the control panel's language is set in the control panel itself.

**Window scale** makes the windows larger when their text looks small on a high-resolution screen. When you press Confirm, an open log or mapping window grows in place, and the settings window and right-click menus open at the new size next time. The character, speech bubbles, status lights and the input box stay as they are. If a scaled window would be larger than the screen, it grows only as far as it fits and is moved back onto the screen. Right-click menus grow only as far as they fit above or below the spot where you open them, so the character's right-click menu, which has many items, may stay almost the same size unless the screen is very large. Window sizes you set by dragging are remembered at 100%, so going back to 100% restores them.

## The log window

Past conversations are shown as speech bubbles. Open it with **Log** in the tray menu.

![Log window](../images/client/log.png)

The **conversation list** on the left stacks your conversations, newest first. Each line is one conversation and shows its title (the start of the first message; you can change it), the time of the last activity and the number of messages; the conversation you are in is highlighted in purple. Click another line to switch to it: the right side shows that conversation, and from the next message on the character continues that thread. **+ New chat** at the top opens a new conversation right away, without a confirmation (the same as **New conversation** in the tray). Right-click a line for **Rename** (the line turns into a text box; Enter confirms, clicking elsewhere cancels; 1 to 40 characters) and **Delete this conversation** (after a confirmation, deletes that conversation and the memories extracted from it). Things the character says first through RealTalk or alert detection, and the first greeting of the day, are recorded in whichever conversation is open at the time. Connected to an older server without conversation lists, the list area says `This server does not support the conversation list` and everything else works as before. If you switch conversations in the control panel's Memory tab, an open log window does not know; close and reopen it.

**Show chat only** keeps just what you and the character said, hiding internal entries such as RealTalk's screen observations and alert detections. Those entries show a small `Spoke first after seeing the screen or a notification` instead of a bubble on your side.

Type a word into the **search box** in the middle of the toolbar and press Enter to see only the conversations that contain it, with the matches highlighted. It searches the conversation log on the server and ignores the case of English letters. Clearing the box brings back the full list, and the log window always opens with the full list.

The `The character remembers the chat from here` line marks where the stretch of conversation the character currently keeps in mind begins. As a conversation grows long the server trims the oldest part, so this line moves down. Each conversation has its own line, so picking another conversation in the list on the left shows that one's line. Conversations above the line stay in the log, and the memories extracted from them stay too. The line appears when the server version reports this boundary.

Right-click an entry to open a menu right there.

![Log window right-click menu](../images/client/log-context-menu.png)

| Menu | What it does |
|---|---|
| Copy | Copies the text of the bubble you clicked to the clipboard |
| Delete this entry | Deletes that single line after a confirmation. Memories extracted from that conversation are deleted too |
| Reset position and size | Returns the character's position and size to the defaults. Also in the character's right-click menu and the tray menu |

**Delete all** at the top right empties every conversation after a confirmation and leaves a single empty conversation in the list on the left. Memories extracted from those conversations are deleted too, and this cannot be undone. Memories you wrote yourself are kept. Conversations are stored on the server, so they survive reinstalling the client. No emotion card appears while the log window is open.

## Lock and password

When you step away, lock the screen with **Lock** in the tray menu or the **Lock** tab of the settings window.

![Lock screen](../images/client/lock-screen.png)

**The initial password is `3545`.** Change it in the **Password** tab of the settings window by entering the current and new passwords. **Manage password** in the tray menu goes to the same place.

While locked:

- The settings window closes and the microphone turns off
- The tray menu offers only Show mascot, Restart and Quit
- Capture keys and alert detection stop, and text in the input box is not sent
- Closing and reopening the program brings it back still locked

With the **Lock on boot** switch in the **Lock** tab turned on, the program starts locked every time. The switch shows the current state and saves as soon as you flip it.

![Settings window, Lock tab](../images/client/settings-lock.png)

If you forget the password, resetting the settings is the only way in. Use the **Reset** tab of the settings window. The password goes back to `3545`, and conversations live on the server so they are not lost.

## Updates

![Settings window, Update tab](../images/client/settings-update.png)

With **Check for updates on startup** on, every launch looks for a newer version on GitHub and, if there is one, asks **Update now / Later**. Choosing **Later** stops it asking about that version; it asks again when a newer one appears.

To check by hand, press **Check for updates**, then **Update now** if there is a newer version to download and apply it. The program restarts, and the files are swapped in the meantime. The settings file and imported characters are not touched by an update.

The server updates separately, from the **Update** tab of the control panel. Client and server are meant to run at matching versions, so do not leave one behind for long.

## Resetting settings

Press **Reset** in the **Reset** tab of the settings window and a confirmation card appears; confirm, and settings return to their original state before the program restarts automatically. The card also summarises what is cleared and what is kept.

![Settings window, Reset tab](../images/client/settings-reset.png)

What goes and what stays is easy to mix up, so here it is.

| Erased | Kept |
|---|---|
| All client settings (including the server address) | Conversations and memory (they live on the server) |
| Character position and size, password (back to 3545) | Imported character files and the currently selected character |
| Jarvis allowed-tool and confirmation settings, and the permissions remembered with **Don't ask again** | Jarvis memos, timers, routines and aliases |
| RealTalk, alert and graphics settings | Display language |

To erase conversations and memory too, use the control panel's **Data** tab (conversations) and **Memory** tab (memory) separately.

## The Debug tab

The tab to use when reporting a problem. Values such as frame rate, memory and character position update live. Press **Start**, close the settings window and leave it for 60 seconds, and it summarises CPU and frame usage while idle. Use **Copy results** and the log's **Copy** to paste the contents into your report.

## The Guide window

**Guide** in the tray menu, or the **Guide** tab of the settings window, shows this document as it is. With internet it fetches the latest copy; without, it shows the last copy it saved, or the built-in summary if there is none. **Open web guide** at the bottom opens the full manual in your browser.

## Where files are stored

| What | Where |
|---|---|
| Settings (`settings.json`) | The program folder. If that is not writable, `AppData\LocalLow` under your user folder |
| Imported characters | `Characters` in the program folder |
| Jarvis memos, timers, routines and aliases | The `Jarvis` folder next to the settings file |
| Screenshots Jarvis saved | `Screenshots` in your Pictures folder |

Move the whole program folder and the settings and characters come with it. Conversations are on the server.

## Troubleshooting

| Symptom | Look here first |
|---|---|
| No reply | The server status light (red means disconnected), is the server running, is the status in the settings window's Server tab `OK` |
| Server status says `Access token rejected` | Does the access token in the Server tab match the access code made on the control panel's Devices tab? Fix it, then **Apply** |
| Server light label says `Server: too many attempts` | Too many tries with a wrong token made the server block the connection for a while. With the token fixed, the client connects by itself once the time on the label has passed |
| No sound | Is **Quiet mode** in the tray menu off, output device in the Sound tab, is TTS on in the server (it is off at first) |
| Microphone ignored | Microphone device in the Sound tab, is speech recognition on in the server, strictness |
| Character not visible | Tray menu, check **Show mascot**, then Bring to center |
| No tray icon | Restart the program |
| Settings are not saved | Did you press **Confirm** at the bottom of the settings window |

If the tray registration fails, the program stays on the taskbar. You can still open the menu by right-clicking the character, but the character cannot be hidden then, because there would be no tray menu to bring it back. Restarting usually brings the tray icon back.

For more, see [Troubleshooting](../troubleshooting.md) and the [FAQ](../faq.md).
