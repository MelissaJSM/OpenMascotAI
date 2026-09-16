# Data and updates

Backing up conversations and moving the server to a newer version. This page covers the **DB**, **Update** and **About Me** tabs together.

## Backing up your data (DB tab)

![DB tab](../images/server/sql.png)

Conversations, settings and memories all live in a single database file. Its location is shown at the top under **DB file path**.

| Button | What it does | Note |
|---|---|---|
| Export DB (backup) | Saves the current state to a file | Always safe |
| Import DB (restore) | Restores from a backup file | Only with the main server stopped |

On restore the existing database is backed up automatically inside the `data` folder, so a bad restore can be undone.

**Export before moving machines or reinstalling.** That one file carries your conversations and memories with you.

## The DB browser

Lower in the same tab you can look at the database directly. Pick a table from the **Table** dropdown.

Double-click a cell to edit it. Enter saves, Shift+Enter adds a line break, Esc cancels.

**Rows can only be deleted from the `logs` table.** Treat the others as read-only.

## Three kinds of reset

The red buttons cannot be undone, so check what goes before pressing.

| Button | What is erased | What stays |
|---|---|---|
| Delete selected rows | The log rows you picked | Everything else |
| Clear conversation log | Conversations and memories extracted from them | Hand-written memories, settings |
| Reset server settings | Server settings | Conversations, memories |

**Clearing the conversation log also removes the memories extracted from it.** Your own note and any items you edited by hand remain.

## Updating the server (Update tab)

![Update tab](../images/server/update.png)

**Check latest version** looks for a new release on GitHub. If there is one, **Update now** downloads and applies it.

**The server stops briefly** while it is applied and the control panel restarts. Do not do this mid-conversation.

`Check failed — HTTP Error 404` means there is no release yet or no internet. It is not an error on your side.

The client updates separately, from the **Update** tab of its settings window. **The two are meant to run at matching versions**, so do not leave one behind for long.

## About Me

![About Me tab](../images/server/about.png)

Lists the external libraries and models this program uses along with their licences. Developer contact and the GitHub link are here too.
