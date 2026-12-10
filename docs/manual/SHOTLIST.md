# 스크린샷 촬영 목록

깃북 동기화 대상(`ko/`·`en/`) 밖에 있어 문서로 발행되지 않는 작업용 문서입니다.

관리 패널은 `scripts/docs/shoot_server.py` 가 자동으로 찍습니다(사이드바 탭 11장 + 하위 탭·외부 서비스 화면 3장 — 아래 '관리 패널' 절, 장면 9장 — '3차 목록' 절).
캐릭터 앱은 `scripts/docs/shoot_client.py` 가 확인용 빌드를 검사 인자로 띄워 그 창의 사각형만 무인으로 찍습니다(아래 '캐릭터 앱' 절). 바탕화면 위에 뜬 장면(캐릭터와 말풍선)과 트레이 메뉴만 직접 찍습니다.

## 캐릭터 앱 (무인 촬영 — 2026-10 캐릭터 앱 개편 뒤 다시 찍음)

캐릭터 앱이 사용자 중심 화면으로 바뀌어(설정 창 11탭과 '고급 설정 보기', 트레이·우클릭 메뉴 새 이름, 대화 기록 창, 표정·모션 설정 창, 확인 카드) 그림을 새 화면·예시 데이터로 다시 찍었습니다(2026-09에 찍은 옛 화면 그림을 바꿨다). 한국어·영어 두 벌, 저장 위치는 `docs/manual/ko/images/client/` · `docs/manual/en/images/client/` 이고 파일 이름은 아래 `파일` 칸 그대로입니다.

무인 촬영은 `python scripts/docs/shoot_client.py <확인용 빌드 폴더> <출력 폴더>` 가 합니다. 사용자의 앱이 아니라 확인용 빌드(제품 이름 `OpenMascotAI … Check` — 사용자 설정·데이터를 쓰지 않는다. 다른 이름이거나 사용자의 앱이 켜져 있으면 찍지 않는다)를 검사 인자로 띄우고, 앱이 로그에 남긴 그 창의 사각형(`shown rect=`)만 잘라 저장합니다. 창 밖의 바탕화면은 찍지 않습니다. 화면 언어는 `-uilang ko|en`, 보기는 `-uiview simple|advanced` 로 그 실행에서만 정합니다(저장하지 않는다). 아무것도 누르지 않습니다 — 확인 카드는 `-confirmpreview` 가 펼쳤다 접고, 우클릭 메뉴는 `-contextmenu`, 잠금 화면은 `-lockpreview`, 자비스 확인 창은 `-jarvisconfirmpreview` 가 띄웠다 닫으며, 대화 기록 창은 `-logsample` 이 예시 대화로 엽니다. 그림은 출력 폴더에 쌓이고, 한 장씩 본 뒤 위 저장 위치로 옮깁니다.

