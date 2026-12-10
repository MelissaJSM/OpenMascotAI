# 제3자 구성요소 고지 (Third-Party Notices)

OpenMascotAI 자체 코드는 MIT 라이선스입니다([`LICENSE`](LICENSE)). 이 문서는 OpenMascotAI가 **함께 배포하거나, 설치할 때 내려받거나, 설치를 안내하는** 외부 구성요소와 그 라이선스를 모은 사실 목록입니다. 법률 판단이 아닙니다.

> EN: OpenMascotAI's own code is MIT-licensed. This file lists third-party components that ship with the client build,
> that the server downloads at install time, or that the install guide asks you to pip-install, with the license each one
> declares. Web sources (upstream license files, model cards, official license pages) were opened on 2026-10-02 and are
> linked in each row. Items marked "확인 필요" (needs confirmation) could not be confirmed from any of these sources.

- **확인한 근거**: 저장소·패키지 안의 라이선스 파일, 설치된 파이썬 패키지의 메타데이터, 실행 파일이 스스로 밝히는 라이선스(FFmpeg `-L`), 폰트 파일 안의 라이선스 정보, 그리고 공식 배포처의 라이선스 파일·모델 카드(`license` 칸)·약관 페이지입니다. 웹 주소는 모두 2026-10-02에 열어 확인했습니다. 이 방법으로 확인하지 못한 것은 **확인 필요**로 적었습니다.
- **기준**: 2026-10-02, 저장소에 고정된 버전. 웹 출처의 판(태그·커밋)이 저장소가 쓰는 판과 다르면 그 칸에 **버전 기준**을 적었습니다. 라이선스 원문은 각 "원문"·"근거" 칸의 위치에 있습니다.
- **같은 파일인지**: 웹에서 받은 파일과 저장소·개발 PC의 파일을 해시(sha256·SHA1·CRC32·git blob)로 대조한 곳은 "해시 일치"라고 적었습니다.
- 각 구성요소의 저작권 표기는 해당 라이선스 원문에 그대로 있습니다.

## 1. 클라이언트 빌드에 들어가는 것

`OpenMascotAI-v<버전>-win64.zip` 에 들어갑니다. 이 파일과 `LICENSE` 는 이 zip과 서버 zip(`OpenMascotAI-server-v<버전>.zip`)의 루트에 함께 들어갑니다(`scripts/package-release.ps1`). 서버 zip의 `LICENSE` 는 서버 폴더에 있는 같은 MIT 본문입니다.

