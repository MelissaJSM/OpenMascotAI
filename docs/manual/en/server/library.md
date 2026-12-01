# Downloads

The tab for downloading the engines and model files the server uses (formerly 'Library'). You visit it once when installing, and again when a new version comes out. At the top are three sub-tabs: 'Required files · Qwen3.8 27B · Character style (LoRA)'. The 'Qwen3.8 27B' sub-tab is where you download the chat model.

![Downloads tab](../images/server/library.png)

## Required files

What the server needs in order to run. [Download all] at the top right downloads everything missing, one after another. Anything already downloaded is only checked and skipped.

| Name | What it does |
|---|---|
| Chat engine (any graphics card) | The engine the character chats with. Runs on any graphics card and always downloads the newest version |
| Chat engine (NVIDIA only, optional) | Makes chatting faster on NVIDIA graphics cards. Optional |
| Voice engine | Creates the character's voice |
| Audio converter | Converts voice audio and adjusts the speaking speed |
| Emotion analysis model | Reads the feeling in what the character says to pick its expression and tone of voice |
| Speech recognition model | Turns what you say into the microphone into text |
| My-voice recognition model | Recognizes your voice for 'Respond to my voice only' in the character app |

Each row shows its state next to the name, and the button on the right changes to match.

| State | Button |
|---|---|
| Not downloaded · about 89MB | [Download] |
| Downloading 42% · 12MB/s · 1 min left | [Cancel]. The progress bar is shown only while downloading. The voice engine and audio converter can also be cancelled while they are being unpacked after the download |
| Installed · size | [Download again] |
| Update available | [Update] (chat engines) |
| Failed | [Try again]. A plain reason appears below |
| Not available · Not uploaded yet | A greyed-out [Download] that cannot be pressed. A `Not uploaded yet` row says `The files are not uploaded yet, so this can't be downloaded for now`, and a `Not available` row gives the reason it cannot be downloaded on this computer |

Open '▸ Details' on a row for the original engine or model name, the installed and newest builds of the chat engines, why it cannot be downloaded, and the original error after a failure.

**What [Download again] does depends on the item.**

| Item | Download again |
|---|---|
| Emotion analysis model | Skips files whose size and hash match and downloads only missing or broken files |
| Speech recognition and my-voice recognition models, chat models (Qwen3.8 27B), character styles | Ends as already installed if every file is there. To replace a broken file, delete it first |
| Voice engine, audio converter | Does not download if it is confirmed installed |
| Both chat engines | Does not download if the newest build of the day is already there |

While downloading, it takes care of these by itself.

| Situation | What it does |
|---|---|
| Connection drops | Retries up to twice |
| Not enough space | Checks before starting; if short, does not start and tells you how much is needed and how much is left |
| Downloaded file differs | The voice engine, audio converter and model files have their hashes checked after downloading; a mismatch is not used and is marked as failed |
| Failure | The row changes to failed and the button becomes [Try again]. If a connection problem cut it off, the partial file is kept, so it continues from where it stopped |
| A chat engine cannot be unpacked | The row changes to failed with [Try again] even though the download finished. If the downloaded file is damaged, it is deleted, the row says `the downloaded file is not valid - please try again`, and [Try again] downloads it afresh. For any other reason it says `couldn't unpack - will retry when the server starts` and the downloaded file is kept. Either way, the engine you had installed before stays as it was |

Clicking [Cancel] on a downloading row opens 'Cancel downloading …?', which tells you how much has been downloaded. [Cancel download] may delete the partial file, so the next download may start from the beginning. [Keep downloading] carries on. A download cut off by closing the control panel keeps its partial file and continues next time.

**The chat engines always download the newest version.** Downloading again replaces it with the new version, and if the server is running it uses the new version after a restart. The NVIDIA-only engine picks the build that matches your driver version by itself. It needs an NVIDIA graphics card and a recent driver (Windows only); if you do not have an NVIDIA card you do not need it. This item is optional and never blocks the server from starting.

Where everything is downloaded from is listed in [Privacy and network](../privacy.md).

## Chat models

![Qwen3.8 27B sub-tab](../images/server/library-qwen.png)

Where you download the model used for conversations (the 'Qwen3.8 27B' sub-tab). It is the Qwen3.8 27B model reduced to eight sizes (1, 2, 3, 4, 5, 6, 8 and 16-bit), so download **just one** that fits your graphics memory. A bigger number is closer to the original and a bigger file. A smaller number is lighter but gives worse replies, and 1-bit and 2-bit can sound noticeably awkward. `Graphics memory on this computer:` at the top lets you compare with the 'Graphics memory needed' on each row.

