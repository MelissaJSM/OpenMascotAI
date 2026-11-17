# Memory

The tab that lets the character remember what it learns about you over the long term. This is different from the chat history. The chat history is "what was said", while memory is "what it learned about you from that". The 'Conversations' list for choosing and renaming past conversations is here too.

![Memory tab](../images/server/memory.png)

From the top: the 'Memory', 'Notes to remember', 'Memory list' and 'Conversations' cards, with a red 'Reset' card at the bottom.

## Turning memory on

Memory works while 'Use memory' on the 'Memory' card is `Yes`. It is `Yes` at first. With `No`, memories are neither made nor used in conversations. Turning it on or off is saved with [Apply settings].

Next to it you see how many are stored, such as `Memories: 12 (up to 80)`. 80 is the limit. When it is full no new memories are added; you can only edit or delete existing ones. While it is off, `off now, so the chat doesn't use it` is added. [Refresh] reads the list again.

A note under the card says `The 'Conversations' list - where you continue, rename or delete past conversations - is further down this tab.` with a [Jump down to Conversations] link. It takes you to the [Conversations](#conversations) card lower on the same tab.

## Notes to remember

Notes you write yourself. Put facts about you that the character should always know here.

```
My cat's name is Mochi. I'm moving on the 3rd of next month.
```

**What you write here goes into every conversation while memory is on.** You can write up to 2000 characters, and [Save] saves it immediately; [Apply settings] is not needed. The text box stops accepting input at 2000 characters, and the `0 / 2000` counter below it shows the current count. If you try to leave the tab without saving, it asks first, and the Memory tab gets a dot.

Write **only facts about yourself** here. To set the character's manner or behaviour, write it in the concept on the [Character](character.md) tab.

These notes **stay** when you delete the chat history or memories. To empty them, clear the box and click [Save].

## Memories picked up automatically

After each conversation the character picks out memories and saves them. When there is no new message for 2 seconds after the last one, it treats the conversation as finished and starts. If you keep talking or the character is still answering, it waits. With an external service, to cut down on calls, it gathers them and extracts once three new exchanges have happened or 90 seconds pass in silence.

| Category | Example |
|---|---|
| Personal info | Name, job, where you live |
| Preferences | Favourite food, dislikes |
| Relationships | Family, friends, pets |
| Plans / schedule | Hospital next week, a Friday meeting |
| Events | Took an exam today |
| Other | Anything that does not fit above |

Each memory is up to 120 characters. Nothing is extracted from stretches that are only RealTalk remarks about the screen or notifications.

## Memory list

The 'Memory list' shows content, category and date with [Edit] and [Delete]. With none yet it says `No memories yet - as you chat, the character picks up things about you`.

If a memory is wrong, fix it with [Edit]. The row turns into input boxes; change the content and category and click [Save], or [Cancel] to stop. An edited memory becomes one 'written by you': it survives deleting the chat history, and the character no longer changes it. To remove one, click [Delete] and confirm with [Delete] in 'Delete this memory?'. It cannot be undone.

## Remembering and forgetting by voice

In Jarvis mode you can tell the character to remember or forget something.

```
My birthday is March 2nd, remember that
Forget that birthday
```

**Memories added by voice are saved the same way as automatic ones.** If a later conversation changes the facts, the character updates them itself, and [Delete all memories taken from chats] deletes them too. Which conversation they came from is not recorded, so deleting a conversation does not delete them.

When forgetting, it takes care not to delete the wrong memory.

| Situation | What the character does |
|---|---|
| Exactly one memory matches | Deletes it and says so |
| Several match, or it is unclear | Deletes nothing and asks which one |
| A memory you wrote (one you edited in the Memory list) | Deletes nothing and tells you to delete it on this tab |

With memory off, "remember that" saves nothing and the character says so. "Forget that" deletes without repeating the content only when exactly one memory clearly matches; otherwise it tells you to delete it on this tab. That is because memories are not used in conversations while it is off. When 80 are stored, new ones are not saved.

**Things it has just read are not remembered right away.** If, in the same answer, it read web search results, a page, a document, a picture, file contents, the clipboard, the screen or a browser address, it does not follow "remember that" and asks you to say it again. This keeps hidden instructions in something it read from quietly changing its memories. If you say it again directly in your next message, it remembers.

If you do not want memories changed by voice, switch off **Memory - remember or forget things when you ask** under **Allowed tools** (with 'Show advanced' on) in the Jarvis tab of the character app settings window. Older character apps without that item are treated as having it on.

## Conversations

Conversations are kept as separate threads. The character follows only the conversation that is open now and does not pull in the others. Memories (automatic ones and 'Notes to remember') are shared by all conversations, so a fact you mention in one is used in every conversation.

The 'Conversations' list shows the title, last chat and actions; the conversation that is open now is marked `Current`.

![Conversations card](../images/server/server-conversations.png)

| Button | What it does |
|---|---|
| [Start a new conversation] | Opens a new conversation. Nothing is deleted (the previous one stays in the list), so it does not ask |
| [Continue] | Goes back to that conversation. The character app continues it from its next message |
| [Rename] | Enter a new name (1 to 40 characters) in the 'Rename conversation' dialog and click [Rename] |
| [Delete] | Deletes that conversation's history and the memories extracted from it |
| [Refresh list] | Reads the list again |

- A new conversation can also be started from the character app's tray menu, the right-click menu on the character and the chat history window. If you start one while the character is answering, it takes effect after that answer. If the current conversation has nothing in it yet, it is reused rather than a new one created.
- The title is filled in automatically from the start of the first message (24 characters).
- After switching with [Continue], close and reopen a chat history window that was already open in the character app.
- [Delete] opens a 'Delete the conversation …?' dialog that says what is deleted. With automatic backup on, a backup is made just before deleting, so it can be restored on the [Data](maintenance.md#backup) tab; with it off, it cannot be undone. If automatic backup is on but that backup cannot be made, nothing is deleted and you are told why. Memories you wrote and 'Notes to remember' stay. Deleting the current conversation makes the most recent one current, and deleting the last one creates a new empty conversation.
- When a conversation gets long and older parts drop out by themselves, they drop out only within that conversation, and the chat history window draws a divider at that point.

## Reset

The red 'Reset' card at the bottom. Deleted memories cannot be recovered. Two notes on the card explain the difference between the two buttons. The first reads `Memories taken from chats are the ones your character picked up from conversations on its own; memories you wrote are the ones you changed with [Edit] in the Memory list above. Deleted memories can't be brought back.` and the second `Neither button deletes the 'Notes to remember' text at the top - to clear it, empty that box and press [Save].`

| Button | Deletes | Keeps |
|---|---|---|
| [Delete all memories taken from chats] | Memories picked up automatically (including ones added by voice) | Memories you wrote, 'Notes to remember' |
| [Delete all memories you wrote] | Memories you changed with [Edit] in the Memory list | Memories taken from chats, 'Notes to remember' |

[Delete all memories taken from chats] asks once and [Delete all memories you wrote] asks twice. **Neither touches 'Notes to remember'.** To delete those notes, clear the box and click [Save].

[Delete all chat history] on the Data tab deletes the conversations together with the memories taken from them. Memories you wrote and 'Notes to remember' stay even then.

## First greeting of the day

The first time you start the character app on a given day, the character greets you with a line or two. If memory holds a plan for today, it mentions that too. If memory has "dentist at 3 pm today", for example, it brings it up while greeting you.

- It happens once a day. The server writes the date of its last greeting to `data/greeting_state.json`, so starting the character app several times does not repeat it.
- If you speak before it has said a word, the greeting is dropped and it greets you the next time you start it that day.
- To turn it off, turn off **Greet first on the day's first connection** on the 'General' tab of the character app settings window.
- With memory off, it greets you without mentioning plans.

## With 'Show advanced' on

Turning on 'Show advanced' at the bottom left adds three columns to the memory list and shows the 'Processing log' card.

| Column | Meaning |
|---|---|
| # | Memory number |
| Status | How the memory is used in conversations now (table below) |
| Source | The chat history entry it was taken from. Empty for memories you wrote |

| Status | Meaning |
|---|---|
| Hidden | The conversation it came from is still within the recent history of the current conversation, so it is not added separately |
| In use | The conversation has moved on, so this memory is added to conversations separately |
| Written by you | A memory you edited in the Memory list. Always added |

This is so the same thing is not passed on twice. A memory from a conversation you just had showing `Hidden` is normal; it turns `In use` as the conversation grows. Memories added by voice are `In use` from the start. Memories from earlier conversations turn `In use` when you move to another conversation and keep being used.

The 'Processing log' card shows one line, such as `Current conversation #n · Current conversation boundary: after chat entry #n · Extracted up to chat entry #m`, and a record of what was done on this tab. The boundary is where the part the character continues from begins in the current conversation, and 'Extracted up to' is the last chat entry memories were extracted from.

## Common problems

| Symptom | What to do |
|---|---|
| Nothing accumulates | Check that 'Use memory' is `Yes` and press [Apply settings]. A very short conversation has nothing to extract, so chat a bit more and click [Refresh] |
| A wrong fact got in | Fix it with [Edit] or [Delete] it. Edited memories do not change afterwards |
| The character does not know 'Notes to remember' | Check that you clicked [Save]. With memory off the notes are not passed on either, so set 'Use memory' to `Yes` and press [Apply settings] |
| It is full at 80 | [Delete] memories you do not need to make room. New facts come in only after that |
| You said "forget that" but it is still there | It is a memory you wrote, or several match. [Delete] it from the list |
