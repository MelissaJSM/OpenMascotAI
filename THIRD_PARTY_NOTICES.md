# 제3자 구성요소 고지 (Third-Party Notices)

OpenMascotAI 자체 코드는 MIT 라이선스입니다([`LICENSE`](LICENSE)). 이 문서는 OpenMascotAI가 **함께 배포하거나, 설치할 때 내려받거나, 설치를 안내하는** 외부 구성요소와 그 라이선스를 모은 사실 목록입니다. 법률 판단이 아닙니다.

> EN: OpenMascotAI's own code is MIT-licensed. This file lists third-party components that ship with the client build,
> that the server downloads at install time, or that the install guide asks you to pip-install, with the license each one
> declares. Items marked "확인 필요" (needs confirmation) could not be confirmed from a license file or package metadata.

- **확인한 근거**: 저장소·패키지 안의 라이선스 파일, 설치된 파이썬 패키지의 메타데이터, 실행 파일이 스스로 밝히는 라이선스(FFmpeg `-L`), 폰트 파일 안의 라이선스 정보. 이 방법으로 확인하지 못한 것은 **확인 필요**로 적었습니다.
- **기준**: 2026-10-02, 저장소에 고정된 버전. 라이선스 원문은 각 "원문" 칸의 위치에 있습니다.
- 각 구성요소의 저작권 표기는 해당 라이선스 원문에 그대로 있습니다.

## 1. 클라이언트 빌드에 들어가는 것

`OpenMascotAI-v<버전>-win64.zip` 에 들어갑니다. 이 파일과 `LICENSE` 는 이 zip과 서버 zip(`OpenMascotAI-server-v<버전>.zip`)의 루트에 함께 들어갑니다(`scripts/package-release.ps1`). 서버 zip의 `LICENSE` 는 서버 폴더에 있는 같은 MIT 본문입니다.

