# 앱 가이드 문서 출처 전환 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 앱 가이드 창이 옛 깃북(`projectlucia_client`) 대신 이 저장소의 새 사용설명서를 읽게 하고, 그 과정에서 필요 없어진 깃북 이미지 우회로를 들어낸다.

**Architecture:** 주소·캐시 이름을 정하는 **순수 로직을 `Layout` 어셈블리의 새 파일 `GuideSource.cs`로 뽑아** EditMode 테스트를 붙인다(`GuideDocument`는 `Assembly-CSharp`의 MonoBehaviour라 테스트할 수 없다 — CLAUDE.md 규칙 2). `GuideDocument`는 그 결과를 쓰기만 한다. 이미지는 저장소 raw 경로에서 상대 경로가 그대로 풀리므로, 깃북 서명 URL을 HTML에서 긁어 오던 폴백 전체를 삭제한다.

**Tech Stack:** Unity 6000.3.5f2 · C# · EditMode 테스트(Test Runner) · IL2CPP Win64 빌드

**선행:** `docs/superpowers/specs/2026-09-16-docs-gitbook-readme-design.md` §7 · 한국어·영어 설명서(완료) · 깃북 발행(완료)

---

## 확정된 사실 (실측)

| 항목 | 값 |
|---|---|
| 새 문서 raw 경로 | `https://raw.githubusercontent.com/MelissaJSM/OpenMascotAI/main/docs/manual/{ko|en}/client/guide.md` |
| 지금 응답 | **404** — 리포가 비공개라서. 공개 전환 뒤 200이 된다 |
| 깃북 발행 주소 | `https://melissa-industry.gitbook.io/openmascotai` · `/en` (둘 다 200 확인) |
| 언어 판정 | `Loc.Language` · `Loc.IsEnglish` (`Localization/Loc.cs:19,20`) |
| 현재 상수 | `PageUrl`(옛 깃북) · `DocUrl = PageUrl + ".md"` · `CacheFile` · `ImageCacheFile` (`GuideDocument.cs:46~57`) |
| 삭제 대상 | `NeedsHtmlLookup` · `FillImages`의 HTML 조회 · `ImageCacheFile`/`SaveImageCache`/`LoadImageCache` · `GuideMarkdown.GitbookImageRx`/`ExtractImageUrls` + 그 테스트 2건(`GuideMarkdownTests.cs:260,276`) |

**공개 전환 전에는 실제 가져오기를 검증할 수 없다.** 구현과 단위 테스트는 지금 하고, 실기 확인은 공개 뒤 §체크리스트로 남긴다. 그 사이에도 앱은 깨지지 않는다 — 원격 실패 시 캐시, 캐시도 없으면 내장 폴백으로 내려간다.

---

## 파일 구조

| 파일 | 책임 |
|---|---|
| `Assets/Scripts/OpenMascotAI/Layout/GuideSource.cs` | **신설** — 언어별 문서 주소·캐시 파일 이름을 정하는 순수 로직 |
| `Assets/Tests/EditMode/Layout/GuideSourceTests.cs` | **신설** — 위 로직 테스트 |
| `Assets/Scripts/OpenMascotAI/GUI/GuideDocument.cs` | 상수 제거 후 `GuideSource` 사용, 이미지 우회로 삭제 |
| `Assets/Scripts/OpenMascotAI/Layout/GuideMarkdown.cs` | `GitbookImageRx`·`ExtractImageUrls` 삭제 |
| `Assets/Tests/EditMode/Layout/GuideMarkdownTests.cs` | 위 두 함수의 테스트 2건 삭제 |
| `Assets/Scripts/OpenMascotAI/GUI/GuideViewer.Sections.cs` | 내장 폴백 가이드를 현재 UI 기준으로 갱신 |
| `OpenMascotAI_Server/Ui/web/index.html` | About 탭에 설명서 링크 추가 |
| `OpenMascotAI_Server/Ui/web/i18n/en.json` | 위 문구 영어 번역 |

