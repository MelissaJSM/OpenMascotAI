# Character app manual

A character that lives on your desktop and talks with you. It does not appear in the taskbar; it stays as a system tray icon.

This document covers everything in the character app. For server settings, see the control panel pages starting with [Home](../server/monitoring.md). What you can ask Jarvis to do is collected separately in the [Jarvis command reference](jarvis.md).

## Start screen

When you start the character app, the start screen first loads the settings, checks for a new version and looks for the server. Once it reaches the server, the character appears.

If it cannot reach the server, the start screen shows what happened (a bold title) and what to do. Below that are [Try again] and [Start without server (30s)], one button for the cause, and '▸ Details' with the address it tried and the original error. If you press nothing for 30 seconds, it starts without the server. Even then it connects on its own once the server is on. Pressing [Open control panel], a manual link (`How to turn it on ↗`, `How to open the firewall ↗`) or '▸ Details' stops the 30-second countdown, so read at your own pace and then choose [Try again] or [Start without server].

| Title on the start screen | What to do |
|---|---|
| `The server is off` | Open the control panel on this computer and press [Start] on Home. If your server is on another computer, use [Change server address] |
| `The server hasn't started yet` | The control panel is open. Open it with [Open control panel] and press [Start] on Home |
| `Starting the server... 12 sec` | Wait. The chat model is loading, which can take a few minutes depending on its size (the seconds in the title are how long it has waited); it moves on by itself when ready. This screen has no [Try again] and no 30-second countdown, so press [Start without server] if you don't want to wait. After 3 minutes it changes to `The server has been getting ready for over 3 minutes` |
| `The server couldn't start` | Open it with [Open control panel] and follow the 'Something went wrong' card on Home |
| `The server has been getting ready for over 3 minutes` | Check the progress in the control panel |
| `The server is on, but the app couldn't connect` | Check that the character app's port matches the server (3545 by default; the 'Port' field on the 'Server connection' tab of the settings window) |
| `The server PC (…) is not accepting connections` | Check that [Start] was pressed in the server PC's control panel and that 'Allow other devices' is on under 'Devices' |
| `Couldn't reach the server PC (…)` | Check the address, that both computers are on the same router, and the server PC's firewall ([Opening the firewall](../firewall.md)) |
| `The server refused the connection` | The access code is wrong. Use [Enter access code] to enter the code from 'Devices' in the server PC's control panel |
| `Connection is blocked for a moment` | The access code was wrong several times. Press [Try again] after about a minute |
| `Another program answered at this address` | Check the server address and port (both are on the 'Server connection' tab of the settings window) |

[Change server address] also appears when the address cannot be found or is not in a valid format. [Change server address] and [Enter access code] start without the server, then open the 'Server connection' tab of the settings window with the cursor in that field. [Open control panel] brings a running control panel to the front or opens it in your browser. If the control panel is not running, it starts nothing and tells you so. How to turn on the server is in [Installing the server](../getting-started/install-server.md).

If the voice detection file is missing or damaged, the start screen downloads it. If that fails, [Try again] and [Start without speech recognition] appear. Typed conversation still works without speech recognition.

## What is on screen

![The character on the desktop](../images/client/desktop.png)

Four things.

- **The character** — sits on your desktop, always above other windows.
- **The input box** — beside the character's head. When the speech bubble appears, it moves down below the bubble. Type here to talk.
- **The speech bubble** — where replies appear, beside the character's face right above the input box. Close it with the `X` at the top right.
- **The emotion card** — the small face above the bubble, showing the character's current mood. It disappears by itself once the reply is finished.

Down in the corner are the **status lights**, small icons showing whether the server is connected and whether the microphone, RealTalk, Thinking mode and Jarvis Mode are on. 'Show status lights on left' in the tray menu moves them to the other side.

Rest the mouse on an icon for a moment and a label such as `Server: connected` tells you what it is and its state. The server light is purple when connected, orange while connecting or while the server is still getting ready, and red when disconnected. When disconnected, a short reason follows, such as `Server: disconnected - The server is off`. It is also red when the server does not accept the access code, with `Server: the access code is wrong`. If too many wrong attempts made the server block the connection for a while, the label shows the time until the next try, such as `Server: too many attempts · retrying in 42 sec`. While the app cannot reach the server, one more line is added: `'Settings' in the menu opens the Server connection tab`. Hovering over the tray icon shows the server connection state too.

The microphone light's label starts with 'Microphone:', as in `Microphone: listening` or `Microphone: off` (it used to be called 'Voice input'). When something is wrong it tells the causes apart, such as `Microphone: no voice detection file`, `Microphone: connection problem`, `Microphone: my-voice check error` or `Microphone: unregistered voice`, and while it rests because the Settings or Chat history window is open it reads `Microphone: paused while a window is open`. During that time the RealTalk light also adds `Paused while a window is open`.

The server light's label carries a few more lines. With 'Mute voice' on in the tray menu it adds `Voice: off`, and when the server reports it, whether your conversation leaves this computer, such as `Outbound: external service (openai) · web search on`. While the server handles chat with an external service, a small `Outbound` tag sits next to the status lights. Clicks pass through it as well.

**Clicks pass through to the desktop** wherever there is no character or window. You can still click an icon even when the character is sitting on top of it.

On first run the character tells you once, in two speech bubbles: first how to talk to it (`Move the mouse near the character to show the input box. Type a message and press Enter to talk`), then how to open the menu (`Right-click the character to open the menu. You can also open Settings from the tray icon`).

## Handling the character

| To do this | Do that |
|---|---|
| Move it | Drag the character with the left mouse button |
| Resize it | Hold Ctrl and scroll the wheel over the character |
| Get a reaction | Click the character |
| Open the menu | Right-click the character |
| Recover it from off-screen | Tray menu, Bring to center |

The size ranges from 30% to 300%, and you can also set it with 'Character size' in the 'Size' card of the 'Character' tab in the settings window. Position and size are remembered per character. Resizing the character does not resize the input box or the speech bubble. To put both back to their defaults, right-click the character or open the tray menu and choose 'Reset position and size'. It is also in the right-click menu of the speech bubbles in the chat history window.

Clicking the character triggers a reaction for the part you touched. Head, body, arms and legs each react differently, and touching a sensitive spot repeatedly makes it shy, then cover up, then angry if you keep going. It calms down after about ten seconds. Turn these reactions off with 'Touch motion' in the 'Reactions' card of the 'Character' tab. While the character is waiting for a reply or speaking, click reactions and idle motions pause so they do not overlap the talking.

