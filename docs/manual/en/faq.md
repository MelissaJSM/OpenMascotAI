# Frequently asked questions

## Before you start

**Do I need a graphics card?**
For local mode, yes. Any card that supports Vulkan will do regardless of maker, and from 8GB of memory the smallest model runs comfortably. Without a card you can borrow an external service through [API mode](server/api-mode.md).

**Does it have to be NVIDIA?**
No. AMD and Intel cards run on Vulkan. NVIDIA is just a little faster if you download CUDA.

**Does it work without the internet?**
You only need it to install. Once the engine and models are downloaded, chat, voice and RealTalk all work offline. Only web search and updates do not.

**What about Mac or Linux?**
The client is Windows only. The server runs on Linux too, but the control panel is built for Windows, and this manual assumes Windows.

**Can the server and client be on different computers?**
Yes. Put the server on the computer with the good graphics card and enter that computer's IP in the **Server** tab of the client settings window. They must be on the same network, and ports 3545 and 3546 must be open in the firewall.

## Conversation

**Where do my conversations go?**
In local mode, nowhere. See [Privacy and network](privacy.md) for the details.

**Can I chat in English?**
Write the character concept and speaking style in English and set the TTS language to `en`. The built-in voice is Japanese, so adding an English reference voice sounds more natural.

**Answers are too slow.**
The first answer is late because the model is loading. If it stays slow after that, check whether Estimated VRAM is close to capacity. Once memory saturates, things slow down sharply. See [Fitting into VRAM](tuning/vram.md).

**The character keeps talking like a secretary.**
Write that habit into **Taboos** in the Character tab and generate the concept again. Also check that LoRA in the LLM tab is not `(None)`.

**The character suddenly brings up something else mid-conversation.**
With RealTalk on, it looks at your screen and speaks up. Turn it off in the tray menu or lower the [Talk frequency](tuning/realtalk.md).

## Character

**I want to use my own character.**
Add a `.model3.json` file for Live2D or a `.vrm` file for VRM with **Import** in the settings window's **Character** tab. Expressions and motions are assigned in **Edit mapping**. See the [client manual](client/guide.md) for the details.

**Does a Live2D model without motions work?**
Yes. On import it builds a set of idle, touch and emotion motions for you. In the mapping window they are the ones tagged `Auto-generated`.

**Where do I change the character's name and personality?**
The [Character tab](server/character.md) of the control panel. The client's Character tab only deals with looks.

## Voice

**There is no voice.**
TTS is off on a fresh install. In the TTS/Filter/RAG tab, switch it to **GPU mode** and press Apply settings.

**Can the character speak in my voice?**
Put a 3 to 10 second `.wav` and its transcript into **Reference voice per emotion** in the TTS/Filter/RAG tab and it imitates that voice.

**The character reacts to my family's voices too.**
Use **Enroll my voice** in the **Voice** tab of the client settings window. It then reacts only to the enrolled voice.

## Jarvis and RealTalk

**Jarvis does not do what I ask.**
Check, in order: is Jarvis Mode on in the tray menu, is that category of tool enabled in the settings window's **Jarvis** tab, and is the LLM context 16k or more. The [Jarvis command reference](client/jarvis.md) lists what it can do.

**Could Jarvis do something dangerous on its own?**
Shutdown and restart, overwriting files, keyboard input and the like show a confirmation window before running. Running shell commands is off by default.

**Does RealTalk store my screen?**
No. The model looks and the image is discarded. Only what it said about the screen stays in the conversation history.

## Data

**I am changing computers and want to take my conversations along.**
Use **Export DB** in the DB tab to get a single file, then **Import** it in the DB tab on the new computer. API keys have to be entered again.

**I changed a setting I should not have.**
**Reset server settings** in the DB tab returns the server to its fresh state, and the **Reset** tab of the client settings window does the same for the client. Neither touches the conversation history.

**I forgot my password.**
Resetting the settings in the **Reset** tab of the client settings window erases the password too. Conversations are on the server and remain.

## Updates

**Will updating wipe my settings?**
No. A server update leaves `data/`, `Models/` and `Lib/` alone, and a client update keeps your settings.

**I updated only the server and the client is acting up.**
The two are meant to run at matching versions. Update the client too, from the **Update** tab of the client settings window.
