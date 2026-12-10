# Frequently asked questions

## Before you start

**Do I need a graphics card?**
To run conversations on this computer, yes. Any card that supports Vulkan will do regardless of maker, and from 8GB of memory the smallest model runs comfortably. Without a card you can borrow an [external service](server/api-mode.md).

**Does it have to be NVIDIA?**
No. AMD and Intel cards run on Vulkan. NVIDIA is just a little faster if you download the 'Chat engine (NVIDIA only, optional)' on the Downloads tab.

**Does it work without the internet?**
You only need it to install. Once the engine and models are downloaded, chat, voice and RealTalk all work offline. Only web search and updates do not.

**What about Mac or Linux?**
**Windows 10 or 11 is recommended.** The character app is Windows only. The server is built to run on Ubuntu too, but this is untested. On Ubuntu there is no NVIDIA-only chat engine (CUDA) and no start-at-sign-in, and you install `ffmpeg`, `build-essential` and `python3-dev` yourself (`sudo apt install ffmpeg build-essential python3-dev`). The control panel is built for Windows, and this manual assumes Windows. Mac is not supported.

**Can the server and the character app be on different computers?**
Yes. Put the server on the computer with the good graphics card, turn on 'Allow other devices' on the **Devices** tab of its control panel and press [Apply settings] (a running server restarts), then enter the address shown under 'Address to enter in the character app' on that tab in 'Server address' on the 'Server connection' tab of the character app's settings window and press [Confirm]. They must be on the same network, and ports 3545 and 3546 must be open in the firewall ([Opening the firewall](firewall.md)). Set an **access code** on the server and only devices that know it can connect ([Devices](server/devices.md)).

## Conversation

**Where do my conversations go?**
When conversations run on this computer, your chats stay on it (only web search words go out while web search is on). With an external service they go to that service. See [Privacy and network](privacy.md) for the details.

**Can I chat in English?**
In text, yes. Write the character concept and speaking style in English and set 'Voice language' on the control panel's Voice & listening tab to English. The built-in voice is Japanese, so adding a voice file spoken in English sounds more natural. **Voice input understands Korean only**, though. Other languages spoken into the microphone are ignored, so type when you chat in English.

**Answers are too slow.**
The first answer is late because the model is loading. If it stays slow after that, check whether the graphics memory estimate on the Chat model tab says `may not be enough` or worse. Once memory saturates, things slow down sharply. See [Fitting into VRAM](tuning/vram.md).

**The character keeps talking like a secretary.**
Write that habit into 'Things to avoid' on the Character tab, create the concept again with [Create concept] and press [Apply settings]. Also check that the character style (LoRA) on the Chat model tab is not `None (original style)`.

**I want to change the subject and start over.**
Use 'New conversation' in the tray menu or the character's right-click menu, or [+ New chat] on the left of the chat history window. The current conversation stays in the list and a new one opens; memories stay as they are. To go back to an earlier conversation, click it in the list on the left of the chat history window ([Memory](server/memory.md)).

**The character suddenly brings up something else mid-conversation.**
With RealTalk on, it looks at your screen and speaks up. Turn it off in the tray menu or lower the [Talk frequency](tuning/realtalk.md). For a short break use 'Pause talking first for 30 min' or 'Pause talking first for 1 hour' in the tray; for set hours or programs, use 'Do not disturb' on the 'General' tab of the settings window.

## Character

**I want to use my own character.**
Add a `.model3.json` file for Live2D or a `.vrm` file for VRM with [Import character] on the 'Character' tab of the settings window. Expressions and motions are chosen in [Expressions & motions]. See the [character app manual](client/guide.md) for the details.

**Does a Live2D model without motions work?**
Yes. Press [Create expressions/motions] in the expressions & motions window and it makes expressions and idle, touch and reaction motions that fit the character, adding them to the lists as 'Auto-generated'.

**Where do I change the character's name and personality?**
The [Character tab](server/character.md) of the control panel. The 'Character' tab of the character app's settings window only deals with looks.

## Voice

**There is no voice.**
The voice is off on a fresh install. On the control panel's Voice & listening tab, set 'Use voice' to `Yes` and press [Apply settings].

**Can the character speak in my voice?**
Put a 3 to 10 second wav file and what is said in it under '▸ Change the character's voice' on the control panel's Voice & listening tab, and it imitates that voice.

**I want to turn just the voice off for a while.**
Turn on 'Mute voice' in the tray menu and replies come as text and expressions only. The control panel's voice setting is left as it is.

**The character reacts to my family's voices too.**
Press [Enroll] in the 'Respond to my voice only' card on the 'Sound & mic' tab of the character app's settings window to enroll your voice. It then reacts only to the enrolled voice.

## Jarvis and RealTalk

**Jarvis does not do what I ask.**
Check, in order: is Jarvis Mode on in the tray menu, is that category of tool enabled under 'Allowed tools' on the 'Jarvis' tab of the settings window (with 'Show advanced' on), and is there no Jarvis warning under the Context field on the 'Performance & memory' card of the control panel's Chat model tab (shown with 'Show advanced' on). The [Jarvis command reference](client/jarvis.md) lists what it can do.

**Could Jarvis do something dangerous on its own?**
Shutdown and restart, overwriting files, keyboard input and the like show a confirmation window before running. Running shell commands is off by default.

**The character talks about every single alert.**
Turn on 'Show advanced' and, in the 'Read alerts aloud' card on the 'General' tab of the settings window, set which apps to hear and which to ignore, and a minimum gap between alerts from the same app. Alerts that arrive while the character is replying are collected and reported together once it is free (on at first).

**Does RealTalk store my screen?**
No. It is kept briefly in a temporary folder on the server and deleted once the model has looked. Only what it said about the screen stays in the conversation history.

**Can another program make the character speak?**
Yes. When a program on this computer sends the server a notification, the character reacts in a sentence or two. How to send one is in [Devices](server/devices.md#making-the-character-speak-from-another-program).

## Data

**I am changing computers and want to take my conversations along.**
Use [Create a backup file now] on the control panel's Data tab to get a single file, then load it with [Restore from backup] on the Data tab of the new computer. API keys and the access code have to be entered again. To keep your conversations as readable text, use 'Export conversation' on the same tab.

**I changed a setting I should not have.**
[Reset server settings] on the control panel's Data tab returns the server to its fresh state, and 'Reset settings' at the bottom of the 'General' tab of the character app's settings window does the same for the character app. Neither touches the conversation history. On the server side, with automatic backup on, the state just before the reset is kept in `data/backups`.

**I forgot my password.**
If you never changed it, it is `3545`. If you forgot it, press [Forgot your password?] then [Reset] on the lock screen; the character app settings go back to their initial state, the lock is removed and the password returns to `3545`. Conversations are on the server and remain ([Troubleshooting](troubleshooting.md)).

**The text in the settings window is too small.**
Raise 'Window size' on the 'General' tab of the settings window to 125% or 150% and press [Confirm]. The settings, chat history and expressions & motions windows and the right-click menus get larger: an open chat history or expressions & motions window grows in place, and the settings window and menus from the next time they open. The character and speech bubbles keep their size.

**I want to change the shortcuts.**
Set the keys for screen capture, region capture, microphone, stop speaking and opening the input box on the 'Shortcuts' card on the 'General' tab of the settings window. At first Pause is region capture and Shift+Pause is screen capture.

## Updates

**Will updating wipe my settings?**
No. A server update leaves `data/`, `Models/` and `Lib/` alone, and a character app update keeps your settings.

**I updated only the server and the character app is acting up.**
The two are meant to run at matching versions. Update the character app too, from the 'Update' tab of its settings window.