| 파일 | 장면 | 들어갈 곳 | 상태 |
|---|---|---|---|
| `desktop.png` | 바탕화면 위 캐릭터·입력창·상태등 | client/guide.md 화면 구성, getting-started/install-client.md, 저장소 README | 완료 — 2026-09-16 그림이 이미 히요리(다시 찍을 필요 없음, 2026-12-10 확인) |
| `chat.png` | 말풍선에 답이 떠 있고 감정 카드가 보이는 대화 | client/guide.md 대화하기, getting-started/first-run.md, 저장소 README | 한국어 완료(2026-12-10 사용자가 직접 찍음, 히요리) · **영어 다시 찍기(직접)**. 이전: 2026-10-24 사용자가 직접 찍음 — 아래 '직접 찍는 그림', 검은 여백은 내용 둘레 40px로 맞춰 자름 |
| `capture-gallery.png` | Pause 캡처 뒤 썸네일 띠 | client/guide.md 화면을 보여 주며 묻기 | 그대로 — 바뀐 화면이 없다 |
| `jarvis-confirm.png` | 자비스 확인 창(`컴퓨터를 절전 모드로 바꿀까요?`) | client/guide.md 자비스, client/jarvis.md | 새 화면 — 완료. 찍는 법: `-jarvisconfirmpreview`(도구를 실행하지 않고 확인 창만 띄웠다 닫는다). 확인 문장이 사람 말로 바뀌었다(옛 그림의 `전원 동작 'sleep'을(를) 실행할까요?`) |
| `tray-menu.png` | 옛 트레이 아이콘 메뉴 | 쓰는 곳 없음 — 트레이 메뉴는 캐릭터 우클릭 메뉴와 같은 표(일곱 묶음 22항목)라 `context-menu.png`를 쓴다 | 지움(2026-10-24 사용자 결정) |
| `context-menu.png` | 캐릭터 우클릭 메뉴(트레이 메뉴와 같은 표 — 일곱 묶음 22항목) | client/guide.md 시스템 트레이 메뉴, getting-started/first-run.md | 새 화면 — 완료. 찍는 법: `-contextmenu` |
| `settings-character.png` | 캐릭터 탭 위쪽(기본 보기) | client/guide.md 캐릭터 바꾸기, 저장소 README | 새 화면 — 완료. 찍는 법: `-settingstab Live2D` |
| `settings-character-2.png` | 캐릭터 탭 아래쪽(말풍선·입력·반응, 기본 보기) | client/guide.md 반응 | 새 화면 — 완료. 찍는 법: `-settingstab Live2Db` |
| `settings-graphics.png` | 그래픽 탭(고급 보기 — 프레임·세부 카드까지) | client/guide.md 그래픽 설정 | 새 화면 — 완료. 찍는 법: `-uiview advanced -settingstab Graphic` |
| `settings-jarvis.png` | 자비스 탭 위쪽(기본 보기) | client/guide.md 자비스, 저장소 README | 새 화면 — 완료. 찍는 법: `-settingstab Jarvis` |
| `settings-jarvis-2.png` | 자비스 탭 고급 카드 '도구 허용'(일상 조작 묶음) | client/guide.md 자비스 | 새 화면 — 완료. 찍는 법: `-uiview advanced -settingstab Jarvism` |
| `settings-sound.png` | 소리·마이크 탭 위쪽(스피커·마이크) | client/guide.md 소리 설정 | 새 화면 — 완료. 찍는 법: `-settingstab Voice` |
| `settings-voice.png` | 소리·마이크 탭 아래쪽(이름 부르면 대답·내 목소리만 듣기) | client/guide.md 목소리로 말 걸기 | 새 화면 — 완료. 찍는 법: `-settingstab Voiceb` |
| `settings-server.png` | 서버 연결 탭(서버 주소 칸 비움 — 서버가 꺼진 화면) | client/guide.md 서버 연결, getting-started/install-client.md | 새 화면 — 완료. 찍는 법: `-settingstab Server`(맨 아래 `고급 설정에서 바꾼 값이 1개 있어요 (포트 번호)` 는 확인용 설정의 포트 탓 — 그대로 둔다) |
| `settings-etc.png` | 일반 탭 리얼톡 카드(고급 보기) | client/guide.md 리얼톡, tuning/realtalk.md | 새 화면 — 완료. 찍는 법: `-uiview advanced -settingstab Etc@RealTalkCard`(그 카드가 보이게 굴린다) |
| `settings-lock.png` | 잠금 탭(잠금·비밀번호 바꾸기) | client/guide.md 잠금과 비밀번호 | 새 화면 — 완료. 찍는 법: `-settingstab Lock` |
| `settings-update.png` | 업데이트 탭 | client/guide.md 업데이트 | 새 화면 — 완료. 찍는 법: `-settingstab Update` |
| `settings-reset.png` | 일반 탭 맨 아래 '설정 초기화' 확인 카드를 펼친 화면 | client/guide.md 설정 초기화 | 새 화면 — 완료. 찍는 법: `-confirmpreview reset` |
| `mapping.png` | 표정·모션 설정 창(기본 보기) | client/guide.md 표정·모션 설정 창 | 새 화면 — 완료. 찍는 법: `-mappingwindow` |
| `log.png` | 대화 기록 창(왼쪽 대화 목록과 말풍선 몇 줄) | client/guide.md 대화 기록 창 | 새 화면 — 완료. 찍는 법: `-logsample <예시 파일>`(**예시 대화만** — 촬영 도구가 쓰는 예시 파일, 실제 대화 금지, 서버에 보내지도 저장하지도 않는다). 사용자가 확인했다(2026-10-24 — 넣기 전에 예시 대화뿐인지 한 장씩 검토했다) |
| `lock-screen.png` | 잠금 화면(비밀번호 입력 대기) | client/guide.md 잠금과 비밀번호 | 새 화면 — 완료. 찍는 법: `-lockpreview`(잠그지 않고 잠금 화면만 보였다 숨긴다) |
| `guide-window.png` | 옛 가이드 창 | 쓰는 곳 없음(도움말은 설정 창 '도움말' 탭) | 지움 |
| `log-context-menu.png` | 옛 로그 창 우클릭 메뉴 | 쓰는 곳 없음(메뉴는 글 표로 설명) | 지움 |
| `settings-advanced.png` | **새 그림** — 왼쪽 메뉴 맨 아래 '고급 설정 보기'와 숨긴 값 알림 줄이 보이는 설정 창 | client/guide.md 설정 창 | 새 그림 — 완료(그림 줄 넣음). 찍는 법: 자비스 탭 아래쪽 `-settingstab Jarvisb`(기본 보기 — 확인용 설정은 파일 색인을 꺼 두어 `(파일 색인)` 알림 줄이 보인다) |
| `mapping-advanced.png` | **새 그림** — 표정·모션 설정 창 고급 카드 '부위별 터치 반응' | client/guide.md 표정·모션 설정 창 | 새 그림 — 완료(그림 줄 넣음). 찍는 법: `-uiview advanced -mappingwindow -mappingwindowreveal GroupCard`(창 아래쪽 '부위별 터치 반응' 카드가 보이게 굴린다) |

