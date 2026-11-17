# Chat model - external service

This page covers processing conversations on an external AI service instead of your own graphics card. Choosing [External service (API)] in 'Where should conversations be processed?' at the top of the Chat model tab switches to this screen. The screen for running on this computer is in [Chat model - this computer](llm.md).

## When to use it

When your graphics memory cannot hold a chat model. Use it when the [graphics memory estimate](llm.md#graphics-memory-estimate) says `likely won't start`, or when loading a model leaves too little for your other work.

Know two things first.

- **Your conversations are sent to that service.** You give up the biggest advantage of running on this computer. If RealTalk (speaking up first after looking at the screen) is on, screenshots are sent too.
- **You are billed for what you use.** You have to register a payment method with the service yourself.

The voice, emotion analysis and speech recognition keep running on this computer even when conversations go to an external service. If those are a strain on memory too, see [Low spec and Restore](#low-spec-and-restore) below.

If you use only an external service, with no graphics card, there is far less to download at first. See **Using an external service only** in [Installing the server](../getting-started/install-server.md#using-an-external-service-only).

## Services you can use

| Service | Notes |
|---|---|
| OpenAI | The gpt-5 family. Choosing a gpt-6 or later model switches to the mode below automatically |
| OpenAI (gpt-6 or later) | The newer response mode. Same key and model list as OpenAI |
| Anthropic (Claude) | Does not accept generation parameters such as Temperature. Response depth is automatic |
| Google Gemini | |
| xAI (Grok) | Models with long reasoning can take close to 20 seconds for the first reply |
| OpenRouter | Many services with one key |
| Custom | Another server that follows the OpenAI format. You enter the address yourself |

**Pick a model that calls tools reliably.** Jarvis mode and web search only work when the model calls its tools properly. As the screen suggests, a model at least as capable as Claude Haiku 4.5 or GPT-4.1 mini is recommended.

## Setting it up

![External service screen](../images/server/llm-api.png)

1. Click [External service (API)] at the top of the Chat model tab. Only the screen changes; nothing is saved yet (` (not applied)` after the button). If you have never set a model, a 'Switching to an external service' guide appears as well
2. Choose a 'Service'. 'Get a key ↗' next to it opens the service's page for getting an API key. For 'Custom', fill in the 'Address' field too (for example `http://192.168.0.10:8000/v1`)
3. Paste the key into the 'API key' field. The key is saved together with your other settings when you press [Apply settings]. Typing a key adds `Pending changes (no restart)` to [Apply settings]
4. Click [Check connection]. It checks with the key in the field (or the saved key if the field is empty) and saves nothing. On success it shows `Connected · models: N (chat: M)` and fills the 'Model' list
5. Choose the model under 'Model'. Chat models are gathered at the top of the list
6. Press [Apply settings] at the bottom left. The 'Save so chats run on an external service?' dialog names the model, says your conversations go to that service, and mentions the cost, including RealTalk's. Click [Save and restart] if the server is on, [Save] if it is off

If no model is chosen, [Apply settings] saves nothing and says `Click [Check connection], then choose a model for the external service`. To give up, click [This computer (graphics card)] at the top; the unsaved choice is dropped.

When the key is saved, the result notice says which service it was saved for, such as `Saved the OpenAI API key (••••1234)`. The field is emptied and only the last four characters remain next to it (`Saved ••••1234`). If you change the service before saving, the key is saved for the service chosen at that moment.

API keys are stored in `data/secrets.json` in the server folder, encrypted with your Windows account, and **are not included in backup files.** Giving a backup to someone else does not leak your key. To remove a key, click [Delete]. Clicking [Delete] in 'Delete the OpenAI API key?' removes it at once, and using it again means entering it again. If another service shares the same key, such as OpenAI and OpenAI (gpt-6 or later), the dialog says that one loses it too.

## When the connection check fails

`Failed:` and a plain reason appear under [Check connection]. The service's original message is under '▸ Details'.

| Reason | What to do |
|---|---|
| There is no API key | Enter a key in the 'API key' field, then check again |
| The API key has spaces or line breaks | Copy the key from the service's page again and paste it |
| The API key has characters that keys never contain | Copy the key from the service's page again and paste it |
| The service did not accept the API key | Check the key, with no spaces before or after |
| The service's usage limit was reached | Try again in a moment; if it keeps happening, check the balance and usage limits of your service account |
| The service didn't answer in time | Check your internet connection and try again in a moment |
| Couldn't connect to the service | Check your internet connection. If it keeps happening, turn on 'Show advanced' and check the 'Address' field |
| The external service address is not valid | Turn on 'Show advanced' and check the 'Address' field |
| The service sent a reply that couldn't be understood | Check that the right service is chosen, and check the 'Address' field too |
| The service returned an error | Try again in a moment |

For the 'Custom' service the 'Address' field is on the basic screen, so address problems point straight at it, as in `The external service address is not valid - check the address field`.

## Usage and cost

- **Home** shows `External service cost: $… today · $… this month` on the status card. Without prices it shows only call counts, such as `External service use: N calls today · N this month`.
- **The detailed table** is on the 'API usage' card of the [Logs & diagnostics](logs.md#api-usage) tab (turn on 'Show advanced'). It breaks today's and this month's tokens down by model and by purpose.
- **Prices** go in the 'Pricing (optional)' card shown with 'Show advanced' (below). The program has no price list built in, so enter them from the service's price page, and enter them again when you change models.

[Create concept] on the Character tab also uses the external service, and costs money, while conversations run there. That usage is not included in the totals.

## Low spec and Restore

With the external service chosen, two more buttons appear on the card at the top of the tab. They free graphics memory at once when the chat model has moved to the service but the voice, emotion analysis and speech recognition are still using this computer's graphics memory.

| Button | What it does |
|---|---|
| [Low spec] | Moves the voice and emotion analysis from the graphics card to the CPU (the voice stays off if it was off) and turns speech recognition off |
| [Undo Low spec] | Puts back the settings from before [Low spec]. With nothing remembered, the voice and emotion analysis go back to the graphics card and speech recognition is turned on |

A note under the buttons says the same: `[Low spec] moves voice and emotion analysis from the graphics card to the CPU and turns speech recognition off, freeing graphics memory. [Undo Low spec] puts back the settings from before [Low spec]. Both take effect after you press [Apply settings].`

Both only change the values on screen, and the result notice says what changed. They take effect when you press [Apply settings]; until then the other button undoes them. See [Running on low-spec hardware](../tuning/low-spec.md) for more.

## Going back to this computer

Click [This computer (graphics card)] at the top of the tab and press [Apply settings]; the 'Save so chats run on this computer?' dialog appears. Once saved, the server restarts if it is on, or the change applies from the next start if it is off. The service, key and model you entered are kept, so you can switch back to the external service at any time. The chat model, graphics card and character style settings you saved for this computer come back as they were.

## With 'Show advanced' on

Turning on 'Show advanced' at the bottom left adds four cards and the 'Address' field to the external service screen.

### Address

The 'Address' field under 'Service'. Left empty, the service's default address is used. 'Custom' has no default address, so for it the field is on the basic screen too. Only changed values are checked; an old saved value only gets a warning.

- Enter external service addresses with `https://`. `http://` is only for a server on this computer or your home network, and even then use an IP address rather than a name
- When you change the address of a known service such as OpenAI or Anthropic, only that service's own address and addresses under it (such as `eu.api.openai.com`) are accepted. For any other address, choose 'Custom' as the service

### External service details

| Field | Meaning |
|---|---|
| Enter model ID | Type the ID of a model that is not in the list |
| Context size (External service chat length) | 70% of this size is the chat history budget. Bigger means more tokens (cost) per request. Starting value 32000 |

The bottom of the card has a line of advice for the chosen service (recommended models, where to get a key and so on).

### Pricing (optional)

Enter USD per 1M tokens for input, output and cache reads, and an estimated cost appears on Home and on the 'API usage' card. Without prices it shows `No price set`. Cache writes for services that charge for creating a cache (Anthropic) have no field of their own and are counted at 1.25 times the input price. If you change only these fields, [Apply settings] does not restart the server (the `No restart` badge next to the title).

### RealTalk cost guard

RealTalk looks at the screen regularly, so left alone it keeps using tokens. That is why it has its own limits.

| Field | Starting value |
|---|---|
| Max RealTalk calls per hour (0 = unlimited) | 20 |
| Daily token budget (0 = unlimited) (Daily usage limit) | 0 (unlimited) |

Enter the daily budget in steps of 1000. It counts every token used that day, not just RealTalk but chat and Jarvis too.

Going over a limit **stops only RealTalk.** Chat, Jarvis and notifications keep working, so the character does not suddenly go silent. The paused state appears as `RealTalk paused` on the line under the 'API usage' card of the Logs & diagnostics tab, and RealTalk resumes once the window clears. Adjusting RealTalk's send interval and how often it speaks lowers the cost further. See [Tuning RealTalk](../tuning/realtalk.md).

### Generation parameters

Four fields: Temperature (Creativity), Top P (Word choice range), Presence Penalty (More new topics) and Frequency Penalty (Fewer repeated words). They mean the same as the sampling fields on the this-computer screen, and start at 0.8 / 0.9 / 0 / 0. [Reset to defaults] puts the four back to their starting values (save with [Apply settings]). Anthropic does not accept these values.

## Common problems

| Symptom | What to do |
|---|---|
| [Apply settings] says `Click [Check connection], then choose a model for the external service` | Click [Check connection], choose a 'Model', then press [Apply settings] again |
| [Check connection] fails | Find the reason in the table under [When the connection check fails](#when-the-connection-check-fails) and do what it says |
| The Home parts row says `No API key is saved` | Enter the key in the 'API key' field and press [Apply settings]. Typing it without applying does not save it |
| RealTalk suddenly went quiet | Turn on 'Show advanced' and check the line under the 'API usage' card on the Logs & diagnostics tab for the cost guard. If it was hit, wait for the window to clear or raise the limit and press [Apply settings] |
| Jarvis cannot use tools | Switch to a larger model that calls tools reliably, then press [Apply settings] |
