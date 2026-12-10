# What is OpenMascotAI

A Windows desktop companion. A Live2D or VRM character lives on your desktop and talks with you.

The character is only the face. The thinking happens in a **server you install alongside it** — chat, speech recognition, the voice, emotion analysis, RealTalk (watching the screen and speaking first) and web search all run there. By default it uses **your own graphics card** and nothing else, so your chats stay on your machine (only web search words go out while web search is on).

Prefer to watch first? See the [intro video (4 min)](https://youtu.be/DG2qaYP3C8I) or the [1-minute overview](https://youtu.be/R5Z3D-ttRHI) (Korean with English subtitles).

## What it does

* **Chat** — Type in the box beside the character, or speak into your microphone. Replies come back with matching expressions, motions and voice. You can also clip part of your screen and ask about it.
* **Jarvis** — Ask it to do things on your computer: launch apps, arrange windows, find files, set the volume, timers and alarms, notes, web searches. Anything hard to undo is confirmed with you first.
* **RealTalk** — It watches your screen and speaks up first when something fits the moment. You choose how often it does.
* **Memory** — It remembers what it learns about you as individual facts, and you can write notes yourself.
* **Character swap** — Bring in your own Live2D and VRM models and assign expressions and motions yourself. The character's personality and manner of speech are set on the server.

## It comes in two parts

| Part | What it does | Where you control it |
|---|---|---|
| Character app | The character on your desktop. Artwork, sound, microphone, screen capture | Tray menu and settings window |
| Server | The chat model plus voice, speech recognition, emotion analysis and web search. Stores conversations and memory | Control panel |

You need both. Set up the server first, then run the character. The server can live on another computer with a better graphics card.

## Finding your way around this manual

| You want to | Look here |
|---|---|
| Install for the first time | [Installing the server](getting-started/install-server.md) → [Installing the character app](getting-started/install-client.md) → [First run](getting-started/first-run.md) |
| Everything in the character app | [Character app manual](client/guide.md) |
| What you can ask Jarvis to do | [Jarvis command reference](client/jarvis.md) |
| A particular control panel tab | The page of the same name under 'Control panel' in the contents. Start with [Home](server/monitoring.md) |
| Running out of memory | [Fitting into VRAM](tuning/vram.md) · [Running on low-spec hardware](tuning/low-spec.md) |
| What leaves your machine | [Privacy and network](privacy.md) |
| Something is not working | [Troubleshooting](troubleshooting.md) · [FAQ](faq.md) |

If your graphics card does not have enough memory, you can supply an API key for an external AI service (OpenAI, Anthropic, Gemini and others) instead. Your conversations are then sent to that service and billed by usage. See [Chat model - external service](server/api-mode.md).