---

### Task 1: GuideSource 순수 로직 (TDD)

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/GuideSource.cs`
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/GuideSourceTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

`Assets/Tests/EditMode/Layout/GuideSourceTests.cs`:
```csharp
using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Tests.Layout
{
    public class GuideSourceTests
    {
        [Test]
        public void DocUrl_Korean_PointsAtKoManual()
        {
            Assert.That(GuideSource.DocUrlFor("ko"),
                Is.EqualTo("https://raw.githubusercontent.com/MelissaJSM/OpenMascotAI/main/docs/manual/ko/client/guide.md"));
        }

        [Test]
        public void DocUrl_English_PointsAtEnManual()
        {
            Assert.That(GuideSource.DocUrlFor("en"),
                Is.EqualTo("https://raw.githubusercontent.com/MelissaJSM/OpenMascotAI/main/docs/manual/en/client/guide.md"));
        }

        [Test]
        public void DocUrl_UnknownLanguage_FallsBackToKorean()
        {
            // 언어 값이 비었거나 모르는 값이면 한국어를 준다 — 빈 화면보다 낫다.
            Assert.That(GuideSource.DocUrlFor(null), Is.EqualTo(GuideSource.DocUrlFor("ko")));
            Assert.That(GuideSource.DocUrlFor(""), Is.EqualTo(GuideSource.DocUrlFor("ko")));
            Assert.That(GuideSource.DocUrlFor("fr"), Is.EqualTo(GuideSource.DocUrlFor("ko")));
        }

        [Test]
        public void CacheFile_IsPerLanguage()
        {
            // 언어를 바꿨을 때 옛 언어의 캐시가 보이면 안 된다.
            Assert.That(GuideSource.CacheFileFor("ko"), Is.EqualTo("guide_cache_ko.md"));
            Assert.That(GuideSource.CacheFileFor("en"), Is.EqualTo("guide_cache_en.md"));
            Assert.That(GuideSource.CacheFileFor("ko"), Is.Not.EqualTo(GuideSource.CacheFileFor("en")));
        }

        [Test]
        public void CacheFile_UnknownLanguage_FallsBackToKorean()
        {
            Assert.That(GuideSource.CacheFileFor("fr"), Is.EqualTo("guide_cache_ko.md"));
        }

        [Test]
        public void SiteUrl_IsThePublishedManual()
        {
            // 브라우저로 열어 줄 주소 — 앱 안에서 못 읽을 때 안내에 쓴다.
            Assert.That(GuideSource.SiteUrlFor("ko"), Is.EqualTo("https://melissa-industry.gitbook.io/openmascotai"));
            Assert.That(GuideSource.SiteUrlFor("en"), Is.EqualTo("https://melissa-industry.gitbook.io/openmascotai/en"));
        }
    }
}
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

에디터를 닫고 저장소 루트에서:
```bash
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode \
  -projectPath "$(pwd)/OpenMascotAI_Client" -runTests -testPlatform EditMode \
  -testResults "<출력>/tests.xml" -logFile "<출력>/tests.log"
```

**`-quit` 를 주면 안 된다.** `-runTests` 와 같이 쓰면 테스트가 돌기 전에 Unity가 종료되어,
컴파일 오류 0인데 결과 XML도 없는 상태가 된다(실측). 테스트 러너는 끝나면 스스로 종료한다.
`-testResults` 경로는 8.3 단축형(`RPIO_D~1`)이 아니라 **긴 절대 경로**여야 한다 — 단축형이면
조용히 XML을 쓰지 않는다(실측). 빌드·컴파일 확인용 `-executeMethod` 에는 `-quit` 을 그대로 쓴다.

기대: 컴파일 오류(`GuideSource` 없음). 로그에서 `error CS` 로 확인한다.

- [ ] **Step 3: 구현**

