# Devices

The tab you need when using the server from another computer or from glasses. If the server and the character app only ever run on the same computer, there is nothing to change here. From the top: the 'Connecting from other devices' card and the 'Connected devices' card.

![Devices tab](../images/server/devices.png)

## Connecting from other devices

On a fresh install the server accepts **only the character app on this computer**. To keep the server on one computer and show the character on another computer or device, go through this card in order.

1. Turn on 'Allow other devices' and press [Apply settings] at the bottom left. If the server is on, it restarts, and other devices on the same network (other PCs, glasses) can connect with the character app too. When it is off, only the character app on this computer connects
2. Open the firewall on the server computer. 'How to open the firewall ↗' at the top right of the card opens [Opening the firewall](../firewall.md) in a new window, with steps for Windows, Windows Server and Ubuntu
3. Click [Create] under 'Access code' to turn on an access code (below)
4. On the other device, enter the 'Address to enter in the character app' below and the access code on the 'Server connection' tab of the character app settings

Installs that already allowed other devices in an earlier version stay open as they were.

### Address to enter in the character app

This computer's network addresses are listed, each with its adapter name (Wi-Fi, Ethernet and so on) and a [Copy] button. With more than one address, the one normally used gets `Usually this one`. Enter it in the 'Server address' field on the 'Server connection' tab of the character app settings (port 3545).

- If you use a VPN, enter the Wi-Fi or Ethernet address, not the VPN one.
- If the saved settings still accept only this computer, it says `Right now only this computer can connect - allow other devices above and press [Apply settings]`.
- If there is no address at all, it says `Couldn't find this computer's network address`. Check the Wi-Fi or cable connection. The address list is read when the control panel opens, so open the control panel again after changing networks.
- If an advanced 'Listening addresses' value is set to one particular address, only that address is shown, and if that address no longer exists on this computer you are told so.

### Access code

When you leave other devices allowed, use an access code as well. With an access code on, other devices can connect only if they know it. The character app on this computer connects without it.

![Right after creating an access code](../images/server/server-devices-code.png)

| To | How |
|---|---|
| Turn it on | Click [Create]. The new code is shown **only once**, right there. [Copy] it, then click [Close]. Once closed, only its last four characters remain, and a saved code cannot be shown again |
| Change it | While it is on, the button reads [Create new]. Clicking [Create new] in 'Create a new access code?' means the old code can no longer be used for new connections. Enter the new code on the other devices again |
| Turn it off | Click [Turn off], then [Turn off] in 'Turn off the access code?'. The current code is deleted; to turn it on again you have to create a new code and enter it on the other devices |
| Where it goes | The 'Server connection' tab of the character app settings on the other device |

- The access code turns on and off the moment you click. Neither [Apply settings] nor a restart is needed. Devices already connected stay connected and are checked from their next connection.
- When other devices are allowed but there is no access code, the warning `With no access code, any device or program on the same network can connect to the server - and read or delete your chat history, or restart the server. Press [Create] to turn on an access code` appears. If you turned on 'Allow other devices' but have not pressed [Apply settings] yet, it warns ahead: `Once you press [Apply settings], any device or program on the same network can connect (and read or delete your chat history, or restart the server) - turn on an access code with [Create] first`. The other way round, if you turned it off but have not pressed [Apply settings] yet, it says `Right now any device or program on the same network can connect without an access code (…) - press [Apply settings] to allow only this computer`.
- If the file that stores the code cannot be written, you get `Couldn't create the access code: Couldn't write to the file - press it again in a moment. If it keeps happening, check that there is free disk space` (or `Couldn't turn off the access code: …` when turning it off), and the code stays as it was before you clicked.
- When the file that stores the code cannot be read for a moment (another program is holding it, or the file is damaged), the server does not treat the code as off. Other devices are refused meanwhile, and things go back to normal once the file can be read again. If the file stays damaged, [Create new] or [Turn off] writes it afresh.
- The code is stored in `data/secrets.json` in the server folder, encrypted with your Windows account. A folder moved to another Windows account or computer cannot read it and shows `On - this account can't read the code`. Click [Create new] or [Turn off].
- Backup files do not contain the access code.

