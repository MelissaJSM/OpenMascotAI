# Library

Where you download the programs and model files the AI uses. You come here once during installation, then again when a new version appears.

![Library tab](../images/server/library.png)

There are three sub-tabs at the top.

## Required files

Everything the server needs to run. **Download all** fetches them in one go.

| Item | What it does |
|---|---|
| llama.cpp (Vulkan) | Runs the chat model. Works on any graphics card |
| llama.cpp (CUDA 13.3) | For NVIDIA cards only. Faster |
| GptSoVits | Speech synthesis, the character's voice |
| FFmpeg | Converts the generated audio (Windows only) |
| Emotion analysis model | Reads the mood of what is said |
| Speech recognition model | Turns microphone audio into text |
| Speaker recognition model | Listens only to your voice |

Each row shows progress and status. Anything already installed shows its installed build beside the name.

If you do not have an NVIDIA card you can skip the CUDA entry. Downloading it anyway means it is ready if you change cards later.

## Gemma4_QAT

Where you download the chat model. Several sizes are offered, so pick one that fits your graphics memory.

Not sure which? Use **Estimated VRAM** in the [LLM tab](llm.md) as your guide. Download one, select it in the LLM tab, and if the estimate exceeds your capacity, drop to a smaller size.

## LoRA

A file that gives the character its manner of speech. It is saved inside the matching model folder and appears in the **LoRA** dropdown of the LLM tab.

LoRA files are tied to a particular model. Download the chat model first, then the LoRA that goes with it.

## New version notices

Sometimes a line like this appears in the Monitoring log.

```
[Update] A new llama.cpp (Vulkan) build b11000 is available (current b10903)
  — download it from Library -> Required files
```

Come here and download that entry again. **There is no hurry.** If everything is working, you can leave it.
