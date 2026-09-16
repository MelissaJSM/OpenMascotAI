# Installing the client

The client is the character that appears on your desktop. Set up the [server](install-server.md) first.

## Download and run

Get `OpenMascotAI-v<version>-win64.zip` from the GitHub Release page and extract it wherever you like.

There is no installer. Just run `OpenMascotAI.exe` from the extracted folder. Settings and imported characters are stored inside this folder, so you can move the whole folder elsewhere and it will still work.

On first run it downloads a small voice model that detects when you start and stop speaking. If the internet is blocked, you can fetch it later from the **Voice** tab of the settings window.

## Point it at the server

If the server is on the **same computer**, there is nothing to do. The defaults already point at it.

| Field | Default |
|---|---|
| Server IP | `localhost` |
| Server port | `3545` |

To reach a server on another machine, enter that machine's IP in the **Server** tab of the settings window and press **Apply**. Ports 3545 and 3546 must be open in the firewall on the server machine.

![Settings window, Server tab](../images/client/settings-server.png)

This tab also shows whether the connection is healthy. A green `OK` under **Server status** means you are connected, and the **Server GPU** card below shows which card the server is using and for what.

## Once the character appears

![The character on the desktop](../images/client/desktop.png)

Four things to know up front.

- **It does not appear in the taskbar.** It lives as a system tray icon (the notification area at the right of the taskbar). Settings, logs and everything else open from that icon. Right-clicking the character opens the same menu.
- **Clicks pass through to the desktop** wherever there is no character or window. You can still click icons underneath the character.
- Type in the box beside the character to start talking.
- Changes in the settings window are only saved when you press **Confirm** at the bottom.

If the character ends up off-screen, use **Bring to center** in the tray menu.

## Automatic updates

On each start the client checks for a newer version and, if there is one, asks **Update now / Later**. To check manually, use the **Update** tab in the settings window.

The server updates separately, from the **Update** tab of the control panel. Client and server are meant to run at matching versions, so do not leave one behind for long.

Now move on to [First run](first-run.md) and start talking.