Right-clicking the character opens the same menu as the tray icon, right where you clicked (picture and items under [The system tray menu](#the-system-tray-menu) below).

To hide the character for a while, uncheck 'Show character' in the tray menu. Check it again to bring the character back. The program keeps running. While hidden you cannot click the character, so use the tray menu to bring it back. If you pick an item that opens a window, such as 'Settings' or 'Chat history', from the tray menu while the character is hidden, the character window is shown again and that window opens.

## The system tray menu

Click the icon in the notification area at the right of the taskbar. Either mouse button works. Nearly every feature of the program is here. The menu has seven groups, and the menu you get by right-clicking the character has the same items.

![Tray menu — the character's right-click menu is the same](../images/client/context-menu.png)

**Open a window**

| Item | What it does |
|---|---|
| Settings | Opens the settings window. If it is already open, brings it to the front. Opened fresh while the app cannot reach the server, it starts on the 'Server connection' tab |
| Chat history | Opens the chat history window with past conversations |
| Help | Opens this manual on the 'Help' tab of the settings window |

**Conversation**

| Item | What it does |
|---|---|
| New conversation | Opens a new conversation right away, without asking. The current one stays in the list on the left of the chat history window, and you can go back to it any time |
| Screen capture | Captures the whole screen to attach to your next message. Same as the 'Screen capture' shortcut |

**Listening, speaking and talking first** — items you switch on and off show their state with a mark in front of the name: a filled coloured dot when on, a faint empty circle when off.

| Item | What it does |
|---|---|
| Microphone | Talk out loud |
| Mute voice | Answers come as text and expressions only, without voice |
| RealTalk | The character watches your screen and starts talking first |
| Pause talking first for 30 min / Pause talking first for 1 hour | For that long, the character does not start talking from RealTalk or alerts. While on, the time left is shown next to the name; press the same item again to stop |

**AI modes**

| Item | What it does |
|---|---|
| Thinking mode | Think longer before answering |
| Jarvis Mode | Ask it to set reminders, launch apps and so on |

Each time you turn RealTalk, Thinking mode or Jarvis Mode on or off from the menu, a one-line speech bubble says what that mode does, such as `RealTalk is on - the character watches your screen and speaks up on its own` or `Thinking mode is off - replies start right away`. While the server is disconnected, RealTalk and Thinking mode cannot be turned on and you get `You can turn this on once the server is connected` (turning them off still works).

**Character and screen**

| Item | What it does |
|---|---|
| Show character | Uncheck to hide the character, check to show it again |
| Bring to center | Moves the character back to the middle of the screen. Size is unchanged |
| Reset position and size | Returns the character's position and size to the defaults |
| Show status lights on left | Moves the status lights to the bottom left |

**Management**

| Item | What it does |
|---|---|
| Lock & password | Opens the 'Lock' tab of the settings window, where locking the app and changing the password sit together |
| Update | Opens the 'Update' tab of the settings window |
| About | Opens the 'About' tab of the settings window |
| Reset settings… | Opens the 'Reset settings' card at the bottom of the 'General' tab. It cannot be undone, so it sits at the bottom of the group |

**End**

| Item | What it does |
|---|---|
| Restart app / Quit | Restarts or closes the program |

Items that open a tab bring the settings window to the front even if it is behind another window. While locked, only 'Show character', 'Restart app' and 'Quit' can be pressed.

## The settings window

Open it with 'Settings' in the tray menu. Tabs run down the menu on the left; the selected tab's contents appear on the right.

At first only the items you use often are shown. Turn on **Show advanced** at the bottom of the left menu and each tab shows its detailed items and advanced cards, plus the 'Developer tools' tab. Advanced items inside a basic card gather at the bottom of that card under a small 'Advanced' heading. This switch saves the moment you click it, and it also applies to the expressions & motions window. If you change an advanced value and then turn the switch off, a line such as `Changed in advanced settings: 1 (File index)` appears at the bottom of that tab; its [Show] button turns the switch back on and takes you to the field.

![The Show advanced switch and the hidden-value line](../images/client/settings-advanced.png)

**Changes are only saved when you press [Confirm] at the bottom.** While there are unsaved changes, [Confirm] is highlighted and `Unsaved changes` appears next to it. [Cancel] throws the changes away and closes. If you close with the `X` at the top right or with Esc while there are unsaved changes, a confirmation card asks once: [Keep editing] / [Discard] / [Save & close]. 'Settings' in the tray menu only brings an open window to the front; it does not close it. If you press [Confirm] and the settings file cannot be written, the window stays open with `Couldn't save the settings` at the bottom, and a speech bubble says `Couldn't save the settings. Press [Confirm] again in a moment.`

Cards with a **Saves instantly** mark at the right of their title save the moment you change them, and [Cancel] does not undo them: the 'Character', 'Size', 'Emotion images', 'Lock' and 'Change password' cards and the 'Turn on Jarvis Mode' row on the Jarvis tab. Hover over the mark to see what it means. Items such as the output device take effect the moment you pick them, but they still need [Confirm] to be saved. The whole expressions & motions window saves instantly.

The 'Server connection' tab is saved with [Confirm] like every other tab. Change the server address or access code and press [Confirm]; the window closes and the app reconnects to the server. The 'Lock', 'Help', 'About' and 'Developer tools' tabs have nothing to save, so they have no [Confirm] or [Cancel] at the bottom. Buttons that are hard to undo, such as deleting or resetting, open a confirmation card in place and ask once; while such a card is open, [Confirm] and [Cancel] at the bottom are hidden too. Esc folds an open confirmation card.

| Tab | What it sets |
|---|---|
| Character | Choosing and importing characters, expressions & motions, size, speech bubble & input, reactions, emotion images (advanced) |
| Graphics | Display monitor, display quality. Frame rate and details are advanced |
| Jarvis | Jarvis Mode, asking again, reminders & notes. Details such as allowed tools and limits are advanced |
| Sound & mic | Output device, volume, microphone, answering when called by name, responding to your voice only |
| Server connection | Server address, port, access code, connection status. Server graphics cards and restarting the server are advanced |
| General | Display language, window size, at startup, RealTalk, reading alerts aloud, do not disturb, shortcuts, resetting settings |
| Lock | Locking the app and changing the password |
| Update | Checking for and installing new versions |
| Help / About | This manual, program information |
| Developer tools | Records and measurements for reporting problems. Shown only with 'Show advanced' on |

On every tab the cards run from top to bottom in the order **things you must set first -> things you toggle often -> things you set once and forget**. Cards that are hard to undo, such as 'Reset settings', sit apart at the very bottom.

While the settings window is open, text in the input box is not sent (it stays in the box) and no emotion card appears. The microphone and RealTalk also pause while the Settings or Chat history window is open. The first time you open a window with them on, a speech bubble says `The microphone and RealTalk pause while the Settings or Chat history window is open. They resume when you close it.`; after that, hovering over the status lights shows the same reason.

## Swapping the character

You can import Live2D and VRM models and switch between them in the 'Character' card of the 'Character' tab. At the top of the tab it says `The name, personality and voice are set on the server.`, with [Open control panel] next to it when the server is on this computer. The character's name and personality are set on the control panel's [Character](../server/character.md) tab.

![Settings window, Character tab](../images/client/settings-character.png)

| Button | What it does |
|---|---|
| Import character | Picks a model file and adds it to the list |
| Delete | Deletes the selected character. `Delete the character '…'?` appears in place, and pressing [Delete] once more deletes the character folder entirely. This cannot be undone |
| Restore original | Shown instead of [Delete] when the default character is selected. After asking once, it removes your expression and motion changes and emotion images and restores the original state |
| Expressions & motions | Opens the expressions & motions window, where you decide which expressions and motions to use (next sections) |
| Open character folder | Opens the folder holding the character files in Explorer. Shown with 'Show advanced' on |

Pick a `.model3.json` file for Live2D or a `.vrm` file for VRM. Importing copies a working copy under `Characters` in the program folder (or in your user folder if it is not writable — see 'Where files are stored' below), so you can move or delete the original afterwards. The app switches to the imported character right away; after that, choosing it from the dropdown switches to it. For a Live2D character without motion files, [Create expressions/motions] in the expressions & motions window makes expressions and motions that fit it.

For a Live2D character, importing copies the whole folder that holds the file you picked (the expression and motion files are looked up in that folder). So files in places like these are not imported, and you are told why. Make a separate folder with only the character files, move them there, and import again.

| When | What it says |
|---|---|
| The character file sits directly in a folder like Desktop, Downloads or Documents (or at the top of a drive) | `A character file placed directly in a folder like Desktop, Downloads or Documents can't be imported (importing copies that whole folder). Make a separate folder with only the character files, move them there, and import again.` |
| That folder (including subfolders) has more than 5,000 files or more than 2GB | `The folder with the character file has too many other files to import (…)` |

If a character you imported or picked from the list cannot be loaded, the failure notice is followed by `Couldn't load the character '…'. Delete this character? Its whole folder will be deleted, and this can't be undone.` Pressing [Delete] removes only that character; the current character stays as it is.

**Character image quality** (with 'Show advanced' on) is the resolution of the character's artwork. Choose `Original` / `Save memory (BC3)` / `Reduce (4096)` / `Reduce more (2048)`, and lower it if your graphics card struggles. It is saved to the character file right away.

When a VRM (3D) character is selected, a '3D character view' card appears below the character card. Changes to 'Light brightness', 'Vertical angle' and 'Horizontal angle' show right away and are saved with [Confirm]. [Reset] puts them back.

## Speech bubble and input

The same 'Character' tab continues with the 'Size' card and the 'Speech bubble & input' card.

| Item | What it does |
|---|---|
| Character size | Character size. Same as Ctrl + wheel, and saved the moment you change it |
| Speech bubble | `All` / `Notifications only` / `Off`. With it off, you get the voice without a bubble |
| Input box | `Always`, `Near the character` (only when the mouse is close to the character), `Hidden (voice only)` (the box disappears and Enter cannot send either; for voice-only chat) |
| Text size | Text size in the speech bubble. Hidden while the speech bubble is `Off` |

## Reactions

On the same tab, below the 'Speech bubble & input' card.

![Lower half of the Character tab](../images/client/settings-character-2.png)

| Item | What it does |
|---|---|
| Follow the mouse | The eyes follow the mouse cursor |
| Idle motion | Moves naturally while idle. Note under the switch: `Moves on its own now and then while idle.` |
| Touch motion | Whether it reacts when clicked. Note under the switch: `Reacts when you click the character.` |
| Emotion card | Whether to show the emotion card above the bubble. Note under the switch: `Shows the current emotion as a picture next to the character while it answers.` |

With 'Show advanced' on, the idle motion interval appears. With 'Random interval' on, idle motions play at random between 'Longest' and 'Shortest'; with it off, they play every 'Interval' (1 to 60 minutes). These fields hide when idle motion is off.

## Emotion images

The small face shown in the emotion card above the speech bubble and as the profile picture in the chat history window. Each character can have its own five images, set in the 'Emotion images' card at the bottom of the 'Character' tab, which is shown with 'Show advanced' on.

| Image | When it appears |
|---|---|
| Neutral | Normal state, surprise |
| Happy | Joy, affection |
| Sad | Sadness, fear |
| Angry | Anger |
| Thinking | While an answer is being prepared |

Use [Change] on a row to pick an image and [Default] to revert. Leave a row empty to use the built-in default. PNG or JPG; images with a transparent background look best. The chat history window shows the 'Neutral' image in place of 'Thinking'.

To turn the emotion card off altogether, switch off 'Emotion card' in the 'Reactions' card.

## Expressions & motions window

After importing a character you decide which expression files to use when, and which motions to play. Open it with the [Expressions & motions] button on the 'Character' tab.

![Expressions & motions window](../images/client/mapping.png)

**Changes in this window are saved instantly.** The 'Saves instantly' mark at the right of the window title and the line at the top say so. Results of the buttons and the [Pick on character] hint appear on the status line right below that top line; above the buttons at the bottom, the window explains what each button does.

'Expressions by emotion' is where you pick the expression for each emotion: Happy, Sad, Angry and Thinking. The lists show readable names instead of file names: character files without their folder and extension, ones made with [Create expressions/motions] as names such as `Happy (auto-generated)`, and the standard expressions of a 3D character by name. Hover over the chosen item to see the original file name.

The 'Idle motion', 'Touch motion' and 'Reaction motion' lists play only the motions that are on. The dim word at the end of a row tells you where that motion came from. Hover over a row to see the original file path, and use the play button on the right to preview the motion. Motions that are off can be previewed too (3D characters included). A list with no motion on shows `No motions are on, so nothing in this list will play.`

| Source mark | Meaning |
|---|---|
| Character | A motion that came in the imported character's folder |
| Auto-generated | A motion made with [Create expressions/motions] |
| Built-in | The 3D default set that ships with the app |
| Not in list | A file that is linked but is not a candidate for this list. Turn it off to remove it from the list |

The three buttons under 'Set all motions at once' change the on/off state of every list at once. The note on the card is one line: `Only motions that are on will play. The buttons below turn every list on or off at once. 'Character', 'Auto-generated' and 'Built-in' show where each motion came from.`

| Button | What it does |
|---|---|
| Character motions first | In each list, turns on only the character folder's motions if there are any. Lists without them stay as they are |
| Default motions only | Turns on only 'Auto-generated' and 'Built-in' motions |
| Enable all | Turns on the character's motions and the 'Auto-generated' and 'Built-in' ones together |

The buttons at the bottom of the window:

| Button | What it does |
|---|---|
| Create expressions/motions | Makes new expressions and motions that fit this character and adds them to the lists as 'Auto-generated'. The character's own files stay. 2D characters only |
| Delete created expressions/motions | Takes the place of the button above once something has been made. After a confirmation card, deletes only the automatically made files and unlinks them |
| Refresh list | Reads the character folder again |
| Reassign from folder files | Relinks the folder's expression and motion files by name from scratch. Links you picked yourself are removed, so it asks with a confirmation card first |

A 3D character shows the motion files in its folder together with the built-in motions that ship with the app. The built-in motions have readable names.

With 'Show advanced' on, two more cards appear. 'Touch reactions by part' is where you set separate click reactions for parts such as the head or body. Add a part with [Add part], then on each row pick the part on the character with [Pick on character], choose its reactions with [Motions...] and remove it with [Delete] (after a confirmation card). Parts that are created automatically every time the character loads (head, body, chest and lower body for 2D; chest and lower body for 3D) do not accept [Delete]; the status line gives the reason, as in `'Head' is a part that's created automatically every time the character loads, so it can't be deleted.` The 'Diagnostics' card points you to the 'Character' card on the 'Developer tools' tab of the settings window, where the technical records from loading the character are kept.

![The 'Touch reactions by part' card (advanced) in the expressions & motions window](../images/client/mapping-advanced.png)

In this window too, Esc first folds an open confirmation card and then closes the window.

## Graphics

How smoothly the character moves and which monitor it appears on. The 'Graphics' tab of the settings window.

![Settings window, Graphics tab](../images/client/settings-graphics.png)

'Show the character on' in the 'Display monitor' card is at the very top (the first thing to set when you have several monitors), with 'Overall quality' in the 'Display quality' card below it. Choosing anything from `Lowest` to `Highest` sets the details at once and locks them. To adjust them yourself, choose `Custom`. The default is `High`. With `Custom`, `You can change the details in advanced settings` and [Show] appear.

With 'Show advanced' on, the detail cards appear. When the display quality is not `Custom`, `Details can only be changed when Display quality is 'Custom' (except Max frame rate)` and [Switch to Custom] appear above them.

| Card | What it sets |
|---|---|
| Frame rate | 'Vertical sync (VSync)' `Off` / `On` / `Half`, and 'Max frame rate' (frames drawn per second). Max frame rate is shown only while vertical sync is `Off` |
| Smooth jagged edges (anti-aliasing) | How smooth the edges are. 'Method' `Off` / FXAA / SMAA / TAA / MSAA and the details for each method |
| Details | 'Anisotropic filtering', 'Texture resolution', 'Render path (dev)' |

Every display quality from `Lowest` to `Highest` has vertical sync off, so you can change the max frame rate with any of them. `Custom` starts with vertical sync `On`, so the max frame rate field is hidden at first and appears once you set vertical sync to `Off`. If a laptop's battery drains fast, lowering the max frame rate has the biggest effect.

If you used `Lowest`, `Low` or `Normal` before updating, the max frame rate is set once to that level's value (30, 45 or 60 fps) the first time you run after the update. If you had changed the max frame rate yourself, it stays as you set it.

When you switch monitors the character moves itself into the new screen. If it still does not appear, use 'Bring to center' in the tray menu. Whether the input box is always shown, shown only near the character or hidden is set in the [Speech bubble & input](#speech-bubble-and-input) card on the 'Character' tab.

## Talking

Type in the input box beside the character and press **Enter** or the **play button** on the right. There are no line breaks.

When the box is empty it shows a faint `Type a message · Enter to send`. If you are not connected to the server or the settings window is open, the text is not sent and stays in the box, and a speech bubble tells you why.

After sending you can keep typing straight away without clicking the box again. Press **Up** in the input box to bring back what you just sent (the last 20, cleared when the program closes), and **Down** to return to what you were typing. **Esc** closes whatever is on top. Alert and confirmation windows come first (closed as if you pressed Cancel), then the topmost window (settings, chat history, expressions & motions), and if no window is open, the speech bubble. Esc never clears your text in the input box. If the empty input box merely has focus and you type nothing for more than 10 seconds, RealTalk carries on watching the screen as usual.

![A conversation in progress](../images/client/chat.png)

Replies are spoken **sentence by sentence as each one is ready**. Even with a long answer you hear the first sentence early, so there is less waiting.

| To do this | How |
|---|---|
| Stop an answer midway | The `X` at the top right of the speech bubble, or Esc when no window is open. It also works on the `Thinking…` bubble that appears right after sending, and cancels the message even if the server has not started on it yet. The voice stops too |
| Say something else without waiting | Just send a new message. The answer in progress is cut off |
| Have it think harder | 'Thinking mode' in the tray menu |
| Change the subject and start fresh | 'New conversation' in the tray menu or the character's right-click menu, or [+ New chat] on the left of the chat history window |
| Chat in text only, without voice | 'Mute voice' in the tray menu |

'New conversation' opens a new conversation right away without asking, because nothing is deleted. When it opens, a speech bubble says `Started a new conversation. Earlier conversations are in the list on the left of the Chat history window.`, and from your next message the character starts fresh instead of carrying on the earlier conversation. Everything said so far stays in the list on the left of the chat history window; click it there to return to that conversation and carry on. Memories drawn from conversations are shared by all of them, so a new conversation still uses them. If you press it again in a new conversation where nothing has been said yet, it does not make another one and tells you `This is already a new conversation.` Pressed while the character is answering, it takes effect after that answer ends, and a speech bubble tells you the result. If the app is not connected to the server, it tells you the new conversation could not be started. It cannot be pressed while locked. When connected to an older server without this feature, you are told after a while that the server did not answer. If a server that has this feature is busy and slow to answer, you are first told that it is taking a while, then told the result once the answer arrives.

Turn on 'Mute voice' in the tray menu and the server stops making voice, sending only text and expressions. Use it at night or during meetings. While it is on, RealTalk, alerts read aloud and the first greeting of the day come as text only, and any voice the server sends anyway is not played. Turn it on while the character is speaking and the voice stops at once; the remaining sentences continue as text only. The setting is saved and stays on after you restart the program.

When an answer comes without voice ('Mute voice' is on, or the voice is off on the server), the microphone, touch and RealTalk work again about 1.5 seconds after the whole answer is shown. The speech bubble stays for its reading time. Even with the voice on, a sentence whose audio file the server could not save comes as text without sound.

Turn on 'Thinking mode' and the character works things through privately before answering. Answers to hard questions get better, but the first word comes later. The thinking itself does not appear on screen. Whether it is on shows in the status lights, and it turns off when the program closes.

The speech bubble closes by itself after the answer. With the mouse resting on it, it stays open; move the mouse away and it closes two seconds later. The conversation stays in the chat history window even after the bubble closes.

When an answer overflows the bubble, the bubble scrolls down to follow the sentence being spoken. While you scroll up to read the beginning, it stays where you are.

If the server cannot produce an answer, `Couldn't make a reply` appears in the speech bubble for a few seconds with the reason and what to do. The reason says in plain words what happened and what to do, such as `The external service's usage limit was reached - …` or `Couldn't connect to the chat engine - click [Restart] on the control panel's Home` (what to do for each is in [Troubleshooting](../troubleshooting.md#the-character-does-not-answer)). Check the server status on the control panel's Home. Detailed records are in the chat model log on the [Logs & diagnostics](../server/logs.md) tab, which appears in the control panel when 'Show advanced' is on.

## Asking about your screen

You can clip part of the screen and attach it to the conversation. Handy for questions like "What is this?".

| Key (default) | What it does |
|---|---|
| Pause | Region capture. The screen dims and you drag to select an area. Esc cancels |
| Shift + Pause | Screen capture. The whole screen in one go |

You can change these keys under [Shortcuts](#shortcuts) below. If your keyboard has no Pause key, change the keys or use 'Screen capture' in the tray menu (it captures after the menu disappears).

![Capture thumbnail strip](../images/client/capture-gallery.png)

Captures stack up next to the character as a **thumbnail strip**. Click a thumbnail to enlarge it, and use its `X` to remove it. **All the images in the strip are sent along with your next message**, and the strip is cleared. Images are not saved to files. Ask what something in an attached image is, such as "What is this?", and the character can search the web using the text and logos in the image to make sure (when web search is on in the server; only the search words go to the search engine, not the image). If an image cannot be uploaded to the server, the message is sent without it and you are told `Couldn't upload 1 captured image(s) to the server, so the message was sent without them. Check the server connection and send again.`

These keys do nothing while locked. Jarvis's "What's on my screen right now?" is separate from this feature; Jarvis takes its own screenshot to look.

## Shortcuts

Set global shortcuts in the 'Shortcuts' card of the 'General' tab in the settings window. They work even when this program is not in front.

| Action | Default key | What it does |
|---|---|---|
| Screen capture | Shift + Pause | Captures the whole screen |
| Region capture | Pause | Drag to select an area and capture it |
| Microphone on/off | None | Same as 'Microphone' in the tray |
| Stop speaking | None | Stops the answer being spoken. Same as the `X` on the speech bubble |
| Open input box | None | Brings the character window to the front so you can type in the input box right away |

Click a row's button and it changes to `Press keys…`. Press the combination you want to use. Esc cancels, and Backspace or Delete clears it (turns off that action's shortcut). Keys you type normally, such as letters and digits, must be pressed with two or more of Ctrl, Alt and Shift, or with Win (so typing and other programs' shortcuts are not intercepted). Pause, ScrollLock and F13 to F24 can be used on their own. F12 and Win+L are reserved by Windows and cannot be chosen, and a combination already used by another action is not accepted either. The reason appears in the hint line under the card. Normally that hint line shows how to change a key together with `Screen capture and Region capture take a picture to attach to your next message. Screen capture is also in the tray and right-click menus.`

Changed keys take effect when you press [Confirm] at the bottom. If Windows or another program (a screen capture tool, for example) already uses the combination, that row shows `Windows or another app is using this combination`, and hovering over the server status light shows how many shortcuts could not be registered. If any key could not be registered when the program starts, you are told once.

The capture, microphone and open-input-box shortcuts do nothing while locked. If the input box is set to `Hidden (voice only)`, the open-input-box shortcut just tells you so.

## Talking out loud

Turn on 'Microphone' in the tray menu to talk out loud. When you finish speaking, it recognises what you said and answers automatically. You do not need to hold a button. The server's [speech recognition](../server/asr.md) must be on (the control panel's 'Voice & listening' tab).

Fine-tune the behaviour on the 'Sound & mic' tab of the settings window.

![Lower half of the Sound & mic tab](../images/client/settings-voice.png)

Turn on 'Answer only when called by name' in the 'Answer when called by name' card and it reacts only to speech that contains the character's name. The name is the character name set on the server, and the current name appears under the switch. Spacing does not matter, and if the name has several words, calling any one word of two or more letters is enough. For example, `모모세 히요리` can be called as `히요리야`. A name said at the start or end of a sentence is stripped, and the rest is sent. Calling only the name with nothing else to say is ignored. Speech input understands Korean only.

The 'Respond to my voice only' card makes it react only to a voice you have enrolled. Use it when you do not want the character reacting to family members or video audio. The server needs the 'My-voice recognition model'; without it, the status line at the top of the card says so.

| Item | What it does |
|---|---|
| Enroll my voice | Press [Enroll] and read five Korean sentences so it learns your voice |
| Delete enrollment | Press [Delete]; after a confirmation card it clears the enrollment and it reacts to every voice again. Available only while a voice is enrolled |
| Strictness | Higher filters out other people better but can also miss your own voice. Default `Normal` |
| Auto-calibrate | Press [Calibrate] and read one Korean sentence here to readjust the threshold |

After enrolling, when someone else speaks the status light just turns orange for a moment and the speech is ignored. With 'Show advanced' on, strictness shows a number too, such as `0.45 · Normal`, and 'Last result' below shows the similarity score to help you set it. Press [Calibrate] once whenever your microphone or room changes. Enrolling and calibrating record with the microphone you just chose in the settings window, even if you have not pressed [Confirm] yet.

The 'Voice detection file' card is where you get the small file that detects when speech starts and stops. The start screen downloads it on first run, so you normally do not see this card. It appears only when the file is missing, with `The voice detection file is missing - speech recognition needs it.`; read and check 'I agree to the terms of use', then press [Download]. [Cancel download] stops a download in progress. With 'Show advanced' on, `Voice detection file: present` is shown even when the file is there. If you turn the microphone on while the file is missing, a speech bubble says `The voice detection file is missing, so the microphone can't be turned on. Download it at the bottom of the Sound & mic tab in Settings.`

## Sound

Where the character's voice comes out and which microphone to use are set in the 'Speaker' and 'Microphone' cards at the top of the 'Sound & mic' tab.

![Settings window, Sound & mic tab](../images/client/settings-sound.png)

| Item | What it does |
|---|---|
| Output device | Where the voice plays. `System default device` or a specific device |
| Volume | The character's voice volume. Separate from the Windows volume |
| Sound test | Press [Play] for a short beep on the selected device and volume |
| Microphone device | Which device listens. `System default microphone` or a specific device |

The output device **switches the moment you pick it.** Use 'Sound test' to confirm you chose the right one. Saving still needs [Confirm]. If the chosen device is not connected it shows `(disconnected)`, and audio plays through the system default device in the meantime. The microphone list is read fresh every time you open the settings window.

The character's voice itself is turned on on the server (the control panel's 'Voice & listening' tab). It is off on a fresh install.

## Server connection

The 'Server connection' tab of the settings window. If the server is on the same computer, leave 'Server address' empty as it is. From the top: the 'Server connection settings' and 'Check server status' cards; with 'Show advanced' on, the 'Server graphics cards' and 'Restart server' cards appear too.

![Settings window, Server connection tab](../images/client/settings-server.png)

| Item | What it does |
|---|---|
| Server address | The address of the computer running the server (for example `192.168.0.10`). Leave empty for this computer |
| Port | The server's port. Leave empty for `3545`. Leave it alone unless you moved the server's ports |
| Access code | When the server on another computer has an access code turned on, paste the code made under 'Devices' in the server PC's control panel. Leave it empty for a server on the same computer |
| Server status | The current connection state. Starts with `Connected` once connected (`Connected · web search on` while the server's web search is on) |
| Restart server | An advanced card. Restarts the server after a confirmation card |

After changing them, press [Confirm] at the bottom; the window closes and the app reconnects to the server.

The 'Access code' field is masked, and [Show] next to it reveals it briefly. It is masked again when you leave the tab. The code is saved in this computer's settings file and never appears in the app log or on the Developer tools tab. If you enter a code in the wrong format, it tells you the allowed length and characters. If the saved code contains characters that cannot be used, such as Korean letters, a speech bubble says once `The access code contains characters that can't be used (such as Korean letters). Paste the access code again on the 'Server connection' tab of the settings window.` If the server rejects the code, the server status changes to `The access code is wrong`, the server light turns red, and the first time a speech bubble tells you as well. In the meantime, to avoid hammering the server with a wrong code, it waits over a minute before trying again. Fix the code and press [Confirm] and it reconnects immediately without waiting. If too many wrong attempts already made the server block it for a while, though, even the right code is accepted only after the server's wait time, so wait the time shown on the server light's label and it reconnects on its own. How to turn the server's access code on and off is on the control panel's [Devices](../server/devices.md) tab.

The 'Server status' line shows:

| Text | Meaning |
|---|---|
| `Checking...` | Connecting |
| `Connected` | Connected. If your conversation leaves this computer, it continues like `Connected · external service (openai) · web search on` |
| `Disconnected - The server is off` | Disconnected. The reason follows the dash |
| `The access code is wrong` | Fix the access code |
| `Restarting...` | After pressing [Restart server] |

If the server and the character app are different versions, `Versions differ` appears with which one to update. Turning the server on and off and the server's settings are done in the control panel. When the server is on this computer, [Open control panel] on the card opens the running control panel, and the original text of the disconnect reason is under '▸ Details'.

The 'Server graphics cards' card (with 'Show advanced' on) shows which card the server is using for what: memory use and usage, and which card holds the chat model, the voice, emotion analysis and speech recognition. Before connecting it says `Shown once connected to the server`.

## Jarvis

The feature that lets you ask the character to do things on your computer. Turn it on with 'Jarvis Mode' in the tray menu or on the 'Jarvis' tab of the settings window. The full list of what it can do and tips on phrasing are in the [Jarvis command reference](jarvis.md).

![Settings window, Jarvis tab](../images/client/settings-jarvis.png)

'Turn on Jarvis Mode' in the 'Jarvis Mode' card at the top of the tab is the switch. Right below are the 'Things you can say' examples, followed by 'Ask again (safety levels)' and 'Reminders & notes'. Once on, it understands requests like these. The examples on screen are split into the same five groups.

- Apps & windows: "Open Notepad" / "Snap the Chrome window to the left" / "Open YouTube"
- Files & web: "Find the report on my desktop" / "Zip this folder" / "Summarize this page"
- Sound & screen: "Set the volume to 30" / "Switch the sound to my headset" / "What's on my screen right now?" / "Lock the computer"
- Reminders & notes: "10-minute timer" / "Remind me to drink water every morning at 9" / "Save the clipboard as a memo"
- Undo & routines: "Undo what you just did" / "Save what you just did as a 'work mode' routine"

'Turn on Jarvis Mode' saves instantly without [Confirm], as its 'Saves instantly' mark says. You can also turn it on or off from the tray menu or the character's right-click menu.

'Ask again before hard-to-undo actions' under 'Ask again (safety levels)' is the switch that brings up a confirmation window before anything hard to undo. With 'Show advanced' on you can turn off power and network, the recycle bin, force-closing, overwriting files, keyboard input and character or mode changes separately below it. PowerShell and commands, and quitting or restarting the app, are switched separately under 'Set separately from the above' (on by default). Registering a custom alias and saving or deleting a routine always ask, whatever the settings. Only targets remembered with 'Don't ask again' skip the question.

![Lower half of the Jarvis tab](../images/client/settings-jarvis-2.png)

The confirmation window has [Yes] / [No] / [Yes, don't ask again], with a countdown in the title. Under the question, the body adds one line: `If you don't choose within 30 seconds, nothing is done.` If time runs out, the action is treated as declined. You can also answer "yes" or "no" in the input box or by voice. [Yes, don't ask again] applies only to that app, path or script, and the remembered list can be cleared under "Allowed with 'Don't ask again'" on the same tab (with 'Show advanced' on).

![Jarvis confirmation window](../images/client/jarvis-confirm.png)

With 'Show advanced' on, these cards appear too ('Confirmation method' sits inside 'Ask again (safety levels)').

| Card | What it does |
|---|---|
| Confirmation method | 'Confirmation timeout' (15 to 120 seconds), answering "yes/no" by text or voice, and showing the [Yes, don't ask again] button in the confirmation window |
| Allowed tools | Turns tools on and off by kind (table below) |
| History | 'Keep execution records in Developer tools', 'Recent executions (20)' with [Clear], and "Allowed with 'Don't ask again'" with [Clear all] (after a confirmation card) |
| Custom aliases | [Edit file] opens the file that links your own words, such as "work mail", to a specific address or app |
| Limits | 'Tasks per request' (4 by default), 'Time limit per task' |
| File index | Pre-scans file names so "find the report" is fast. The scope can be widened to all drives |
| Character style | 'Use the character style (LoRA) for computer tasks too'. Keep it on normally |

'Allowed tools' lets you turn categories off. When off, the character never even tries that kind of task.

| Group | What it includes |
|---|---|
| Everyday controls | Apps and processes, windows, files and folders, web, media, this app |
| Status & adjustments | System, display, network, screen view |
| Memos & reminders | Timers, alarms and reminders, memos and to-dos, clipboard, memory |
| Use with care | Input assist (typing and shortcuts for you), shell (PowerShell, cmd) |

**The shell is off by default.** When on, it asks before running, and that question follows the PowerShell and commands item under 'Set separately from the above'. Turn that item off and it runs without asking.

'Memory' under 'Allowed tools' lets the character write or erase its memories when you say things like "My birthday is March 2nd, remember that" or "Forget that". It is on by default, and since the server handles it directly, no confirmation window appears. What gets erased and how is in the server manual under [Remembering and forgetting by voice](../server/memory.md#remembering-and-forgetting-by-voice).

The server's conversation length limit is enough at its default (13,312). If you reduce it so the tool list and chat history no longer fit, a warning appears under the `Context (Chat length)` field in the 'Performance & memory' card of the control panel's chat model tab (visible with 'Show advanced' on).

**Showing an image file.** Name an image file, as in "Look at cat.png on my desktop", and the character app uploads that file to the server so the character can answer about it. Only png and jpg (jpeg) images up to 20 MB work. 'Files & folders' must be on in 'Allowed tools', and no confirmation window appears. Files on a network location (`\\server\share`, mapped network drives) and files that only have an image name but are not really images are not shown. PDF and DOCX documents are read by the server directly, which works only when the character app is on the same computer as the server.

**Attaching a routine to an alarm.** Say something like "Run work mode at 9 tomorrow morning" and the saved routine runs along with the alarm. Because it may run with nobody around, a routine that contains steps that ask again (recycle bin, power, shell and so on) is not scheduled. If after scheduling a setting changes so that a step now needs confirmation, the routine has been deleted, or Jarvis Mode is off, the routine is not run at that time and a speech bubble tells you. If you are mid-conversation with the character, it runs after the conversation ends; if the conversation or other work is still going after 5 minutes, it does not run and you are told. An alarm whose time passed while the app was off and is more than 10 minutes late also does not run its routine, and you are told. Either way, the notice that the alarm went off still appears.

'Reminders & notes' lists timers, alarms and reminders, to-dos, memos and routines made through Jarvis, by kind. When empty it says so, and long sections scroll within themselves. Press [Delete] on an item and it changes to `Delete?`; press it again within 3 seconds to delete. Memos do not vanish immediately but move to a trash file (`Notes/notes_trash.json` in the `Jarvis` folder next to the settings file). Adding or deleting things by talking to Jarvis updates the list right away.

Alarms and reminders with a routine attached show which routine will run at the end of the row, such as `Routine 'work mode'`. If a routine saved earlier contains a tool that no longer exists (clipboard history, on-screen text recognition, turning on night mode), it gets `includes discontinued tools`. Running it skips just those steps, and such a routine cannot be attached to an alarm, so save it again without those steps. For night mode, ask it to open the settings page instead.

## RealTalk

The character watches your screen periodically and starts talking **first** when something fits the moment. Turn it on with 'RealTalk' in the tray menu; the detailed settings are in the 'RealTalk' card on the 'General' tab of the settings window. What each setting means and how to tune it is covered in [Tuning RealTalk](../tuning/realtalk.md).

![Settings window, General tab](../images/client/settings-etc.png)

The basic view has only 'Talk frequency' (`Quiet` / `Normal` / `Active` / `Silent`); turn on 'Show advanced' for the rest.

| Item | What it sets |
|---|---|
| Talk frequency | How often it starts talking. `Quiet` / `Normal` / `Active` / `Silent` |
| Screen reading resolution | How sharply it sees the screen. `Low` / `Normal` / `High` / `Highest` |
| Screen check interval | How often it looks at the screen. 1 to 60 seconds, 10 seconds by default |
| Screen to watch | Which monitor to watch |
| Look up unfamiliar things | Whether to look up unfamiliar names once on the web |
| Include the character and windows in captures | Whether captures include the character and windows |

**A screen reading resolution of `High` or above is recommended.** At `Low` or `Normal` it cannot read the text on screen and says odd things.

`Silent` never starts talking but keeps watching, and uses what it saw in later conversation. 'Screen to watch' defaults to the screen the character is on, and the titles of windows on other monitors are not sent to the server.

With 'Look up unfamiliar things' on, unfamiliar names read from the screen go out to an external search engine. Turn it off if you do not want screen content to leave your machine.

During [do not disturb](#do-not-disturb) hours, while a do-not-disturb program is in front, and during 'Pause talking first for 30 min' or 'Pause talking first for 1 hour' from the tray, it neither captures the screen nor sends anything to the server.

## Reading alerts aloud

When a Windows notification or a messenger popup appears, the character sees it and speaks up. Choose this with 'Alerts to read' in the 'Read alerts aloud' card on the 'General' tab of the settings window. The first line under the card title says `The character reads out notifications from Windows or KakaoTalk. Turn on 'Show advanced' to choose which apps to include or skip.`

| Value | What it watches |
|---|---|
| Off | Nothing. The default |
| Windows notifications | App name and body of notifications in the Windows notification center |
| KakaoTalk + Windows notifications | The above, plus capturing and reading KakaoTalk notification popups as images |

Notifications that Jarvis raised itself are ignored to avoid feedback loops.

When Windows notifications cannot be read, a speech bubble gives the reason and what to do.

| Speech bubble | What to do |
|---|---|
| `Windows hasn't allowed this app to read notifications, so alerts can't be read aloud. …` | Allow notification access for this app in Windows Settings > Privacy & security > Notifications |
| `Couldn't start reading Windows notifications. Restart the character app.` | Restart the character app |
| `A file needed to read Windows notifications is missing, so alerts can't be read aloud. Reinstall the character app.` | Reinstall the character app |

With 'Show advanced' on, the same card lets you choose which alerts to hear. These have no effect while 'Alerts to read' is `Off`.

| Item | What it does |
|---|---|
| Only hear alerts from | Hears alerts only from the listed apps. Leave empty for all apps |
| Never hear alerts from | Never hears alerts from the listed apps. Checked before the list above |
| Minimum gap between alerts from one app (s) | An alert from the same app within this time is not heard. 0 means no limit (default) |
| Collect alerts that arrive while busy and hear them at once | Holds alerts that arrive while the character is answering or during do not disturb or the lock, then tells you once it is free, as "n missed alerts". On by default |

In the lists, write app names (as shown in the alert, such as KakaoTalk or Slack, or the exe name) or words in the alert title, separated by commas. Case does not matter. Up to 10 alerts are held (when full, the oldest drop off but are still counted), and anything older than two hours is discarded. KakaoTalk popups have no title, so they are filtered by app name only, and only the last image is sent along. With collecting turned off, alerts that arrive while busy or locked are discarded as before. Alerts that arrive while not connected to the server are not collected, and held alerts are discarded if the connection drops. Jarvis timer and alarm notices skip alert filtering and do not disturb.

Notifications other programs send to the server (see the control panel's [Devices](../server/devices.md#making-the-character-speak-from-another-program) tab manual) and the first greeting of the day are not discarded if they arrive while the character is answering; they are played once that answer ends. Up to two wait; beyond that the oldest are dropped, and so is anything older than 5 minutes. Anything cut off because you spoke in the meantime is not played. The missed-alert summary is sent after all of these held messages have finished.

## Do not disturb

In the 'Do not disturb' card on the 'General' tab of the settings window, you set when the character should not start talking. It applies to both RealTalk screen watching and speaking about alerts; your own messages, the first greeting of the day and Jarvis timers and alarms are unaffected. Notifications other programs send to the server (`POST /notify`, see the control panel's [Devices](../server/devices.md#making-the-character-speak-from-another-program) tab manual) are not blocked by do not disturb.

| Item | What it does |
|---|---|
| Don't start talking during set hours | When on, it rests during the hours below. Off by default |
| Time | Start and end time (for example 23:00 ~ 07:00). Can cross midnight; it talks again from the end time. An invalid entry reverts to the previous value |
| While these programs are in front | Rests while a listed program's window is in front. Write exe names separated by commas (for example game.exe, obs64). Case and `.exe` do not matter |

'Pause talking first for 30 min' and 'Pause talking first for 1 hour' in the tray pause it right away for that long. While active, the time left appears next to the name in the menu, and pressing the same item again cancels it. Pressing the other length restarts with that length. The remaining time carries over even if you restart the program. If the answer to a screen RealTalk had already sent to the server arrives after you turn the pause on, it is not spoken. Whether it is resting now, and why, shows when you hover over the RealTalk status light.

Alerts that arrive during the pause are held if collecting is on in the [Read alerts aloud](#reading-alerts-aloud) card, and the character tells you about them all at once when the pause ends.

## Other settings

The 'General' tab runs from the top: 'Language (언어)' -> 'Window size' -> 'At startup' -> 'RealTalk' -> 'Read alerts aloud' -> 'Do not disturb' -> 'My emotions' (with 'Show advanced' on) -> 'Shortcuts' -> 'Reset settings'. RealTalk, alerts, do not disturb, shortcuts and resetting have their own sections; the rest are below.

| Item | What it does |
|---|---|
| Display language | The language of the program's text (한국어 / English). Change it and press [Confirm], and it first asks whether to restart the app |
| Window size | The size of the settings, chat history and expressions & motions windows and the right-click menu (100% / 125% / 150%). 100% by default |
| Start with Windows | Launches with Windows |
| Restore the microphone and RealTalk as last used | The next time it starts, turns the microphone and RealTalk back on, if you had them on, as soon as it connects to the server. Off by default |
| Greet first on the day's first connection | The first greeting of the day. If memories include plans for today, it mentions them. On by default |
| Send emotional state | Shown with 'Show advanced' on. When on, your emotional state is sent to the chat model too. For now it doesn't read emotions and always sends 'Normal'. Off by default |

Change the display language and press [Confirm], and the 'Change language' card asks `Changing the language restarts the app. Save and restart now?`. [Save and restart] saves and restarts; [Cancel] just folds the card and leaves the settings window as it is. If you did not change the language, it does not ask. After this kind of restart (the restart after resetting settings is the same), the program starts in the same state as when it is freshly opened. RealTalk and Thinking mode that were on are not carried over; the microphone and RealTalk come back after the server connects only if 'Restore the microphone and RealTalk as last used' is on.

**The first greeting of the day** happens once per day. After greeting, it remembers the date and does not greet again that day even if you restart or reconnect. If the greeting got buried because you spoke right after connecting, or the connection dropped mid-greeting, it greets again the next time it connects that day. While locked, it greets after you unlock. Older servers without this feature do not greet.

The display language only changes the character app's screens. The character's own language follows the server's character settings, and the control panel's language is set separately in the control panel.

'Window size' enlarges window text that looks small on high-resolution screens. Press [Confirm] and an open chat history or expressions & motions window grows on the spot, while the settings window and right-click menu open at the new size next time. The character, speech bubble, status lights and input box stay the same. If an enlarged window would be bigger than the screen, it grows only as far as fits and moves inside the screen. Right-click menus grow only as far as the space above or below where they open allows, so the long character right-click menu may barely change unless your screen is very large. Window sizes you set are remembered at the 100% baseline, so returning the size restores the original dimensions.

## Chat history window

Shows past conversations as speech bubbles. Open it with 'Chat history' in the tray menu.

![Chat history window](../images/client/log.png)

The conversation list on the left collects your conversations, newest first. Each row is one conversation and shows its title (the start of its first message, which you can change) with the last activity time and count; the one you are continuing now is highlighted in purple. Click another row to switch to that conversation; it appears on the right, and from your next message the character carries on from it. [+ New chat] at the top opens a new conversation right away, without asking (the same as 'New conversation' in the tray). Right-click a row for 'Rename' (the row turns into a text field; Enter confirms, clicking elsewhere cancels, 1 to 40 characters) and 'Delete this conversation' (after a confirmation card, deletes everything said in it and the memories drawn from it). What the character said first from RealTalk or alerts, and the first greeting of the day, are recorded in whichever conversation was open at the time. When connected to an older server without the list, the list area shows `This server does not support the conversation list` and everything else works as before. If you switch conversations on the control panel's Memory tab, an open chat history window does not know about it, so close and reopen it.

Turn on 'Chat only' in the toolbar to keep only the conversation between you and the character, hiding internal entries such as RealTalk screen observations and alerts. In place of the speech bubble on your side, these entries show a small `Spoke first after seeing the screen or a notification`.

Type a word in the toolbar's search box (`Search chats · Enter`) and press Enter to show only the messages containing it in the conversation open on the right, with the matches highlighted. Other conversations are not searched; to search another one, pick it in the list on the left and search again. Letter case is ignored. Clear the box to see the whole conversation again; closing and reopening the chat history window also starts without a search. With no saved conversations it shows `No saved conversations.`, and with a very long history `Showing the most recent 2000 entries only`.

The `The character remembers the chat from here` line marks where the stretch of conversation the character currently keeps in mind begins. As the conversation grows, the server tidies up from the oldest end, so this line moves down. Each conversation has its own line; pick another conversation on the left and you see its line. Conversation above the line is still kept in the history, and so are the memories drawn from it. The line appears only when the server reports the boundary.

Right-click a speech bubble for a menu right there.

| Menu | What it does |
|---|---|
| Copy | Copies the text of the bubble you clicked to the clipboard |
| Delete this entry | After a confirmation card, deletes that one entry (your message and its reply, or just the line if the character spoke first). Memories drawn from it are deleted too |
| Reset position and size | Returns the character's position and size to the defaults. Also in the character's right-click menu and the tray menu |

[Delete all] at the right of the toolbar, after a confirmation card, empties the history of every conversation and leaves a single empty conversation in the list. Memories drawn from those conversations are deleted too, and this cannot be undone. Memories you wrote yourself stay. If it cannot delete, `Couldn't delete the chat history` appears at the bottom of the window with possible reasons and where to check (the control panel's 'Data' tab). The chat history is stored on the server, so it survives reinstalling the character app. While the chat history window is open, no emotion card appears.

While the character is answering, the confirmation card for deleting (one entry, this conversation, or everything) does not open and you get `The character is still answering. Please try again when it finishes.` If you open the window while it is answering, it shows `The character is still answering. The chat history will load when it finishes.` and reads the history again by itself once the answer is done.

## Lock and password

When you step away, lock the character app from the 'Lock' tab of the settings window (this locks only this app, not the Windows screen). 'Lock & password' in the tray menu opens this tab. This tab has no [Confirm] or [Cancel] at the bottom, and both of its cards save instantly.

![Settings window, Lock tab](../images/client/settings-lock.png)

Press [Lock] next to 'Lock the app' in the 'Lock' card, and a confirmation card asks `Lock the character app? You'll need the password to unlock it.` Press [Lock] on the card to lock.

![Lock screen](../images/client/lock-screen.png)

**The initial password is `3545`.** Change it in the 'Change password' card on the same tab: enter 'Current password', 'New password' and 'New password again', then press [Change]. If a field is empty, the current password is wrong or the two new passwords differ, it tells you right there.

When locked:

- The settings window (unsaved changes are discarded), the chat history window and the expressions & motions window close, and the microphone stops listening (a microphone you had on listens again after unlocking)
- In the tray menu only 'Show character', 'Restart app' and 'Quit' work
- The capture keys and reading alerts aloud stop, and text in the input box is not sent
- Closing and reopening the program brings it back still locked

Turn on 'Lock when the app starts' in the 'Lock' card and the program starts locked every time. The switch shows the current state and saves the moment you change it.

If you forget the password, the only way back is to reset the settings. On the lock screen, press [Forgot your password?] and then [Reset]. The password returns to `3545`, and your chat history and memories are on the server, so they are not erased.

## Updates

![Settings window, Update tab](../images/client/settings-update.png)

With 'Check for updates when the app starts' on, it checks GitHub for a new version every time it starts, and if there is one the start screen shows `New version available` with [Update now] / [Later]. Choose [Later] and it will not ask about that version again, but will ask when a newer one comes out. While it downloads after you press [Update now], [Start without updating] gives up the download and starts right away; a version skipped this way is offered again the next time you start.

To check yourself, press [Check for updates]. The result appears on the 'Latest version' row, such as `You're up to date` or `No new version has been released yet`; if it could not check because the internet is down, it says so with '▸ Details'. If a new version is available, [Update now] downloads and applies it. The program restarts and the files are replaced in between. Your settings file and imported characters are not changed by updating. [What's new ↗] opens what changed in this version in your browser. The row names next to the three buttons add briefly what each does: 'Looks it up online' for [Check for updates], 'Opens in your browser' for [What's new ↗] and 'The app restarts after the download' for [Update now].

The server is updated separately, using the control panel's 'Updates' tab. The bottom of the Update tab also says `Update the server to the same version too`. The character app and the server work with matching versions, so do not leave one far behind.

## Resetting settings

Press [Reset] in the 'Reset settings' card that sits apart at the very bottom of the 'General' tab and a confirmation card opens in place; confirm and the settings return to their original state and the program restarts. The card also summarises what is cleared and what is kept. 'Reset settings…' in the tray menu opens the tab with this card in view.

![Reset settings confirmation card](../images/client/settings-reset.png)

It is easy to get confused about what is erased, so in short:

| Erased | Kept |
|---|---|
| All character app settings (including the server address) | Chat history and memories (they are on the server) |
| Character position and size, the password (back to 3545) | Imported character files and the currently selected character |
| Jarvis permissions and confirmation settings, approvals remembered with 'Don't ask again' | Jarvis notes, timers, routines and aliases |
| RealTalk, alert and graphics settings, 'Show advanced' | Display language |

To erase the chat history and memories too, do it separately in the control panel's 'Data' tab (chat history) and 'Memory' tab (memories).

## Developer tools tab

The tab that appears at the bottom of the left menu when 'Show advanced' is on. Use it when reporting a problem. At the top it says `This screen is for reporting problems. The records below may contain your conversations, so check them before sharing.`

The 'Performance' (frame rate, memory), 'Character' (the current character, position and scale, and the technical records from loading it) and 'Window & input' cards show live values. Press [Start] in the 'Measurement' card, close the settings window and leave it for 60 seconds, and the idle CPU and frame usage is summarised. Use [Copy results] and the [Copy] button of the 'App log' card to paste the contents and send them. The app log can be filtered by `Details`, `General`, `Warning` and `Error`.

## Help and About tabs

'Help' in the tray menu and the 'Help' tab of the settings window show this document as is. With an internet connection it fetches the latest version; without one it shows the last copy it saved, and failing that, a built-in summary. To read the full manual in your browser, click the 'Manual' link on the 'About' tab.

The 'About' tab has the program name and version, a one-line introduction, links (Manual, GitHub, Get the new version, Contact), the developer credit and the license. The list of libraries used opens with '▸ Libraries used'.

## Where files are stored

| What | Where |
|---|---|
| Settings (`settings.json`) | The program folder. If it is not writable, `AppData\LocalLow` under your user folder |
| Imported characters | `Characters` in the program folder. If it is not writable, `AppData\LocalLow` under your user folder |
| Jarvis memos, timers, routines and aliases | The `Jarvis` folder next to the settings file |
| Screenshots saved by Jarvis | `Screenshots` in your Pictures folder |

Move the whole program folder and the settings and characters come with it. The chat history lives on the server.

## Troubleshooting

| Symptom | Check first |
|---|---|
| No reply | The server status light (red means disconnected), whether the server is running, and whether 'Server status' on the 'Server connection' tab starts with `Connected` |
| Server status says `The access code is wrong` | Whether 'Access code' on the 'Server connection' tab matches the code made under 'Devices' in the server PC's control panel. Fix it and press [Confirm] |
| The server light label says `Server: too many attempts` | Too many tries with a wrong code made the server block for a while. Once the code is fixed, it reconnects by itself after the time shown on the label |
| No sound | Whether 'Mute voice' in the tray menu is off, 'Output device' on the 'Sound & mic' tab, and whether the voice is turned on in the control panel (it starts off) |
| Microphone not picking up | 'Microphone device' on the 'Sound & mic' tab, whether speech recognition is on in the server, strictness |
| Character not visible | The 'Show character' check in the tray menu, 'Bring to center' |
| No tray icon | Restart the program |
| Settings not saved | Whether you pressed [Confirm] at the bottom of the settings window |
| A field you are looking for is missing | Whether 'Show advanced' at the bottom of the left menu is on |

If registering the tray icon fails, the program stays in the taskbar. You can still open the menu by right-clicking the character, but with no tray menu to bring it back you cannot hide the character in that state. Restarting the app usually brings it back.

For more, see [Troubleshooting](../troubleshooting.md) and the [FAQ](../faq.md).