**안 찍는 화면** — 도움말·정보·개발자 도구 탭(글이 전부이거나, 개발자 도구에는 경로가 든 앱 기록이 보인다)과 시작 화면(바탕화면 위에 뜬다 — 글 표로 설명)은 찍지 않습니다.

### 캐릭터 앱 — 직접 찍는 그림 (`chat.png`)

평소 쓰는 캐릭터 앱으로 한국어·영어 한 장씩 찍습니다. 찍기 전에 바탕화면의 다른 창을 닫거나 최소화합니다. 영어 그림은 설정 창 '일반' 탭 '언어 (Language)'를 `English`로 바꿔 앱을 다시 시작한 뒤 찍고, 다 찍으면 `한국어`로 되돌립니다. 그림은 캡처 도구에서 PNG로 저장해 `docs/manual/ko/images/client/`·`docs/manual/en/images/client/`의 같은 이름에 덮어씁니다.

`chat.png`

1. 서버를 켜 둡니다(관리 패널 홈 [시작]).
2. 바탕화면 대신 검은 단색 배경을 띄웁니다 — 브라우저 주소창에 `data:text/html,<body style="background:#000">` 를 넣고 F11(전체 화면). 캐릭터는 늘 다른 창보다 위에 있어 그 배경 위에 뜹니다.
3. 입력창에 무해한 질문 하나만 보냅니다 — 한국어 `안녕! 오늘 기분 어때?`, 영어 `Hi! How are you today?`(답이 한국어로 오면 `Please answer in English.` 를 붙여 다시). 실제 대화(일정·이름·파일 이름 등)는 쓰지 않습니다.
4. 답이 말풍선에 다 나오면 마우스를 말풍선 위에 올려 둔 채(그동안 닫히지 않는다) Win+Shift+S를 누르고 '사각형'으로 캐릭터·감정 카드·말풍선·입력창만 둘러 잡습니다. 상태등·작업표시줄은 빼고 잡습니다.
5. F11로 전체 화면을 끕니다. 이 질문과 답은 대화 기록에 남으니 원하면 대화 기록 창에서 말풍선을 오른쪽 클릭해 '대화 한 건 삭제'로 지웁니다.

### 캐릭터 앱 — 찍기 전에 (개인정보)

