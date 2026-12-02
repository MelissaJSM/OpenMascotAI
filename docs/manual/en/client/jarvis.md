# Jarvis command reference

With Jarvis Mode on, the character operates your computer for you. This page lists **what you can ask for** and **how to phrase it so it understands**. For turning it on and off and its settings, see the [Character app manual](guide.md).

## How to phrase requests

There are no fixed commands. Speak the way you normally would and the character picks the right tool. A few habits cut down on failures.

- **Name the target.** "Close the Chrome window" works better than "Close the window". If you do not know the name, ask "What windows are open?" first.
- **One or two things at a time.** One request can chain up to 4 actions by default (with 'Show advanced' on, choose 1, 2, 4, 6 or 8 with 'Tasks per request' in the 'Limits' card of the Jarvis tab). "Open Notepad, set the volume to 30 and start a ten minute timer" is fine.
- **Being asked back is normal.** Risky actions bring up a confirmation. Press a button, or answer "yes" or "no" by typing or speaking. A "yes" counts only when it is short and clear; mixed with hesitation, as in "yes, but wait", it counts as a no.
- **It reports back.** It tells you what it did and what it could not, so listen to the end.

You do not need to say the character's name. With Jarvis Mode on, everything you say is read both as a request and as conversation. Plain chat still works.

## Apps and windows

| Say this | What it does |
|---|---|
| "Open Notepad" / "Launch KakaoTalk" | Launches an app by its Start menu name or an alias |
| "Close Chrome" | Closes an app normally. Add "force" for a force-quit (confirmed) |
| "Restart Excel" | Closes and relaunches it |
| "What is hogging the CPU?" | Top processes by CPU and memory |
| "What windows are open?" | Titles and programs of visible windows |
| "Bring Chrome to the front" | Brings that window forward |
| "Snap this window to the left" / "Maximise" / "Minimise" | Arranges windows. Left or right half, centre, maximise, minimise, restore |
| "Put these two windows side by side" | Lays out several windows in halves or three columns |
| "Keep this window on top" | Pins or unpins a window as always on top |
| "Show the desktop" | Minimises every window |
| "Close the YouTube tab" | Closes just the browser tab whose title matches |

## Files and folders

| Say this | What it does |
|---|---|
| "Find the report on my desktop" | Finds files by name. Faster with the file index turned on |
| "Find files in this folder containing 'budget'" | Searches file contents |
| "Open the Downloads folder" | Opens a folder or file with its default app |
| "Open this file in Notepad" | Opens it with a particular app |
| "What is in here?" | Lists a folder |
| "How big is this file?" | Size, date and type |
| "Read me this text file" | Reads a text file (up to the first 2000 characters) |
| "Show me this photo" / "Read this PDF" | Shows a picture file (jpg, jpeg, png, up to 20MB) to the character, or reads the text of a PDF or DOCX document. Pictures are uploaded without a confirmation; files in network locations and files that are pictures in name only are not shown. Documents are read only when the server is on the same computer |
| "Write this down in memo.txt" | Writes or appends to a file. Overwriting is confirmed |
| "Make a new folder" / "Rename" / "Copy" / "Move" | Creates folders, renames, copies, moves |
| "Delete this" | Sends it to the Recycle Bin (confirmed). It never deletes permanently |
| "Zip this folder" / "Unzip it" | Compresses and extracts |
| "What files did I use recently?" | Recently used files |

If you do not give a path, it looks in the usual places first: Desktop, Documents, Downloads. If you have the exact path, just say it.

## Web

| Say this | What it does |
|---|---|
| "Open YouTube" / "Open GitHub" | Opens a site by a known alias. YouTube, Netflix, Gmail, GitHub, Naver and more |
| "Open example.com" | Opens an address |
| "Search Google for Python" | Opens a search results page. Google, Naver, YouTube, Bing, DuckDuckGo |
| "What is the address of this page?" | The active browser's URL and title |
| "Summarise this page" | Reads the page body and summarises it. The server fetches the body |
| "What is the weather today?" | Answers from a web search. The server searches several engines (ddgs) |
| "Work mail is mail.example.com, remember that" | Registers a custom alias (confirmed). "Open work mail" works from then on |