| 구성요소 | 버전 | 라이선스 | 원문 (웹 주소는 2026-10-02 확인) |
|---|---|---|---|
| Live2D Cubism SDK for Unity — Cubism Components(Framework) | 5-r.4.2 | Live2D Open Software License | `OpenMascotAI_Client/Assets/Live2D/Cubism/LICENSE.md` · https://www.live2d.com/eula/live2d-open-software-license-agreement_en.html |
| Live2D Cubism Core (`Live2DCubismCore.dll`) | 5-r.4.2 | Live2D Proprietary Software License | `OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/LICENSE.md` · https://www.live2d.com/eula/live2d-proprietary-software-license-agreement_en.html (2.1판, 2025-02-03 개정) |
| UniVRM — UniGLTF(`com.vrmc.gltf`: UniGLTF·UniUnlit·UniHumanoid·SpringBoneJobs) | 0.131.2 | MIT | 패키지 안 `LICENSE.md` · https://github.com/vrm-c/UniVRM/blob/v0.131.2/Packages/UniGLTF/LICENSE.md |
| UniVRM — VRM-1.0(`com.vrmc.vrm`: VRM10·MToon10·VrmLib·FastSpringBone10) | 0.131.2 | MIT | UniVRM 저장소 루트 `LICENSE.txt`: https://github.com/vrm-c/UniVRM/blob/v0.131.2/LICENSE.txt — 태그 v0.131.2 는 `Packages/packages-lock.json` 이 고정한 커밋(`a4711bbf`)과 같음. 패키지 폴더(`Packages/VRM10`)에는 라이선스 파일이 없고, 저장소 README의 License 절이 이 `LICENSE.txt` 를 가리킴 |
| ONNX Runtime (`onnxruntime.dll`, `com.github.asus4.onnxruntime`) | 패키지 0.4.2 | MIT | `OpenMascotAI_Client/Packages/com.github.asus4.onnxruntime/LICENSE` · 같은 폴더 `ThirdPartyNotices.txt` · https://github.com/asus4/onnxruntime-unity/blob/v0.4.2/com.github.asus4.onnxruntime/LICENSE (ONNX Runtime 본체: https://github.com/microsoft/onnxruntime/blob/main/LICENSE) |
| ONNX Runtime for Unity (`com.github.asus4.onnxruntime.unity`) | 0.4.2 | MIT | `OpenMascotAI_Client/Packages/com.github.asus4.onnxruntime.unity/LICENSE` · https://github.com/asus4/onnxruntime-unity/blob/v0.4.2/com.github.asus4.onnxruntime.unity/LICENSE |
| Emoji Search API for TextMeshPro (`com.kyub.emojisearch`) | 1.1.5 | MIT 허가문 | 패키지 안 `LICENSE.md` · https://gitlab.com/KyubInteractive/emojisearchapi/-/blob/com.kyub.emojisearch-1.1.5/LICENSE.md |
| 이모지 그림 시트(`Assets/Icons/Emojis/sheet_twitter_64.png`) — Twemoji 그래픽 | emoji-data 16.0.0 (Twemoji 16.0.1) | CC BY 4.0 | https://github.com/jdecked/twemoji/blob/v16.0.1/LICENSE-GRAPHICS — 시트는 emoji-data v16.0.0 의 같은 이름 파일과 sha256 일치. 그 판 README의 이미지 출처 표가 트위터 세트를 Twemoji(포크) v16.0.1 로, 트위터 그림의 라이선스를 CC BY 4.0 으로 밝힘: https://github.com/iamcal/emoji-data/blob/v16.0.0/README.md. 버전 기준: README의 라이선스 링크는 Twemoji v15.0.2 판을 가리키며, 같은 CC BY 4.0 원문을 v16.0.1 판에서 확인 |
| 이모지 데이터(`Assets/Icons/Emojis/emoji_pretty.json`) | emoji-data 16.0.0 | MIT | https://github.com/iamcal/emoji-data/blob/v16.0.0/LICENSE — emoji-data v16.0.0 의 같은 이름 파일과 sha256 일치 |
| 음성 구간 감지 모델(`StreamingAssets/Vad/silero_vad.onnx`) — Silero VAD | 원본 v5.1~v5.1.2 와 같은 파일 | MIT | 원본 `LICENSE`: https://github.com/snakers4/silero-vad/blob/v5.1.2/LICENSE — 빌드에 없으면 클라이언트가 Hugging Face `deepghs/silero-vad-onnx`(커밋 `193243f7` 고정 주소)에서 받는 파일로, SHA1 `e1e78d47…` 이 원본 v5.1·v5.1.1·v5.1.2 의 `src/silero_vad/data/silero_vad.onnx` 와 일치. 받는 저장소의 모델 카드도 `license: mit`: https://huggingface.co/deepghs/silero-vad-onnx/blob/193243f7d961b15e6de789d3f90cb0ee867e7b62/README.md |
| TextMesh Pro (`com.unity.ugui` 에 포함) | 2.0.0 | Unity Companion License | 패키지 안 `LICENSE.md` |
| Liberation Sans 글꼴(TextMesh Pro 기본 자원) | 2.00.1 | SIL Open Font License 1.1 | `OpenMascotAI_Client/Assets/TextMesh Pro/Fonts/LiberationSans - OFL.txt` · https://github.com/liberationfonts/liberation-fonts/blob/main/LICENSE (버전 기준: 저장소 main) |
| Galmuri11 Bold · GalmuriMono9 글꼴 | 2.399 | SIL Open Font License 1.1 | 글꼴 파일 안의 라이선스 정보 · https://github.com/quiple/galmuri/blob/main/ofl.md (버전 기준: 저장소 main) |
| DNF Bit Bit v2 글꼴 | 1.010 | 넥슨 서체 이용 조건(오픈소스 라이선스 아님) — 무료, 상업적 사용 가능, 서체의 저작권 안내를 포함하면 다른 소프트웨어와 번들하거나 임베디드 폰트로 사용 가능, 폰트 파일을 수정 편집해 재배포하거나 글꼴 자체를 유료로 파는 것은 금지, 출처 표기 권장 | 넥슨 브랜드 사이트 서체 페이지의 FAQ: https://brand.nexon.com/ko/ci-brand-guidelines/typeface — 글꼴 파일은 같은 사이트의 배포 파일 https://brand.nexon.com/resources/DNF_BitBit_v2.zip 안 TTF와 sha256 일치(그 zip 안에는 라이선스 파일이 없음). 글꼴 파일의 저작권 표기는 NEOPLE, FAQ는 권리자를 넥슨코리아로 적음. 영문 FAQ에는 "수정 편집해 재배포할 수 없다"는 문장이 없음 |
| Unity 엔진 런타임(`UnityPlayer.dll` 등 빌드에 함께 나오는 Unity 파일) | 6000.3.5f2 | Unity Editor Software Terms 2.2절 "Unity Runtime"(오픈소스 라이선스 아님) | https://unity.com/legal/editor-terms-of-service/software (2026-06-30 갱신본. `unity.com/legal/terms-of-service/software` 도 이 페이지로 넘어감). 빌드와 저장소 안에는 라이선스 파일이 없음 |
| DirectX 12 Agility SDK (`D3D12/D3D12Core.dll`) | 1.618.1 | Microsoft Software License Terms(Microsoft DirectX) — 패키지의 재배포 가능 파일 목록에 `D3D12Core.dll` 이 있음 | https://www.nuget.org/packages/Microsoft.Direct3D.D3D12/1.618.1/License — 빌드의 파일이 NuGet `Microsoft.Direct3D.D3D12` 1.618.1 의 `build/native/bin/x64/D3D12Core.dll`, Unity 6000.3.5f2 설치본의 `windowsstandalonesupport/External/AgilitySDK/x64/D3D12Core.dll` 과 sha256 일치 |
| Unity 패키지 — Input System | 1.17.0 | Unity Companion License | 패키지 안 `LICENSE.md` |
| Unity 패키지 — Post Processing | 3.5.1 | Unity Companion License | 패키지 안 `LICENSE.md` |
| Unity 패키지 — Timeline | 1.8.10 | Unity Companion License | 패키지 안 `LICENSE.md` |
| Unity 패키지 — Collections · Mathematics | 2.6.2 · 1.3.3 | Unity Companion License | 패키지 안 `LICENSE.md` |
| Unity 패키지 — Burst | 1.8.27 | 소스는 Unity Companion License, 그 밖은 Unity Package Distribution License — 함께 든 제3자 구성요소는 별도 | 패키지 안 `LICENSE.md` · `Third Party Notices.md` |
| Unity 패키지 — Vector Graphics | 3.0.0-preview.2 | Unity Companion License — 함께 든 제3자 구성요소는 별도 | 패키지 안 `LICENSE.md` · `Third-Party Notices.md` |
| Unity 패키지 — Visual Scripting | 1.9.9 | Unity Package Distribution License — 함께 든 제3자 구성요소는 별도 | 패키지 안 `LICENSE.md` · `Third Party Notices.md` |
| Unity 패키지 — Multiplayer Center | 1.0.1 | Unity Package Distribution License | 패키지 안 `LICENSE.md` |

