# TTS / Filter / RAG

Three things share one screen: speech synthesis that makes the voice, emotion analysis that reads the feeling in the words, and web search.

![TTS/Filter/RAG tab](../images/server/ttsfilter.png)

## Speech synthesis (TTS)

### Use TTS

| Value | Meaning |
|---|---|
| GPU mode | Made on the graphics card. Fastest |
| CPU mode | Made on the CPU. Slower, but uses no graphics memory |
| No | No voice is made. Text-only conversation |

**On a fresh install this is `No`.** To hear the voice, change it to GPU mode or CPU mode and press Apply settings.

If graphics memory is tight, switching to CPU mode alone saves close to 2GB. In return, each sentence takes several seconds longer to come out as sound.

### Language

The language of the voice. Choose from `ko` / `ja` / `zh` / `en` / `auto`; the default is `ko`. Match it to the language the character speaks. `auto` guesses the language per sentence, but mixed-in Chinese characters can make it read as Chinese, so `ko` is recommended for a Korean character.

### Reference voice per emotion

Where the character's voice is decided. Give it one short audio file and it imitates that voice. You set one per emotion.

| Emotion | What to provide |
|---|---|
| Normal · Happy · Sad · Angry · Surprised | A `.wav` file spoken in that emotion, and the words spoken in it |

Choose the file with **Browse**, type exactly what is said in the recording into the transcript field, then pick the transcript's language (`ko` / `ja` / `en` / `zh`) beside it.

The file requirements are these.

| Condition | If broken |
|---|---|
| Extension is `.wav` | Saving is refused |
| PCM WAV with a readable header | Saving is refused |
| 3 to 10 seconds long | Only a warning; it is saved. Quality may suffer |
| Transcript filled in | Only a warning. Leave it empty and the intonation goes odd |

Leave a slot empty and the built-in default voice is used. **The default voice is a Japanese recording,** so Korean sentences may sound slightly foreign in intonation. A Korean reference voice makes it noticeably more natural. The **Reset all** button puts everything back at once.

Files of the same person speaking in all five emotions work best. If you only have one, put it in **Normal** and leave the rest empty.

### TTS GPU selection

With several graphics cards, choose which one handles speech synthesis. Putting it on a different card from the chat model spreads the memory load. Only selectable in GPU mode.

### Quiet mode

Turn on **Quiet mode** in the client's tray menu and the server stops making voice for that client. Text and expressions still arrive; only the per-sentence synthesis time and the graphics card load go away. Use it to chat in text only at night or during a meeting.

The setting is per client and does not change Use TTS above. Notifications sent by other programs (see the external programs section in [Monitoring](monitoring.md)) follow the last setting that client sent.

## Emotion analysis

Reads the emotion in the character's words to decide expression, motion and tone of voice. Without it the character always speaks with the same face. It is always on; you only choose where it runs.

| Value | Meaning |
|---|---|
| Use GPU | Runs on the graphics card |
| CPU mode | Runs on the CPU. The default |

This model is small (under 1GB), so running it on the CPU makes almost no noticeable difference. Keep it on CPU if memory is tight.

## Web search

Whether the character looks things up on its own when it does not know. The default is **Yes**.

| Value | Behaviour |
|---|---|
| Yes | When it judges it necessary, the character searches the web by itself |
| No | Answers only from what it knows, without searching |

**Jarvis mode always uses search, regardless of this setting.** It has to, in order to take instructions like "search for this".

Searches go out through **DuckDuckGo**. The search terms and the addresses of the pages the model decides to read are all that leaves the machine. The conversation itself does not go out, but a search term may contain part of it. Turn it off if that bothers you. What goes out is listed in [Privacy and network](../privacy.md).

Press **Test RAG** to run one search and see the number of results and the time it took. Use it to check whether search is blocked, as on a company network.

## Common problems

| Symptom | Where to look |
|---|---|
| No sound | Is Use TTS set to `No`? The output device in the client's Sound tab |
| Only the first sentence is late | Speech synthesis coming up for the first time. It is faster after that |
| The voice sounds off | Try a Korean reference voice, 3 to 10 seconds long |
| Reference voice is refused when saving | Not a `.wav`, or the header is broken. Convert it to PCM WAV |
| The character always has the same face | Is the expression mapping in the client's Character tab empty? |
| Test RAG fails | Internet connection; search blocked on a company network |
