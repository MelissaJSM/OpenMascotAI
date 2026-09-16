# 사용설명서 원본

발행된 문서: [한국어](https://melissa-industry.gitbook.io/openmascotai) · [English](https://melissa-industry.gitbook.io/openmascotai/en)

이 폴더가 **정본**입니다. 깃북이 Git Sync로 가져가므로, 깃북 웹 에디터가 아니라 여기를 고치고 커밋하세요.

```
docs/manual/
  ko/              한국어 — 깃북 한국어 스페이스가 이 폴더를 동기화
    README.md        홈
    SUMMARY.md       목차 (새 페이지는 여기에도 넣어야 발행된다)
    getting-started/ 서버 설치 · 클라이언트 설치 · 첫 실행
    client/          guide.md(앱 가이드 창의 정본) · jarvis.md(명령 사전)
    server/          관리 패널 탭별 9페이지
    tuning/          VRAM · 저사양 · 리얼톡
    privacy.md       무엇이 밖으로 나가고 어디에 저장되나
    faq.md · troubleshooting.md
    images/          client/ 는 손으로, server/ 는 스크립트로 촬영
  en/              영어   — 동일 구조
  SHOTLIST.md      클라이언트 스크린샷 촬영 목록 (작업용)
  README.md        이 문서
```

`ko/`·`en/` 밖의 파일은 깃북에 올라가지 않습니다.

## 고친 뒤에는 검사기를 돌린다

```bash
python scripts/docs/check_manual.py docs/manual/ko docs/manual/en
python -m pytest scripts/docs
```

다섯 가지를 잡습니다.

| 검사 | 왜 |
|---|---|
| 목차에 없는 페이지 / 없는 파일을 가리키는 목차 | 깃북 동기화가 깨진다 |
| 깨진 이미지 경로 | 그림이 빈칸으로 나온다 |
| 깨진 문서 링크 | 독자가 막힌다 |
| 이모지 | **앱 가이드 파서가 지운다** — 깃북에서만 보이는 불일치가 생긴다 |
| 4열 이상 표 | **앱 표는 내용 길이로 폭을 나눠** 열이 겹친다 |

뒤의 두 가지는 취향이 아니라 제약입니다. `ko/client/guide.md` 는 깃북뿐 아니라
**앱의 가이드 창이 그대로 받아 그리는 문서**라서 그렇습니다
(`OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/GuideSource.cs`).
같은 이유로 `client/guide.md` 에는 **코드 펜스(```)를 쓰지 않습니다** — 앱 파서가 펜스 줄을 글자 그대로 찍습니다.
인용문(`>`)·목록·표·헤딩·굵게·인라인 코드는 됩니다.

**사실은 코드에서 확인하고 씁니다.** 기본값·선택지·단축키는 추측하지 말고 소스를 보세요.
서버는 `Core/db/sql_schema.py`(기본값)·`Ui/web/js/tabs/*.js`(컨트롤), 클라이언트는 `Settings/AppSettings.cs`(기본값)·`Editor/*Baker.cs`(설정 탭)·`Layout/TrayMenuModel.cs`(트레이)입니다.

## 스크린샷

**서버 관리 UI는 자동으로 찍습니다.**

```bash
python scripts/docs/run_manager.py --port 3990          # 창 없이 관리 서버만 띄운다
uv run --with playwright python scripts/docs/shoot_server.py --lang ko --out docs/manual/ko/images/server
uv run --with playwright python scripts/docs/shoot_server.py --lang en --out docs/manual/en/images/server
```

촬영 직전에 윈도우 계정명과 생년월일을 화면에서 치환하고, **하나라도 남아 있으면 촬영을 중단합니다.**
UI 언어를 바꿔 두 벌을 찍은 뒤 원래 언어로 되돌립니다.

탭 10장 외에 `EXTRA_SHOTS` 로 하위 탭·모드 전환 장면 3장(`library-qat` · `library-lora` · `llm-api`)을 더 찍습니다.
API 화면은 저장 없이 폼만 바꾸고 되돌리므로 사용자 설정은 건드리지 않으며, 저장된 키의 끝 4자리 힌트도 가립니다.

**클라이언트는 자동화가 불가능합니다.** Unity IL2CPP 투명 오버레이라 접근성 트리가 없습니다.
무엇을 어떤 상태로 찍을지는 [`SHOTLIST.md`](SHOTLIST.md)에 있습니다.

## 두 언어를 함께 고친다

`ko/` 를 고쳤으면 `en/` 의 같은 파일도 고칩니다. 구조와 목차가 같아야 언어 전환이 자연스럽습니다.

영어판은 번역이 아니라 **영어 UI 문구에 맞춰 쓴 문서**입니다. 화면에 `Apply settings` 로 나오는 것은
본문에서도 그렇게 씁니다. 영어 스크린샷이 영어 UI라 글과 그림이 어긋나지 않아야 합니다.
