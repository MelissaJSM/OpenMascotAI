# OpenMascotAI Server

<p align="center"><img src="../docs/brand/hero.png" alt="OpenMascotAI" width="960"></p>

**OpenMascotAI Server**는 실시간 멀티모달 AI 비서 'Lucia'를 위한 고성능 로컬 백엔드 서버 및 관리 도구입니다.  
LLM(대규모 언어 모델), TTS(음성 합성), Vision(화면 인식), 감정 분석 기능을 통합하여 사용자에게 자연스럽고 생동감 있는 상호작용을 제공합니다.

모든 AI 추론은 로컬 GPU 자원을 활용하여 수행되며, 웹 기반 관리 UI(네이티브 창)를 통해 서버 상태를 모니터링하고 제어할 수 있습니다.

---

## 📚 목차
1. [소개](#-소개)
2. [주요 기능](#-주요-기능)
3. [기술 스택](#-기술-스택)
4. [설치 방법](#-설치-방법)
5. [사용 방법](#-사용-방법)
6. [프로젝트 구조](#-프로젝트-구조)
7. [LLM 백엔드 준비](#-llm-백엔드-준비-프리빌드-llamacpp-vulkan)

---

## 📝 소개

이 프로젝트는 외부 API 의존도를 최소화하고, 개인정보 보호와 빠른 응답 속도를 위해 **On-Premise(로컬)** 환경에서 동작하도록 설계되었습니다.  
사용자의 화면을 실시간으로 인식하여 상황에 맞는 대화를 주도하거나, 사용자의 질문에 대해 웹 검색(RAG)을 통해 최신 정보를 답변합니다.

---

## ✨ 주요 기능

*   **통합 제어 패널 (관리 UI)**: 로컬 웹 대시보드(pywebview 네이티브 창)에서 서버 시작/중지, 하드웨어(GPU/CPU) 모니터링, 로그 확인, 설정 변경이 가능합니다.
*   **고성능 로컬 LLM**: 프리빌드 `llama.cpp`(Vulkan) `llama-server` 바이너리를 사용하여 Gemma 3, Gemma 4 등의 최신 모델을 고속으로 추론합니다. (GGUF 양자화, 멀티 GPU, 인텔/AMD/엔비디아 GPU 지원, 모델 폴더 드롭다운(코어·mmproj·MTP 자동 배정)·LoRA 드롭다운, `--swa-full` 토글 — 요청당 고정 지연↓·콜드 프롬프트↓ 대신 VRAM 크게↑, 기본 꺼짐)
*   **API 모드**: 그래픽카드 메모리가 부족하면 로컬 대신 외부 LLM 서비스(OpenAI·Anthropic·Gemini·xAI(Grok)·OpenRouter·Groq·사용자 정의)로 채팅·자비스·관찰·기억 추출을 돌립니다. 기본은 로컬이며, LLM 탭에서 서비스·키·모델을 먼저 설정한 뒤 모니터링 탭에서 API로 전환합니다(모델이 없으면 전환이 거부됩니다). API 모드에서는 모니터링 탭의 **API 사용량** 카드가 오늘·이달 토큰을 모델·용도별로 집계하고(컨셉 자동 생성 호출은 집계에 포함되지 않습니다), LLM 탭에 단가(1M 토큰당 USD)를 넣으면 추정 금액도 함께 보여줍니다. 관찰(리얼톡)은 시간당 호출 상한(기본 20회)과 하루 토큰 예산으로 따로 제한되며, 넘으면 관찰만 멈추고 채팅·자비스는 계속됩니다. API 모드에서는 캐릭터 탭의 컨셉 자동 생성도 외부 서비스로 동작합니다(서버 실행 중에도 가능, 토큰 과금).
*   **저사양 프리셋·예상 VRAM**: 모니터링 탭의 `저사양` 버튼은 TTS·감정분석을 CPU로, 음성인식을 끄기로 한 번에 바꿉니다(TTS가 꺼져 있으면 그대로 두며, **설정 적용** 뒤 반영). `원래대로` 버튼은 저사양을 누르기 전 설정으로 되돌립니다(기억된 값이 없으면 TTS GPU·감정분석 GPU·음성인식 켜기). 두 버튼은 API 모드에서만 표시됩니다. LLM 탭의 GPU 카드는 현재 설정으로 예상되는 VRAM(가중치 + KV 캐시 + 보조 모델)을 슬롯별로 보여 주고, 용량의 90%·100%를 넘으면 경고합니다.
*   **감성적인 TTS**: `GPT-SoVITS`를 활용하여 텍스트의 감정(기쁨, 슬픔, 분노 등)을 분석하고 그에 맞는 톤으로 음성을 생성합니다.
*   **실시간 화면 인식 (Vision)**: 사용자의 화면을 캡처하여 상황을 분석하고, AI가 먼저 말을 거는 능동적인 상호작용을 지원합니다.
*   **RAG 웹 검색**: `DuckDuckGo`(ddgs)를 통해 최신 웹 정보를 검색하여 답변의 정확도를 높입니다.
*   **모델 관리자**: 관리 UI 내에서 필요한 AI 모델 파일을 손쉽게 다운로드하고 관리할 수 있습니다. llama.cpp 백엔드는 항상 GitHub 최신 릴리스를 받아 자동으로 해제·관리됩니다.

---

## 🛠 기술 스택

### Core
*   **Language**: Python 3.11~3.13 (3.13 권장)
*   **Framework**: FastAPI (WebSocket & REST API)
*   **Database**: SQLite (대화 로그 및 설정 저장 — 파이썬 내장, 별도 설치 불필요)

### AI & ML
*   **LLM Backend**: llama.cpp 프리빌드 `llama-server` (Vulkan, GGUF, Gemma 3/4 지원 — 최신 릴리스 자동 관리)
*   **TTS Engine**: GPT-SoVITS (ONNX)
*   **Emotion Analysis / 검색 분류**: KoELECTRA (ONNX Runtime — torch 불필요, 전 GPU 벤더 호환)
*   **Vision**: Multimodal LLM Integration

### 관리 UI & Tools
*   **Interface**: HTML/CSS/JS + FastAPI(WebSocket), pywebview 네이티브 창 (미설치 시 기본 브라우저 폴백)
*   **Process Management**: asyncio subprocess, psutil
*   **Search**: DuckDuckGo (ddgs)
*   **GPU Monitoring**: Vulkan 직접 열거(ctypes) + OS별 사용량(Windows PDH / Linux NVML·sysfs)

---

## 📥 설치 방법

### 1. 필수 요구 사항
*   **OS**: Windows 10/11 (Linux 호환 가능하나 관리 UI는 Windows 최적화)
    *   우분투에서 네이티브 창을 쓰려면 `sudo apt install python3-gi gir1.2-webkit2-4.1` 이 필요합니다. 설치하지 않으면 기본 브라우저로 폴백됩니다.
*   **Python**: 3.11~3.13 (3.13 권장) — 설치 스크립트가 자동 탐색
*   **GPU**: Vulkan 지원 GPU (인텔/AMD/엔비디아, VRAM 8GB 이상 권장)

데이터베이스는 SQLite 내장이므로 별도 설치가 필요 없습니다 (`data/lucia.db` 자동 생성).

### 2. 클론 및 자동 세팅
```bash
git clone https://github.com/YourRepo/OpenMascotAI_Server.git
cd OpenMascotAI_Server
```
설치 스크립트를 실행합니다.

*   **윈도우**: `setup.bat` 더블클릭 (또는 터미널에서 `setup.bat`)
*   **우분투**: `./setup.sh` (또는 `bash setup.sh`)

스크립트가 Python 3.11~3.13 탐색(3.13 권장) → `venv` 생성 → 의존성 설치(서버 +
TTS) → 시스템 의존성(Vulkan/ffmpeg 등) 점검까지 수행하고 요약을 출력합니다.
`[주의]`로 표시된 항목은 안내된 명령으로 설치한 뒤 스크립트를 다시 실행하면
재점검됩니다. 설치가 반복 실패하면 `venv/` 폴더를 지우고 다시 실행하세요.
(LLM 백엔드 아카이브와 모델 파일은 관리 UI의 **필수 파일** 탭에서
다운로드합니다 — 아래 [LLM 백엔드 준비](#-llm-백엔드-준비-프리빌드-llamacpp-vulkan) 참고.)

### 3. (참고) 구버전 MySQL 데이터
신규 설치라면 이 절은 건너뜁니다 — SQLite DB(`data/lucia.db`)와 테이블은 첫 실행 시
자동 생성됩니다. MySQL 시절(2026-08-06 이전) 대화 로그를 옮겨야 한다면 이 정리 이전 릴리스(v1.2.5 이하)에
동봉된 `scripts/migrate_mysql_to_sqlite.py`를 사용하세요 (현재 버전에서는 제거됨).

---

## 🚀 사용 방법

### 1. 관리 도구 실행
프로젝트 루트에서 다음 명령어로 관리 UI를 실행합니다.
```bash
# 윈도우
venv\Scripts\python openmascotai.py
# 우분투
venv/bin/python openmascotai.py
```
pywebview 네이티브 창이 뜨며, 창을 띄울 수 없는 환경에서는 기본 브라우저로 폴백됩니다.

### 2. 초기 설정
1.  **필수 파일 다운로드**: 라이브러리 탭의 **필수 파일** 하위 탭에서 llama.cpp(Vulkan)·GptSoVits·ffmpeg(윈도우 전용)·감정분석 모델을 받습니다 (`일괄 다운로드` 버튼으로 한 번에 가능). LLM GGUF(Gemma4 QAT 시리즈)는 **Gemma4_QAT** 하위 탭에서 받습니다.
2.  **LLM 모델 선택**: LLM 탭의 **모델** 드롭다운에서 `Models/LLM/` 아래 폴더를 고릅니다(코어·mmproj·MTP GGUF는 폴더 안에서 자동 배정). 직접 받은 모델도 폴더째 `Models/LLM/`에 넣으면 목록에 뜹니다(**폴더 열기** 버튼이 선택한 모델 폴더, 선택이 없으면 `Models/LLM/` 루트를 탐색기로 엽니다). 캐릭터 LoRA는 라이브러리 탭 **LoRA** 하위 탭에서 받고(저장 위치 = 해당 모델 폴더, 파일명 규칙 `{캐릭터}-{모델키 소문자}.lora.gguf`), LLM 탭 **LoRA** 드롭다운에서 고릅니다. "(없음)"이면 LoRA 없이(순정) 구동합니다.
3.  **API 모드**: 그래픽카드 메모리가 부족하면 모니터링 탭 상단의 `로컬 / API` 토글로 외부 LLM 서비스를 쓸 수 있습니다. 지원 서비스: OpenAI·OpenAI (gpt-6 이상)·Anthropic(Claude)·Gemini·xAI(Grok)·OpenRouter·Groq(groq.com, xAI와 별개)·사용자 정의(OpenAI 호환 서버). gpt-6 계열은 "OpenAI (gpt-6 이상)" 프리셋을 고르거나 OpenAI 프리셋에서 자동 전환되며, Claude는 Anthropic (Claude) 프리셋으로 씁니다. LLM 탭에서 서비스·키·모델을 먼저 설정한 뒤 모니터링 탭에서 API로 전환합니다(모델이 없으면 전환이 거부됩니다) — 서비스를 고르고 API 키를 저장한 뒤 연결 테스트로 모델을 선택하세요. 키는 `data/secrets.json`에 암호화(Windows DPAPI)되어 저장되며 DB·설정 백업에는 들어가지 않습니다. TTS·감정분석·음성인식은 계속 이 PC에서 돌아가며, VRAM이 부족하면 각 탭에서 CPU 모드나 끄기를 고르세요 — 모니터링 탭의 `저사양` 버튼을 누르면 TTS·감정분석을 CPU로, 음성인식을 끄기로 한 번에 바꿉니다(TTS가 꺼져 있으면 그대로; **설정 적용** 뒤 반영). `원래대로` 버튼은 저사양을 누르기 전 설정으로 되돌리며(기억된 값이 없으면 TTS GPU·감정분석 GPU·음성인식 켜기), 두 버튼은 API 모드에서만 표시됩니다. LLM 탭의 GPU 카드는 현재 설정으로 예상되는 VRAM(가중치 + KV 캐시 + 보조 모델)을 슬롯별로 보여 주고 90%·100%를 넘으면 경고하니, 컨텍스트·슬롯 수를 정할 때 참고하세요. API 모드에서는 캐릭터 탭의 컨셉 자동 생성도 외부 서비스로 동작합니다(서버 실행 중에도 가능, 토큰 과금). 기본은 로컬 모드입니다. 사용량은 모니터링 탭의 **API 사용량** 카드에서 오늘·이달 토큰을 모델·용도별로 확인할 수 있고(컨셉 자동 생성 호출은 집계에 포함되지 않습니다), LLM 탭의 단가 칸(1M 토큰당 USD)을 채우면 추정 금액도 표시됩니다(단가표는 내장하지 않으니 서비스 요금표를 보고 직접 입력하세요). 관찰(리얼톡)은 LLM 탭의 **관찰 비용 가드**(시간당 호출 상한 기본 20회·하루 토큰 예산, 0 = 무제한)로 따로 제한되며, 넘으면 관찰만 멈추고 채팅·자비스·알림은 계속됩니다.
4.  **하드웨어 설정**: 사용할 GPU 인덱스와 VRAM 할당량을 설정합니다.

DB 접속 설정은 필요 없습니다 — SQLite DB(`data/lucia.db`)가 자동 생성·관리됩니다.
**DB 탭**은 DB 경로 확인, 백업(내보내기)·복원(가져오기), 내장 DB 브라우저(조회·편집),
대화 로그/서버 설정 초기화 용도로 사용합니다. RAG(웹 검색) 진단은 **TTS/필터/RAG 탭**에 있습니다.
백업은 서버 실행 중에도 안전하며(WAL 반영 스냅샷), 복원은 서버 중지 상태에서만 가능하고
복원 직전의 DB가 `data/lucia-pre-restore-*.db`로 자동 보관됩니다.

### 3. 서버 시작
*   메인 화면의 **Start** 버튼을 클릭합니다.
*   `Main Server`, `LLM Server`, `TTS Server`가 순차적으로 부팅됩니다.
*   상태 표시등이 모두 **초록색(Running)**으로 바뀌면 준비 완료입니다.

### 4. 클라이언트 연결
*   Unity, Unreal Engine, 또는 웹 클라이언트에서 `ws://<SERVER_IP>:3545/ws`로 WebSocket 연결을 시도합니다.

#### 자비스 모드(도구 호출) 프로토콜
`chat` 요청에 `jarvis: {enabled: true, allow_<카테고리>: bool, confirm_<그룹>: bool, max_calls, tool_timeout, confirm_wait}`를 실으면
서버가 `Core/ai/jarvis_tools.py` 카탈로그를 LLM에 주입한다. 모델이 도구를 호출하면 서버→클라 `tool_request
{call_id, name, args_json, risk: "safe"|"confirm", say}`를 보내고 클라→서버 `tool_result {call_id, ok, output, error?}`를
기다린 뒤(한 턴 최대 `max_calls`개 도구 호출) 평소와 같은 `chat_result`로 마무리한다. 처리 중 `status.stage == "tool_running"`이 흐른다.
`jarvis`가 없거나 `enabled:false`면 기존 경로와 완전히 동일하다. 설계: `docs/superpowers/specs/2026-08-22-jarvis-mode-design.md`(루트).
서버→클라 `tool_request`는 `{op, call_id, name, args_json, risk, say}` 형태의 최상위 평면 객체다(`data` 래핑 없음)인 반면,
클라→서버 `tool_result`는 다른 op들과 같은 봉투 규칙을 따라 `{op: "tool_result", data: {call_id, ok, output, error?}}`로 감싼다.
`capture_screen`은 클라가 캡처한 JPEG를 `POST /upload/image`로 먼저 올린 뒤 `output`에 그 `image_id`를 담아 `tool_result`로 돌려주면,
서버가 임시 폴더에서 그 파일을 찾아 다음 LLM 호출의 입력 이미지로 첨부한다.
확인 등급 중 `powershell`(임의 코드 실행)과 `app_exit`(`mascot quit`/`restart` — 마스코트 앱 종료·재시작)은 `confirm_master`를 꺼도 각자의 토글(`confirm_powershell`·`confirm_app_exit`, 기본 켜짐)만 본다. 앱 종료·재시작은 되돌릴 수 없고(어시스턴트로는 복구 불가) 실행 뒤 결과를 보고할 수도 없어, 클라이언트는 도구 결과를 먼저 돌려주고 작별 발화가 끝난 뒤에 실제로 종료한다.

카탈로그 89개 중 **`web_search`·`read_webpage` 두 도구는 서버가 직접 실행한다** — 이 둘만은 `tool_request`가 클라이언트로 내려가지 않고(확인 팝업도 없다 — 읽기 전용) 서버가 기존 RAG 모듈(`Core/ai/rag_search.py`)의 ddgs 코드를 그대로 돌려 결과를 모델에게 되먹인다. 클라이언트가 구현하는 도구는 나머지 87개다. 출력 포맷은 재학습 데이터셋과 글자 단위로 맞춰져 있다 — `web_search`는 `1. {제목} — {url}` + 공백 3칸 들여쓴 스니펫, `read_webpage`는 `title:`/`url:`/`---`/본문(2,000자 상한), 실패는 `timeout`·`no_results`·`fetch_failed` 셋 중 하나다. `allow_web`이 꺼져 있으면 애초에 프롬프트에서 빠지고, 그래도 호출되면 `category_disabled`로 되돌린다.

**최신 정보는 자비스 턴·일반 채팅 턴 모두 모델이 `web_search`를 직접 부르는 도구 경로로만 들어온다.** 예전의 자동 RAG(KoELECTRA 검색분류 ONNX 라우터 → 검색 → 프롬프트 주입) 경로는 2026-09-02에 퇴역·삭제됐다 — 실모델·실네트워크 E2E(2026-08-25, 21턴)에서 자동 RAG 문맥이 프롬프트에 있으면 모델은 도구를 아예 부르지 않고(문서를 얻은 11턴에서 호출 0회) 그중 5턴은 "정확한 수치가 없다"며 근거 없이 물러났지만, 끈 상태에서는 6/6이 구체적 수치를 근거와 함께 답했다(한 턴은 스스로 `web_search` → `read_webpage`까지 갔다). 일반 채팅 턴은 2026-09-02부터 자비스와 같은 `web_search`/`read_webpage` 도구 경로를 쓰며, 이 도구 2개를 프롬프트에 실을지는 관리 UI **TTS/필터/RAG 탭의 "웹 검색 사용"** 토글(DB `chat_web_tools`, 기본 켜짐)로 켜고 끈다 — 끄면 도구 없는 순수 대화 경로다. 자비스 ON 턴은 이 토글과 무관하게 카탈로그 전체를 싣는다.

중복 검색은 **턴 캐시**로 막는다. 자비스 턴이 시작될 때 (정규화 검색어 → 문서) 딕셔너리를 하나 만들어, 같은 턴에서 같은 검색어를 두 번 부르면 네트워크는 한 번만 탄다(실측 1965ms → 0ms). 캐시는 턴이 끝나면 사라진다(전역 캐시가 아니다 — 최신성 유지). 캐시 히트 여부는 로그에 남는다.

자비스 턴은 기본적으로 요청 payload에 `lora: [{id, scale: 0.0}]`을 실어 **페르소나 LoRA를 그 요청에만 끈다** — LoRA 8.0을 얹은 채로는 도구를 한 번도 호출하지 않고 "실행했어요"라고 거짓 보고하는 것이 실측으로 확인됐다(스펙 부록 A). 일반 채팅·관찰·기억 추출 요청은 그대로라 페르소나는 유지된다. 클라 자비스 설정의 `use_lora`("도구 턴에 페르소나 LoRA 사용", **기본 꺼짐**)를 켜면 override를 보내지 않아 어댑터가 기동 스케일 그대로 쓰인다 — 도구 호출 샘플을 섞어 재학습한 LoRA가 준비되면 그때 켠다.

자비스 턴이 대화 로그에 남기는 `[도구] 이름(인자) ok` 한 줄은 **DB에만 남고 다음 턴 프롬프트에는 들어가지 않는다** — `Core/ai/memory.py`의 `strip_tool_summary`가 히스토리를 만들 때 꼬리의 그 줄을 걷어낸다(저장·로그 창 표시는 그대로다). 2차 재학습 LoRA 실측에서 모델이 프롬프트에 보이는 이 형식을 자기 출력으로 흉내 내, 도구를 한 번도 부르지 않은 채 `[도구] cancel_timer(...) ok`를 지어내고 작업 완료를 보고했다(채점 164턴 중 17턴이 허위 완료 보고, 그중 13턴이 마커 위조 — 스펙 부록 I.4·I.11). 두 학습 데이터셋(도구 4,695행·대화 9,742행)에 이 문자열은 0건이라, 배운 것이 아니라 프롬프트 문맥을 모방한 것이다. 거르는 규칙은 의도적으로 보수적이다 — **줄 맨 앞이 `[도구] `로 시작하는 꼬리 줄**만 지우고 문장 중간이나 들여쓴 인용은 남긴다. 같은 필터가 사실 추출 입력(`build_extract_messages`)과 트리밍 토큰 계산(실제로 보내는 텍스트 기준)에도 걸리고, 관찰 경로는 DB 로그를 쓰지 않아 해당이 없다. 무엇을 했는지는 모델의 본문 응답("볼륨 30으로 맞췄어요")에 이미 자연어로 남아 있어 **다른 형식으로 되살리지 않는다** — 새 주석 형식은 흉내 낼 대상을 하나 더 만들 뿐이다.

---

## 📂 프로젝트 구조

```
OpenMascotAI_Server/
├── openmascotai.py       # 프로그램 진입점 (관리 UI 실행)
├── setup.bat / setup.sh   # 자동 세팅 스크립트 (윈도우/우분투)
├── Core/                  # 핵심 로직 (AI, DB, 통신)
│   ├── manager/             # 관리 서버 (FastAPI) — 프로세스 감독·다운로드·자체 업데이트·이벤트/로그 버스
│   │   ├── app.py / routes/     # 앱 조립·WS·정적 서빙 / 도메인별 REST 라우터 (system·config·db·downloads·update)
│   │   ├── supervisor.py        # 자식 프로세스 생명주기 (헬스: supervisor_health.py, 기동: supervisor_launch.py)
│   │   ├── downloads.py         # 다운로드 관리자 (잡: download_jobs.py, HTTP: download_http.py)
│   │   └── db_service.py        # 관리 앱 DB 작업 (설정 저장·브라우저; 백업·복원: db_backup.py)
│   ├── server/              # 메인 서버 (FastAPI WebSocket) — app·handlers/(op별)·audio_store·connection·frame_gate·ws_loop·tool_waiter
│   ├── ai/                  # 추론 어댑터 — llm_handler(+llm_prompts)·memory·rag_search·emotion_analyzer·tts_client·asr·onnx_*·jarvis_tools·web_tools
│   ├── db/                  # SQLite — sql(연결/쿼리)·sql_schema(명세/자동 등록)·sql_settings(설정 저장)
│   ├── hardware/            # gpu_info(Vulkan 열거·총 VRAM)·vram_usage(PDH/NVML/sysfs)
│   ├── runtime/             # server_config(전역 설정)·process_utils·runtime_control·essential_check·failure_diagnosis
│   ├── LlamaCpp/            # llama.cpp 바이너리 스캔/자동 해제/서버 인자 (binaries.py 등)
│   └── __version__.py       # 서버 버전 원천
├── Lib/                   # 런타임 코어파일 (대용량 파일은 직접 다운로드 — 커밋 금지)
│   ├── LlamaCpp/            # 프리빌드 llama.cpp(Vulkan) 아카이브 + 해제된 llama-server 바이너리
│   ├── GptSoVits/           # TTS 백엔드 (GPT-SoVITS ONNX — 필수 파일 탭에서 다운로드, 리포 미포함)
│   ├── Emotion/             # 감정 분석 ONNX 모델
│   └── ffmpeg/              # 윈도우용 FFmpeg 실행 파일/DLL (필수 파일 탭에서 다운로드, PATH 주입용)
├── Models/                # 다운로드된 모델 저장소
│   └── LLM/                 # LLM GGUF 모델 파일
├── data/                  # SQLite DB (lucia.db — 첫 실행 시 자동 생성, 커밋 금지)
├── Ui/                    # 관리 UI 정적 자원 (서버 제어 로직은 Core/manager/)
│   └── web/
│       ├── index.html       # 관리 UI 화면
│       ├── css/style.css
│       ├── img/             # 캐릭터/GPU 이미지
│       └── js/              # api·ws 클라이언트 + 탭별 로직(tabs/; LLM 탭은 tabs/llm/, TTS/필터 탭은 tabs/ttsfilter/ 하위 모듈)
├── scripts/               # 보조 도구 (setup_env.py, repackage_gptsovits.py, apply_update.py)
└── tests/                 # pytest 테스트 스위트 (db·ai·hardware·runtime·server·manager 하위 폴더)
```

---

## ⚠️ 주의 사항
*   **포트 충돌**: 기본 포트(3545, 3546, 3982, 4595)가 사용 중인지 확인하세요.
*   **GPU 메모리**: LLM과 TTS 모델을 동시에 로드하므로 충분한 VRAM이 필요합니다. 부족할 경우 LLM 탭의 캐시 양자화(Cache Quantization) 옵션을 조절하세요.
*   **설정 저장소**: 모든 설정은 관리 UI에서 변경하며 SQLite DB(`data/lucia.db`)에 저장됩니다. 구버전의 `config.json`이 있으면 첫 기동 시 자동으로 흡수되고 `config.json.migrated`로 이름이 바뀝니다.

---

## 🧩 LLM 백엔드 준비 (프리빌드 llama.cpp, Vulkan)

LLM은 llama.cpp 공식 프리빌드 `llama-server`(Vulkan)로 구동됩니다. 인텔/AMD/엔비디아
GPU 모두 지원합니다. 아카이브는 용량 문제로 리포에 포함되지 않습니다.

**권장 방법 — 관리 UI에서 자동 설치:** 라이브러리 탭의 **필수 파일** 하위 탭에서
받으면 GitHub **최신 릴리스**를 자동으로 내려받아 즉시 해제합니다 (해제 성공 시
원본 아카이브는 삭제). 이후에도 다시 받으면 항상 최신 빌드로 갱신되며, 구버전
아카이브·해제 폴더는 자동 정리됩니다.

**수동 방법:** https://github.com/ggml-org/llama.cpp/releases 에서 원하는 릴리스의
아래 파일을 받아 압축을 풀지 말고 그대로 `Lib/LlamaCpp/` 폴더에 둡니다.
서버 기동 시 자동으로 해제됩니다.
   - Windows: `llama-b<빌드>-bin-win-vulkan-x64.zip`
   - Ubuntu: `llama-b<빌드>-bin-ubuntu-vulkan-x64.tar.gz`

빌드 버전은 고정 핀이 아니라 `Lib/LlamaCpp/` 스캔으로 결정됩니다 — 여러 빌드가
있으면 가장 높은 빌드를 사용하므로, 별도의 코드 수정 없이 아카이브만 두면 됩니다.

**llama.cpp (CUDA):** Windows + NVIDIA 전용 선택 항목입니다. 드라이버 580.88 이상은
CUDA 13.3, 528.33 이상은 12.4를 자동 선택해 본체와 cudart 런타임을 함께 받습니다
(라이브러리 탭 **필수 파일**의 별도 행 — 조건을 못 갖춘 PC에서는 사유와 함께
비활성). LLM 탭에서 **실행 백엔드**(자동/Vulkan/CUDA)와 **다중 GPU 분할 방식**
(레이어/행)을 지원하며, 자동 모드에서 CUDA 기동이 실패하면 Vulkan으로 한 번
재시도합니다. Ubuntu는 CUDA 프리빌드가 없어 Vulkan 전용입니다.

참고(다중 GPU): Vulkan의 GPU 열거 순서는 CUDA(PCI_BUS_ID) 순서와 다를 수 있습니다.
다중 GPU 환경에서 GPU 인덱스 설정이 이전과 다른 물리 GPU를 가리키면 인덱스를 조정하세요.
