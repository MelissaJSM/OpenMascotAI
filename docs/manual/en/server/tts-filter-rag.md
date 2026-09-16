# TTS / Filter / RAG

Three things share one screen: the speech synthesis that makes the voice, the emotion analysis that reads mood, and web search.

![TTS / Filter / RAG tab](../images/server/ttsfilter.png)

## Speech synthesis (TTS)

### Mode

| Value | Meaning |
|---|---|
| GPU mode | Generated on the graphics card. Fastest |
| CPU mode | Generated on the CPU. Slower, but uses no graphics memory |
| No | No voice at all. Text only |

If graphics memory is tight, switching to CPU mode alone frees up close to 2GB.

### Language

The language of the voice. Match it to the language your character speaks.

### Reference audio per emotion

This is where the character's voice is defined. Give it one short clip and it imitates that voice.

Each emotion is set separately.

| Emotion | What you provide |
|---|---|
| Neutral, happy, sad, angry, surprised | A `.wav` spoken in that mood, plus its transcript |

**Use PCM `.wav` files, 3 to 10 seconds long.** In the transcript field write exactly what is said in that clip, and pick its language beside it.

Leave a row empty to use the built-in voice. **Reset all** puts every row back at once.

### TTS GPU

With several cards, choose which one handles speech synthesis. Splitting it away from the chat model spreads the memory load.

## Emotion analysis

Reads the mood of the character's words and sets the expression, motion and tone of voice. With this off the character always speaks with the same face.

Choose between **Use GPU** and **CPU mode**. This model is small (under 1GB) and you will barely notice the difference on CPU, so move it there when memory is tight.

## Web search

Whether the character may look things up on its own.

| Value | Behaviour |
|---|---|
| Yes | The character searches the web when it decides it needs to |
| No | It answers from what it already knows |

**Jarvis Mode always searches regardless of this setting**, because it has to in order to honour requests like "look this up for me".

**RAG test** runs one search and shows the result. Use it to check whether searching is blocked in your environment.

Search terms leave your machine for an external search engine. Turn this off if you would rather nothing left.