* 확인용 빌드의 설정은 서버 주소를 비우고 아무도 듣지 않는 포트를 씁니다 — 사용자의 서버·관리 패널·데이터에 붙지 않습니다.
* 대화 기록이 찍히는 그림(`log.png`)에는 실제 대화를 넣지 않습니다. 예시 데이터로만 찍고, 사용자가 확인한 뒤에 바꿉니다.
* 직접 찍는 그림(`chat.png`)은 그 장면만 잘라, 작업표시줄의 다른 프로그램 아이콘·바탕화면·계정 이름이 나오지 않게 합니다. `chat.png`의 대화는 실제 대화가 아닌 무해한 질문 하나로 찍습니다.
* 파일 경로가 나오는 풍선 도움말(표정·모션 설정 창의 원래 경로 등)은 띄운 채 찍지 않습니다.
* 촬영 도구는 실행마다 그 창의 글(`-uitextdump`)에서 계정 이름·컴퓨터 이름·사용자 폴더 경로·IP 주소 모양을 찾아, 보이면 그 실행의 그림을 지우고 실패로 끝냅니다.
* 찍은 뒤 한 장씩 봅니다. 계정 이름·컴퓨터 이름·사설 주소가 보이면 가리거나 다시 찍습니다.

## 관리 패널 (자동 촬영 — 2026-10 관리 패널 개편 뒤 다시 찍음)

관리 패널이 사용자 중심 화면으로 바뀌어(탭 이름·순서, 기본 화면과 '고급 설정 보기', 홈·기기 연결·기록·진단 탭) 서버 그림을 모두 새 화면·예시 데이터로 다시 찍었습니다(2026-09-16에 찍은 옛 화면 그림을 바꿨다). 찍는 명령은 [`README.md`](README.md)의 스크린샷 절에 있고, `shoot_server.py` 가 사이드바 탭 11장과 하위 탭·외부 서비스 화면 3장을 한 번에 찍습니다. 한국어·영어 두 벌, 저장 위치는 `docs/manual/ko/images/server/` · `docs/manual/en/images/server/` 입니다.

| 파일 | 장면 | 들어갈 곳 | 상태 |
|---|---|---|---|
| `monitoring.png` | 홈 | server/monitoring.md, getting-started/install-server.md | 새 화면 — 완료 |
| `character.png` | 캐릭터 | server/character.md, getting-started/first-run.md | 새 화면 — 완료 |
| `memory.png` | 기억 | server/memory.md | 새 화면 — 완료 |
| `llm.png` | 대화 모델 — 이 컴퓨터 | server/llm.md | 새 화면 — 완료 |
| `llm-api.png` | 대화 모델 — 외부 서비스 | server/api-mode.md | 새 화면 — 완료 |
| `ttsfilter.png` | 목소리·듣기 | server/tts-filter-rag.md | 새 화면 — 완료 |
| `library.png` | 다운로드 — 필수 파일 | server/library.md, getting-started/install-server.md | 새 화면 — 완료(2026-12-01 다시 찍음 — 하위 탭 셋) |
| `library-qat.png` | 옛 다운로드 — 대화 모델(옛 다섯 줄) | 쓰는 곳 없음 — 2026-12-01 사용자 결정으로 옛 대화 모델 하위 탭을 뺐다 | 지움 |
| `library-qwen.png` | 다운로드 — Qwen3.8 27B(대화 모델 1·2·3·4·5·6·8·16비트, 2026-12-01 새 하위 탭) | server/library.md | 새 그림 — 완료(2026-12-02 다시 찍음 — 여덟 크기) |
| `library-lora.png` | 다운로드 — 캐릭터 말투(LoRA, 히요리 × Qwen 크기) | server/library.md | 새 화면 — 완료(2026-12-02 다시 찍음 — 히요리만, 받을 수 있음, 여덟 크기) |
| `devices.png` | 기기 연결 | server/devices.md | 새 그림 — 완료(페이지 첫 문단 아래 그림 줄) |
| `sql.png` | 데이터 | server/maintenance.md | 새 화면 — 완료 |
| `update.png` | 업데이트 | server/maintenance.md | 새 화면 — 완료 |
| `about.png` | 정보 | server/maintenance.md | 새 화면 — 완료 |
| `logs.png` | 기록·진단 (고급 전용) | server/logs.md | 새 그림 — 완료(페이지 첫 문단 아래 그림 줄) |

