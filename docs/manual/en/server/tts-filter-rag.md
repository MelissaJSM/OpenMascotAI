# Voice/Emotion/Search

Three things share one screen: speech synthesis (TTS) that makes the voice, emotion analysis that reads the feeling in the words, and web search. The menu used to be called `TTS/Filter/RAG`.

![Voice/Emotion/Search tab](../images/server/ttsfilter.png)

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

Emotion analysis reads seven feelings (joy, sadness, hurt, anger, anxiety, embarrassment, neutral), but there are five reference voice rows. Hurt is read with the **Sad** voice, embarrassment with **Surprised**, and anxiety and neutral with **Normal**, because there is no matching reference voice for anxiety. Anger, hurt, sadness and embarrassment fall back to Normal when the model is less than half sure.

### Preview

Press **Preview** on an emotion's row to hear the voice made from that row's reference audio right away, instead of saving, restarting and checking in a conversation. Files, transcripts and languages you have not applied yet can be previewed as they are, and a preview saves nothing.

| Field | Meaning |
|---|---|
| Preview sentence | The sentence to hear. Leave it empty and a set greeting is read |
| A row with no file | Plays that emotion's built-in default voice |

The preview uses the value currently set in **Speaking speed** below, even before it is applied.

When a preview can't play, the reason is shown.

| When | What to do |
|---|---|
| The server is off | Start it on the Monitoring tab, then press again |
| Use TTS is `No` | Switch to GPU mode or CPU mode and press Apply settings |
| The character is replying | Press again after the reply ends. Previews are kept from overlapping a conversation |

Only `.wav` files inside your user folder (under `C:\Users\<user>`), the built-in voice folder, or a folder that holds a reference voice in use can be previewed. Files on network drives and in the server's `data` folder can't be used. Move a file kept elsewhere into your user folder, such as Documents, and choose it there. **Browse** opens in your user folder; a row where you already picked your own file opens in that file's folder.

While a preview is playing, the other rows' **Preview** buttons are locked. They come back when playback ends or you stop it in the player.

### Speaking speed

Makes the voice a little faster or slower. Choose from **0.8** (slower) to **1.3** (faster); the default is **1.0**. Only the pace changes; the pitch stays the same.

| Value | Feel |
|---|---|
| 0.8 to 0.95 | Slow and clear |
| 1.0 | Original speed. No extra processing |
| 1.05 to 1.3 | For hearing long replies quickly |

Anything other than 1.0 has its pace changed with FFmpeg after each sentence is synthesized, which adds a moment per sentence. If FFmpeg from the required files is missing, speech comes out at the original speed and a `[말 속도]` warning appears once in the System log of the Monitoring tab.

Press **Apply settings** after changing it to use it in conversation; if the server is running it restarts.

### TTS GPU selection

With several graphics cards, choose which one handles speech synthesis. Putting it on a different card from the chat model spreads the memory load. Only selectable in GPU mode.

### Quiet mode

Turn on **Quiet mode** in the client's tray menu and the server stops making voice for that client. Text and expressions still arrive; only the per-sentence synthesis time and the graphics card load go away. Use it to chat in text only at night or during a meeting.

The setting is per client and does not change Use TTS above. Notifications sent by other programs (see the external programs section in [Monitoring](monitoring.md)) follow the last setting that client sent.

Connected to an older server that does not know quiet mode, the server still makes the voice and the client simply does not play it. In that case the synthesis time and graphics card load do not go away.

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

Searches go out to several search engines picked by the search library (ddgs). A text search always asks Wikipedia and Grokipedia first, and if the results fall short, asks Brave, DuckDuckGo, Google, Mojeek, Startpage and Yahoo in random order until it has enough. The search terms going to the engines, and requests for the pages the model decides to read going to those sites, are all that leaves the machine. The conversation itself does not go out, but a search term may contain part of it. Turn it off if that bothers you. What goes out is listed in [Privacy and network](../privacy.md).

If you attach a picture and ask what something in it is, the character turns the text, logos and brand names it can see into a search term and checks the web. The picture itself never leaves the machine; only the search term does. This is not a reverse image search (uploading a picture to find similar ones), so a picture with no text or logo may only get described as it looks. Asking for an opinion ("how does this photo look?") does not trigger a search.

Press **Test RAG** to run one search and see the number of results and the time it took. Use it to check whether search is blocked, as on a company network.

## Common problems

| Symptom | Where to look |
|---|---|
| No sound | Is Use TTS set to `No`? The output device in the client's Sound tab |
| Only the first sentence is late | Speech synthesis coming up for the first time. It is faster after that |
| The voice sounds off | Try a Korean reference voice, 3 to 10 seconds long |
| Reference voice is refused when saving | Not a `.wav`, or the header is broken. Convert it to PCM WAV |
| Preview doesn't play | Is the server on, and is Use TTS not `No`? Press again after the reply ends |
| Speaking speed changed but sounds the same | Did you press Apply settings? Is FFmpeg present in the Library tab's required files? |
| The character always has the same face | Is the expression mapping in the client's Character tab empty? |
| Test RAG fails | Internet connection; search blocked on a company network |