알아 둘 것

- **Live2D Cubism Core는 저장소에 없습니다.** 저장소에 넣어 배포할 수 없어 Unity 편집기의 설치 창(메뉴 `OpenMascotAI > Live2D Cubism Core 설치…`)이 Live2D 서버에서 받아 채우고, 플레이어 빌드에는 `Live2DCubismCore.dll` 로 들어갑니다. 빌드에 넣는 `Windows/x86_64/Live2DCubismCore.dll` 은 `Plugins/RedistributableFiles.txt` 의 재배포 가능 파일 목록에 있습니다. `LICENSE.md` 는 직전 회계연도 매출 1,000만 엔 이상 사업자에게 **Cubism SDK Release License**(출판 허락 계약)를 요구합니다. 확장형 앱(Expandable Application)은 매출과 관계없이 출시 전에 Live2D의 심사와 별도 계약을 거치게 되어 있습니다(Proprietary Software License Agreement 2.1·2.2조, 4절).
- **UniVRM·Unity 패키지·Emoji Search API**는 Unity가 `Packages/manifest.json` 의 주소에서 받아 오는 패키지라 원문도 그 패키지 안(`Library/PackageCache`)에 있습니다. ONNX Runtime 패키지 세 개는 `Packages/` 아래 내장 패키지로 쓰지만 git에서 빠져 있어, 새 클론에서는 `manifest.json` 의 npm 레지스트리 판(0.4.2)으로 복원됩니다. Unity 라이선스 원문: Unity Companion License https://unity.com/legal/licenses/unity-companion-license · Unity Package Distribution License https://unity.com/legal/licenses/unity-package-distribution-license
- **빌드에 들어가는 이모지 그림은 트위터(Twemoji) 시트 하나입니다.** `OpenMascotAI_Client/Assets/TextMesh Pro/Resources/Sprite Assets/emoji_pretty.asset` 이 이 시트를 참조합니다. Emoji Search API 패키지의 `Tests/` 에 든 Apple·Google 시트는 프로젝트의 어떤 자산도 참조하지 않습니다(GUID 검색). Twemoji 그래픽은 CC BY 4.0 이라 저작자 표시가 필요합니다(4절).
- **글꼴(`OpenMascotAI_Client/Assets/Fonts/`)은 git에서 빠져 있습니다.** 저장소에는 DNF Bit Bit v2·Galmuri11 Bold·GalmuriMono9 파일도, 그 라이선스 파일도 없습니다. 위 표의 글꼴 정보는 개발 PC의 글꼴 파일 안에 든 정보이고, DNF Bit Bit v2 파일은 넥슨 공식 배포 파일과 같은 파일입니다(해시 일치).
- **동봉 캐릭터 팩(`CharacterPacks/` 의 `hiyori`·`DefaultVrma`)** 도 git에서 빠져 있고, 빌드할 때 이 두 폴더만 빌드 옆에 복사됩니다(`OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/CharacterPackPostBuild.cs` 의 허용 목록). `DefaultVrma` 의 `.vrma` 52개는 이 프로젝트 코드 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/Vrma/DefaultMotionCatalog.cs` 가 절차적으로 만드는 생성물입니다(파일 머리 주석). `hiyori` 는 기본 캐릭터 히요리로, Live2D 무료 샘플 모델 `hiyori_free_t08`(저작권 Live2D Inc. — 모델·텍스처·물리 `hiyori_free_t08.*`, 모션 `motion/hiyori_m01`~`hiyori_m08`)에 배포자가 만든 표정·동작 파일(`oma_*`)과 매니페스트(`lucia.character.json`), 감정 그림 5장(`emotion/*.png`)을 더한 것입니다. 이 더한 파일들은 배포자 제작이고, 클라이언트에 내장된 기본 감정 그림(`OpenMascotAI_Client/Assets/Icons/Images/Characters/default_emotion_*.png`)도 같은 그림으로 배포자가 만들었습니다. 샘플 모델 파일의 이용 조건은 4절에 적었습니다.
- 개발 도구로만 쓰는 패키지(Test Framework, Code Coverage, IDE 연동, Unity Version Control 등)는 빌드에 들어가지 않아 표에서 뺐습니다.
- 클라이언트의 네이티브 알림 감지 플러그인 `LuciaToastListener.dll` 은 이 프로젝트의 코드(`OpenMascotAI_Client/NativePlugins/`)입니다.

## 2. 서버가 설치할 때 내려받는 것

관리 패널 **라이브러리** 탭이 받습니다. 받는 주소는 `OpenMascotAI_Server/Core/manager/registry.py`(와 llama.cpp는 `Core/LlamaCpp/releases.py`)에 있습니다. 저장소와 서버 zip에는 들어 있지 않습니다.

| 구성요소 | 받는 곳 | 라이선스 | 근거 (웹 주소는 2026-10-02 확인) |
|---|---|---|---|
| llama.cpp (llama-server 등) | GitHub `ggml-org/llama.cpp` 최신 릴리스 | MIT | 같은 저장소에서 배포하는 `gguf` 파이썬 패키지(0.19.0)의 `LICENSE` · 저장소 `LICENSE`: https://github.com/ggml-org/llama.cpp/blob/master/LICENSE |
| LLVM OpenMP(`libomp.dll`, llama.cpp zip에 포함) | 위와 같음 | Apache License 2.0 with LLVM Exceptions | zip 안 `LICENSE-LLVM-OpenMP` · https://github.com/llvm/llvm-project/blob/main/openmp/LICENSE.TXT |
| NVIDIA CUDA 런타임(`cudart64`·`cublas64`·`cublasLt64`, CUDA판만) | 위와 같음(`cudart-llama-bin-…zip`) | NVIDIA CUDA Toolkit EULA — Attachment A가 CUDA Runtime(`cudart`)과 CUDA BLAS(`cublas`·`cublasLt`)를 응용프로그램과 함께 배포할 수 있는 파일로 올림(버전 번호가 붙은 파일 이름도 포함). 배포 조건은 1.1.2절 | https://docs.nvidia.com/cuda/eula/index.html (2026-01-26 갱신본). zip 안에는 라이선스 파일이 없음(개발 PC에 받은 CUDA 13.3 판 zip은 DLL 3개뿐). cuBLAS 일부 루틴의 제3자 고지는 같은 EULA의 Attachment B에 있음. 버전 기준: 문서 사이트의 현재 EULA이며, 받은 CUDA 13.x 런타임에 딸린 EULA 판과 따로 대조하지 않음 |
| FFmpeg (`ffmpeg.zip`) | 이 프로젝트의 GitHub 릴리스 자산(sha256 고정) | GPL v3 이상 | `ffmpeg -L` 출력, 빌드 설정 `--enable-gpl --enable-version3` (빌드 N-124419-gc8a4770599-20260508) · https://ffmpeg.org/legal.html |
| GPT-SoVITS ONNX 판 (`GptSoVits.zip`) | 이 프로젝트의 GitHub 릴리스 자산(sha256 고정) | 구성별로 다름 — 아래 표. 일부 **확인 필요** | zip 안에는 라이선스·고지 파일이 없음. 배포 중인 zip의 74개 항목을 개발 PC의 압축 해제본(`Lib/GptSoVits/`)과 CRC32·크기로 대조해 모두 같음을 확인 |
| fastText 언어 판별 모델(`lid.176.bin`, `GptSoVits.zip` 에 포함) | 위와 같음 | CC BY-SA 3.0 | `fast-langdetect` 1.0.1 패키지 메타데이터의 모델 라이선스 표기 · 공식 페이지의 License 절("distributed under the Creative Commons Attribution-Share-Alike License 3.0"): https://fasttext.cc/docs/en/language-identification.html |
| 감정 분석 모델(KoELECTRA 파인튜닝 ONNX 판) | Hugging Face `MelissaJ/koelectra-emotion-7-emotion-base-onnx` | Apache-2.0 | 받은 모델 카드(`Lib/Emotion/README.md`)의 `license` 칸: https://huggingface.co/MelissaJ/koelectra-emotion-7-emotion-base-onnx. 원본 `monologg/koelectra-base-v3-discriminator` 카드도 `license: apache-2.0`: https://huggingface.co/monologg/koelectra-base-v3-discriminator |
| 음성인식 모델 0.6B(필수)·1.7B(선택) | Hugging Face `ggml-org/Qwen3-ASR-0.6B-GGUF` · `ggml-org/Qwen3-ASR-1.7B-GGUF` | Apache-2.0(원본 모델 기준) | 원본 모델 카드의 `license: apache-2.0`: https://huggingface.co/Qwen/Qwen3-ASR-0.6B · https://huggingface.co/Qwen/Qwen3-ASR-1.7B. 받는 GGUF 저장소 카드에는 `license` 칸이 없고, `base_model` 칸과 본문이 이 원본을 `convert_hf_to_gguf.py` 로 변환했다고 밝힘: https://huggingface.co/ggml-org/Qwen3-ASR-0.6B-GGUF |
| 화자 인식 모델 | Hugging Face `csukuangfj/speaker-embedding-models` 의 `3dspeaker_speech_campplus_sv_zh_en_16k-common_advanced.onnx` | Apache License 2.0(원본 모델 기준) | 받는 저장소에는 README·라이선스 표기가 없음: https://huggingface.co/csukuangfj/speaker-embedding-models. 받는 파일(개발 PC 파일과 sha256 일치)의 ONNX 메타데이터가 원본을 ModelScope `iic/speech_campplus_sv_zh_en_16k-common_advanced` 로 밝히고, ModelScope의 그 모델 정보에 라이선스가 Apache License 2.0 으로 적혀 있음: https://www.modelscope.cn/models/iic/speech_campplus_sv_zh_en_16k-common_advanced/summary. 이 모델을 낸 3D-Speaker 저장소도 Apache-2.0: https://github.com/modelscope/3D-Speaker/blob/main/LICENSE |
| 대화 모델(Qwen3.8 27B — 1·2·3·4·5·6·8·16비트, 본체·mmproj·MTP) | Hugging Face `unsloth/Qwen3.8-27B-GGUF` | Apache-2.0 | 받는 저장소 카드의 `license: apache-2.0`(승인 절차 없음, `base_model: Qwen/Qwen3.8-27B`): https://huggingface.co/unsloth/Qwen3.8-27B-GGUF. 원본 카드도 `license: apache-2.0`: https://huggingface.co/Qwen/Qwen3.8-27B (2026-12-01 확인) |
| LoRA(히요리) | Hugging Face `MelissaJ/hiyori_qwen38_27b_gguf-GGUF` | 배포자가 정함(지금은 카드에 `license` 칸 없음, 2026-12-01 확인) | 이 프로젝트가 직접 학습한 어댑터(학습·재학습 기록: `docs/superpowers/specs/2026-08-22-jarvis-mode-design.md`). 직접 구해 넣는 모델·LoRA는 그 모델의 이용 약관을 따릅니다 |

`GptSoVits.zip` 에 든 것(배포 중인 zip 기준)

| zip 안 구성 | 라이선스 | 근거 (웹 주소는 2026-10-02 확인) |
|---|---|---|
| 원본 GPT-SoVITS에서 온 코드·데이터: `GPT_SoVITS/text/`, `tools/i18n/`, 원본을 고친 `api_v2.py`, 원본을 옮긴 `GPT_SoVITS/onnx_infer/frontend.py`·`text_segmentation_method.py` | MIT | 원본 `LICENSE`: https://github.com/RVC-Boss/GPT-SoVITS/blob/main/LICENSE (2024-01-14 최초 커밋 이후 바뀌지 않음). `GPT_SoVITS/text/` 32개 파일 중 28개, `tools/` 15개 파일 모두가 원본 main의 같은 경로 파일과 git blob 해시 일치. `chinese2.py`·`api_v2.py` 는 원본과 내용이 다르고, 나머지 3개(`cmudict_cache.pickle`, `japanese.py` 가 쓰는 사용자 사전 `ja_userdic/user.dict`·`userdict.md5`)는 원본 저장소에 없는 파일. `onnx_infer/` 두 파일의 출처는 zip 안 `README.md`·파일 주석. 버전 기준: 원본 main(2026-10-02)과 대조했으며 zip이 원본의 어느 커밋에서 왔는지는 zip에 기록이 없음 |
| 그중 `GPT_SoVITS/text/zh_normalization/`·`GPT_SoVITS/text/tone_sandhi.py` | Apache License 2.0 | 각 파일 머리의 라이선스 표기(PaddlePaddle Authors) |
| 그중 사전 데이터(`cmudict.rep`·`cmudict-fast.rep`·`engdict-hot.rep`·`opencpop-strict.txt`·`ja_userdic/userdict.csv` 등) | **확인 필요** — 사전 자체의 원 라이선스 | 원본 GPT-SoVITS 저장소에 함께 든 같은 파일이지만, 사전의 원 출처와 라이선스는 그 저장소에 따로 적혀 있지 않음 |
| 이 프로젝트가 새로 쓴 추론 코드(`GPT_SoVITS/onnx_infer/` 의 나머지 파일) | **확인 필요** — zip 안에 라이선스 표기가 없음 | zip을 올린 릴리스 저장소의 루트 `LICENSE` 는 MIT이지만, zip 안 코드는 그 저장소 소스 트리에 들어 있지 않음 |
| hubert 모델(`pretrained_models/onnx/chinese-hubert-base.onnx`·`chinese-hubert-base_weights_fp16.bin`) | MIT | 원본 `TencentGameMate/chinese-hubert-base` 카드 `license: mit`: https://huggingface.co/TencentGameMate/chinese-hubert-base. 두 파일은 ONNX 변환본을 배포하는 `High-Logic/Genie` 의 `GenieData/chinese-hubert-base/` 파일과 sha256 일치(카드 `license: mit`): https://huggingface.co/High-Logic/Genie |
| 화자 인코더(`pretrained_models/onnx/speaker_encoder.onnx`) | 배포처 카드 기준 MIT — 원본 모델은 **확인 필요** | `High-Logic/Genie` 의 `GenieData/speaker_encoder.onnx` 와 sha256 일치(카드 `license: mit`). 무엇을 변환한 파일인지는 그 저장소와 변환 도구 Genie-TTS(MIT, https://github.com/High-Logic/Genie-TTS)에 적혀 있지 않음. 참고: 출력은 원본 GPT-SoVITS v2Pro 화자 검증 모델(ERes2NetV2, `sv/pretrained_eres2netv2w24s4ep4.ckpt`)의 임베딩과 같은 20480차원이고, 원본 README의 Credits가 드는 그 사전학습 모델 ModelScope `iic/speech_eres2netv2w24s4ep4_sv_zh-cn_16k-common` 의 라이선스 표기는 Apache License 2.0 이지만, 같은 모델이라는 기록은 찾지 못함 |
| 목소리 모델(`pretrained_models/onnx/` 의 `t2s_*`·`vits_*`·`prompt_encoder_*` 9개 파일) | **확인 필요** — 파인튜닝 데이터의 조건 | zip 안 `README.md`: 이 프로젝트가 파인튜닝한 가중치를 Genie-TTS로 ONNX 변환한 것, 베이스는 GPT-SoVITS v2ProPlus. 사전학습 모델 저장소 `lj1995/GPT-SoVITS` 카드는 `license: mit`: https://huggingface.co/lj1995/GPT-SoVITS |
| fastText 모델(`pretrained_models/fast_langdetect/lid.176.bin`) | CC BY-SA 3.0 | 위 표 |
| 감정별 참조 음성 5개(`Emotions/*.wav`) | **확인 필요** | 파일 안에 출처 정보(RIFF INFO)가 없고 zip 안 `README.md` 에도 출처가 없음 |

`ffmpeg.zip` 과 `GptSoVits.zip` 은 이 프로젝트가 재배포하는 파일입니다. 두 zip 안에는 고지 파일이 없습니다.

## 3. 서버 실행에 설치하는 파이썬 패키지

사용자가 `pip` 으로 PyPI에서 설치하는 것이라 이 프로젝트가 재배포하지 않습니다. 라이선스는 설치된 패키지의 메타데이터(`License-Expression`, `License`, 분류자)에 적힌 그대로입니다. `requirements.txt` 는 버전이 고정돼 있고, `Lib/GptSoVits/requirements_onnx.txt`(서버에도 같은 목록을 `requirements-voice.txt` 로 함께 싣습니다)는 대부분 고정하지 않아 표의 버전은 개발 환경에 설치된 판입니다. 각 패키지의 PyPI 페이지는 `https://pypi.org/project/<패키지 이름>/` 입니다.

`OpenMascotAI_Server/requirements.txt`

| 패키지 | 버전 | 라이선스 |
|---|---|---|
| fastapi | 0.141.1 | MIT |
| starlette | 1.6.0 | BSD-3-Clause |
| uvicorn | 0.52.4 | BSD-3-Clause |
| python-multipart | 0.0.32 | Apache-2.0 |
| pydantic | 2.13.5(범위 `>=2.9,<3`) | MIT |
| websockets | 17.1 | BSD-3-Clause |
| huggingface_hub | 1.31.0 | Apache-2.0 |
| onnxruntime-webgpu | 1.27.0(하한) | MIT — 패키지 안 `ThirdPartyNotices.txt` 별도 |
| tokenizers | 0.23.2 | Apache Software License(분류자) |
| numpy | 2.4.6(범위 `>=2,<2.6`) | BSD-3-Clause AND 0BSD AND MIT AND Zlib AND CC0-1.0 |
| sherpa-onnx | 1.13.8 | Apache(패키지 `LICENSE`) |
| nvidia-ml-py | 13.610.43 | BSD |
| requests | 2.34.2 | Apache-2.0 |
| httpx | 0.28.1 | BSD-3-Clause |
| anthropic | 1.5.0 | MIT |
| psutil | 7.2.2 | BSD-3-Clause |
| Pillow | 12.3.0 | MIT-CMU |
| ddgs | 9.16.0 | MIT |
| primp | 2.0.0 | MIT |
| pywebview | 6.2.1 | BSD-3-Clause |
| pypdf | 6.19.0 | BSD-3-Clause |
| pytest(테스트용) | 9.1.1 | MIT |

`OpenMascotAI_Server/Lib/GptSoVits/requirements_onnx.txt` (`GptSoVits.zip` 안에 있는 파일 — 같은 목록을 서버에 `OpenMascotAI_Server/requirements-voice.txt` 로도 싣습니다)

| 패키지 | 버전 | 라이선스 |
|---|---|---|
| onnx | 1.22.0 | Apache-2.0 |
| librosa | 1.0.0 | ISC |
| soxr | 1.1.0 | LGPL-2.1-or-later |
| pyopenjtalk-plus | 0.4.1.post9 | MIT — 사전·음성 데이터는 패키지 안 라이선스 파일 별도 |
| g2p-en | 2.1.0 | Apache Software License |
| wordsegment | 1.3.1 | Apache 2.0 |
| nltk | 3.10.3 | Apache License 2.0 |
| inflect | 7.5.0 | MIT(분류자) |
| jamo | 0.4.1 | Apache License 2.0 |
| setuptools | 80.10.2(범위 `<81`) | MIT |
| ko-pron | 1.3 | MIT |
| g2pk2 | 0.0.3 | Apache License 2.0 |
| eunjeon(Windows) | 0.4.0 | GPL v3 이상 |
| python-mecab-ko(Linux) | 1.3.7 | BSD-3-Clause |
| cn2an | 0.5.24 | MIT |
| pypinyin | 0.55.0 | MIT |
| jieba_fast | 0.53 | MIT |
| jieba | 0.42.1 | MIT |
| fast-langdetect | 1.0.1 | MIT(코드) — 함께 든 fastText 모델은 CC BY-SA 3.0 |
| split-lang | 2.1.1 | MIT |
| soundfile | 0.14.0 | BSD-3-Clause — 함께 든 libsndfile은 패키지 안 `COPYING` 별도 |

onnxruntime-webgpu, numpy, fastapi, uvicorn, pydantic도 이 파일에 다시 적혀 있으며 위 표와 같습니다.

## 4. 사용자 문의·결정이 필요한 것

이 프로젝트를 공개 배포하기 전에 배포자가 확인해야 하는 것입니다. 기준 문장은 각 원문을 2026-10-02에 확인한 것이고, 이 프로젝트가 해당하는지는 판단하지 않았습니다.

| 항목 | 확인할 것 |
|---|---|
| Live2D 확장형 앱(Expandable Application) | 사용자가 임의의 `.model3.json` 을 가져오게 하는 이 앱이 확장형 앱에 해당하는지. **Live2D에 문의해야 합니다**(`docs/superpowers/specs/2026-09-29-improvement-audit.md` R10). 기준 원문: Live2D Proprietary Software License Agreement(2.1판, 2025-02-03 개정) 1.5조는 확장형 앱을 "significant expandability"가 있는 파생 저작물로 정의하고, 파일이나 데이터를 더하거나 조합해 정해지지 않은 수의 모델을 쓰거나 만드는 것(예: 아바타, 라이브 스트리밍 앱, 영상 생성기)을 특히 포함한다고 적습니다. 확장형 앱은 출시 전에 Live2D에 신청해 승인을 받고 별도 출판 허락 계약을 맺어야 하며(2.1조), 개인·소규모 사업자 면제(2.2조)도 적용되지 않습니다. SDK 라이선스 안내 페이지는 AI나 챗봇의 인터페이스로 Live2D를 쓰는 콘텐츠라면 확장형 앱 해당 여부부터 흐름도로 확인하라고 안내합니다. https://www.live2d.com/eula/live2d-proprietary-software-license-agreement_en.html · https://www.live2d.com/en/sdk/license/ |
| Cubism SDK Release License | 배포 주체의 직전 회계연도 매출(계약서의 "Latest Sales"). 같은 계약서는 매출 1,000만 엔 미만인 일반 사용자(1.21조)·소규모 사업자(1.22조)를, 확장형 앱이 아니면 출판 허락 계약과 요금에서 면제할 수 있다고 하고(2.2조), 매출이 1,000만 엔을 넘으면 Live2D에 알리고 넘은 달부터 소급해 계약하도록 정합니다(2.2조). 안내 페이지: https://www.live2d.com/en/sdk/license/ |
| `GptSoVits.zip` | 2절 아래 표의 **확인 필요** 항목: 새로 쓴 추론 코드의 라이선스 표기, 사전 데이터의 원 라이선스, 화자 인코더의 원본 모델, 파인튜닝한 목소리 모델의 학습 데이터 조건, 참조 음성 5개의 권리. 확인된 MIT·Apache-2.0·CC BY-SA 3.0 도 재배포할 때 라이선스 원문이나 저작권 표기를 함께 두도록 정하고 있는데 zip 안에는 고지 파일이 없음 — 고지 파일을 넣을지 |
| `ffmpeg.zip` | GPL v3 바이너리를 재배포할 때 따르는 의무(소스 제공 등)와 고지 방법 |
| fastText 모델(`lid.176.bin`) | CC BY-SA 3.0 의 저작자 표시·같은 조건 배포를 어떻게 지킬지 |
| NVIDIA CUDA 런타임 | 서버가 llama.cpp 릴리스에서 직접 받는 파일이라 이 프로젝트가 재배포하지는 않습니다. 이 파일들을 서버 zip 등에 직접 넣게 되면 CUDA Toolkit EULA 1.1.2절을 따라야 합니다: 응용프로그램에 SDK 부분 말고도 실질적인 기능이 있을 것, 배포한 SDK 부분은 그 응용프로그램만 접근할 것, 응용프로그램을 배포하는 조건이 EULA(라이선스 부여·제한, NVIDIA 지적 재산 보호)와 어긋나지 않을 것, 응용프로그램 사용자의 개인정보·보안·법적 권리를 보호할 것, 알게 된 위반 배포·사용은 NVIDIA에 서면으로 알릴 것. 2.1절은 NVIDIA GPU가 있는 시스템용 응용프로그램 개발로 범위를 정합니다. https://docs.nvidia.com/cuda/eula/index.html |
| DNF Bit Bit v2 글꼴 | 넥슨 서체 FAQ의 조건을 어떻게 지킬지: 번들·임베디드할 때 포함하라는 "서체의 본 저작권 안내"로 어떤 문구를 넣을지(공식 배포 zip에는 별도 안내 파일이 없음), TextMesh Pro가 글꼴에서 만든 SDF 글꼴 자산이 "폰트 파일 수정 편집"에 해당하지 않는지, 권장하는 출처 표기를 어디에 할지. https://brand.nexon.com/ko/ci-brand-guidelines/typeface |
| 이모지 그림 시트 | Twemoji 그래픽(CC BY 4.0)의 저작자 표시를 어디에 둘지. Twemoji README의 Attribution Requirements 절은 프로젝트 README, 앱의 About(설정) 화면, 소스 안의 표기를 받아들인다고 밝힙니다. https://github.com/jdecked/twemoji/blob/v16.0.1/README.md |
| Unity 엔진 런타임 | Unity Editor Software Terms 2.2절은 Unity Runtime을 프로젝트에 넣은 형태로만, 프로젝트를 받는 제3자에게, Unity와 그 라이선스 제공자·서비스 제공자를 이 약관보다 덜 보호하지 않는 약정에 따라 배포하도록 정하고, 해당 요금·플랜 자격(Tier Eligibility)을 조건으로 둡니다. MIT로 공개하는 이 프로젝트의 빌드를 배포할 때 이 조건을 어떻게 맞출지. https://unity.com/legal/editor-terms-of-service/software |
| `D3D12/D3D12Core.dll`(DirectX 12 Agility SDK) | Microsoft 라이선스의 배포 요건: 응용프로그램에 중요한 주 기능을 더할 것, 배포자와 외부 최종 사용자에게 이 라이선스만큼 그 코드와 Microsoft를 보호하는 조건에 동의하게 할 것, 응용프로그램의 배포·사용에 관한 청구에서 Microsoft를 면책할 것(고치지 않은 배포 코드만이 원인인 청구는 제외). 제한: Microsoft가 보증하는 것처럼 상표를 쓰지 말 것, 배포 코드가 소스 공개를 요구하는 라이선스에 묶이게 하지 말 것. Unity 빌드가 함께 넣는 파일인데 이 조건을 어떻게 맞출지. https://www.nuget.org/packages/Microsoft.Direct3D.D3D12/1.618.1/License |
| 동봉 캐릭터 팩 `hiyori`(기본 캐릭터 히요리) | Live2D 무료 소재 이용 허락 조건을 이 배포 방식이 지키는지 — 앱 zip에 샘플 모델 `hiyori_free_t08`(© Live2D Inc.)을 함께 넣어 누구나 받게 하는 것, 배포자가 만든 표정·동작·매니페스트를 더한 것, 대화 캐릭터 '모모세 히요리'(기본 설명 `OpenMascotAI_Server/Core/llm/default_concept.txt`)로 쓰는 것. 또 감정 그림 다섯 장(팩의 `emotion/*.png`, 클라이언트 내장 `OpenMascotAI_Client/Assets/Icons/Images/Characters/default_emotion_*.png`)은 배포자가 그렸지만 Live2D의 캐릭터 '히요리'(모모세 히요리)를 그린 것이므로, 캐릭터 그림으로 쓰는 것도 Live2D 이용 조건이 허용하는 범위인지 |
| 동봉 모션 `DefaultVrma` | 이 프로젝트 코드가 만드는 `.vrma` 52개에 어떤 이용 조건을 붙일지(코드와 같은 MIT로 둘지 등) |
| 대화 모델·LoRA | 대화 모델(Qwen3.8 27B GGUF)을 받게 하면서 Apache License 2.0 4조(라이선스 사본 제공, 고친 파일의 변경 표시, 저작권 등 고지 유지, NOTICE 파일이 있으면 그 내용 유지)를 어떻게 지킬지. 히요리 LoRA는 학습 데이터(페르소나 대화·도구 호출 샘플)의 권리·재배포 조건과 붙일 라이선스 |