### 촬영 전 확인 (개인정보)

`shoot_server.py` 는 시작할 때 이 절을 출력하고, 장면마다 찍기 직전에 화면 글을 바꿔 아래를 가립니다. 가린 뒤에도 알려진 개인정보 모양(계정명·컴퓨터 이름·생년월일, 경로 속 사용자 폴더 이름, 사설 IPv4·IPv6 주소, 키 힌트의 끝 글자, 서버가 알려 준 어댑터·기기 이름(낱말 전체로), 밑줄을 '-'로 바꾼 계정명 — 스크래치 폴더 이름 꼴)이 하나라도 보이면 그 장면에서 멈춥니다. 내 이름은 일부러 가리지 않습니다(`shoot_server.py` 주석).

* 계정명·컴퓨터 이름·경로 속 사용자 폴더 이름(→ `사용자`), 캐릭터 탭의 생년월일
* 기억 탭 — 기억 목록의 '내용' 칸(머리글 이름으로 찾고, 못 찾으면 멈춘다), '직접 남기는 기억' 글, '대화 목록'의 제목. 데이터 탭 '대화 내보내기'의 대화 고르기도
* 기기 연결 탭 — '캐릭터 앱에 넣을 주소'의 주소(예시 `192.168.0.10` 부터)와 어댑터 이름(VPN 이름 포함 → Wi-Fi·이더넷), '연결된 기기'의 이름, [만들기] 직후 한 번 보이는 새 접속 코드(예시 코드로). 홈 상태 카드의 '연결된 캐릭터 앱' 줄도
* 기록·진단 탭 — 서버 기록은 예시 줄로 바꾸고 대화 모델 기록은 비웁니다(기억 탭 '처리 기록'도 비운다)
* 화면 어디든 사설 IPv4·IPv6 주소(예시 주소로), API 키·접속 코드 끝 네 글자 힌트

그래도 찍기 전에 손봅니다.

* **새 데이터로 찍는다.** `run_manager.py` 는 그 스크립트가 든 서버 폴더의 `data/` 를 그대로 씁니다. `OpenMascotAI_Server/` 와 `scripts/docs/` 를 같은 모양으로 스크래치에 복사하고(추적하는 파일만 — `git archive`), 복사본의 빈 `data/` 에 `seed_shots.py` 로 예시 데이터만 넣은 뒤 복사본의 `run_manager.py` 로 띄웁니다(기동 점검·서버 자동 시작은 돌지 않는다). `Models/`·`Lib/` 는 복사하지 말고 정션으로 잇습니다('처음 설정' 장면만 잇지 않은 새 복사본에서). 복사본은 짧은 정션 경로(예: `%TEMP%` 아래)로 띄워 화면에 나오는 경로에 스크래치 폴더 이름이 찍히지 않게 합니다. 촬영은 `--repo <스크래치 폴더>` 를 줘야 시작합니다 — 관리 패널이 그 복사본의 `data/` 를 쓰는지 확인하고(`/api/db/status`), 이 저장소의 실제 데이터로 띄운 관리 패널은 `--allow-real-data` 없이는 찍지 않습니다.
* **[시작]은 누르지 않는다.** 촬영하는 관리 패널에서 서버를 켜면 포트 정리가 이 PC에서 도는 실제 서버를 이전 실행의 잔여물로 보고 끌 수 있습니다. '문제가 생겼습니다' 카드는 `run_manager.py --problem` 이 서버를 켜지 않고 만듭니다. '자동 시작'(예전 이름 '켜는 방법') 칸·[폴더 열기]·다운로드도 누르지 않습니다(Windows 시작 프로그램·탐색기·실제 `Models/`·`Lib/` 에 닿는다).
* **캐릭터 탭** — 컨셉·저장해 둔 캐릭터는 가리지 않습니다. 예시 캐릭터만 둡니다.
* **목소리·듣기 탭** — 목소리 파일 이름은 가리지 않습니다(경로 속 사용자 폴더 이름만 가린다). 예시 파일만 둡니다.
* **찍은 뒤 한 장씩 봅니다.** 가림은 알려진 칸과 글 모양만 잡습니다 — 관리 패널에 새 칸이 생기면 빠질 수 있습니다.