You can also edit aliases by hand with [Edit file] in the 'Custom aliases' card of the Jarvis tab ('Show advanced').

## Sound and media

| Say this | What it does |
|---|---|
| "Volume 30" / "Mute" | Master volume and mute (speaker output) |
| "Mute the microphone" / "Turn the microphone on" | Mutes or unmutes the microphone (the default recording device). While it is muted you cannot talk to the character by voice, so type to unmute it or say "undo" in text |
| "What is the volume?" | The current volume |
| "Turn down just Chrome" | Per-app volume |
| "Switch the sound to my headset" | Changes the default output device. Without a device name it shows the list |
| "Pause" / "Next track" | Media keys |
| "What is playing right now?" | The current track and app |
| "Play this video" | Plays a media file with its default app |
| "Turn on the camera" / "Open the volume mixer" | Opens the Camera app or the volume mixer |

## System and display

| Say this | What it does |
|---|---|
| "Lock the computer" / "Sleep" / "Shut down" / "Restart" / "Log out" | Power actions (confirmed) |
| "Shut down the computer in two hours" | A scheduled shutdown or restart (up to 24 hours ahead). The confirmation shows when, for example `Shut down the computer in 2 hr?` |
| "Cancel the shutdown" | Cancels a scheduled shutdown or restart |
| "How is the computer doing?" | A summary of CPU, memory, graphics card, disk and battery |
| "How much battery is left?" | Remaining charge and estimated time |
| "Empty the Recycle Bin" | Empties it (confirmed) |
| "Switch to dark mode" | Switches the Windows theme |
| "Use this picture as the wallpaper" | Sets the desktop background |
| "Open Bluetooth settings" | Opens a particular page of Windows Settings |
| "Screen brightness 50" | Brightness (laptops and supported monitors) |
| "Turn off the screen" | Turns the screen off. Moving the mouse wakes it |
| "Open night light settings" | Opens the night light page of Windows Settings. You flip the switch yourself |
| "How many monitors do I have?" | Monitor list and resolutions |

## Network

| Say this | What it does |
|---|---|
| "Is the internet working?" / "Which Wi-Fi am I on?" | Connection type, name, IP and whether the internet is reachable |
| "Turn off Wi-Fi" | Wi-Fi on or off (confirmed) |
| "Turn on Bluetooth" | Opens the Bluetooth settings page. It does not toggle it directly |
| "Ping Google" | Four pings |
| "Test my internet speed" | Opens a speed test site |

## Looking at the screen

| Say this | What it does |
|---|---|
| "What is on my screen right now?" | Takes a screenshot and describes it. You can name "the second monitor" or a window |
| "Save a screenshot" | Saves to `Screenshots` in your Pictures folder |

There is no OCR for pulling text off the screen verbatim. It looks at the screen and describes it instead.

## Timers and reminders

| Say this | What it does |
|---|---|
| "Ten minute timer" | A countdown. The character tells you when it ends |
| "Alarm at 7 tomorrow" / "Alarm every weekday at 8am" / "Alarm at 7 on Mondays, Wednesdays and Fridays" | Alarms. Repeat daily, on weekdays, on weekends, weekly, or on the days you pick |
| "Remind me to stretch every 30 minutes" | A timer that repeats at the same interval (one minute or longer). Say "cancel stretch" to stop it |
| "Remind me to go to the hospital on March 5th at 2pm" | A reminder. It survives closing and reopening the program |
| "Start a pomodoro" | Four rounds of 25 minutes of focus and 5 of rest. You can set the lengths |
| "What timers are running?" / "Cancel the alarm" | List and cancel |
| "Show a notification in 5 minutes" | A Windows notification |
| "What time is it?" | The current date, time and weekday |
| "What is 1234 times 5678?" / "How many days until Christmas?" / "What date is 100 days from now?" | Calculations. The server works out arithmetic, percentages, the days between dates and the date some days ahead, then answers |
| "Set an alarm for 7 tomorrow and run work mode when it rings" | Attaches a saved routine to an alarm or reminder and runs it when it goes off |

