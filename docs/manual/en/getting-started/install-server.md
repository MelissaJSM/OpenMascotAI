# Installing the server

The server is where your character thinks. Chat, speech recognition, speech synthesis, emotion analysis, screen observation and web search all run here. Set it up **before** the character (the client).

## What you need

| Item | Requirement |
|---|---|
| Operating system | Windows 10 or 11 (64-bit) |
| Python | 3.11 to 3.13 (3.13 recommended) |
| Graphics card | Vulkan capable, 8GB of memory or more recommended. Any manufacturer |
| Disk space | A comfortable 30GB or more once models are installed |
| Internet | Needed during installation to fetch the engines and models. Not needed afterwards |

Short on graphics memory? That is fine. You can borrow an external AI service instead ([API mode](../server/api-mode.md)). Your conversations are then sent to that service and billed by usage.

You do not install a database. One is created automatically in the `data` folder on first run.

## Download

Get `OpenMascotAI-server-v<version>.zip` from the GitHub Release page and extract it wherever you like. A path without spaces or non-ASCII characters causes the fewest problems.

That folder is your **server folder**. Whenever this manual mentions `Models` or `data`, it means inside this folder.

## Set up Python

The server runs on Python. If you do not have it, the cleanest route is to install Anaconda (or Miniconda) and make a dedicated environment.

```
conda create -n openmascotai python=3.13
conda activate openmascotai
```

Then install the dependencies from inside the server folder.

```
python -m pip install -r requirements.txt -r Lib/GptSoVits/requirements_onnx.txt
```

This takes a few minutes. If it fails partway, first check that your Python version is between 3.11 and 3.13.

## Open the control panel

With the same environment active, run this from the server folder.

```
python openmascotai.py
```

The **control panel** window opens. Everything server-related happens here from now on. Where a window cannot be shown, it opens in your default browser instead.

The first time you open it, the required files are not there yet, so the Monitoring tab log shows several lines about missing files (`[필수 파일] ... 누락`). That is normal. You fetch them in the next step.

**Language** at the bottom left switches the control panel between Korean and English.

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

These are large. Leave it running until it finishes. Without an NVIDIA card the CUDA item fails or is skipped, which does not stop the server from starting.

## Choose a chat model

The chat model is downloaded separately. In the same **Library** tab, open the **Gemma4_QAT** sub-tab and pick a size that fits your graphics memory. The table in the [Library](../server/library.md) page tells you which one. LoRA files, which give the character its manner of speech, are in the **LoRA** sub-tab; download the one of the same size after the model.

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

**TTS and speech recognition are off at first.** To hear the voice, turn them on as described in [First run](first-run.md). We recommend confirming that text chat works before that.

Next, [install the client](install-client.md).