## 3차 목록 (관리 패널 장면 — 새 화면 기준, 완료)

탭 전체 그림(위 '관리 패널' 절)만으로는 안 보이는 장면입니다. 창이 열리거나 값이 들어간 상태라 따로 찍습니다. 2026-10-02에 옛 화면 기준으로 정했던 목록(옛 이름 `server-autostart`·`server-remote-access`·`server-new-conversation`)을 2026-10 관리 패널 개편에 맞춰 바꿨습니다. 저장 위치는 위와 같고, 위의 '촬영 전 확인'에서 손볼 것(새 데이터로 찍기 등)을 똑같이 따릅니다. `shoot_server.py --shots 이름` 으로 찍습니다(그 카드·창만 자르고, 가림·확인은 탭 그림과 같다). 장면마다 먼저 띄울 상태는 [`README.md`](README.md) 스크린샷 절의 표에 있습니다. 찍은 뒤 '들어갈 곳'에 그림 줄을 넣습니다.

| 번호 | 이름 | 무엇을 | 어떤 상태로 | 들어갈 곳 |
|---|---|---|---|---|
| 24 | `server-home-setup` | 홈 '처음 설정' 카드 | 새 데이터로 띄워 ①~⑥ 단계와 '할 차례'·'대기' 표시가 보이게 | server/monitoring.md 처음 설정 절, getting-started/install-server.md |
| 25 | `server-home-problem` | 홈 '문제가 생겼습니다' 카드 | 서버 시작이 실패한 뒤 원인·할 일·바로 가기 버튼·[진단 정보 복사]·[진단 묶음 저장]이 보이게('▸ 자세히'는 접은 채) | server/monitoring.md 문제가 생겼을 때 절, troubleshooting.md 서버가 켜지지 않는다 절 |
| 26 | `server-diag-bundle` | [진단 묶음 저장] 뒤 '진단 묶음 미리보기' 창 | settings.json을 펼쳐 노란 가림 표시가 보이게 | server/monitoring.md 진단 묶음 저장 절 |
| 27 | `server-home-start` | 홈 아래쪽 '자동 시작' 카드(예전 이름 '켜는 방법') | 두 칸과 `바로 저장` 표시가 보이게 | server/monitoring.md 자동 시작 절 |
| 28 | `server-devices-code` | 기기 연결 탭 '다른 기기에서 접속' 카드 | 허용을 켜고 접속 코드 [만들기]를 누른 직후 코드가 한 번 보이는 상태. 코드 글자는 예시 코드로, 네트워크 주소는 예시 주소로 바뀌어 찍힌다 | server/devices.md 접속 코드 절 |
| 29 | `server-auto-backup-export` | 데이터 탭 '자동 백업'·'대화 내보내기' 카드 | 보관 개수와 기간 칸이 보이게 | server/maintenance.md 자동 백업·대화 내보내기 절 |
| 30 | `server-character-profiles` | 캐릭터 탭 맨 아래 '저장해 둔 캐릭터(프로필)' 카드 | 예시 캐릭터 프로필 두 개 이상, 하나에 `사용 중` 표시 | server/character.md 저장해 둔 캐릭터 절 |
| 31 | `server-tts-preview` | 목소리·듣기 탭 '목소리' 카드의 말 속도·미리 듣기 | 한 줄을 미리 듣는 중이라 재생기가 보이게 | server/tts-filter-rag.md 말 속도·미리 듣기 절 |
| 32 | `server-conversations` | 기억 탭 '대화 목록' 카드 | 가짜 제목의 예시 대화 서너 개, 하나에 `지금 대화` 표시 | server/memory.md 대화 목록 절 |

## 4차 목록 (재촬영 — 2026-10 점검 반영으로 화면이 바뀐 그림)

이미 있는 그림인데 화면이 바뀌어 지금과 다른 것입니다. 지금은 아래처럼 각 절로 옮겼습니다.

