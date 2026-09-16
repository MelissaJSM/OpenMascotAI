# Installing the client

The client is the character that appears on your desktop. Set up the [server](install-server.md) first.

## Download and run

Get `OpenMascotAI-v<version>-win64.zip` from the GitHub Release page and extract it wherever you like.

There is no installer. Just run `OpenMascotAI.exe` from the extracted folder. You can move the whole folder elsewhere and it will still work.

## Point it at the server

On first run it asks for the server address. If the server is on the **same computer**, leave the defaults and continue.

| Field | Default |
|---|---|
| Server IP | `localhost` |
| Server port | `3545` |

To reach a server on another machine, enter that machine's IP. To change it later, edit it in the **Server** tab of the settings window and press **Apply server settings**.

![Settings window, Server tab](../images/client/settings-server.png)

This tab also shows whether the connection is healthy. A green **Normal** under **Server status** means you are connected, and the **Server graphics card** card below shows which card the server is using and for what.

## Once the character appears

![The character on the desktop](../images/client/desktop.png)

Three things to know up front.

- **It does not appear in the taskbar.** It lives as a system tray icon (the notification area at the right of the taskbar). Settings, logs and everything else open from that icon's right-click menu.
- **Clicks pass through to the desktop** wherever there is no character or window. You can still click icons underneath it.
- Type in the box beside the character to start talking.

If the character ends up off-screen, use **Bring to center** in the tray menu.

## Automatic updates

On each start the client checks for a newer version, downloads it, applies it and restarts. To check manually, use the **Update** tab in the settings window.

The server updates separately, from the **Update** tab of the control panel. Client and server are meant to run at matching versions, so do not leave one behind for long.
