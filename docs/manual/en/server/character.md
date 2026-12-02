# Character

The tab where you decide who the character is and what it calls you. Its looks (the Live2D or VRM model) are chosen in the character app, but **its name, personality and way of talking are set here.** Because they live on the server, every character app connected to this server is the same character.

![Character tab](../images/server/character.png)

From the top: the 'Names', 'Concept material', 'Character concept' and 'Saved characters (profiles)' cards. This tab has no advanced fields.

A new install already has the default character **Hiyori**: 'Character name' is `히요리` and 'Character concept' is Hiyori's description (written in Korean; she calls you '오빠', big brother). To use a different character, change both fields and press [Apply settings]. If you may want Hiyori back later, save her with [Save as profile] below before you change anything. Saving the two fields empty keeps them empty; they do not go back to Hiyori.

## Names

| Field | Used for |
|---|---|
| My name | What the character calls you |
| Character name | The character's name. It appears in speech bubbles and the chat history, and the character uses it to introduce itself |

Both names are used in the chat as written. Open '▸ More about me' for 'My gender' and 'My birthday', which help with choosing a way of speaking and working out your age.

These values are passed to the character in every conversation. On this computer they never leave the machine, but with an external service they go to that service along with the conversation. Press [Apply settings] after changing them.

## Concept material

Where you write the character's details item by item. The fields on this card are **material for writing the concept**; the chat uses the 'Character concept' text right below. Empty fields are left out, so you do not need to fill in everything at first.

| Field | What to write |
|---|---|
| Personality | What kind of personality it has. Several lines are fine |
| Speech style | How it talks, such as "casual, short" |
| Relationship / name for me | What it calls you and how you are related |
| Things to avoid | Words and behaviour it must never use |

Open '▸ Add more detail' for gender, birthday, what the character calls itself (such as I or me), occupation / background, likes and dislikes. A fold that already has values starts open.

Empty fields show a greyed-out example such as `e.g. Casual, short and warm` or `e.g. A college student who works at a cafe`. Examples are not saved; just type over them. The 'Character concept' box below has an example too.

**'Things to avoid' works surprisingly well.** A single line such as "don't act like an assistant asking 'how can I help you'" changes its manner a lot. Put habits you dislike here, such as too many emoji, overly polite speech or long explanations.

**Speech style overlaps with the character style (LoRA).** If you use a character style downloaded on the Downloads tab, a short 'Speech style' is enough. Without a character style, this is the only place that sets how it talks, so be specific.

As the `No restart` badge next to the card title says, if you changed only the fields on this card, [Apply settings] saves them without restarting the server.

## Create concept

[Create concept] writes the 'Character concept' text from the concept material.

| Where conversations run | Condition |
|---|---|
| This computer | Works **only while the server is off.** It loads the chat model separately for a moment, so it usually takes up to a minute |
| External service | Works even while the server is on. It uses the external service, and each run is billed for what it uses |

On this computer with the server on, `Can't create a concept while the server is running` appears with [Pause the server], and a line below it gives the order (`Steps: [Pause the server] → [Create concept] → [Apply settings] at the bottom left → [Start] on Home`). Clicking [Pause the server] stops the server, and then [Create concept] can be pressed. After pausing this way, a [Go to Home] button appears next to it. When it is done, click [Start] on Home to bring the server back. The server cannot be started while a concept is being created.

While it works, a progress line such as `Loading the chat model... this usually takes up to a minute`, `Creating the concept...` or `Asking the external service...` appears under the button. When finished it says `Done - check the 'Character concept' text below and save it with [Apply settings] at the bottom left`. If it fails, a plain reason appears, with the original under '▸ Details'.

Even if 'Character concept' already has text, it is replaced without asking. If you do not like the result, [Restore previous text] undoes it once.

## Character concept

**This text is what the conversation actually uses.** The concept material above is only material for writing it.

If you do not like the result, edit it yourself. You can change the material and create it again, polish just this text by hand, or write it from scratch. When it is ready, press [Apply settings] at the bottom left to save it. Nothing changes until you do. If the server is on, it asks whether to restart.

## Saved characters (profiles)

If you use more than one character, save each character's settings as a profile and switch between them. This is the card at the bottom of the tab; the title shows how many are saved, such as `0 / 50`. Up to 50 can be saved.

![Saved characters (profiles) card](../images/server/server-character-profiles.png)

| Button | What it does |
|---|---|
| [Save as profile] | Saves the settings applied now under the name in 'Profile name' |
| [Load] | Switches to the chosen profile's settings and saves them right away |
| [Delete] | Deletes the chosen profile. The current settings stay as they are |

The list shows the name, character name, the start of the concept, voice (how many emotions were changed), character style (LoRA) and when it was saved; a profile matching the current settings is marked `In use`.

A profile holds only these.

| Included | Not included |
|---|---|
| Character name, concept material, character concept | My gender and birthday |
| My name (what the character calls you) | Chat model, graphics card and external service settings |
| Character voice (voice file locations, what is said in them, their language) | Chat history and memories |
| Character style (LoRA) file location | API keys |

**Saving uses the settings already applied.** If the Character tab or the character voice has unapplied changes, the 'Save with the settings applied now?' dialog warns that those edits are not included. To include them, click [Cancel], press [Apply settings], then click [Save as profile] again. If the name already exists, it asks whether to overwrite. A name typed in the box but not yet saved counts as unsaved input, so the Character tab gets a dot.

**Loading changes the items above and saves them at once.** Before loading, the 'Load the profile …?' dialog says what changes. To keep the current values, save them with [Save as profile] first. After loading, if the server is on, it asks 'Restart the server now?' so the conversation picks up the change. If you chose [Later], click [Restart] on Home when it suits you. Loading reloads the page so every tab shows the loaded settings.

Voice files and character styles are remembered by location only; the files are not copied. If you moved or deleted them, loading does this.

| When | Result of loading |
|---|---|
| The character style file is missing | The character style keeps its current setting and you are told |
| A voice file is missing | Only that emotion falls back to the default voice and you are told |

Character profiles are server settings. They are separate from changing the character model in the character app, so load the matching profile here when you change models.

## Common problems

| Symptom | What to do |
|---|---|
| The character calls you something odd | Fix 'My name' and 'Relationship / name for me', then press [Apply settings] |
| It sounds stiff, like an assistant | Write the habit in 'Things to avoid', create the concept again with [Create concept] and press [Apply settings]. Also check on the Chat model tab that the character style (LoRA) is not `None` |
| [Create concept] cannot be pressed | On this computer the server must be off. Click [Pause the server], then try again |
| Creating fails | Read the reason line. Often no chat model is chosen or graphics memory is short. Check the model on the Chat model tab, then try again |
| Loading a profile did not change how it talks | The server must restart for the conversation to pick it up. Click [Restart] on Home |
