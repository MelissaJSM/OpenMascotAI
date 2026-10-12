# Installing the server

The server is where your character thinks. Chat, speech recognition, speech synthesis, emotion analysis, screen observation and web search all run here. Set it up **before** the character (the client).

## What you need

| Item | Requirement |
|---|---|
| Operating system | Windows 10 or 11 (64-bit) |
| Python | 3.12 or later (3.13 recommended) |
| Graphics card | Vulkan capable, 8GB of memory or more recommended. Any manufacturer |
| Disk space | A little over 2.5GB for the required files alone (a little over 3.5GB with CUDA for NVIDIA). A comfortable 30GB or more once chat models are installed |
| Internet | Needed during installation to fetch the engines and models. Not needed afterwards |
| Microsoft C++ Build Tools | Needed for the voice (TTS). Some packages of the voice engine are compiled while they install |
| WebView2 Runtime | Needed to show the control panel in its own window. Without it the panel opens in your default browser |

Short on graphics memory? That is fine. You can borrow an external AI service instead ([API mode](../server/api-mode.md)). Your conversations are then sent to that service and billed by usage. Used that way, there is far less to download (see [Using API mode only](#using-api-mode-only) below).

You do not install a database. One is created automatically in the `data` folder on first run.

## Download

Get `OpenMascotAI-server-v<version>.zip` from the GitHub Release page and extract it wherever you like. A path without spaces or non-ASCII characters causes the fewest problems.

The server keeps its database, engines and models inside this folder. Avoid places you cannot write to, such as `C:\Program Files`. Models run to tens of GB, so a synced folder such as OneDrive is best avoided too.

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

The **control panel** window opens. Everything server-related happens here from now on. If it opens in your default browser instead of a window, this computer does not have the WebView2 Runtime. The control panel still works; closing the browser tab does not stop it, so press **Quit** at the bottom left when you are done. To get the dedicated window, install the Microsoft Edge WebView2 Runtime and run it again.

The first time you open it, the required files are not there yet, so the Monitoring tab log shows several lines about missing files (`[필수 파일] ... 누락`). That is normal. You fetch them in the next step.

**한국어 / English** at the bottom left switches the control panel between Korean and English.

**To start it again another day**, open Anaconda Prompt and type `cd /d <server folder>`, then `conda activate openmascotai`, then `python openmascotai.py`. Turn on the two [automatic start](../server/monitoring.md) boxes in the Monitoring tab and the control panel and server come up by themselves when you sign in to Windows.

## Download the required files

The first time, you need to fetch the programs and models the AI uses. Go to the **Library** tab, open the **Required files** sub-tab and press **Download all**.

![Library tab](../images/server/library.png)

Seven things are downloaded.

| Item | What it does |
|---|---|
| llama.cpp (Vulkan) | The engine that runs the chat model |
| llama.cpp (CUDA) | The engine for NVIDIA cards. Optional |
| GptSoVits | Speech synthesis, the character's voice |
| FFmpeg | Converts the generated audio (Windows only) |
| Emotion analysis model | Reads the mood so expressions and tone match |
| Speech recognition model | Turns your microphone audio into text |
| Speaker recognition model | Listens only to your voice |

Leave it running until it finishes. If the connection drops it retries twice on its own; an item that still fails turns red, and **Try again** continues from where it stopped. GptSoVits, FFmpeg and the model files are checked against their hashes after downloading. Without an NVIDIA card the CUDA item is shown as unavailable, which does not stop the server from starting. See [Library](../server/library.md) for the details.

## Install the voice engine packages

After GptSoVits is downloaded, install the packages the voice engine uses. Their list (`Lib/GptSoVits/requirements_onnx.txt`) comes inside GptSoVits, so this cannot be done before the engine is downloaded. Leave the control panel running, open a second Anaconda Prompt and run this from the server folder.

```
conda activate openmascotai
python -m pip install -r Lib/GptSoVits/requirements_onnx.txt
python -m nltk.downloader averaged_perceptron_tagger_eng averaged_perceptron_tagger cmudict
```

- `eunjeon` and `jieba_fast` in that list are compiled while they install, so **Microsoft C++ Build Tools** must be present. Without them this step stops with a compile error. In the Visual Studio Build Tools installer choose **Desktop development with C++**, install it, then run the same command again.
- The last line fetches data used when reading sentences that contain English.
- If you will not use the voice, you can skip this. TTS is off at first; install these any time before you turn TTS on.

If you turn TTS on without this step, the server stops while starting and the Monitoring tab shows `[진단] 원인: 파이썬 패키지 누락` (diagnosis: a Python package is missing). Run the commands above then.

## Choose a chat model

The chat model is downloaded separately. In the same **Library** tab, open the **Gemma4_QAT** sub-tab and pick a size that fits your graphics memory. The table in the [Library](../server/library.md) page tells you which one. LoRA files, which give the character its manner of speech, are in the **LoRA** sub-tab; download the one of the same size after the model. Rows marked `Coming soon` have not been uploaded yet and cannot be downloaded. Until then, add a model you obtained yourself or use [API mode](../server/api-mode.md).

To use a model you obtained elsewhere, drop it into `Models/LLM` **as a folder**. One folder is one model.

```
Models/
  LLM/
    my-downloaded-model/
      model.gguf
      mmproj-....gguf      (used for looking at images. Must be present)
```

Then select that folder from the **Model** dropdown in the **LLM** tab. If it is not listed, press **Refresh**. Check that **Estimated VRAM** below fits inside your card's memory now, and you will avoid a failed start later.

## Start the server

Press **Start** in the **Monitoring** tab.

![Monitoring tab](../images/server/monitoring.png)

When the status lights at the top turn green, you are ready. Loading the model into memory can take tens of seconds. Progress scrolls through the log below. A few yellow warnings are normal — they mean a newer version is available, or that the update check failed because there is no internet.

If it stops with a red line, find the `[진단] 원인:` line and see [Troubleshooting](../troubleshooting.md).

On a fresh install the server accepts only clients on this computer, so Windows Firewall usually does not ask anything. If you turn on [Allow other devices](../server/monitoring.md) in the Monitoring tab, the firewall may ask for permission when the server starts. Allow it for both private and public networks; Windows often classifies a home network as public. Where no window appears, such as on Windows Server or Ubuntu, open the ports yourself as described in [Opening the firewall](../firewall.md). If you only use this computer, you do not have to allow it.

**TTS and speech recognition are off at first.** To hear the voice, turn them on as described in [First run](first-run.md). We recommend confirming that text chat works before that.

## Using API mode only

If you chat only through an external AI service, without a graphics card, there is far less to download. In API mode the chat model engine (llama.cpp) is not started, and TTS and speech recognition are not used until you turn them on.

1. Follow [Set up Python](#set-up-python) and open the control panel
2. In the Library tab, download only the **Emotion analysis model**. The server starts without it too (a confirmation asks once when you start), but the expression and tone of voice are always neutral
3. Press **API** at the top right of the Monitoring tab, set the service, key and model as described in [API mode](../server/api-mode.md), then press **Apply settings**
4. Press **Start**. API mode counts as ready once the emotion analysis model and the service, key and model are in place, so it starts right away without a confirmation. Line ① of the Getting started card also counts only what this mode needs, as in `1/1 ready (only what API mode needs)`

Download more only when you turn more features on.

| To turn on | Also download |
|---|---|
| Voice (TTS) | GptSoVits and the [voice engine packages](#install-the-voice-engine-packages). FFmpeg to change the speaking speed |
| Speech recognition | llama.cpp (Vulkan) and the speech recognition model. Speech recognition runs on llama.cpp too |
| Listening only to your voice | The speaker recognition model |

Once you turn on TTS or speech recognition and press **Apply settings**, that feature's engine files join the readiness check: GptSoVits for TTS, and llama.cpp (Vulkan) with the speech recognition model for speech recognition. FFmpeg and the speaker recognition model are left out of the check, because the server starts without them.

**Start the server with the control panel** (automatic start) uses the same check. It holds the server back only when the emotion analysis model or a turned-on feature's files are missing, or the API key or model is not set; in that case download what is missing or start the server yourself from the Monitoring tab.

Next, [install the client](install-client.md).
