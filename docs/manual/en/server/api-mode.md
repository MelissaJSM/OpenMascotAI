# LLM — API mode

Processing conversation through an external AI service instead of your own graphics card.

## When to use it

When your graphics memory cannot hold the chat model: [estimated VRAM](../tuning/vram.md) exceeds capacity, or loading the model makes everything else sluggish.

Two things to understand first.

- **Your conversations are sent to that service.** You are giving up the main advantage of local mode.
- **You pay for what you use.** You register a payment method with the service directly.

Speech synthesis, emotion analysis and speech recognition still run on this computer in API mode. If those also strain memory, switch them to CPU or turn them off in their own tabs.

## Available services

| Service | Note |
|---|---|
| OpenAI | General models |
| OpenAI (gpt-6 and later) | For the newest models. OpenAI may switch to this automatically |
| Anthropic (Claude) | |
| Google Gemini | |
| xAI (Grok) | |
| OpenRouter | Several services behind one key |
| Custom | Any server that speaks the OpenAI format |

## The order to set it up

1. Choose a service in the **LLM** tab
2. Enter and save the **API key** you obtained from that service
3. Press **Test connection** to fetch the list of models
4. Choose the **model** to use
5. Switch **Local / API** to **API** in the **Monitoring** tab

![The Local / API switch in the Monitoring tab](../images/server/monitoring.png)

Switching is refused if no model has been chosen. Follow the order.

API keys are stored in `data/secrets.json`, encrypted with Windows DPAPI, and **are never included in database or settings backups.** You can hand someone a backup file without leaking your key.

## Usage and cost

The **API usage** card in the **Monitoring** tab shows today's and this month's tokens by model and by purpose.

Enter a price per 1M tokens in USD in the **unit price** field of the LLM tab and an estimated cost is shown alongside. No price table ships with the program, so copy the figures from your service's pricing page.

**Generate concept** in the Character tab is excluded from this tally, but in API mode it also uses the external service and costs money.

## Observation cost guard

RealTalk looks at your screen repeatedly, so left alone it would keep spending tokens. It is limited separately, under **Observation cost guard** in the **LLM** tab.

| Item | Default |
|---|---|
| Calls per hour | 20 |
| Daily token budget | As configured |

Set either to `0` for no limit.

When a limit is hit **only observation stops.** Chat, Jarvis and notifications keep working, so the character does not suddenly go silent.

## Going back to local

Choose **Local** in the Monitoring tab. The service, key and model in the LLM tab are kept, so you can switch back at any time.
