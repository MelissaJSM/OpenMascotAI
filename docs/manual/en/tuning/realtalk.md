# Tuning RealTalk

RealTalk is the character speaking up **first** after looking at your screen. Tuned well it feels like company; tuned badly it is a nuisance.

## What it does

It captures your screen periodically and sends it to the server, which decides whether anything is worth mentioning. If so, the character speaks first. What it saw is also used in later conversation.

Turn it on and off with 'RealTalk' in the character app's tray menu. The details are in the 'RealTalk' card on the 'General' tab of the character app's settings window. The basic view has only 'Talk frequency'; the rest appears with 'Show advanced' on. The chat model has to be able to see images, so it needs a model with an mmproj. Every model from the control panel's Downloads tab qualifies.

![Settings window, General tab](../images/client/settings-etc.png)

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

## Screen reading resolution

How sharply it sees your screen (`Low` / `Normal` / `High` / `Highest`).

**Use `High` or better.** At `Low` or `Normal` it cannot read text on screen and says irrelevant things. Once it cannot read text, RealTalk loses more than half its value. Raising the resolution barely increases graphics memory; each look just takes a little longer.

## Screen check interval

How often it looks. The default is 10 seconds. Shorter means faster reactions, but the graphics card stays that much busier. With an external service it also means more cost.

If the screen has barely changed, the server treats it as the same screen and does not call the model, so a short interval does not always mean cost.

## Screen to watch

With several monitors, which screen to watch.

The default is **Screen with the character.** If the monitor you picked is disconnected, it watches the character's screen instead.

**Window titles from other monitors are never sent to the server.** If you work on one monitor and keep the other for private things, select the work one.

## Include the character and windows in captures

Whether captures include the character and its windows. With this off, the character does not see itself, so remarks like "there is a character next to me" become rarer.

## Look up unfamiliar things

When it reads an unfamiliar name on screen, such as a game or video title, it searches the web once and uses what it finds. It searches at most once per segment. This does not depend on Talk frequency, so it still searches at `Quiet` and `Silent`. It does not search when it is unsure of the name it read.

**The search term is the name read off your screen, and it goes to the same search engines as web search.** On a game, video or coding screen, one Korean word (`게임`, `영상` or `프로그래밍`, meaning game, video or programming) is added after the name. The search library (ddgs) picks two of Brave, DuckDuckGo, Google, Mojeek, Startpage and Yahoo at random each time and asks them first, and if the results fall short, asks the remaining ones. It does not ask Wikipedia or Grokipedia separately. Common program names such as Chrome, YouTube and Notepad are not searched. Turn it off if screen content leaving your machine bothers you.

## Server-side limits

The server limits RealTalk so it cannot run without pause. There is no screen for these; they work at their defaults.

| Limit | Default behaviour |
|---|---|
| Same-screen check | A screen that has barely changed is not sent to the model. Switching to another program is looked at right away |
| Windows that keep changing | Once the same window comes through changed three times in a row (a video, a game), that window is looked at only once every 120 seconds |
| Whether to speak | There is no fixed count; the character decides each time. It stays quiet at the `Silent` level or when it could not read the screen |

The "180 seconds after speaking" and "8 per hour" limits from earlier versions of this manual are no longer used.

With an external service the [RealTalk cost guard](../server/api-mode.md#realtalk-cost-guard) is added on top. When a limit is hit **only RealTalk stops.** Chat and Jarvis keep working.

## Do not disturb

You can keep RealTalk from capturing or sending your screen during set hours or while particular programs are in front. Set it on the 'Do not disturb' card on the 'General' tab of the settings window; for a short break, use 'Pause talking first for 30 min' or 'Pause talking first for 1 hour' in the tray. Speaking about alerts pauses too, while your own messages, the first greeting of the day, Jarvis timers and alarms, and messages sent by other programs (`POST /notify`) carry on. The [Character app manual](../client/guide.md) has the details.

## Turning it off

'RealTalk' in the tray menu stops it immediately. The result of an observation already in flight is discarded, so it will not speak up belatedly after you switch it off.

## Common problems

| Symptom | Where to look |
|---|---|
| Says nothing at all | Is Talk frequency set to `Silent`? Is do not disturb, or 'Pause talking first for 30 min' / 'Pause talking first for 1 hour' from the tray, active (hover over the RealTalk status light to see why)? |
| Misreads what is on screen | Set Screen reading resolution to `High` |
| Speaks too often | Set Talk frequency to `Quiet` and lengthen the Screen check interval |
| Watches the wrong monitor | Screen to watch |
| Interrupts mid-conversation | Normal. Observation yields while a conversation is going on, but it may speak up right after an answer ends |
