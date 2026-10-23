# Installing the character app

The character app is the character that appears on your desktop. Set up the [server](install-server.md) first.

## Download and run

Get `OpenMascotAI-v<version>-win64.zip` from the GitHub Release page and extract it wherever you like.

There is no installer. Just run `OpenMascotAI.exe` from the extracted folder. Settings and imported characters are stored inside this folder, so you can move the whole folder elsewhere and it will still work.

Extract it somewhere you can write to, such as your Documents folder. In a place you cannot write to, such as `C:\Program Files`, settings and characters are stored in your user folder (`AppData\LocalLow`) instead and automatic updates cannot run. When it starts, it tells you once that automatic updates will not work.

The first time you run it, Windows may show a **Windows protected your PC** window. That is because the program is not code-signed. Press **More info**, then **Run anyway**.

The small file that detects when you start and stop speaking (the voice detection file) is checked by the start screen on every start and downloaded from Hugging Face only when it is missing or damaged. If the release zip already contains it, nothing is downloaded. If the internet was blocked and it could not be fetched, press [Start without speech recognition] on the start screen; you can download it later from the 'Sound & mic' tab of the settings window.

## Point it at the server

If the server is on the **same computer**, there is nothing to do. Leave 'Server address' on the 'Server connection' tab of the settings window empty and it points at this computer, on port `3545`.

To reach a server on another machine, three things are needed.

1. On the server machine, turn on 'Allow other devices' on the 'Devices' tab of the control panel and press [Apply settings] (a running server restarts to pick it up). A freshly installed server at first accepts only the character app on its own computer. The address to enter is shown under 'Address to enter in the character app' on the same tab ([Devices](../server/devices.md))
2. Open ports 3545 and 3546 in the firewall on the server machine ([Opening the firewall](../firewall.md))
3. Enter that machine's address in 'Server address' on the 'Server connection' tab of this character app's settings window and press [Confirm] at the bottom. If the server has an access code turned on, put that code in the 'Access code' field too. If the server's port was changed, turn on 'Show advanced' and fill in 'Port' as well

![Settings window, Server connection tab](../images/client/settings-server.png)

Pressing [Confirm] closes the window and reconnects to the server. This tab also shows whether the connection is healthy. `Connected` under 'Server status' means you are connected. With 'Show advanced' on, the 'Server graphics cards' card shows which card the server is using and for what.

## Once the character appears

![The character on the desktop](../images/client/desktop.png)

When you start it, the start screen first looks for the server. If it cannot reach the server, it shows the cause and what to do, so follow it. What to do for each cause is in the [Character app manual](../client/guide.md#start-screen). Even if you start without the server, it connects on its own once the server is on.

Four things to know up front.

- **It does not appear in the taskbar.** It lives as a system tray icon (the notification area at the right of the taskbar). Settings, the chat history and everything else open from that icon. Right-clicking the character opens the same menu.
- **Clicks pass through to the desktop** wherever there is no character or window. You can still click icons underneath the character.
- Type in the box beside the character to start talking.
- Changes in the settings window are only saved when you press [Confirm] at the bottom. At first only the items you use often are shown; turn on 'Show advanced' at the bottom of the left menu for more.

If the character ends up off-screen, use 'Bring to center' in the tray menu.

## Automatic updates

On each start it checks for a newer version and, if there is one, asks [Update now] / [Later]. Choose [Later] and it will not ask about that version again, but will ask when a newer one comes out. To check manually, press [Check for updates] on the 'Update' tab of the settings window.

The server updates separately, from the 'Updates' tab of the control panel. The character app and the server are meant to run at matching versions, so do not leave one behind for long.

## Removing it

Deleting the folder alone leaves the Windows startup entry and files in your user folder behind. For the full steps, see **Removing and reinstalling** in [Data and updates](../server/maintenance.md).

Now move on to [First run](first-run.md) and start talking.
