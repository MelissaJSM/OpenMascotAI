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

At the end of each conversation, the character picks out items on its own and saves them. If nothing new is said for 2 seconds after the last message, it counts as "finished" and extraction starts. Keep talking in the meantime and extraction is pushed back.

| Category | Examples |
|---|---|
| Personal info | Name, job, where you live |
| Preferences | Favourite food, things you dislike |
| Relationships | Family, friends, pets |
| Plans / schedule | Hospital next week, Friday meeting |
| Events | Took an exam today |
| Other | Anything that fits nowhere above |

One item is up to 120 characters. Nothing is extracted from stretches where only RealTalk screen comments or notifications occurred.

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

## Start a new conversation

Use this when you want to change the subject. Chat history and memories stay as they are; only the recent conversation the character follows is cleared. From the next message on, the character starts fresh instead of being pulled along by the earlier talk.

You can do it from the client's tray and character right-click menus, and with **Start a new conversation** in this tab. Pressed while the character is answering, it takes effect once that answer is finished.

- Chat history is not deleted. The client's log window draws a divider where the new conversation began.
- Memories extracted from the earlier conversation change to `In prompt` and keep being passed along. The character does not forget what it learned.
- The same divider is drawn where old parts of a long conversation scroll out on their own.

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