**A routine with a step that asks for confirmation is not scheduled.** A scheduled routine may run while nobody is there. When it refuses, it tells you why. The exact conditions are in the Jarvis tools section of [LLM - local model](../server/llm.md).

When the alarm goes off, the routine does not run if a step now needs confirmation (the settings changed after it was scheduled), the routine was deleted, or Jarvis mode is off; a speech bubble tells you instead. It also tells you when the routine ran but no step succeeded. The alarm itself still goes off. An alarm or reminder with a routine shows it at the end of its line under **Reminders & notes** in the Jarvis tab, as in `Routine 'work mode'`.

## Memos and to-dos

| Say this | What it does |
|---|---|
| "Make a note: buy milk" | Saves a memo |
| "What memos do I have?" / "Find memos about milk" | Lists and searches memos |
| "Delete that memo" | Deletes a memo (confirmed). It is moved to a trash folder |
| "Add the report to my to-do list" | Adds a to-do |
| "What is left on my to-do list?" / "The report is done" | Lists and marks done |
| "What is on the clipboard?" / "Copy this to the clipboard" | Reads and writes the clipboard |

It cannot see the clipboard history (Win+V); it reads only what is on the clipboard now.

Memos and to-dos are stored as files by the character app, separately from the server's memory. Under 'Reminders & notes' on the Jarvis tab of the settings window you can also see timers, alarms, reminders, to-dos, memos and routines and delete them one by one. For the facts the character picks up from conversation on its own, see the [Memory](../server/memory.md) page.

## Memory

| Say this | What it does |
|---|---|
| "My birthday is March 2nd, remember that" | Writes it into the server's memory list |
| "Forget that birthday" | Deletes the matching memory. If several match or it is unclear, it asks back instead of deleting |

If it read a web search, a web page, a document or picture file, file contents, the clipboard, the screen or the browser address earlier in the same reply, it does not follow "remember that" and asks you to say it again. Memories you added or edited yourself cannot be deleted by voice; delete them in the control panel's Memory tab. The rules are in [Memory](../server/memory.md). To stop memories being changed by voice, turn off 'Memory - remember or forget things when you ask' under 'Allowed tools' on the Jarvis tab ('Show advanced').

## The character itself

| Say this | What it does |
|---|---|
| "Open the settings window" / "Open the chat history" / "Open the General tab" | Opens that window, or that tab of the settings window. The 'Developer tools' tab opens only while 'Show advanced' is on |
| "Hide" / "Come out" | Hides or shows the character |
| "Go to the bottom right" / "Go to the middle" | Moves to a corner of the screen, the middle of an edge ("go left") or the centre |
| "Switch the character to Hiyori" | Swaps the character (confirmed). If the switch fails, a notification says `Couldn't switch to 'Hiyori'. Check the Character tab in Settings.` |
| "Turn on RealTalk" / "Turn off Thinking mode" | Switches a mode (confirmed) |
| "How are you doing?" | RealTalk, Thinking mode, voice (TTS), character and server connection status |
| "Quit" / "Restart yourself" | Quits or restarts the character app (confirmed) |

## Undo and routines

**Undo what it just did.** Say "Undo what you just did" and the last action is reversed. Several steps work too, as in "Undo three". "What can you undo?" shows the list.

These are the things it can undo.

| Kind | How it is undone |
|---|---|
| Writing, copying, moving, renaming and zipping files | What was created goes to the Recycle Bin, what was moved goes back |
| Moving to the Recycle Bin | Restored from the Recycle Bin |
| Volume, mute, output device, theme, wallpaper | Back to the previous value |
| Screen brightness | Back to the previous value |

The undo history is cleared when the program closes. Launching and closing apps, window actions and power actions are not undone.

