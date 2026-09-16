# Memory

Lets the character remember what it learns about you over the long term. This is not the same as the conversation log: the log is "what was said", memory is "what was learned from it".

![Memory tab](../images/server/memory.png)

## Turning it on

**Use long-term memory** switches it on. With it off, nothing is extracted and nothing is used.

The number of stored items is shown beside it.

## Notes you write yourself

Facts you want the character to always know.

```
The user's cat is named Mochi. They are moving house on the 3rd of next month.
```

**Anything written here is passed along in every conversation.** Up to 2000 characters, saved with **Save note**.

Write only **facts about you** here. To direct the character's manner or behaviour, use the concept in the Character tab.

This note **survives** clearing the conversation log and resetting memory.

## Items extracted automatically

At the end of each conversation the character pulls out items on its own: personal details, tastes, relationships, commitments, things that happened.

The **State** column says how each item is being used.

| State | Meaning |
|---|---|
| In window (hidden) | The source conversation is still in recent history, so it is not sent separately |
| Exposed | The conversation has scrolled out, so this item is sent on its own |

The point is to avoid telling the model the same thing twice.

## The memory list

| Column | Contents |
|---|---|
| Category, content | What kind of fact it is and what it says |
| State, source | How it is used now and which conversation it came from |
| Updated, actions | When it last changed; edit and delete |

**Edit** fixes anything wrong, **Delete** removes what you do not need. Items you edited by hand survive clearing the conversation log.

## The two reset buttons

| Button | What it erases |
|---|---|
| Reset extracted memory | Only the automatically extracted items |
| Reset hand-written items | Only items you added or edited by hand |

**Neither touches the note at the top.** To empty the note, clear the text box and press **Save note**.

Neither can be undone, so check before you press.