| 구성요소 | 버전 | 라이선스 | 원문 |
|---|---|---|---|
| Live2D Cubism SDK for Unity — Cubism Components(Framework) | 5-r.4.2 | Live2D Open Software License | `OpenMascotAI_Client/Assets/Live2D/Cubism/LICENSE.md` |
| Live2D Cubism Core (`Live2DCubismCore.dll`) | 5-r.4.2 | Live2D Proprietary Software License | `OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/LICENSE.md` |
| UniVRM — UniGLTF(`com.vrmc.gltf`: UniGLTF·UniUnlit·UniHumanoid·SpringBoneJobs) | 0.131.2 | MIT | 패키지 안 `LICENSE.md` |
| UniVRM — VRM-1.0(`com.vrmc.vrm`: VRM10·MToon10·VrmLib·FastSpringBone10) | 0.131.2 | **확인 필요** — 패키지 안에 라이선스 파일이 없음 | — |
| ONNX Runtime (`onnxruntime.dll`, `com.github.asus4.onnxruntime`) | 패키지 0.4.2 | MIT | `OpenMascotAI_Client/Packages/com.github.asus4.onnxruntime/LICENSE` · 같은 폴더 `ThirdPartyNotices.txt` |
| ONNX Runtime for Unity (`com.github.asus4.onnxruntime.unity`) | 0.4.2 | MIT | `OpenMascotAI_Client/Packages/com.github.asus4.onnxruntime.unity/LICENSE` |
| Emoji Search API for TextMeshPro (`com.kyub.emojisearch`) | 1.1.5 | MIT 허가문 | 패키지 안 `LICENSE.md` |
| 이모지 그림 시트(`Assets/Icons/Emojis/sheet_twitter_64.png`, `emoji_pretty.json`) | — | **확인 필요** — 저장소 안에 라이선스 파일이 없음. 출처 단서: Emoji Search API 패키지의 `README.txt` 가 시트와 JSON을 `github.com/iamcal/emoji-data` 에서 받으라고 안내함 | — |
| 음성 구간 감지 모델(`StreamingAssets/Vad/silero_vad.onnx`) | — | **확인 필요** — 저장소 안에 라이선스 파일이 없음. 빌드에 없으면 클라이언트가 Hugging Face `deepghs/silero-vad-onnx`(커밋 고정 주소)에서 받음 | — |
| TextMesh Pro (`com.unity.ugui` 에 포함) | 2.0.0 | Unity Companion License | 패키지 안 `LICENSE.md` |
| Liberation Sans 글꼴(TextMesh Pro 기본 자원) | 2.00.1 | SIL Open Font License 1.1 | `OpenMascotAI_Client/Assets/TextMesh Pro/Fonts/LiberationSans - OFL.txt` |
| Galmuri11 Bold · GalmuriMono9 글꼴 | 2.399 | SIL Open Font License 1.1 | 글꼴 파일 안의 라이선스 정보 |
| DNF Bit Bit v2 글꼴 | 1.010 | **확인 필요** — 글꼴 파일에는 저작권 표기와 배포처 주소만 있음 | — |
| Unity 엔진 런타임(`UnityPlayer.dll`, `D3D12/D3D12Core.dll` 등 빌드에 함께 나오는 파일) | 6000.3.5f2 | **확인 필요** — 빌드와 저장소 안에 라이선스 파일이 없음 | — |
| Unity 패키지 — Input System | 1.17.0 | Unity Companion License | 패키지 안 `LICENSE.md` |
| Unity 패키지 — Post Processing | 3.5.1 | Unity Companion License | 패키지 안 `LICENSE.md` |
| Unity 패키지 — Timeline | 1.8.10 | Unity Companion License | 패키지 안 `LICENSE.md` |
| Unity 패키지 — Collections · Mathematics | 2.6.2 · 1.3.3 | Unity Companion License | 패키지 안 `LICENSE.md` |
| Unity 패키지 — Burst | 1.8.27 | 소스는 Unity Companion License, 그 밖은 Unity Package Distribution License — 함께 든 제3자 구성요소는 별도 | 패키지 안 `LICENSE.md` · `Third Party Notices.md` |
| Unity 패키지 — Vector Graphics | 3.0.0-preview.2 | Unity Companion License — 함께 든 제3자 구성요소는 별도 | 패키지 안 `LICENSE.md` · `Third-Party Notices.md` |
| Unity 패키지 — Visual Scripting | 1.9.9 | Unity Package Distribution License — 함께 든 제3자 구성요소는 별도 | 패키지 안 `LICENSE.md` · `Third Party Notices.md` |
| Unity 패키지 — Multiplayer Center | 1.0.1 | Unity Package Distribution License | 패키지 안 `LICENSE.md` |

알아 둘 것

- **Live2D Cubism Core는 저장소에 없습니다.** 저장소에 넣어 배포할 수 없어 Unity 편집기의 설치 창(메뉴 `OpenMascotAI > Live2D Cubism Core 설치…`)이 Live2D 서버에서 받아 채우고, 플레이어 빌드에는 `Live2DCubismCore.dll` 로 들어갑니다. 빌드에 넣는 `Windows/x86_64/Live2DCubismCore.dll` 은 `Plugins/RedistributableFiles.txt` 의 재배포 가능 파일 목록에 있습니다. `LICENSE.md` 는 직전 회계연도 매출 1,000만 엔 이상 사업자에게 **Cubism SDK Release License**(출판 허락 계약)를 요구합니다.
- **UniVRM·Unity 패키지·Emoji Search API**는 Unity가 `Packages/manifest.json` 의 주소에서 받아 오는 패키지라 원문도 그 패키지 안(`Library/PackageCache`)에 있습니다. ONNX Runtime 패키지 세 개는 `Packages/` 아래 내장 패키지로 쓰지만 git에서 빠져 있어, 새 클론에서는 `manifest.json` 의 npm 레지스트리 판(0.4.2)으로 복원됩니다.
- **글꼴(`OpenMascotAI_Client/Assets/Fonts/`)은 git에서 빠져 있습니다.** 저장소에는 DNF Bit Bit v2·Galmuri11 Bold·GalmuriMono9 파일도, 그 라이선스 파일도 없습니다. 위 표의 글꼴 정보는 개발 PC의 글꼴 파일 안에 든 정보입니다.
- **동봉 캐릭터 팩(`CharacterPacks/` 의 `Lucia`·`DefaultVrma`)** 도 git에서 빠져 있고, 빌드할 때 이 두 폴더만 빌드 옆에 복사됩니다. 이용 조건은 이 저장소에 적혀 있지 않습니다(4절).
- 개발 도구로만 쓰는 패키지(Test Framework, Code Coverage, IDE 연동, Unity Version Control 등)는 빌드에 들어가지 않아 표에서 뺐습니다.
- 클라이언트의 네이티브 알림 감지 플러그인 `LuciaToastListener.dll` 은 이 프로젝트의 코드(`OpenMascotAI_Client/NativePlugins/`)입니다.

