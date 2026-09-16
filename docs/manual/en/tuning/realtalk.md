# Tuning RealTalk

RealTalk is the character speaking up **first** after looking at your screen. Tuned well it feels like company; tuned badly it is a nuisance.

## What it does

It captures your screen periodically and sends it to the server, which decides whether anything is worth mentioning. If so, the character speaks first. What it saw is also used in later conversation.

Turn it on and off with **RealTalk** in the client's tray menu. The details are in the **Other** tab of the client's settings window. The chat model has to be able to see images, so it needs a model with an mmproj. Every model from the Library qualifies.

![Settings window, Other tab](../images/client/settings-etc.png)

## Talk frequency

The first setting to touch.

| Level | How it feels |
|---|---|
| Quiet | Hardly ever speaks up. Only when what you are doing changes completely |
| Normal | The default. A word when the kind of activity changes, such as from coding to watching a video |
| Active | Greets changes eagerly. If you have been at the same thing for a long time, that becomes a topic too |
| Silent | Never speaks up, but keeps watching |

**`Silent` is not the same as off.** It still watches, so later, when you speak to it, it can use what it saw. "You know what I was working on earlier" works.

If it feels intrusive, try `Quiet` before turning it off entirely.

## Analysis resolution

How sharply it sees your screen.

**Use High or better.** At Low or Medium it cannot read text on screen and says irrelevant things. Once it cannot read text, RealTalk loses more than half its value. Raising the resolution barely increases graphics memory; each look just takes a little longer.

## Send interval

How often it looks. The default is 10 seconds. Shorter means faster reactions, but the graphics card stays that much busier. In API mode it also means more cost.

If the screen has barely changed, the server treats it as the same screen and does not call the model, so a short interval does not always mean cost.

## Capture display

With several monitors, which screen to watch.

The default is **Screen with the character.** If the monitor you picked is disconnected, it watches the character's screen instead.

**Window titles from other monitors are never sent to the server.** If you work on one monitor and keep the other for private things, select the work one.

## Include character/UI

Whether captures include the character and its windows. With this off, the character does not see itself, so remarks like "there is a character next to me" become rarer.

## Look up unfamiliar things

When it reads an unfamiliar name on screen, such as a game or video title, it searches the web once and uses what it finds. It searches at most once per segment, and skips the search when Talk frequency is `Quiet`.

**The search term is the name read off your screen, and it goes to DuckDuckGo.** Common program names such as Chrome, YouTube and Notepad are not searched. Turn it off if screen content leaving your machine bothers you.

## Server-side limits

The server limits RealTalk so it cannot run without pause. There is no screen for these; they work at their defaults.

| Limit | Default |
|---|---|
| After speaking, until the next utterance | 180 seconds |
| Utterances per hour | 8 |
| Same-screen check | A screen that has barely changed does not call the model |

In API mode the [RealTalk cost guard](../server/api-mode.md) is added on top. When a limit is hit **only observation stops.** Chat and Jarvis keep working.

## Turning it off

**RealTalk** in the tray menu stops it immediately. The result of an observation already in flight is discarded, so it will not speak up belatedly after you switch it off.

## Common problems

| Symptom | Where to look |
|---|---|
| Says nothing at all | Is Talk frequency set to `Silent`. Are you inside the 180-second cooldown |
| Misreads what is on screen | Set Analysis resolution to High |
| Speaks too often | Set Talk frequency to `Quiet` and lengthen the Send interval |
| Watches the wrong monitor | Capture display |
| Interrupts mid-conversation | Normal. Observation yields while a conversation is going on, but it may speak up right after an answer ends |