## Connected devices

Each character app connected to the server right now gets a line. The list is read again every 5 seconds while this tab is visible.

- Each line shows the computer name the device sent, its type (PC or Glasses) and when it connected, such as `connected just now` or `connected 5 min ago`. A device on this computer gets `(this computer)`, and devices that send no name show as `This computer`, `Glasses` or their address. Hover over another device's line to see its address too.
- With nothing connected it says `No devices connected`.
- While the server is off it says `The server is off - press [Start] on Home and connected devices will show up here`.

The 'Connected character apps' line on the Home status card shows the same list on one line.

## With 'Show advanced' on

Turning on 'Show advanced' at the bottom left adds the 'Listening addresses' card: two fields, 'Main server address' and 'Voice file server address', each with its port next to it.

`0.0.0.0` means accepting on every network of this computer, and `127.0.0.1` means accepting from this computer only. Turning on 'Allow other devices' puts `0.0.0.0` in both fields; turning it off sets them back to `127.0.0.1` and locks them. To accept on one network only, you can type this computer's IP address on that network instead. A value that is neither an IP address nor a computer name is not saved by [Apply settings], and you are told why.

The ports (3545 and 3546) are not changed on screen. If you really need to, see 'Moving the ports' in [Troubleshooting](../troubleshooting.md#moving-the-ports).

## Making the character speak from another program

This section and the next one are technical notes for people writing their own programs.

Another program on this computer can send the character a notification to react to, for example when a build finishes or when home automation fires. The server must be running with a character app connected.

Send a POST request to `http://127.0.0.1:3545/notify` with a UTF-8 JSON body.

```json
{"text": "The build finished", "app": "Build server"}
```

| Field | Meaning |
|---|---|
| `text` | What to tell the character. Required, up to 2000 characters |
| `app` | Name of the sending program. If left out, it is treated as an external notification |

The character reacts in a sentence or two, as it does to a notification, and what it says is kept in the chat history. A notification that arrives while the character is still playing an answer may be held back or dropped by the character app, and if you talk to the character the notification gives way. A character app with 'Mute voice' on in its tray gets it without voice. The character app's do not disturb (set hours, programs, and 'Pause talking first for 30 min / 1 hour' in the tray) does not hold these notifications back, so pause the sending program when you do not want to be disturbed. With several character apps connected, each one makes and speaks its own reaction, and each is kept in the chat history.

| Response | Meaning |
|---|---|
| 202 | Accepted. The number of connected character apps comes back as `queued` |
| 409 | No character app is connected |
| 429 | More than 30 in a minute. Try again shortly |

A malformed body gets 400. By default only requests from this computer are accepted. To send from another device, turn the access code on and add the header below.

## Connecting from your own programs

With an access code on, add an `Authorization: Bearer <access code>` header to HTTP requests, and add `token=<access code>` to WebSocket and voice file addresses. Without the code, or with a wrong one, HTTP requests and voice files are refused with 401 and WebSocket connections with 403. After 10 wrong attempts from the same address within a minute, even the right code is refused for a while, and HTTP requests and voice files get 429 during that time. Requests from this computer are accepted without the code.

## Common problems

| Symptom | What to do |
|---|---|
| Another device is refused at once | 'Allow other devices' is off. Turn it on and press [Apply settings] |
| Another device waits a long time and then fails | The firewall is blocking it. Open ports 3545 and 3546 as described under 'How to open the firewall ↗' |
| The character app says the server refused the connection | The access code is wrong. Create a new code here with [Create new], [Copy] it and enter it on the 'Server connection' tab of the other device |
| It fails even on the same Wi-Fi | Check for a guest network or a setting that blocks devices from talking to each other, and connect to the router's regular network. See [Opening the firewall](../firewall.md#if-it-still-does-not-connect) |
| 'Connected devices' is empty | Check on Home that the server is on, and that 'Server address' on the character app's 'Server connection' tab matches the address above |