## 2. 서버가 설치할 때 내려받는 것

관리 패널 **라이브러리** 탭이 받습니다. 받는 주소는 `OpenMascotAI_Server/Core/manager/registry.py`(와 llama.cpp는 `Core/LlamaCpp/releases.py`)에 있습니다. 저장소와 서버 zip에는 들어 있지 않습니다.

| 구성요소 | 받는 곳 | 라이선스 | 근거 |
|---|---|---|---|
| llama.cpp (llama-server 등) | GitHub `ggml-org/llama.cpp` 최신 릴리스 | MIT | 같은 저장소에서 배포하는 `gguf` 파이썬 패키지(0.19.0)의 `LICENSE` |
| LLVM OpenMP(`libomp.dll`, llama.cpp zip에 포함) | 위와 같음 | Apache License 2.0 with LLVM Exceptions | zip 안 `LICENSE-LLVM-OpenMP` |
| NVIDIA CUDA 런타임(`cudart64`·`cublas64`·`cublasLt64`, CUDA판만) | 위와 같음(`cudart-llama-bin-…zip`) | **확인 필요** — zip 안에 라이선스 파일이 없음 | — |
| FFmpeg (`ffmpeg.zip`) | 이 프로젝트의 GitHub 릴리스 자산(sha256 고정) | GPL v3 이상 | `ffmpeg -L` 출력, 빌드 설정 `--enable-gpl --enable-version3` (빌드 N-124419-gc8a4770599-20260508) |
| GPT-SoVITS ONNX 판 (`GptSoVits.zip`) | 이 프로젝트의 GitHub 릴리스 자산(sha256 고정) | **확인 필요** — zip 안에 라이선스 파일이 없음 | 아래 설명 |
| fastText 언어 판별 모델(`lid.176.bin`, `GptSoVits.zip` 에 포함) | 위와 같음 | CC BY-SA 3.0 | `fast-langdetect` 1.0.1 패키지 메타데이터의 모델 라이선스 표기 |
| 감정 분석 모델(KoELECTRA 파인튜닝 ONNX 판) | Hugging Face `MelissaJ/koelectra-emotion-7-emotion-base-onnx` | Apache-2.0 | 받은 모델 카드(`Lib/Emotion/README.md`)의 `license` 칸. 원본은 `monologg/koelectra-base-v3-discriminator` |
| 음성인식 모델 0.6B(필수)·1.7B(선택) | Hugging Face `ggml-org/Qwen3-ASR-0.6B-GGUF` · `ggml-org/Qwen3-ASR-1.7B-GGUF` | **확인 필요** — 각 저장소 참조(4절) | — |
| 화자 인식 모델 | Hugging Face `csukuangfj/speaker-embedding-models` 의 `3dspeaker_speech_campplus_sv_zh_en_16k-common_advanced.onnx` | **확인 필요** — 저장소 참조(4절) | — |
| 대화 모델(Gemma4 QAT 5종)·LoRA | 저장소가 아직 등록되지 않음(라이브러리 탭에 `준비 중`) | 각 저장소 참조 | 직접 구해 넣는 모델은 그 모델의 이용 약관을 따릅니다 |

