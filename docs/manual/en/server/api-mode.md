# LLM — API mode

Processing conversation through an external AI service instead of your own graphics card.

## When to use it

When your graphics memory cannot hold the chat model. Use it when [estimated VRAM](../tuning/vram.md) exceeds capacity, or when loading the model makes everything else sluggish.

Two things to understand first.

- **Your conversations are sent to that service.** You are giving up the biggest advantage of local mode. With RealTalk on, screen images go out too.
- **You pay for what you use.** You register a payment method with the service directly.

Speech synthesis, emotion analysis and speech recognition still run on this computer in API mode. If those also strain memory, see [Running on low-spec hardware](../tuning/low-spec.md).

If you use only API mode, without a graphics card, there is far less to download at first. See **Using API mode only** in [Installing the server](../getting-started/install-server.md).

## Available services

| Service | Note |
|---|---|
| OpenAI | The gpt-5 family. Choosing a gpt-6 or later model switches to the method below automatically |
| OpenAI (gpt-6 and later) | The newer Responses API. Key and model list are the same as OpenAI |
| Anthropic (Claude) | Does not accept sampling values such as Temperature. Response depth is automatic |
| Google Gemini | |
| xAI (Grok) | Models with long reasoning can take close to 20 seconds for the first response |
| OpenRouter | Several services behind one key |
| Custom | Any other server that speaks the OpenAI format. You enter the address yourself |

**Choose a model with reliable tool calling.** Jarvis and web search only work when the model calls tools properly. As the on-screen hint says, Claude Haiku 4.5 / GPT-4.1 mini class or better is recommended over small models.

## The order to set it up

![The API screen of the LLM tab](../images/server/llm-api.png)

1. Press **API** at the top right of the **Monitoring** tab. On a first switch, with no model set yet, you are taken straight to the API screen of the LLM tab with a short guide, without a confirmation dialog. Nothing is saved at this point
2. Choose a **Service**. For Custom, enter the `base_url` too
3. Enter the **API key** you obtained from that service and press **Save key**. The key is saved immediately, independent of Apply settings
4. Press **Test connection**. On success, the chat models are filled into **Pick from list**
5. Choose a model and, if needed, adjust **Context size** (default 32000)
6. Press **Apply settings** at the bottom left

**Apply settings is refused if the model ID is empty** (`model ID is empty`). Run Test connection and choose a model from the list. To give up on switching to API, press **Local** in the Monitoring tab and only the screen goes back. When a model is already set, pressing **API** shows a confirmation dialog describing what changes, and confirming saves at once.

`base_url` has rules. Only a changed value is checked; a value saved earlier just gets a warning.

- Enter an outside service's address with `https://`. `http://` works only for a server on this computer or your home network, and even then enter its IP address rather than a name
- When you change the address of a fixed service such as OpenAI or Anthropic, only that service's address and addresses under it (for example `eu.api.openai.com`) are accepted. For anything else, choose **Custom** as the service

API keys are stored in `data/secrets.json`, encrypted with Windows DPAPI, and **are never included in database or settings backups.** You can hand someone a backup file without leaking your key. To remove a key, press **Delete**.

## Usage and cost

The **API usage** card in the **Monitoring** tab shows today's and this month's tokens by model and by purpose.

Enter USD per 1M tokens under **Pricing (optional)** in the LLM tab, split into input, output and cache read, and an estimated cost is shown alongside. Cache writes, charged separately by services such as Anthropic, have no field of their own and are counted at 1.25 times the input price. No price table ships with the program, so copy the figures from your service's pricing page, and enter them again when you change models.

**Generate concept** in the Character tab is excluded from this tally, but in API mode it also uses the external service and costs money.

## RealTalk cost guard

RealTalk looks at your screen periodically, so left alone it would keep spending tokens. So it is limited separately.

| Item | Default |
|---|---|
| Max RealTalk calls per hour | 20 |
| Daily token budget | 0 (unlimited) |

`0` means no limit. The daily budget is entered in steps of 1000. It counts all the tokens used that day, including chat and Jarvis, not just RealTalk; even so, only RealTalk stops when it is exceeded.

When a limit is hit **only RealTalk stops.** Chat, Jarvis and notifications keep working, so the character does not suddenly go dead. The paused state is shown on the line under the API usage card in the Monitoring tab, and it resumes on its own once the window clears.

Adjusting RealTalk's **Send interval** and **Talk frequency** as well cuts cost further. See [Tuning RealTalk](../tuning/realtalk.md).

## Generation parameters

At the bottom of the API screen are Temperature, Top P, Presence and Frequency. They mean the same as in local mode, with defaults of 0.8 / 0.9 / 0 / 0. Anthropic does not accept these values.

## Going back to local

Press **Local** in the Monitoring tab and accept the confirmation; it is saved right away. A running server restarts; otherwise it applies from the next start. Unapplied changes on other tabs are saved along with it. The service, key and model in the LLM tab are not erased, so you can switch back to API at any time. Your previously saved local model, GPU and LoRA settings come back as they were.

## Common problems

| Symptom | Where to look |
|---|---|
| Saving refused with `model ID is empty` | Run Test connection, then choose a model from the list |
| Test connection fails | Is the key right? For Custom, does the address start with `https://` (`http://` only for addresses on this computer or your home network)? |
| The LLM light is red with `No API key set` | Did you enter a key and press **Save key**? |
| RealTalk suddenly went quiet | Check in the Monitoring tab whether the RealTalk cost guard kicked in |
| Jarvis cannot use tools | Try a larger model |
