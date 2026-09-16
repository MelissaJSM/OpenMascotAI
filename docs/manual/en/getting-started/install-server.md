# Installing the server

The server is where your character thinks. Chat, speech recognition, speech synthesis, emotion analysis, screen observation and web search all run here. Set it up **before** the character.

## What you need

| Item | Requirement |
|---|---|
| Operating system | Windows 10 or 11 (64-bit) |
| Python | 3.11 to 3.13 (3.13 recommended) |
| Graphics card | Vulkan capable, 8GB of memory or more recommended |
| Disk space | 30GB or more once models are installed |

Short on graphics memory? You can borrow an external AI service instead (API mode). Your conversations are then sent to that service and billed by usage.

You do not install a database. One is created automatically in the `data` folder on first run.

## Download

Get `OpenMascotAI-server-v<version>.zip` from the GitHub Release page and extract it wherever you like.

That folder is your **server folder**. Whenever this manual mentions `Models` or `data`, it means inside this folder.

## Set up Python

The server runs on Python. If you do not have it, install Anaconda and make a dedicated environment.

```
conda create -n openmascotai python=3.13
conda activate openmascotai
```

Then install the dependencies from inside the server folder.

```
python -m pip install -r requirements.txt -r Lib/GptSoVits/requirements_onnx.txt
```

This takes a few minutes. If it fails, check that your Python version is between 3.11 and 3.13.

## Open the control panel

With the same environment active, run this from the server folder.

```
python openmascotai.py
```

The **control panel** window opens. Everything server-related happens here from now on. Where a window cannot be shown, it opens in your default browser instead.

## Download the required files

The first time, you need to fetch the programs and models the AI uses. Go to the **Library** tab, open the **Required files** sub-tab and press **Download all**.

![Library tab](../images/server/library.png)

Seven things are downloaded.

| Item | What it does |
|---|---|
| llama.cpp (Vulkan) | The engine that runs the chat model |
| llama.cpp (CUDA 13.3) | The engine for NVIDIA cards |
| GptSoVits | Speech synthesis, the character's voice |
| FFmpeg | Converts the generated audio (Windows only) |
| Emotion analysis model | Reads the mood so expressions and tone match |
| Speech recognition model | Turns your microphone audio into text |
| Speaker recognition model | Listens only to your voice |

These are large. Leave it running until it finishes.

## Choose a chat model

The chat model is downloaded separately. In the same **Library** tab, open the **Gemma4_QAT** sub-tab and pick a size that fits your graphics memory. LoRA files, which give the character its manner of speech, are in the **LoRA** sub-tab.

To use a model you obtained elsewhere, drop it into `Models/LLM` **as a folder**. One folder is one model.

```
Models/
  LLM/
    my-downloaded-model/
      model.gguf
      mmproj-....gguf      (used for looking at images; picked up automatically)
```

Then select that folder from the **Model** dropdown in the **LLM** tab. If it is not listed, press **Refresh**.

## Start the server

Press **Start** in the **Monitoring** tab.

![Monitoring tab](../images/server/monitoring.png)

When the status squares at the top turn green, you are ready. Progress scrolls through the log below. A few yellow warnings are normal — they mean a newer version is available, or that the update check failed because there is no internet.

Next, install the character.