| Row | Graphics memory needed | In a word |
|---|---|---|
| Qwen3.8 27B 1-bit | around 12GB | The smallest. It fits even a 12GB graphics card, but replies can get quite awkward |
| Qwen3.8 27B 2-bit | around 16GB | Sized for a single 16GB graphics card. Replies are noticeably worse than 3-bit |
| Qwen3.8 27B 3-bit | around 20GB | Sized for a single 20GB graphics card. With a card smaller than 24GB, try this one first |
| Qwen3.8 27B 4-bit | around 24GB | Sized for a single 24GB graphics card. A good balance of quality and size |
| Qwen3.8 27B 5-bit | around 28GB | Between 4-bit and 6-bit. Tight on a 24GB card, roomy on a 32GB card |
| Qwen3.8 27B 6-bit | around 32GB | Between 5-bit and 8-bit. Sized for a single 32GB graphics card |
| Qwen3.8 27B 8-bit | 40GB or more | Quality close to the original. Sized to be split across two 24GB graphics cards |
| Qwen3.8 27B 16-bit (original) | 64GB or more | The original, not reduced. It needs a very large amount of memory - 8-bit is enough for most people |

Each row shows that line after the memory it needs, as in `Graphics memory needed: around 24GB — Sized for a single 24GB graphics card…`. Including the two files that come with the main file, the download is about 8.4GB for 1-bit, 11.4GB for 2-bit, 14.4GB for 3-bit, 18.6GB for 4-bit, 21.7GB for 5-bit, 25.7GB for 6-bit, 28.3GB for 8-bit and 53.0GB for 16-bit.

The memory needed is a rough figure. Once downloaded, the [graphics memory estimate](llm.md#graphics-memory-estimate) on the Chat model tab is more accurate. It varies a lot with the context length and the voice and speech recognition settings, so treat the table as a starting point. If it does not fit, go one size down. A big model squeezed in until memory is full is actually slower than a smaller model with room to spare. With a graphics card smaller than 24GB, try 3-bit first. Below 12GB, [add a smaller model yourself](llm.md#adding-a-model-yourself) or use [Chat model - external service](api-mode.md).

Each row downloads two files into the same folder along with the main file.

| File | What it does |
|---|---|
| Picture file (`mmproj-F16.gguf`) | Used to look at photos and the screen. **Without it the server will not start** |
| Faster-replies file (`mtp-Qwen3.8-27B-Q4_0.gguf`) | Used when you turn on 'Show advanced' and set [Fast generation (MTP)](llm.md#performance--memory) to `Yes` under 'Performance & memory' on the Chat model tab. It starts off, and chatting works without it |

Each size goes into its own folder (such as `Models/LLM/Qwen38_27b_q4/` - the row's '▸ Details' shows the location and the original name). After downloading, choose that folder on the Chat model tab and press [Apply settings]. When the [model file summary](llm.md#model-file-summary) line (shown with 'Show advanced' on) has a check mark on all of `Core · mmproj · MTP`, everything is there.

The 16-bit main file is split into two parts (`…-00001-of-00002.gguf` and `…-00002-of-00002.gguf`). Both must be in the same folder for it to start, and the Chat model tab shows the first part as the main file. The graphics memory estimate counts both parts.

## Character style (LoRA)

![Character style sub-tab](../images/server/library-lora.png)

Files that give the character its way of talking. There is currently one, Hiyori's (the group heading shows the Korean name `히요리`), and each row is named after the chat model size it pairs with (such as `For Qwen3.8 27B 8-bit`). There is one style file per character and it fits every size - each size has its own row because the file has to go into that size's model folder.

A character style must match its chat model. **Download the chat model you want first, then the row for the same size.** It is saved inside that chat model's folder and can then be chosen under 'Character style (LoRA)' on the Chat model tab. Under its name, each row says whether you have its chat model: `Matches a chat model you have downloaded`, or `Its chat model is not downloaded yet - you need that model to use this`. The save location and the file naming rules for files you add yourself are under the row's '▸ Details'. Without a character style, the character talks in its original style.

A character style changes only how the character talks. Its name, personality and relationship are set on the [Character](character.md) tab.

## When a new version comes out

When the control panel opens, it checks once for a new chat engine version. If there is one, that row changes to `Update available` with an [Update] button. **It is not urgent.** If everything works, you can leave it. You can download it while the server is running, but the new engine is used only after the server next restarts. If the download fails, the version you already have stays and keeps working.

## Common problems

| Symptom | What to do |
|---|---|
| A download stops partway | It retries up to twice by itself. If it still fails, continue with [Try again] |
| A row changed to failed | Read the reason under it. If disk space is short, free space on the drive with the server folder; otherwise click [Try again] after a moment |
| Step ① of 'First-time setup' on Home lists missing files | Click [Download all] on this tab |
| The NVIDIA-only engine cannot be downloaded | Read the reason under '▸ Details'. If the driver is too old, update the NVIDIA driver; if your card is not NVIDIA, you do not need it |
| A downloaded model does not show on the Chat model tab | Click [Refresh list] on the Chat model tab |
| Qwen3.8 27B 16-bit does not start | Check that both parts of the main file are in its folder. If either is missing, the row goes back to `Not downloaded` - clicking [Download] only checks the size and hash of the files already there and downloads just the missing one |