`GptSoVits.zip` 에 든 것: GPT-SoVITS 추론을 ONNX로 옮긴 코드(`GPT_SoVITS/onnx_infer/`), 원본 GPT-SoVITS의 텍스트 처리 모듈(`GPT_SoVITS/text/`)과 `tools/i18n/`, ONNX 그래프 7개와 가중치 파일 5개(파인튜닝한 목소리 모델, `chinese-hubert-base`, 화자 인코더), 위의 fastText 모델, 감정별 참조 음성 5개(`Emotions/*.wav`). 각각의 라이선스와 참조 음성의 권리는 zip 안에 적혀 있지 않습니다.

`ffmpeg.zip` 과 `GptSoVits.zip` 은 이 프로젝트가 재배포하는 파일입니다. 두 zip 안에는 고지 파일이 없습니다.

## 3. 서버 실행에 설치하는 파이썬 패키지

사용자가 `pip` 으로 PyPI에서 설치하는 것이라 이 프로젝트가 재배포하지 않습니다. 라이선스는 설치된 패키지의 메타데이터(`License-Expression`, `License`, 분류자)에 적힌 그대로입니다. `requirements.txt` 는 버전이 고정돼 있고, `Lib/GptSoVits/requirements_onnx.txt` 는 대부분 고정하지 않아 표의 버전은 개발 환경에 설치된 판입니다.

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

`OpenMascotAI_Server/Lib/GptSoVits/requirements_onnx.txt` (`GptSoVits.zip` 안에 있는 파일)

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

이 프로젝트를 공개 배포하기 전에 배포자가 확인해야 하는 것입니다.

| 항목 | 확인할 것 |
|---|---|
| Live2D 확장형 앱(Expandable Application) | 사용자가 임의의 `.model3.json` 을 가져오게 하는 이 앱이 확장형 앱에 해당하는지. **Live2D에 문의해야 합니다.** 해당하면 별도 계약이 필요할 수 있습니다(확인 필요, `docs/superpowers/specs/2026-09-29-improvement-audit.md` R10) |
| Cubism SDK Release License | 배포 주체가 매출 기준(직전 회계연도 1,000만 엔 이상)에 드는지 |
| `GptSoVits.zip` | 들어 있는 코드·모델의 라이선스, 참조 음성 5개의 권리, 파인튜닝한 목소리 모델의 원본 데이터 조건 |
| `ffmpeg.zip` | GPL v3 바이너리를 재배포할 때 따르는 의무(소스 제공 등)와 고지 방법 |
| fastText 모델(`lid.176.bin`) | CC BY-SA 3.0 의 저작자 표시·같은 조건 배포를 어떻게 지킬지 |
| NVIDIA CUDA 런타임 | 서버가 llama.cpp 릴리스에서 직접 받는 파일이라 재배포는 아니지만, 이용 조건 |
| DNF Bit Bit v2 글꼴 | 앱에 넣어 배포할 수 있는 조건 |
| 이모지 그림 시트 · 음성 구간 감지 모델 | 출처와 라이선스, 저작자 표시가 필요한지(이모지 시트는 `iamcal/emoji-data` 가 출처 단서) |
| UniVRM VRM-1.0 패키지 | 패키지 안에 라이선스 파일이 없는 부분의 라이선스 |
| Unity 엔진 런타임 | 빌드에 함께 나오는 `UnityPlayer.dll`·`D3D12/D3D12Core.dll` 등의 배포 조건 |
| 음성인식·화자 인식 모델 | Hugging Face 저장소(`ggml-org/Qwen3-ASR-*-GGUF`, `csukuangfj/speaker-embedding-models`)의 라이선스와 이용 조건 |
| 동봉 캐릭터 팩 `Lucia`·`DefaultVrma` | 다른 사람이 받아 쓸 때의 이용 조건(그림·모델·모션) |
| 대화 모델·LoRA | 저장소를 등록할 때 원본 모델(Gemma)과 학습 데이터의 재배포 조건 |