`Assets/Scripts/OpenMascotAI/Layout/GuideSource.cs`:
```csharp
namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 가이드 문서를 어디서 가져올지 정하는 순수 로직.
    ///
    /// 왜 여기 있나: GuideDocument는 MonoBehaviour라 EditMode 테스트가 안 된다(CLAUDE.md 규칙 2).
    /// 주소를 잘못 만들면 사용자가 빈 가이드를 보게 되므로 판정만 떼어 테스트를 붙인다.
    ///
    /// 왜 깃북이 아니라 저장소 raw 경로인가: 깃북이 내보내는 마크다운의 이미지는
    /// "/files/&lt;id&gt;" 내부 참조라 그대로 받을 수 없고, 서명된 주소를 HTML에서 긁어 와야 했다.
    /// 저장소 raw 경로에서는 문서에 적힌 상대 경로가 그대로 풀린다.
    /// </summary>
    public static class GuideSource
    {
        const string RawBase =
            "https://raw.githubusercontent.com/MelissaJSM/OpenMascotAI/main/docs/manual/";
        const string SiteBase = "https://melissa-industry.gitbook.io/openmascotai";

        /// <summary>지원 언어로 정규화 — 모르는 값·빈 값은 한국어.</summary>
        static string Normalize(string language) => language == "en" ? "en" : "ko";

        /// <summary>앱이 본문을 받아올 주소.</summary>
        public static string DocUrlFor(string language) =>
            RawBase + Normalize(language) + "/client/guide.md";

        /// <summary>언어별 캐시 파일 이름 — 언어를 바꿨을 때 옛 캐시가 보이지 않게 나눈다.</summary>
        public static string CacheFileFor(string language) =>
            "guide_cache_" + Normalize(language) + ".md";

        /// <summary>브라우저로 열어 줄 발행 주소.</summary>
        public static string SiteUrlFor(string language) =>
            Normalize(language) == "en" ? SiteBase + "/en" : SiteBase;
    }
}
```

- [ ] **Step 4: 테스트 통과 확인**

Step 2와 같은 명령. 기대: `GuideSourceTests` 6건 통과, 전체 실패 수가 기준선(서드파티 기존 1건)에서 늘지 않음.

- [ ] **Step 5: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/GuideSource.cs \
        OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/GuideSource.cs.meta \
        OpenMascotAI_Client/Assets/Tests/EditMode/Layout/GuideSourceTests.cs \
        OpenMascotAI_Client/Assets/Tests/EditMode/Layout/GuideSourceTests.cs.meta
git commit -m "test(guide): 가이드 문서 출처 판정 — 언어별 주소·캐시 이름

Co-Authored-By: Claude Opus 5 (1M context) <noreply@anthropic.com>"
```

---

### Task 2: GuideDocument가 GuideSource를 쓰게 한다

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/GuideDocument.cs`

- [ ] **Step 1: 상수 교체**

`GuideDocument.cs:41~57`의 `SampleDocUrl`·`PageUrl`·`DocUrl`·`CacheFile` 선언과 그 앞의 설명 주석을 지우고, 대신 현재 언어를 한 번 잡아 두는 필드를 넣는다.

```csharp
        // 문서 출처는 Layout/GuideSource가 정한다(테스트 대상). 여기서는 현재 언어만 잡아 쓴다.
        string _language;
        string DocUrl => GuideSource.DocUrlFor(_language);
        string CachePathForLanguage =>
            Path.Combine(Application.persistentDataPath, GuideSource.CacheFileFor(_language));
```

`Begin()`에서 `_language = Loc.Language;` 로 한 번 정한다. 파일 맨 위에 `using OpenMascotAI.Layout;` 과 `using OpenMascotAI.Localization;` 이 필요하다.

- [ ] **Step 2: 캐시 경로 사용처 교체**

`CachePath`·`SaveCache`·`LoadCache`가 쓰던 고정 `CacheFile` 을 `CachePathForLanguage` 로 바꾼다. `static` 이던 세 멤버는 인스턴스 멤버가 된다.

