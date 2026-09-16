# Jarvis command reference

With Jarvis Mode on, the character operates your computer for you. This page lists **what you can ask for** and **how to phrase it so it understands**. For turning it on and off and its settings, see the [Client manual](guide.md).

## How to phrase requests

There are no fixed commands. Speak the way you normally would and the character picks the right tool. A few habits cut down on failures.

- **Name the target.** "Close the Chrome window" works better than "Close the window". If you do not know the name, ask "What windows are open?" first.
- **One or two things at a time.** One request can chain up to 4 actions by default. "Open Notepad, set the volume to 30 and start a ten minute timer" is fine.
- **Being asked back is normal.** Risky actions bring up a confirmation. Answer "yes" or "no".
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
| "Read me this text file" | Reads a text file (first 4000 characters) |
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
| "What is the weather today?" | Answers from a web search. The server searches DuckDuckGo |
| "Work mail is mail.example.com, remember that" | Registers a personal alias (confirmed). "Open work mail" works from then on |

You can also edit aliases by hand with **Custom aliases > Edit file** in the Jarvis tab of the settings window.

## Sound and media

| Say this | What it does |
|---|---|
| "Volume 30" / "Mute" | Master volume and mute |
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
| "Lock the computer" / "Sleep" / "Shut down" / "Restart" / "Log out" | Power actions. Always confirmed |
| "Cancel the shutdown" | Cancels a scheduled shutdown or restart |
| "How is the computer doing?" | A summary of CPU, memory, graphics card, disk and battery |
| "How much battery is left?" | Remaining charge and estimated time |
| "Empty the Recycle Bin" | Empties it (confirmed) |
| "Switch to dark mode" | Switches the Windows theme |
| "Use this picture as the wallpaper" | Sets the desktop background |
| "Open Bluetooth settings" | Opens a particular page of Windows Settings |
| "Screen brightness 50" | Brightness (laptops and supported monitors) |
| "Turn off the screen" | Turns the screen off. Moving the mouse wakes it |
| "Turn on night light" | Night light |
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

There is no OCR yet for pulling text off the screen verbatim. It looks at the screen and describes it instead.

## Timers and reminders

| Say this | What it does |
|---|---|
| "Ten minute timer" | A countdown. The character tells you when it ends |
| "Alarm at 7 tomorrow" / "Alarm every weekday at 8am" | Alarms. Repeat daily, on weekdays or weekly |
| "Remind me to go to the hospital on March 5th at 2pm" | A reminder. It survives closing and reopening the program |
| "Start a pomodoro" | Four rounds of 25 minutes of focus and 5 of rest. You can set the lengths |
| "What timers are running?" / "Cancel the alarm" | List and cancel |
| "Show a notification in 5 minutes" | A Windows notification |
| "What time is it?" | The current date, time and weekday |

## Memos and to-dos

| Say this | What it does |
|---|---|
| "Make a note: buy milk" | Saves a memo |
| "What memos do I have?" / "Find memos about milk" | Lists and searches memos |
| "Delete that memo" | Deletes a memo (confirmed). It is moved to a trash folder |
| "Add the report to my to-do list" | Adds a to-do |
| "What is left on my to-do list?" / "The report is done" | Lists and marks done |
| "What is on the clipboard?" / "Copy this to the clipboard" | Reads and writes the clipboard |
| "Show me what I copied earlier" | Recent clipboard history (Win+V) |

Memos and to-dos are stored as files on the client, separately from the server's memory. For the facts the character picks up from conversation on its own, see the [Memory](../server/memory.md) page.

## The character itself

| Say this | What it does |
|---|---|
| "Open the settings window" / "Open the log" | Opens a window |
| "Hide" / "Come out" | Hides or shows the character |
| "Go to the bottom right" | Moves the character |
| "Switch the character to Lucia" | Swaps the character (confirmed) |
| "Turn on RealTalk" / "Turn off Thinking mode" | Switches a mode (confirmed) |
| "How are you doing?" | RealTalk, Thinking mode, TTS and server connection status |
| "Quit" / "Restart yourself" | Quits or restarts the program. Always confirmed |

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

**Routines.** Things you often ask for together can be saved under a name. Say "Save what you just did as my work mode" and the actions you just took become one set; from then on "Run work mode" does them all at once. "What routines do I have?" and "Delete work mode" also work. A routine holds up to 10 steps. Saving and deleting are confirmed.

## Things that ask for confirmation

Anything hard to undo brings up a confirmation before it runs. You can turn these off by kind under **Ask again** in the **Jarvis** tab of the settings window.

![Jarvis confirmation window](../images/client/jarvis-confirm.png)

| Kind | What it covers |
|---|---|
| Power and network | Shut down, restart, sleep, lock, log out, turning off Wi-Fi |
| Recycle Bin | Sending to the Recycle Bin, emptying it, deleting memos |
| Force-closing | Force-quitting a process |
| Overwriting files | Writing, copying, moving or zipping over a file that already exists |
| Keyboard input assist | Typing and pressing shortcuts for you |
| Changing character or mode | Swapping the character, switching RealTalk or Thinking mode |

The two below **always** ask, regardless of that setting.

- Running PowerShell or Command Prompt (the shell tool itself is off by default)
- Quitting or restarting the character program

Pressing **Yes, don't ask again** in the confirmation stops it asking next time for that target only (the same app, the same path, the same script). The remembered list can be cleared under **Remembered permissions** in the Jarvis tab.

## Shell commands

Turn on **Shell** in the Jarvis tab of the settings window and requests like "Count the files in this folder with PowerShell" run as a script. The full script is shown in the confirmation before it runs, and up to 2000 characters of output come back. Read what it is about to run before you approve it. It is off by default precisely because it is that powerful.

## When it does not work

| Symptom | Look here |
|---|---|
| It only replies and does nothing | Is Jarvis Mode on in the tray menu. Is the server context 16k or more |
| Only one kind of thing fails | Is that group turned on under **Allowed tools** in the Jarvis tab |
| The confirmation appears and vanishes | You must answer within the timeout (30 seconds by default). Raise it in the Jarvis tab |
| It cannot find an app | Use the name from the Start menu, or register the path as an alias |
| It cannot find a file | Is **File index** on in the Jarvis tab. For another drive, **All fixed drives** |
| It does noticeably worse in API mode | A small model with weak tool calling. Move up one model size |