**서버(자동 촬영)** — 위 '관리 패널' 절로 옮겼습니다. 2026-10 관리 패널 개편 뒤 서버 그림은 모두 다시 찍었습니다.

**캐릭터 앱(무인 촬영)** — 위 '캐릭터 앱' 절로 옮겼습니다. 2026-10 캐릭터 앱 개편으로 그림 대부분을 다시 찍습니다.

## 5차 목록 (재촬영 — 2026-11-17 점검 수정으로 화면이 바뀐 그림, 아직 안 찍음)

2026-11-17 점검 수정으로 화면 글과 모양이 바뀌었습니다. 설명서 글은 새 화면에 맞췄고 그림은 그대로라, 아래 그림이 지금 화면과 다릅니다. 한국어·영어 두 벌 모두 다시 찍습니다. 찍는 법은 위 각 절과 같습니다.

**관리 패널(자동 촬영)** — 사이드바 맨 아래 [프로그램 종료]가 빨간 테두리(채움 없음)로 바뀌어 사이드바가 찍힌 탭 그림은 모두 해당합니다. 2026-11-18에는 사이드바 묶음(캐릭터·대화·관리) 사이에 여백이 생기고 맨 위 로고가 작아졌습니다(같은 그림들).

| 파일 | 바뀐 것 |
|---|---|
| `monitoring.png` | 홈 카드 이름 '켜는 방법' → '자동 시작', 사이드바 [프로그램 종료] 모양 |
| `server-home-setup.png` | '처음 설정' ①의 세는 기준 글, ② 버튼 [대화 모델 받으러 가기], ⑥ 버튼 [다른 기기 연결 설정] |
| `server-home-start.png` | 카드 제목 '자동 시작' |
| `llm.png` | '대화 모델' 카드 안내 두 줄, 사이드바 |
| `llm-api.png` | [저사양]·[원래대로] 아래 안내 줄(영어 버튼 이름 [Undo Low spec]) |
| `ttsfilter.png` · `server-tts-preview.png` | '읽을 언어' 옆 설명 |
| `character.png` | 컨셉 재료 칸의 예시 글, 서버가 켜져 있을 때의 순서 안내(영어 칸 이름 'Relationship / name for me') |
| `memory.png` | 맨 위 카드의 [대화 목록으로 내려가기] 안내, '초기화' 카드 안내 두 줄 |
| `sql.png` · `server-auto-backup-export.png` | 자동 백업 카드 안내 글, 내보내기 형식 이름(`글 파일 (.txt)` 먼저), [대화 목록으로 가기] |
| `devices.png` · `server-devices-code.png` | 접속 코드 없음 경고 문구(보이는 상태로 찍힌 경우), 사이드바 |
| `update.png` · `about.png` · `logs.png` | 사이드바 [프로그램 종료] 모양만 |

**캐릭터 앱(무인 촬영)** — 2026-11-18에 설정 창 왼쪽 메뉴의 묶음 구분선 위아래 여백이 늘어 메뉴가 찍힌 설정 창 그림(`settings-*.png`)은 모두 해당합니다.

| 파일 | 바뀐 것 |
|---|---|
| `context-menu.png` | 꺼진 스위치 항목 앞에 빈 동그라미 |
| `settings-lock.png` | 줄 이름 '화면 잠그기' → '앱 잠그기' |
| `settings-update.png` | 줄 이름 셋('인터넷에서 찾아봐요'·'브라우저에서 열려요'·'받은 뒤 앱이 다시 시작돼요') |
| `settings-server.png` | 포트 번호 칸이 기본 보기에 보임(맨 아래 숨긴 값 알림 줄 `(포트 번호)` 는 더 나오지 않음) |
| `settings-jarvis.png` | '이런 말을 할 수 있어요' 예시가 다섯 묶음 |
| `settings-character-2.png` | '반응' 카드의 스위치 아래 설명 줄 셋 |
| `jarvis-confirm.png` | 본문에 `N초 안에 고르지 않으면 하지 않아요.` 한 줄 |
| `mapping.png` | '모션 한 번에 고르기' 안내 글이 짧아짐 |

