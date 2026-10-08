# Memory

Lets the character remember what it has learned about you for the long term. It is different from chat history. If history is "what was said", memory is "what was learned from it".

![Memory tab](../images/server/memory.png)

## Turning long-term memory on

It works when **Use long-term memory** is on. The default is on. Turn it off and no memories are made or used in conversation. Whether it is used is saved with **Apply settings**.

Beside it, something like `Memories 12 / 80` shows how many are stored right now. 80 is the limit. Once full, no new items are added; you can only edit or delete existing ones.

## Notes

Notes you write yourself. Put facts the character should always know here.

```
The user's cat is called Bokshil. Moving house on the 3rd of next month.
```

**Once written, it is passed along as-is with every conversation.** You can write up to 2000 characters, and **Save notes** saves immediately. Apply settings is not needed. Beyond 2000 characters it is not truncated; saving is refused.

Write **only facts about yourself** here. To direct the character's manner of speech or behaviour, write that in the concept in the [Character tab](character.md).

These notes **survive** clearing chat logs and resetting memory. To empty them, clear the box and press **Save notes**.

## Automatically extracted memory

At the end of each conversation, the character picks out items on its own and saves them. If nothing new is said for 2 seconds after the last message, it counts as "finished" and extraction starts. Keep talking in the meantime, or while the character is still replying, and extraction is pushed back. In API mode, to make fewer calls, it extracts in batches: after three new exchanges, or once things have been quiet for 90 seconds after the last message.

| Category | Examples |
|---|---|
| Personal info | Name, job, where you live |
| Preferences | Favourite food, things you dislike |
| Relationships | Family, friends, pets |
| Plans / schedule | Hospital next week, Friday meeting |
| Events | Took an exam today |
| Other | Anything that fits nowhere above |

One item is up to 120 characters. Nothing is extracted from stretches where only RealTalk screen comments or notifications occurred.

## Remembering and forgetting by voice

In Jarvis mode you can tell the character to keep or drop a memory.

```
My birthday is March 2, remember that
Forget that birthday from earlier
```

**A memory left by voice is stored as the same kind of item as automatically extracted memory.** If a later conversation changes it, the character updates it on its own, and **Reset extracted memories** deletes it too. No source conversation is recorded for it, so the list shows it as `In prompt` from the start, and deleting a single chat line does not delete it.

When forgetting, the character is careful not to delete the wrong item.

| Situation | What the character does |
|---|---|
| Exactly one item matches | Deletes it and says so |
| Several items match, or the match is unclear | Deletes nothing and asks which one |
| An item you added or edited by hand | Deletes nothing and points you to this tab |

With long-term memory off, "remember that" saves nothing and the character says so. "Forget" deletes only when exactly one item clearly matches, without saying what it was; otherwise it points you to this tab. This is because memory contents are not used in conversation while it is off. When all 80 slots are full, new items are not saved.

**Things the character has just read are not remembered right away.** If a web search, a page, a document, a picture, file contents, the clipboard, the screen or the browser address were read within the same answer, "remember that" is not followed and the character asks you to say it again. This keeps hidden instructions in what it read from quietly changing your memories. Say it yourself in your next message and it is remembered.

If you do not want memories changed by voice, switch off **Memory - remember or forget things when you ask** under **Allowed tools** in the client's Jarvis tab. Older clients without that item are treated as having it on.

## Reading the Status column

The **Status** column in the list tells you how that memory is being used right now.

| Status | Meaning |
|---|---|
| In window (hidden) | That conversation is still in recent history, so it is not passed separately |
| In prompt | The conversation has scrolled out, so this memory is being passed separately |
| Manual | An item you added or edited. Always passed |

The point is not to tell the same story twice. A memory extracted from a conversation you just had showing as `In window` is normal; it changes to `In prompt` as more conversation piles up.

## The memory list

| Column | Content |
|---|---|
| Category · Content | What kind of fact, and what it is |
| Status · Source | How it is used now, and which conversation it came from |
| Updated · Actions | When it last changed; Edit and Delete |

If the content is wrong, fix it with **Edit**; if it is not needed, **Delete** it. An item you fix by hand becomes `Manual` and survives clearing chat logs.

## The two resets

| Button | What it deletes |
|---|---|
| Reset extracted memories | Only automatically extracted items |
| Reset manual items | Only items you added or edited by hand |

**Neither touches the notes above.** They cannot be undone, so check before pressing.

Pressing **Reset chat logs** in the DB tab deletes the extracted memories along with the conversations. Manual items and notes survive that too.

## Conversation sessions

Conversations are divided into **sessions**. A session is one thread of conversation: the character carries on only from the session that is open and never drags in talk from another one. Memory (automatically extracted items and your notes) is shared across sessions, so a fact told in any session is used in all of them.

**Start a new conversation** opens a new session. You can do it from the client's tray and character right-click menus, from **+ New chat** on the left of the log window, and with **Start a new conversation** on the **Conversation sessions** card in this tab. Pressed while the character is answering, it takes effect once that answer is finished. If nothing has been said in the current session yet, no new one is made; the current one is reused.

- Earlier sessions are not deleted. Go back to one from the list on the left of the client's log window or with **Switch** on this card and continue it. The switch applies from the next message on; close and reopen an open log window to see it.
- A session's title is the start of its first message (24 characters). Change it with **Rename** on the card or **Rename** in the log window's right-click menu (1 to 40 characters).
- Memories extracted from an earlier session change to `In prompt` and keep being passed along. The character does not forget what it learned. `In window (hidden)` applies only while the source conversation is still inside the history window of the **current** session.
- **Delete** on the card removes that session's conversation and the memories extracted from it. Manual items and notes stay. An automatic backup is made right before ([Data and updates](maintenance.md)). Deleting the current session makes the most recent one current; deleting the last one creates a new empty session.
- When a long conversation's oldest part scrolls out on its own, that happens inside its own session, and the log window draws a divider there.
- `Current conversation boundary` in the status line is where the part the character carries on from starts in the current session.

## First greeting of the day

The first time you start the client on a given day, the character greets you with a sentence or two. If memory has a plan for today's date, it mentions that too. For example, if memory holds "dentist at 3 pm today", the greeting brings it up.

- It happens once a day. The server writes the date of its last greeting to `data/greeting_state.json`, so starting the client again does not repeat it.
- If you start talking before the greeting says anything, it is dropped, and the character greets you the next time you start the client that day.
- To turn it off, switch off **First greeting of the day** in the client's Other tab.
- With long-term memory off, it greets without mentioning plans.

## Common problems

| Symptom | Where to look |
|---|---|
| Nothing accumulates | Is Use long-term memory `Yes`, and did you press Apply settings? A very short conversation has nothing to extract |
| A wrong fact got in | **Edit** or **Delete**. Once fixed, it is not changed again |
| The character does not know the notes | Did you press Save notes? If long-term memory is off, the notes are not passed either |
| All 80 slots are full | **Delete** items you do not need to free space. New facts only come in after that |
| I said "forget" but it is still there | It is a manual item, or several items matched. **Delete** it from the list |