**Routines.** Things you often ask for together can be saved under a name. Say "Save what you just did as my work mode" and the actions you just took become one set; from then on "Run work mode" does them all at once. "What routines do I have?" and "Delete work mode" also work. A routine holds up to 10 steps. Saving and deleting always ask, whatever the **Ask again** settings (except targets remembered with **Yes, don't ask again**).

## Things that ask for confirmation

Anything hard to undo brings up a confirmation before it runs. Turn them off with 'Ask again (safety levels)' on the 'Jarvis' tab of the settings window; with 'Show advanced' on you can turn them off by kind.

![Jarvis confirmation window](../images/client/jarvis-confirm.png)

| Kind | What it covers |
|---|---|
| Power and network | Shut down, restart, sleep, lock, log out, turning Wi-Fi on or off |
| Recycle Bin | Sending to the Recycle Bin, emptying it, deleting memos |
| Force-closing | Force-quitting a process |
| Overwriting files | Writing, copying, moving or zipping over a file that already exists |
| Keyboard input assist | Typing and pressing shortcuts for you |
| Changing character or mode | Swapping the character, switching RealTalk or Thinking mode |

The two below ask even when 'Ask again' is off. They are on at first and can only be turned off with their own switches under 'Set separately from the above' on the Jarvis tab ('Show advanced').

- **PowerShell, commands, writing .exe files (incl. protected)** — besides running the shell (the shell tool itself is off by default), this covers launching apps with arguments, opening files that are not documents or media, creating or renaming executable or script files, and writing to the Startup or app data folders
- **Quitting/restarting the app** — quitting or restarting the character app

Registering a custom alias and saving or deleting a routine always ask, whatever the settings above. Only targets remembered with **Yes, don't ask again** are not asked again.

The confirmation describes the action in plain words and has [Yes], [No] and [Yes, don't ask again] buttons. Esc means No. [Yes, don't ask again] stops it asking next time for that target only (the same app, the same path, the same script); as the line under the button says, it remembers only this action. The button does not appear for power actions, turning Wi-Fi on or off, force-quitting, or quitting and restarting the character app. Turn on 'Show advanced' and clear the remembered list with [Clear all] under "Allowed with 'Don't ask again'" on the Jarvis tab (it asks with a confirmation card). In the same advanced view, 'Confirmation method' can hide the button altogether; hidden, remembered permissions are not used either.

For risky actions such as PowerShell, power and force-quitting, a spoken "yes" is accepted only if you enrolled your voice on the 'Sound & mic' tab. Without enrollment `Please answer this with a button or by typing` appears, so press a button or type the answer.

If the server is on another computer, it asks once whether that device may operate this PC. If you turn Jarvis on in the settings window's Jarvis tab, it asks then; if you turned it on from the tray menu, or restarted the program with it left on, it asks the first time that server tries to use a tool. The permission lasts until the program closes.

## Shell commands

Turn on 'Shell' under 'Allowed tools' on the Jarvis tab of the settings window ('Show advanced') and requests like "Count the files in this folder with PowerShell" run as a script. The full script is shown in the confirmation before it runs (unless you turned the PowerShell confirmation above off), and up to 2000 characters of output come back. Read what it is about to run before you approve it. It is off by default precisely because it is that powerful.

## When it does not work

| Symptom | Look here |
|---|---|
| It only replies and does nothing | Is Jarvis Mode on in the tray menu. Is there no Jarvis warning under the Context field in 'Performance & memory' on the control panel's Chat model tab ('Show advanced') |
| It does only part of a request | The number of tool calls per request (4 by default) ran out. Split the request, or raise it under 'Limits' on the Jarvis tab ('Show advanced') |
| Saying "yes" to a risky action does nothing | Without an enrolled voice, such actions can only be answered with a button or by typing |
| Only one kind of thing fails | Is that group turned on under 'Allowed tools' on the Jarvis tab ('Show advanced') |
| The confirmation appears and vanishes | You must answer within the timeout (30 seconds by default). Raise 'Confirmation timeout' under 'Confirmation method' on the Jarvis tab ('Show advanced') |
| It cannot find an app | Use the name from the Start menu, or register the path as an alias |
| It cannot find a file | Is the file index on in the 'File index' card of the Jarvis tab ('Show advanced'). For another drive, 'All fixed drives' |
| It does noticeably worse with an external service | A small model with weak tool calling. Move up one model size on the Chat model tab |
