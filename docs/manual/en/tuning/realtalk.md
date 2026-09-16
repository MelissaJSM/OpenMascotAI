# Tuning RealTalk

RealTalk is the character speaking up **first** after looking at your screen. Tuned well it feels like company; tuned badly it is a nuisance.

## What it does

It captures your screen periodically and sends it to the server, which decides whether anything is worth mentioning. If so, the character speaks first.

Turn it on and off with **RealTalk** in the client's tray menu. The details are in the **Other** tab of the client's settings window.

![Settings window, Other tab](../images/client/settings-etc.png)

## How talkative

The first setting to touch.

| Level | How it feels |
|---|---|
| Quiet | Rarely speaks up |
| Normal | The default. When something noticeable changes |
| Active | Speaks up often |
| Silent | Never speaks up, but keeps watching |

**`Silent` is not the same as off.** It still watches, so later, when you speak to it, it can use what it saw. "You know what I was working on earlier" works.

If it feels intrusive, try `Quiet` before turning it off entirely.

## Analysis resolution

How sharply it sees your screen.

**Use High or better.** At Low or Medium it cannot read text on screen and says irrelevant things, which removes most of the value.

## Send interval

How often it looks. Shorter means faster reactions and more resources spent. In API mode it also means more cost.

## Capture display

With several monitors, which screen to watch.

The default is **whichever screen the character is on.** If the monitor you picked is disconnected, it watches the character's screen instead.

**Window titles from other monitors are never sent to the server.** If you work on one monitor and keep the other for private things, select the work one.

## Include character and UI

Whether captures include the character and its windows. With this off, the character does not see itself.

## Look up what it does not know

When it reads an unfamiliar name on screen, it searches the web once and uses what it finds.

**The search term is the name read off your screen, and it goes to an external search engine.** Turn it off if that bothers you.

## Call limits

The server limits RealTalk so it cannot run without pause.

| Limit | Where it is set |
|---|---|
| Cooldown and hourly cap | Built into the server as defaults |
| Daily token budget | Observation cost guard in the LLM tab (API mode) |

When a limit is hit **only observation stops.** Chat and Jarvis keep working.

## Turning it off

**RealTalk** in the tray menu stops it immediately. The result of an observation already in flight is discarded, so it will not speak up belatedly after you switch it off.