`settings-etc.png` 는 리얼톡 카드만 담아 그대로입니다('알림 읽어 주기' 카드의 첫 설명 줄은 이 그림 밖).

## 6차 목록 (기본 캐릭터 히요리 — 2026-12-02, 무인 4장·chat 한국어 2026-12-10 · chat 영어 남음)

배포판의 기본 캐릭터가 루시아에서 히요리(id `hiyori`, Live2D 무료 샘플 모델 `hiyori_free_t08`)로 바뀌어(스펙 `docs/superpowers/specs/2026-12-02-release-1.0.0-design.md` 3-0절), 캐릭터나 캐릭터 이름이 찍힌 그림을 한국어·영어 두 벌 모두 다시 찍습니다. 무인 촬영은 화면 전체를 덮으므로 **사용자가 "촬영 진행"이라고 한 뒤에만** 찍습니다. 확인용 빌드는 히요리 팩과 이 변경이 든 새 빌드여야 합니다(제품 이름 `OpenMascotAI … Check` — 릴리스 계획의 시험판 `OpenMascotAI Update Check` 도 된다).

| 파일 | 지금 그림에 보이는 루시아 | 찍는 법 |
|---|---|---|
| `desktop.png` | 바탕화면 위 캐릭터 | 직접(사용자) — '직접 찍는 그림'의 검은 배경 준비로 캐릭터·입력창·상태등이 함께 보이게 — 필요 없음(2026-09-16 그림이 이미 히요리) |
| `chat.png` | 대화 중인 캐릭터·감정 카드 | 직접(사용자) — '캐릭터 앱 — 직접 찍는 그림' — 한국어 완료(2026-12-10), 영어 남음 |
| `settings-character.png` | 캐릭터 고르기 칸 `[2D] 멜리사3` | 무인 `--runs tabs` — 완료(2026-12-10) |
| `settings-voice.png` | 안내 줄 `켜면 '루시아 발렌타인'이 들어간 말에만 반응해요` | 무인 `--runs tabs` — 완료(2026-12-10) |
| `mapping.png` | 감정별 표정 `하트눈`·`경멸`·`빠직`·`해킹중` | 무인 `--runs menu-mapping` — 완료(2026-12-10) |
| `mapping-advanced.png` | 부위별 터치 반응 칸(히요리 매니페스트의 부위·접두사로 바뀐다) | 무인 `--runs mapping-advanced` — 완료(2026-12-10) |

`context-menu.png`·`settings-character-2.png` 에는 캐릭터가 보이지 않아 넣지 않았습니다(5차 목록에서 따로 다시 찍는다). 무인 묶음 `tabs`·`menu-mapping` 은 같은 실행의 다른 그림(`settings-sound.png` 등과 `context-menu.png`)도 함께 찍으므로 5차 목록과 한 번에 찍어도 됩니다.

## 진행 표시

- [ ] 6차 목록 재촬영 — 기본 캐릭터 히요리, 한국어·영어(무인 4장·`chat.png` 한국어 2026-12-10 완료, `desktop.png` 는 이미 히요리, `chat.png` 영어만 남음)
- [ ] 5차 목록 재촬영 — 관리 패널·캐릭터 앱, 한국어·영어(2026-11-17 점검 수정 반영)
- [x] 캐릭터 앱 무인 촬영 — 한국어('캐릭터 앱' 표의 '다시 찍기'와 새 그림, '캐릭터 앱 — 찍기 전에' 먼저)
- [x] 캐릭터 앱 무인 촬영 — 영어
- [x] 캐릭터 앱 직접 촬영 — `chat.png`(한국어·영어)
- [x] 관리 패널 자동 촬영 — 한국어(탭 11장 + 3장, '촬영 전 확인' 먼저)
- [x] 관리 패널 자동 촬영 — 영어
- [x] devices.md·logs.md에 그림 줄 넣기, 옛 음성인식 탭 그림 지우기(한국어·영어)
- [x] 한국어 24~32
- [x] 영어 24~32
- [x] 캐릭터 앱 그림 줄 넣기(새 그림 둘), `guide-window.png`·`log-context-menu.png` 지우기(한국어·영어)
