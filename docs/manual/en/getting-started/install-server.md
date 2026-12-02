# Installing the server

The server is where your character thinks. Chat, speech recognition, the voice, emotion analysis, RealTalk (watching the screen and speaking first) and web search all run here. Set it up **before** the character app.

## What you need

| Item | Requirement |
|---|---|
| Operating system | Windows 10 or 11 (64-bit) |
| Python | 3.12 or later (3.13 recommended) |
| Graphics card | Vulkan capable, 8GB of memory or more recommended. Any manufacturer |
| Disk space | A little over 2.5GB for the required files alone (a little over 3.5GB with the NVIDIA-only chat engine). A comfortable 30GB or more once chat models are installed |
| Internet | Needed during installation to fetch the engines and models. Not needed afterwards |
| Microsoft C++ Build Tools | Needed for the voice. Some packages of the voice engine are compiled while they install |
| WebView2 Runtime | Needed to show the control panel in its own window. Without it the panel opens in your default browser |

Short on graphics memory? That is fine. You can borrow an external AI service instead ([Chat model - external service](../server/api-mode.md)). Your conversations are then sent to that service and billed by usage. Used that way, there is far less to download (see [Using an external service only](#using-an-external-service-only) below).

There is no separate data file to install. It is created automatically in the `data` folder on first run.

## Download

Get `OpenMascotAI-server-v<version>.zip` from the GitHub Release page and extract it wherever you like. A path without spaces or non-ASCII characters causes the fewest problems.

The server keeps its data file, engines and models inside this folder. Avoid places you cannot write to, such as `C:\Program Files`. Models run to tens of GB, so a synced folder such as OneDrive is best avoided too.

That folder is your **server folder**. Whenever this manual mentions `Models` or `data`, it means inside this folder.

## Set up Python

The server runs on Python. Making a Python environment just for this server keeps things clean. These steps use Miniconda (or Anaconda).

1. Download and install **Miniconda** from the Anaconda website (anaconda.com)
2. Open **Anaconda Prompt** from the Start menu. Type every command below into this window
3. Move into the server folder. If you extracted it to `D:\OpenMascotAI\server`, for example, type

```
cd /d D:\OpenMascotAI\server
```

4. Create the environment and switch to it

```
conda create -n openmascotai python=3.13
conda activate openmascotai
```

5. Install the packages the server needs

```
python -m pip install -r requirements.txt
```

This takes a few minutes. If it fails partway, first check with `python --version` that Python is 3.12 or later. The packages the voice engine uses are installed separately, after you download the engine ([below](#install-the-voice-engine-packages)).

## Open the control panel

In the same window (with the environment still active), run this.

```
python openmascotai.py
```

The **control panel** window opens. Everything server-related happens here from now on. If it opens in your default browser instead of a window, this computer does not have the WebView2 Runtime. The control panel still works; closing the browser tab does not stop it, so press [Quit] at the bottom left when you are done. To get the dedicated window, install the Microsoft Edge WebView2 Runtime and run it again.

**Leave the Anaconda Prompt window you typed the command into open.** Closing it shuts down the control panel and the server with it. When you are done, close the control panel window or press [Quit] at the bottom left.

The first time you open it, the 'First-time setup' card at the top of [Home](../server/monitoring.md) lists what to do before you can start the server. The required files are not there yet, so you begin with ① Download the required files, in the next step.

![First-time setup card](../images/server/server-home-setup.png)

'한국어 / English' at the bottom left switches the control panel between Korean and English.

**To start it again another day**, open Anaconda Prompt and type `cd /d <server folder>`, then `conda activate openmascotai`, then `python openmascotai.py`. Turn on the two boxes on the ['Auto start'](../server/monitoring.md#auto-start) card on Home and the control panel and server come up by themselves when you sign in to Windows.

## Download the required files

The first time, you need to fetch the engines and models the server uses. Click [Go to Downloads] on step ① of 'First-time setup', or go to the **Downloads** tab, and press [Download all] on the 'Required files' sub-tab.

![Downloads tab](../images/server/library.png)

Seven things are downloaded.

| Item | What it does |
|---|---|
| Chat engine (any graphics card) | The engine that runs the chat model |
| Chat engine (NVIDIA only, optional) | A faster engine for NVIDIA cards. Optional |
| Voice engine | Makes the character's voice |
| Audio converter | Converts the generated audio and adjusts the speaking speed (Windows only) |
| Emotion analysis model | Reads the mood so expressions and tone of voice match |
| Speech recognition model | Turns your microphone audio into text |
| My-voice recognition model | Listens only to your voice |

Leave it running until it finishes. If the connection drops it retries twice on its own; an item that still fails is marked as failed, and [Try again] continues from where it stopped. The voice engine, audio converter and model files are checked against their hashes after downloading. Without an NVIDIA card the 'Chat engine (NVIDIA only, optional)' is shown as unavailable, which does not stop the server from starting. See [Downloads](../server/library.md) for the details.

Step ① of 'First-time setup' counts only what your current settings need. The optional NVIDIA-only chat engine, and the files used only by the voice or speech recognition while that feature is off (the voice engine and audio converter; the speech recognition model and the my-voice recognition model), can be missing and the server still starts. If you plan to turn those features on later, download them now as well.

## Install the voice engine packages

After the 'Voice engine' is downloaded on the Downloads tab, install the packages the voice engine uses. Their list (`Lib/GptSoVits/requirements_onnx.txt`) comes inside the voice engine, so this cannot be done before the engine is downloaded. Leave the control panel running, open a second Anaconda Prompt and run this from the server folder.

```
conda activate openmascotai
python -m pip install -r Lib/GptSoVits/requirements_onnx.txt
python -m nltk.downloader averaged_perceptron_tagger_eng averaged_perceptron_tagger cmudict
```

- `eunjeon` and `jieba_fast` in that list are compiled while they install, so **Microsoft C++ Build Tools** must be present. Without them this step stops with a compile error. In the Visual Studio Build Tools installer choose **Desktop development with C++**, install it, then run the same command again.
- The last line fetches data used when reading sentences that contain English.
- If you will not use the voice, you can skip this. The voice is off at first; install these any time before you turn it on.

If you turn the voice on without this step, the server stops while starting and the 'Something went wrong' card on Home says `A component the voice engine needs is not installed`. Run the commands above, then start the server again.

## Choose a chat model

The chat model is downloaded separately. In the same **Downloads** tab, open the 'Qwen3.8 27B' sub-tab and pick one size that fits your graphics memory (the smallest, 1-bit, needs around 12GB; 4-bit, a good balance of quality and size, needs around 24GB). While no chat model is downloaded, [Go download a chat model] on step ② of 'First-time setup' opens this sub-tab directly. The table on the [Downloads](../server/library.md#chat-models) page tells you which one. If your graphics memory is short, add a smaller model you obtained yourself or use an [external service](../server/api-mode.md). The character style (LoRA), which gives the character its way of talking, is on the 'Character style (LoRA)' sub-tab; download the row of the same size after the model (currently Hiyori's style). Without one, the character talks in its original style.

To use a model you obtained elsewhere, drop it into `Models/LLM` **as a folder**. One folder is one model.

```
Models/
  LLM/
    my-downloaded-model/
      model.gguf
      mmproj-....gguf      (used for looking at images. Must be present)
```

Then choose that folder under 'Chat model' on the **Chat model** tab and press [Apply settings]. If it is not listed, press [Refresh list]. Check now that the 'Graphics memory' estimate below says `enough room`, and you will avoid a failed start later.

## Set up the character

This is step ③ of 'First-time setup'. A new install already has the default character **Hiyori** (character name `히요리` and Hiyori's character concept), so ③ is done from the start and you can keep it. To use a different character, change the character name and character concept on the [Character](../server/character.md) tab before you start the server and press [Apply settings]. When conversations run on this computer, [Create concept] only works **while the server is off**, so it is easiest to do it now. How to fill in the fields is in [First run](first-run.md#set-up-the-character). You can also change it later.

## Start the server

Click [Start] on **Home** (the [Start] on step ⑤ of 'First-time setup' does the same).

![Home](../images/server/monitoring.png)

When the sentence on the status card changes to `Ready - you can talk to your character` and the dot turns green, you are ready. Loading the model into memory can take tens of seconds; meanwhile it shows what it is doing, such as `Starting… loading the chat model`.

If it fails to start, the 'Something went wrong' card right under the status card gives the cause and what to do, with a button that takes you to the place to fix it. Common causes are collected in [Troubleshooting](../troubleshooting.md#the-server-will-not-start).

On a fresh install the server accepts only the character app on this computer, so Windows Firewall usually does not ask anything. If you turn on 'Allow other devices' on the [Devices](../server/devices.md) tab, the firewall may ask for permission when the server starts. Allow it for both private and public networks; Windows often classifies a home network as public. Where no window appears, such as on Windows Server or Ubuntu, open the ports yourself as described in [Opening the firewall](../firewall.md). If you only use this computer, you do not have to allow it.

**The voice and speech recognition are off at first.** To hear the voice, turn them on as described in [First run](first-run.md). We recommend confirming that text chat works before that. Once 'First-time setup' is finished, the bottom of Home also shows a line saying the voice and speech recognition are still off, with a [Go to Voice & listening] button.

## Using an external service only

If you chat only through an external AI service, without a graphics card, there is far less to download. With an external service the chat engine is not started, and the voice and speech recognition are not used until you turn them on.

1. Follow [Set up Python](#set-up-python) and open the control panel
2. On the Downloads tab, download only the 'Emotion analysis model'. The server starts without it too (a confirmation asks once when you start), but the expression and tone of voice are always neutral
3. Click [External service (API)] at the top of the Chat model tab, set the service, key and model as described in [Chat model - external service](../server/api-mode.md#setting-it-up), then press [Apply settings]
4. Click [Start] on Home. With an external service it counts as ready once the emotion analysis model and the service, key and model are in place, so it starts right away without a confirmation. Step ① of 'First-time setup' also counts only what this mode needs, as in `1/1 downloaded (only what the external service needs)`

Download more only when you turn more features on.

| To turn on | Also download |
|---|---|
| Voice | The 'Voice engine' and the [voice engine packages](#install-the-voice-engine-packages). The 'Audio converter' to change the speaking speed |
| Speech recognition | The 'Chat engine (any graphics card)' and the 'Speech recognition model'. Speech recognition runs on the chat engine too |
| Respond to my voice only | The 'My-voice recognition model' |

Once you turn on the voice or speech recognition and press [Apply settings], that feature's engine files join the readiness check: the 'Voice engine' for the voice, and the 'Chat engine (any graphics card)' with the 'Speech recognition model' for speech recognition. The 'Audio converter' and the 'My-voice recognition model' are left out of the check, because the server starts without them.

'Start the server with the control panel' in 'Auto start' on Home uses the same check. It holds the server back only when the emotion analysis model or a turned-on feature's files are missing, or the API key or model is not set; in that case download what is missing or click [Start] on Home yourself.

Next, [install the character app](install-client.md).