- [ ] **Step 3: 컴파일 확인**

```bash
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit \
  -projectPath "$(pwd)/OpenMascotAI_Client" -logFile "$TEMP/oma-compile.log"
grep -c "error CS" "$TEMP/oma-compile.log"
```
기대: `0`

- [ ] **Step 4: 커밋** — `feat(guide): 문서 출처를 저장소 사용설명서로 교체 (언어별)`

---

### Task 3: 깃북 이미지 우회로 삭제

저장소 raw 경로에서는 문서의 상대 경로가 그대로 풀리므로 이 경로 전체가 죽은 코드가 된다.

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/GuideDocument.cs`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/GuideMarkdown.cs`
- Modify: `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/GuideMarkdownTests.cs`

- [ ] **Step 1: `GuideDocument`에서 삭제**

지울 것: `ImageCacheFile` 상수 · `NeedsHtmlLookup` · `ImageCachePath`·`SaveImageCache`·`LoadImageCache` · `FillImages` 안의 HTML 조회 블록 전체.

`FillImages` 는 이렇게 줄어든다.

```csharp
        IEnumerator FillImages(List<RectTransform> holders, List<string> srcUrls)
        {
            for (int i = 0; i < holders.Count; i++) yield return FillImage(holders[i], srcUrls[i]);
        }
```

- [ ] **Step 2: `GuideMarkdown`에서 삭제**

지울 것: `GitbookImageRx` 필드와 `ExtractImageUrls` 메서드, 그리고 그 위의 설명 주석(깃북 서명 URL 이야기).

- [ ] **Step 3: 테스트 2건 삭제**

`GuideMarkdownTests.cs` 의 `ExtractImageUrls_PicksOneVariantPerImage_InOrder`(260줄)와
`ExtractImageUrls_EmptyHtml_ReturnsNone`(276줄)을 지운다. **다른 테스트는 건드리지 않는다.**

- [ ] **Step 4: 테스트 실행**

Task 1 Step 2와 같은 명령. 기대: 컴파일 오류 0, 실패 1건(서드파티 기존) 그대로. 전체가 2000건에서 1998건으로 준다 — `GuideMarkdown` 테스트 2건을 지웠으므로.

- [ ] **Step 5: 커밋** — `refactor(guide): 깃북 이미지 우회로 삭제 — raw 경로에서 상대 경로가 그대로 풀린다`

---

### Task 4: 내장 폴백 가이드 갱신

원격도 캐시도 없을 때(첫 실행·오프라인) 보이는 글이다. 지금 내용이 **틀렸다** — "설정 창 Live2D 카테고리", "왼쪽 카테고리 5종"이라고 안내하는데 실제 탭은 `캐릭터` 이고 14개다.

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/GuideViewer.Sections.cs`

- [ ] **Step 1: 본문 다시 쓰기**

`Sections` 배열을 아래 절 구성으로 바꾼다. 내용은 `docs/manual/ko/client/guide.md` 를 **줄여서** 옮긴다(전문을 넣지 않는다 — 원격이 정본이고 이건 비상용이다).

```
시작하기          트레이 상주·입력창·클릭 통과
캐릭터 조작        이동·Ctrl+휠 크기·터치·가운데로 불러오기
시스템 트레이 메뉴  실제 항목 그대로(설정/로그/마스코트 보이기/가운데로 불러오기/
                  마이크/리얼톡/생각 모드/자비스 모드/상태등 왼쪽에 표시/
                  잠금/가이드/About me/비밀번호 관리/설정 초기화/업데이트/재시작/종료)
