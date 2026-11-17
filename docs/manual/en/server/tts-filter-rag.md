# Voice & listening

The tab for the character's 'Voice' (speaking out loud) and 'Listening' (understanding what you say into the microphone, that is, speech recognition). The 'Voice' card is at the top and the 'Listening' card below it. Listening has its own page, [Listening - speech recognition](asr.md).

This tab combines the old 'Voice/Emotion/Search' and 'Speech recognition' tabs. Web search moved to the 'Chat features' card on the [Chat model](llm.md#chat-features) tab.

![Voice & listening tab](../images/server/ttsfilter.png)

## Voice card

### Use voice and Runs on

**On a fresh install, 'Use voice' is `No`.** To hear the voice, set it to `Yes` and press [Apply settings]. If the server is on, it restarts. Before using the voice engine for the first time, install the [voice engine packages](../getting-started/install-server.md#install-the-voice-engine-packages).

| Runs on | Meaning |
|---|---|
| Graphics card - fast | Makes the voice on the graphics card. Fastest |
| CPU - slow, doesn't use graphics memory | Makes it on the CPU. Saves close to 2GB of graphics memory, but each sentence takes a few seconds longer to become sound |

While 'Use voice' is `No`, the Runs on, Voice language and Speaking speed fields are locked. The values you chose stay as they are.

### Voice language

The language the voice reads in. Choose Auto, Korean, Japanese, Chinese or English; it starts as Korean. As the note next to the field says, it only sets the language the voice reads text aloud in and does not change the language your character replies in. Match it to the language the character speaks. Auto guesses the language of each sentence, but mixed-in Chinese characters can make it read Korean as Chinese, so Korean is recommended for a Korean character.

### Speaking speed

Makes the voice a little faster or slower. Choose from **0.80x** (slower) to **1.30x** (faster) with the Slower–Faster slider or the box next to it; it starts at **1.00x**. Only the speed changes; the pitch stays the same.

| Value | Feel |
|---|---|
| 0.80 to 0.95x | Slow and clear |
| 1.00x | Original speed. No extra processing |
| 1.05 to 1.30x | For hearing long answers faster |

At anything other than 1.00x, each sentence is made first and then sped up or slowed down, which takes a moment longer per sentence. Without the 'Audio converter' among the required files on the Downloads tab, it plays at the original speed. Press [Apply settings] after changing it for it to take effect.

### Preview

[Preview] next to the 'Preview sentence' box plays that sentence right away in the 'Normal' emotion's voice (the other emotions have their own [Preview] on each row under '▸ Change the character's voice' below). Leave the box empty to hear a set greeting. You do not have to save, restart and talk to check, and values you have not applied yet (file, spoken text, language, speed) are used as they are. Preview saves nothing.

![Voice card while previewing](../images/server/server-tts-preview.png)

When it cannot play, the status line says why.

| When | What to do |
|---|---|
| The server is off | Click [Start] on Home, then try again |
| 'Use voice' is `No` | Set it to `Yes`, press [Apply settings], then try again |
| The character is answering | Try again when the answer is done. It is blocked so it does not overlap the conversation |

### Change the character's voice

Open '▸ Change the character's voice' for one row per emotion that decides the character's voice. Give it one short voice file and it imitates that voice. A note above the emotion rows says what to prepare: `What to record: a 3-10 second voice file of one person speaking with that emotion (wav - if it is another format, save it again as wav in a recording program) and the exact words spoken in it. If you have only one, putting it in the 'Normal' row alone is fine. The default voice is a Japanese recording, so a file spoken in Korean makes Korean sound more natural.`

| Emotion | What to put in |
|---|---|
| Normal · Happy · Sad · Angry · Surprised | A 3 to 10 second wav file spoken in that emotion, what is said in the file, and the language of it |

On each row, choose the file with [Browse] (a 'Select a file' window opens), type exactly what is said in that recording into 'What is said in the file', and choose its language (Korean, Japanese, English, Chinese) next to it. The label at the end of the row is `Default` for the built-in voice and `Custom` for a file you chose. The row's [Preview] plays it with that row's values, [Reset to default] resets the row, and [Reset all to default] above resets every row. Save with [Apply settings].

| File condition | If it is not met |
|---|---|
| An existing wav file | [Apply settings] saves nothing and shows the reason under that row. Choose the file again or click that row's [Reset to default], then press [Apply settings] again |
| A wav that can be read | Nothing is saved, as above. Choose a file saved again as wav from a recording program |
| 3 to 10 seconds long | A note appears under the row and it is saved. The voice sounds most natural within that length |
| 'What is said in the file' is filled in | A note appears and it is saved. Leaving it empty makes the intonation awkward |

Rows left empty use the built-in default voice. **The default voice is a Japanese voice**, so Korean sentences may sound a little unfamiliar. A Korean voice file makes it noticeably more natural. Files of the same person speaking in all five emotions work best; if you have only one, put it in 'Normal' and leave the rest empty.

Emotion analysis reads seven emotions (happy, sad, hurt, angry, anxious, surprised, neutral) but there are five voice rows. Hurt uses the 'Sad' voice, and anxious and neutral use the 'Normal' voice. Angry, hurt, sad and surprised fall back to normal when the model is less than half sure.

Preview can only use wav files inside your user folder (under `C:\Users\<user>`), the default voice folder, and the folder of the voice file in use now. Files on network drives and the server's `data` folder cannot be used. Move files from elsewhere into your user folder, such as Documents, before choosing them. [Browse] opens in your user folder, or in the folder of the file already chosen on that row. While one preview plays, the other rows' [Preview] buttons are locked until it finishes.

### Mute voice

When **Mute voice** is turned on in the character app's tray menu, the server does not make a voice for that character app. Text and expressions still arrive; only the time spent making voice for each sentence and the graphics card load go away. The setting is per character app and does not change 'Use voice' on this tab. Notifications sent by other programs (see [Devices](devices.md#making-the-character-speak-from-another-program)) also follow the setting that character app last sent.

While conversations run on an external service, `Chat goes through the external service, but voice, emotion analysis and speech recognition run on this computer` appears above the card. To save graphics memory, click [Low spec] on the Chat model tab.

## Listening card

Set 'Use speech recognition' to `Yes` and press [Apply settings] to talk to the character through the character app's microphone. It is `No` at first. The 'Status' on the right of the card uses the same words as the Home parts row (off, starting, ready, problem, disabled). See [Listening - speech recognition](asr.md) for details.

## With 'Show advanced' on

Turning on 'Show advanced' at the bottom left adds three cards to this tab.

### Voice graphics card

With several graphics cards, choose which one makes the voice under 'Graphics card for the voice'. Putting it on a different card from the chat model spreads the memory load. It can only be chosen while the voice is on and Runs on is the graphics card.

### Emotion analysis

Reads the feeling in what the character says to pick its expression, motion and tone of voice. Without it the character speaks with the same face every time. It is always on; you only choose where it runs.

| Runs on (Emotion analysis device) | Meaning |
|---|---|
| Graphics card | Runs on a graphics card, chosen under 'Graphics card for emotion analysis' |
| CPU | Runs on the CPU. The starting value |

The model is small (under 1GB), so running it on the CPU makes almost no noticeable difference. If memory is tight, leave it on the CPU.

### Speech recognition details

The model size and graphics card for listening. They are described in [Listening - speech recognition](asr.md#with-show-advanced-on).

## Common problems

| Symptom | What to do |
|---|---|
| No sound | Check that 'Use voice' is `Yes` and press [Apply settings]. If there is still no sound, check 'Output device' on the 'Sound & mic' tab of the character app settings window |
| Only the first sentence comes late | That is the voice getting ready for the first time. Later sentences are faster, so leave it as it is |
| The voice sounds awkward | Put a 3 to 10 second wav spoken in Korean and what is said in it under '▸ Change the character's voice', then press [Apply settings] |
| A reason appears under a voice row after [Apply settings] | Choose a file saved again as wav, or click [Reset to default] on that row, then press [Apply settings] again |
| [Preview] does not work | Read the reason on the status line. Usually the server or the voice is off. Turn them on, then try again |
| Changing the speaking speed did nothing | Check that you pressed [Apply settings], and that the 'Audio converter' is installed among the required files on the Downloads tab |
| The character always has the same face | Check that the character app's expressions & motions are not empty |
