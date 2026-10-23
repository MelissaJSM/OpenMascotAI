# Opening the firewall

How to keep the firewall on the server computer from blocking connections when you use the server from another computer or device. If the server and the character run on the same computer, you do not need this page.

## When you need this

| Case | Firewall |
|---|---|
| Server and character app on the same computer | Not needed. Traffic inside one computer is not blocked |
| Server used from another computer or device | Open the two ports below on the **server computer** |
| The character app's computer | Not needed. Every connection goes out from the character app to the server, and outgoing connections are allowed by default |

Only two ports are involved. Both are TCP.

| Port | What | Note |
|---|---|---|
| 3545 | Server: chat, speech recognition, notifications | The same value as 'Port' on the character app's 'Server connection' tab ('Show advanced') |
| 3546 | Voice file server: delivers the character's voice files | Without it, text arrives but no voice plays |

If you changed the ports, use the port shown under 'Address to enter in the character app' on the control panel's Devices tab (the main port) and the number one above it (the voice file port) instead. With 'Show advanced' on, the 'Listening addresses' card also shows both ports next to its fields. The other ports used by the chat model, the voice and the control panel stay inside the computer and are not opened.

## The whole sequence

1. On the **Devices** tab of the server's control panel, turn on 'Allow other devices' and press [Apply settings]. A running server restarts ([Devices](server/devices.md))
2. Open the firewall on the server computer as described on this page
3. Under 'Access code' on the same card, click [Create] to make an access code
4. In the character app on the other device, enter the server computer's address (shown under 'Address to enter in the character app' on the Devices tab) and the access code on the 'Server connection' tab of the settings window, then press [Confirm]. If the port was changed, turn on 'Show advanced' and fill in 'Port' too ([Installing the character app](getting-started/install-client.md))

## Windows 10 and 11

The first time the server starts after you allow other devices, a **Windows Security Alert** window appears asking on which networks to allow it. Check both **Private networks** and **Public networks**, then press **Allow access**. Windows often classifies a home network as public, so allowing private only can leave you blocked.

If you did not see the window or pressed **Cancel**, follow "Adding the rule yourself" below. If you pressed Cancel at some point, also read the block-rule row under "If it still does not connect".

## Windows Server

On Windows Server editions this window usually does not appear. The firewall is on and incoming connections are blocked, so until you add a rule no other device can reach the server at all. Add the rule as described in "Adding the rule yourself".

## Adding the rule yourself

Either method works. The single command is the fastest.

### One command

Right-click the Start button, open **Terminal (Admin)** or **Windows PowerShell (Admin)**, and paste:

```
netsh advfirewall firewall add rule name="OpenMascotAI Server" dir=in action=allow protocol=TCP localport=3545,3546 profile=any
```

`Ok.` means the rule is in. If you changed the ports, change the numbers after `localport=`. Without administrator rights the command is refused with a message that elevation is required; run it again from an administrator window.

| To | Command |
|---|---|
| See whether it is registered | `netsh advfirewall firewall show rule name="OpenMascotAI Server"` |
| Remove it | `netsh advfirewall firewall delete rule name="OpenMascotAI Server"` |

### In the firewall window

1. Open **Windows Security** → **Firewall & network protection** → **Advanced settings** at the bottom. Typing `wf.msc` in the Run box (Win+R) opens the same window
2. Select **Inbound Rules** on the left and press **New Rule** on the right
3. Rule type **Port** → **TCP**, **Specific local ports** `3545,3546`
4. **Allow the connection** → check all three profiles, **Domain, Private and Public**
5. Name it `OpenMascotAI Server` and finish

## When the network is marked Public

Windows gives each network a profile, private or public, and applies firewall rules per profile. A rule allowed for the private profile only is ignored on a network marked public. The command and the window steps above add the rule for every profile, so you can leave them as they are.

To change the network itself to private, open **Settings** → **Network & internet** → the connected network's **Properties** → **Network profile type** → **Private**. In an administrator PowerShell, `Get-NetConnectionProfile` shows the current classification and `Set-NetConnectionProfile -InterfaceAlias "Ethernet" -NetworkCategory Private` changes it; the quoted name is the network adapter.

## Ubuntu

Ubuntu's firewall is ufw, and it starts out disabled. Check its state first.

```
sudo ufw status
```

`Status: inactive` means the firewall blocks nothing and there is nothing to do. If it says `Status: active`, allow the two ports.

```
sudo ufw allow 3545/tcp comment 'OpenMascotAI Server'
sudo ufw allow 3546/tcp comment 'OpenMascotAI Server'
```

Run `sudo ufw status` again and both lines show `ALLOW`. To remove them, use `sudo ufw delete allow 3545/tcp` and `sudo ufw delete allow 3546/tcp`.

On distributions that use firewalld instead of ufw, it is these two lines.

```
sudo firewall-cmd --permanent --add-port=3545/tcp --add-port=3546/tcp
sudo firewall-cmd --reload
```

## Checking that it worked

With the server running, open `http://SERVER-IP:3545/health` in a browser on the **other device**. If the server's IP is 192.168.0.10, that is `http://192.168.0.10:3545/health`.

| What you see | Meaning |
|---|---|
| `{"status":"ok", ...}` | Pass. The firewall is open and the server is ready |
| `{"status":"warming_up"}` | Reached. The model is still loading; try again shortly |
| 401 | Reached. An access code is on and the browser was simply refused |
| `Connection refused` right away | Not the firewall. 'Allow other devices' on the server's Devices tab is off. Turn it on and press [Apply settings] |
| A long wait, then failure | The firewall is blocking. Check the rule and the ports again |

When 'Server status' on the 'Server connection' tab of the character app's settings window starts with `Connected`, you are done.

## If it still does not connect

| Symptom | Cause and what to do |
|---|---|
| Refused immediately | 'Allow other devices' on the server's Devices tab is off (the listening address is `127.0.0.1`). Turn it on and press [Apply settings] |
| Timeout | No rule, or the ports differ. Check the rule's ports with the show command above |
| You pressed **Cancel** on the Windows alert earlier | That created a rule that **blocks** `python.exe`, and block rules win over port allows. In **Inbound Rules**, delete the python entries with the red block icon, or check Private and Public on the python line under **Allow an app through firewall** |
| `Server: the access code is wrong` | Enter the server's access code in the 'Access code' field on the character app's 'Server connection' tab and press [Confirm]. If you lost the code, make a new one with [Create new] on the Devices tab |
| Same Wi-Fi but still nothing | Guest networks and AP isolation block traffic between devices. Join the router's normal network |
| You want to connect from outside the home | That needs port forwarding on the router, which is outside this manual. If you open it, always turn the **access code** on |

## Security

Keep an **access code** on while other devices are allowed; only devices that know it get in. When you stop using other devices, turn 'Allow other devices' on the Devices tab off, press [Apply settings], and remove the firewall rule with the delete command above. What leaves the computer is described in [Privacy and network](privacy.md).
