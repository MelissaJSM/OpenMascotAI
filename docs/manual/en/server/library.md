# Library

Where you download the programs and model files the AI uses. You visit once on first install, and come back when a new version is out.

![Library tab](../images/server/library.png)

There are three sub-tabs at the top.

## Required files

Things the server cannot run without. **Download all** fetches them in one go.

| Item | What it does |
|---|---|
| llama.cpp (Vulkan) | The engine that runs the chat model. Works on every graphics card |
| llama.cpp (CUDA) | Engine for NVIDIA cards only. Faster |
| GptSoVits | Speech synthesis that makes the voice |
| FFmpeg | Converts the generated sound (Windows only) |
| Emotion analysis model | Reads the emotion in the words |
| Speech recognition model | Turns microphone audio into text (Qwen3-ASR 0.6B) |
| Speaker recognition model | Listens to your voice only |

Each item shows progress, speed and time remaining. If it is already installed, the installed build number appears beside the title.

**llama.cpp always downloads the latest release.** Downloading again replaces it with the new version. For CUDA, the CUDA 12.x or 13.x build (the newest one in the release) is chosen automatically by your driver version, and the installed version is shown in the title. If the driver is too old or there is no NVIDIA card, the reason is shown in the title and it cannot be downloaded.

If you do not have an NVIDIA card, you can skip the CUDA item. The required files check treats it as `optional`, so it never blocks the server from starting.

Where the files come from is written up in [Privacy and network](../privacy.md).

## Gemma4_QAT

![Gemma4_QAT sub-tab](../images/server/library-qat.png)

Where you download the model for conversation. There are five sizes, so pick the one that fits your graphics memory. A rough guide:

| Model | For which computer |
|---|---|
| Gemma4 E2B / E4B | Cards with around 8GB. Light and fast |
| Gemma4 12B | 12 to 16GB cards |
| Gemma4 26B-A4B | Around 24GB. Only part of it takes part in each computation, so it is fast for its size |
| Gemma4 31B | 24GB or more. The smartest and the heaviest |

The exact figure comes from **Estimated VRAM** in the LLM tab after downloading. It varies a lot with context length and the auxiliary model settings, so treat the table above only as a starting point.

Once downloaded, the core and mmproj land together in `Models/LLM/<model name>/`.

If it exceeds capacity, step down one size. Forcing a big model in until memory saturates is actually slower than running a smaller one with room to spare.

## LoRA

![LoRA sub-tab](../images/server/library-lora.png)

Files that give the character its manner of speech. Two characters (Lucia and Hiyori) times five model sizes makes ten. Once downloaded, each is stored inside the matching model folder and appears in the **LoRA** dropdown of the LLM tab.

A LoRA must match its model. **Download the chat model you intend to use first,** then the LoRA for that size. Hover over a row to see the location and file naming rule.

A LoRA changes only the manner of speech. The character's name, personality and relationship are set in the [Character tab](character.md).

## New version notices

A line like this sometimes appears in the Monitoring tab log.

```
[업데이트] llama.cpp (Vulkan) 새 버전 b11000 출시 (현재 b10903)
  — 라이브러리 탭 -> 필수 파일에서 다운로드하세요
```

It means a new llama.cpp build is out (the installed build is in parentheses) and it can be downloaded from Library > Required files. Come here and download that item again. **It is not urgent.** If things are working, leaving it alone is fine. You can download while the server is running, but the new engine is used from the next restart.

## Common problems

| Symptom | Where to look |
|---|---|
| The download stalls | **Cancel**, then **Download** again. A half-finished `.part` file is resumed or fetched again automatically |
| The required files check says `손상 의심` (suspected damage) | Download that item again and it is repaired |
| The CUDA item says `Requires NVIDIA driver ... or later` | Update the NVIDIA driver, or just use Vulkan |
| Downloaded but not showing in the LLM tab | **Refresh** in the LLM tab |
