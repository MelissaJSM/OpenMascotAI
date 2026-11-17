# Downloads

The tab for downloading the engines and model files the server uses (formerly 'Library'). You visit it once when installing, and again when a new version comes out. At the top are three sub-tabs: 'Required files · Chat models · Character style (LoRA)'.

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
| Emotion analysis model, chat models | Skips files whose size and hash match and downloads only missing or broken files |
| Speech recognition and my-voice recognition models, character styles | Ends as already installed if every file is there. To replace a broken file, delete it first |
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

![Chat models sub-tab](../images/server/library-qat.png)

Where you download the model used for conversations. `Graphics memory on this computer:` at the top lets you compare with the 'Graphics memory needed' on each row and pick a size that fits.

| Model | Graphics memory needed | In a word |
|---|---|---|
| Gemma4 E2B | 6~8GB | The smallest and lightest. Runs even on a 6GB-class graphics card, but replies are simpler and Jarvis Mode (having it do things on your computer) can be unreliable |
| Gemma4 E4B | around 8GB | One step up from E2B. Light and fast |
| Gemma4 12B | 12~16GB | The middle size of the five |
| Gemma4 26B-A4B | around 24GB | Only part of it takes part in each calculation, so it is fast for its size |
| Gemma4 31B | 24GB or more | The smartest and the heaviest |

Each row shows that line after the memory it needs, as in `Graphics memory needed: 6~8GB — The smallest and lightest…`.

The memory needed is a rough figure. Once downloaded, the [graphics memory estimate](llm.md#graphics-memory-estimate) on the Chat model tab is more accurate. It varies a lot with the context length and the voice and speech recognition settings, so treat the table as a starting point. If it does not fit, go one size down. A big model squeezed in until memory is full is actually slower than a smaller model with room to spare.

A downloaded model goes into `Models/LLM/<model name>/` together with the file used to see pictures. After downloading, choose it on the Chat model tab and press [Apply settings].

Rows marked `Not uploaded yet` have no files uploaded yet and cannot be downloaded. When no chat model can be downloaded at all, `No chat model can be downloaded yet - you can add a model you downloaded yourself or use an external service` appears with a [See how ↗] link. See [Adding a model yourself](llm.md#adding-a-model-yourself) or [Chat model - external service](api-mode.md).

## Character style (LoRA)

![Character style sub-tab](../images/server/library-lora.png)

Files that give the character its way of talking. They are grouped by character (Lucia and Hiyori, shown with their Korean names `루시아` and `히요리`), and each row is named after the chat model it pairs with (such as `For Gemma4 31B`).

A character style must match its chat model. **Download the chat model you want first, then the style made for the same size.** It is saved inside that chat model's folder and can then be chosen under 'Character style (LoRA)' on the Chat model tab. Under its name, each row says whether you have its chat model: `Matches a chat model you have downloaded`, or `Its chat model is not downloaded yet - you need that model to use this`. The save location and the file naming rules for files you add yourself are under the row's '▸ Details'. Like chat models, rows marked `Not uploaded yet` cannot be downloaded yet, and when there are none at all it says `No character style (LoRA) can be downloaded yet - without one, the character talks in its original style`.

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
