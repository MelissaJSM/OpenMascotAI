# 사용설명서 원본

발행된 문서: [한국어](https://melissa-industry.gitbook.io/openmascotai) · [English](https://melissa-industry.gitbook.io/openmascotai/en)

이 폴더가 **정본**입니다. 깃북이 Git Sync로 가져가므로, 깃북 웹 에디터가 아니라 여기를 고치고 커밋하세요.

```
docs/manual/
  ko/              한국어 — 깃북 한국어 스페이스가 이 폴더를 동기화
  en/              영어   — 깃북 영어 스페이스가 이 폴더를 동기화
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

## 스크린샷

**서버 관리 UI는 자동으로 찍습니다.**

```bash
python scripts/docs/run_manager.py --port 3990          # 창 없이 관리 서버만 띄운다
uv run --with playwright python scripts/docs/shoot_server.py --lang ko --out docs/manual/ko/images/server
uv run --with playwright python scripts/docs/shoot_server.py --lang en --out docs/manual/en/images/server
```

촬영 직전에 윈도우 계정명과 생년월일을 화면에서 치환하고, **하나라도 남아 있으면 촬영을 중단합니다.**
UI 언어를 바꿔 두 벌을 찍은 뒤 원래 언어로 되돌립니다.

**클라이언트는 자동화가 불가능합니다.** Unity IL2CPP 투명 오버레이라 접근성 트리가 없습니다.
무엇을 어떤 상태로 찍을지는 [`SHOTLIST.md`](SHOTLIST.md)에 있습니다.

## 두 언어를 함께 고친다

`ko/` 를 고쳤으면 `en/` 의 같은 파일도 고칩니다. 구조와 목차가 같아야 언어 전환이 자연스럽습니다.

영어판은 번역이 아니라 **영어 UI 문구에 맞춰 쓴 문서**입니다. 화면에 `Apply settings` 로 나오는 것은
본문에서도 그렇게 씁니다. 영어 스크린샷이 영어 UI라 글과 그림이 어긋나지 않아야 합니다.
