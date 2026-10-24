# 사용설명서 원본

발행된 문서: [한국어](https://melissa-industry.gitbook.io/openmascotai) · [English](https://melissa-industry.gitbook.io/openmascotai/en)

이 폴더가 **정본**입니다. 깃북이 Git Sync로 가져가므로, 깃북 웹 에디터가 아니라 여기를 고치고 커밋하세요.

```
docs/manual/
  ko/              한국어 — 깃북 한국어 스페이스가 이 폴더를 동기화
    README.md        홈
    SUMMARY.md       목차 (새 페이지는 여기에도 넣어야 발행된다)
    getting-started/ 서버 설치 · 캐릭터 앱 설치 · 첫 실행
    client/          guide.md(캐릭터 앱 도움말 탭의 원본) · jarvis.md(명령 사전)
    server/          관리 패널 탭별 11페이지(홈은 monitoring.md — 예전 파일 이름 그대로)
    tuning/          VRAM · 저사양 · 리얼톡
    privacy.md       무엇이 밖으로 나가고 어디에 저장되나
    faq.md · troubleshooting.md
    images/          client/ 는 확인용 빌드의 검사 인자로(트레이 메뉴·대화 장면은 손으로), server/ 는 스크립트로 촬영
  en/              영어   — 동일 구조
  SHOTLIST.md      스크린샷 촬영 목록 (작업용 — 캐릭터 앱 무인 촬영 + 관리 패널 자동 촬영 상태)
  README.md        이 문서
```

`ko/`·`en/` 밖의 파일은 깃북에 올라가지 않습니다.

## 고친 뒤에는 검사기를 돌린다

```bash
python scripts/docs/check_manual.py docs/manual/ko docs/manual/en
python -m pytest scripts/docs
```

여섯 가지를 잡습니다.

| 검사 | 왜 |
|---|---|
| 목차에 없는 페이지 / 없는 파일을 가리키는 목차 | 깃북 동기화가 깨진다 |
| 깨진 이미지 경로 | 그림이 빈칸으로 나온다 |
| 깨진 문서 링크 | 독자가 막힌다 |
| 이모지 | **앱 가이드 파서가 지운다** — 깃북에서만 보이는 불일치가 생긴다 |
| 4열 이상 표 | **앱 표는 내용 길이로 폭을 나눠** 열이 겹친다 |
| `.gitbook.yaml` redirects에 없는 루트 페이지 | 깃북은 루트 페이지(`faq.md`)의 짧은 주소(`/faq`)를 만들어 주지 않는다 — 아래 "깃북 주소" |

## 깃북 주소

발행된 주소는 목차 묶음의 슬러그가 앞에 붙습니다. 한국어 묶음 제목은 슬러그가 되지 않아 `undefined-2/monitoring` 처럼 나오고,
영어판은 `control-panel/monitoring` 입니다(묶음 이름이 'Control panel' — 2026-10 덩어리 3 전에는 `server-control-panel`). 폴더 안 페이지는 파일 경로 주소(`/server/monitoring`, `/en/server/monitoring`)를
깃북이 실제 주소로 알아서 보내 주므로 README·관리 패널(`Ui/web/js/docs.js`)은 파일 경로 주소만 씁니다. `undefined-N` 은 묶음 순서가
바뀌면 달라지니 어디에도 적지 않습니다.

**루트 페이지(`faq.md`·`privacy.md`·`troubleshooting.md`·`firewall.md`)는 이 자동 리다이렉트가 없어** `/faq` 가 404입니다(2026-10-12 실측).
그래서 `ko/.gitbook.yaml`·`en/.gitbook.yaml` 의 `redirects:` 에 `faq: faq.md` 처럼 한 줄씩 두고, 루트 페이지를 더하면 거기에도 넣습니다.
검사기가 빠진 것을 잡습니다.

뒤의 두 가지는 취향이 아니라 제약입니다. `ko/client/guide.md` 는 깃북뿐 아니라
**캐릭터 앱의 도움말 탭이 그대로 받아 그리는 문서**라서 그렇습니다
(`OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/GuideSource.cs`).
같은 이유로 `client/guide.md` 에는 **코드 펜스(```)를 쓰지 않습니다** — 앱 파서가 펜스 줄을 글자 그대로 찍습니다.
앱 글꼴 둘(Galmuri11과 대체 글꼴 GalmuriMono9) 어디에도 없는 글자는 빈 네모로 나오니 쓰지 않습니다. 접힘 표시 '▸'는 대체 글꼴에 있어 화면 그대로 씁니다(캐릭터 앱의 '▸ 자세히').
인용문(`>`)·목록·표·헤딩·굵게·인라인 코드는 됩니다.

**사실은 코드에서 확인하고 씁니다.** 기본값·선택지·단축키는 추측하지 말고 소스를 보세요.
서버는 `Core/db/sql_schema.py`(기본값)·`Ui/web/js/tabs/*.js`(컨트롤), 캐릭터 앱은 `Settings/AppSettings.cs`(기본값)·`Settings/SettingsLayoutSpec.cs`(설정 창 글자 표)·`Layout/TrayMenuModel.cs`(트레이)이고, 영어 화면 글은 `Assets/Resources/Localization/en.json` 에 있습니다.

## 스크린샷

**서버 관리 UI는 자동으로 찍습니다.** 실제 데이터로는 찍지 않습니다 — `OpenMascotAI_Server/` 와 `scripts/docs/` 를 스크래치에 복사해(`<복사본>`) 예시 데이터로 띄웁니다([`SHOTLIST.md`](SHOTLIST.md) '촬영 전 확인'). 복사본은 짧은 정션 경로로 부릅니다 — 화면에 나오는 경로에 스크래치 폴더 이름이 찍히지 않게(촬영 도구는 그 이름 꼴이 보이면 멈춘다).

```bash
python <복사본>/scripts/docs/seed_shots.py --lang ko     # 새 data/에 예시 데이터(실제 저장소·쓰던 data/면 거부)
python <복사본>/scripts/docs/run_manager.py              # 복사본의 관리 서버만 창 없이 3973에 띄운다(서버는 켜지 않는다)
uv run --with "playwright==1.63.0" python scripts/docs/shoot_server.py --repo <복사본> --lang ko --out <스크래치>/shots/ko
```

시작할 때 SHOTLIST의 '촬영 전 확인'을 출력하고, 관리 패널이 `--repo` 복사본의 `data/` 를 쓰는지 확인합니다(이 저장소의 실제 데이터로 띄운 관리 패널은 `--allow-real-data` 없이는 찍지 않는다).
장면마다 찍기 직전에 화면 글을 바꿔 계정명·컴퓨터 이름·경로 속 사용자 폴더·생년월일·기억 내용·대화 제목·네트워크 주소와 어댑터 이름·기기 이름·새 접속 코드·기록 줄·키 힌트를 가리고, **알려진 개인정보 모양이 하나라도 남아 있으면 촬영을 중단합니다.**
UI 언어를 바꿔 두 벌을 찍은 뒤 원래 언어로 되돌립니다. 예시 데이터는 언어마다 새 복사본에 넣습니다(영어 그림에 한국어 예시가 찍히지 않게).

`--shots` 를 주지 않으면 사이드바 탭 11장(고급 전용 '기록·진단'은 그 장면에서만 '고급 설정 보기'를 켜고 찍는다)과 `EXTRA_SHOTS` 의 하위 탭·모드 전환 장면 3장(`library-qat` · `library-lora` · `llm-api`)을 찍습니다. 무엇을 가리고 무엇을 손봐야 하는지는 [`SHOTLIST.md`](SHOTLIST.md)의 '촬영 전 확인'에 있습니다.
API 화면은 저장 없이 폼만 바꾸고 되돌리므로 사용자 설정은 건드리지 않습니다.

SHOTLIST '3차 목록' 장면은 `--shots 이름…` 으로 찍습니다(그 카드·창만 자른다). 장면마다 관리 패널을 먼저 이 상태로 띄웁니다.

| 장면 | 먼저 띄울 상태 |
|---|---|
| `server-home-setup` | `Lib/`·`Models/` 를 잇지 않은 새 복사본, 예시 데이터 없이 `run_manager.py` |
| `server-home-problem` · `server-diag-bundle` | 예시 데이터 + `run_manager.py --problem out_of_memory`(서버를 켜지 않고 진단 하나를 싣는다) |
| 나머지 여섯 | 예시 데이터 + `run_manager.py` |

촬영하는 관리 패널에서는 [시작]을 누르지 않습니다 — 포트 정리가 이 PC에서 도는 실제 서버를 이전 실행의 잔여물로 보고 끌 수 있습니다. 찍은 그림은 스크래치(`--out`)에 두고 한 장씩 본 뒤 `docs/manual/ko/images/server/` · `docs/manual/en/images/server/` 로 옮깁니다(가림은 알려진 칸과 글 모양만 잡는다).

**캐릭터 앱은 확인용 빌드를 `scripts/docs/shoot_client.py` 로 무인 촬영합니다.** 투명 오버레이라 화면을 밖에서 조작할 수 없어, 앱이 검사 인자로 스스로 창을 열고 그 창의 사각형을 로그(`shown rect=`)에 남기면 도구가 그 사각형만 잘라 저장합니다(`-settingstab`·`-mappingwindow`·`-confirmpreview`·`-contextmenu`·`-logsample`(예시 대화)·`-lockpreview`·`-jarvisconfirmpreview`, 언어 `-uilang`, 보기 `-uiview` — 모두 그 실행에서만, 아무것도 누르지 않는다). 창 밖의 바탕화면은 찍지 않고, 찍는 동안 화면 전체를 어두운 단색 창으로 덮어 둥근 창 모서리에도 바탕화면이 비치지 않게 합니다. 도구는 제품 이름이 확인용(`OpenMascotAI … Check`)인 빌드만 띄우고, 사용자의 캐릭터 앱이 켜져 있으면 찍지 않습니다. 바탕화면 위에 뜬 대화 장면은 손으로 찍습니다([`SHOTLIST.md`](SHOTLIST.md) '캐릭터 앱 — 직접 찍는 그림'). 트레이 메뉴는 캐릭터 우클릭 메뉴와 항목이 같아 그 그림(`context-menu.png`)을 씁니다.
무엇을 어떤 상태로 찍을지는 [`SHOTLIST.md`](SHOTLIST.md)에 있습니다.

## 두 언어를 함께 고친다

`ko/` 를 고쳤으면 `en/` 의 같은 파일도 고칩니다. 구조와 목차가 같아야 언어 전환이 자연스럽습니다.

영어판은 번역이 아니라 **영어 UI 문구에 맞춰 쓴 문서**입니다. 화면에 `Apply settings` 로 나오는 것은
본문에서도 그렇게 씁니다. 영어 스크린샷이 영어 UI라 글과 그림이 어긋나지 않아야 합니다.