설정 창            탭 14개 이름 나열 + 자주 쓰는 것 몇 개
문제 해결          연결·소리·마이크·캐릭터 안 보임
자세한 설명서       깃북 주소 안내
```

**주의:** 이 파일은 i18n 허용 목록 keep 대상이라 한국어로 둔다(영어 UI에서도 내장 폴백은 한국어 — 별도 과제).
파일 머리 주석의 "4차 공사 산출물" 설명도 지금 기준으로 고친다.

- [ ] **Step 2: 컴파일 확인** — Task 2 Step 3과 같은 명령, 기대 `0`

- [ ] **Step 3: 커밋** — `fix(guide): 내장 폴백 가이드를 현재 UI 기준으로 갱신 (Live2D 탭 -> 캐릭터)`

---

### Task 5: 서버 About 탭에 설명서 링크

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/index.html`
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json`

- [ ] **Step 1: 링크 추가**

`index.html:56~58` 의 GitHub·Releases 링크 옆에 설명서 링크를 넣는다. 문구는 `t()` 로 감싼다
(서버 CLAUDE.md 규칙 4). 주소는 `https://melissa-industry.gitbook.io/openmascotai`.

- [ ] **Step 2: 번역 보충**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
"<conda>/python.exe" scripts/i18n/i18n_scan.py fill
```

- [ ] **Step 3: i18n 게이트**

```bash
"<conda>/python.exe" -m pytest scripts/i18n -q
```
기대: 통과 (기준선 44건)

- [ ] **Step 4: 커밋** — `feat(server): About 탭에 사용설명서 링크`

---

### Task 6: 빌드와 마무리

- [ ] **Step 1: EditMode 전체 테스트**

Task 1 Step 2와 같은 명령. 기대: 실패 1건(서드파티 기존) 그대로.

- [ ] **Step 2: Win64 빌드**

```bash
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit \
  -projectPath "$(pwd)/OpenMascotAI_Client" \
  -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 \
  -buildDir "$TEMP/oma-build" -logFile "$TEMP/oma-build.log"
```
기대: `$TEMP/oma-build/OpenMascotAI.exe` 생성

- [ ] **Step 3: 서버 테스트**

```bash
"<conda>/python.exe" -m pytest OpenMascotAI_Server/tests scripts/docs scripts/i18n -q
```
기대: 모두 통과

- [ ] **Step 4: 스펙에 구현 상태 기록**

`docs/superpowers/specs/2026-09-16-docs-gitbook-readme-design.md` §7에 완료 표시와 커밋 해시를 적고,
공개 전환 뒤 확인할 항목을 §13에 남긴다.

- [ ] **Step 5: 커밋·푸시** — `docs(guide): 코드 변경 완료 상태 기록`

---

## 완료 기준

- [ ] `GuideSourceTests` 6건 통과, EditMode 실패 수가 기준선에서 늘지 않음
- [ ] `error CS` 0, `PlayerBuild.Win64` 성공
- [ ] `GuideMarkdown`에 `ExtractImageUrls`·`GitbookImageRx` 가 없다
- [ ] `GuideDocument`에 `PageUrl`·`ImageCacheFile`·`NeedsHtmlLookup` 이 없다
- [ ] 내장 폴백 가이드에 "Live2D 카테고리" 표현이 없다
- [ ] `python -m pytest OpenMascotAI_Server/tests scripts/docs scripts/i18n` 통과

## 공개 전환 뒤 확인할 것 (실기)

리포를 공개로 돌린 다음에만 할 수 있다.

1. `curl https://raw.githubusercontent.com/MelissaJSM/OpenMascotAI/main/docs/manual/ko/client/guide.md` 가 **200**
2. 빌드한 앱에서 가이드 창을 열면 **새 본문**이 뜬다(옛 "Project Lucia - Hiyori Edition" 이 아니다)
3. 그림이 전부 보인다(상대 경로가 raw 경로에서 풀린다)
4. 표가 깨지지 않는다
5. 설정에서 언어를 English로 바꾸면 **영어 가이드**가 뜬다
6. 네트워크를 끊으면 캐시본이, `persistentDataPath` 의 `guide_cache_*.md` 를 지우면 내장 폴백이 뜬다
7. `guide-window` 스크린샷 재촬영 → `docs/manual/{ko,en}/images/client/` 교체
