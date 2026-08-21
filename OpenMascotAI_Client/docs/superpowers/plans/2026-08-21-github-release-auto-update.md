# GitHub Release 자동 업데이트 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 인트로 스테이지에서 GitHub Release의 최신 클라이언트 빌드를 확인하고, 사용자가 동의하면 zip을 내려받아 새 빌드가 스스로 파일을 교체·재기동하게 한다.

**Architecture:** 순수 로직(SemVer·릴리스 JSON 해석·교체 계획·판정/문구·파일 적용기)은 엔진 비의존 asmdef `OpenMascotAI.Intro`(`Assets/Scripts/OpenMascotAI/Intro/Model/`)에 두고 EditMode 테스트로 고정한다. 네트워크·압축·UI는 Assembly-CSharp의 `UpdateChecker`(코루틴)와 기존 `IntroFlowController`/`IntroView`에 얹는다. 적용은 내려받은 새 빌드의 exe가 `-batchmode -nographics --apply-update <appDir> <pid>`로 떠서 `UpdateApplyBootstrap`(RuntimeInitializeOnLoad) → `UpdateApplier`로 `_Data` 스왑 + 나머지 덮어쓰기(백업→롤백)를 끝내고 정식 exe를 재기동한다.

**Tech Stack:** Unity 6000.3.5f2 · C# (.NET Standard 2.1: `System.IO.Compression.ZipFile`) · UnityWebRequest · NUnit EditMode · PowerShell 5.1(패키징 스크립트)

**스펙:** `docs/superpowers/specs/2026-08-21-github-release-auto-update-design.md`

---

## 실행 규칙 (모든 Task 공통)

- 테스트 실행(Unity 에디터는 이 프로젝트를 **닫아 둔다** — 배치모드가 프로젝트 락을 못 잡는다. `-quit` 금지):

```powershell
$U = "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe"
$P = "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client"
& $U -batchmode -projectPath $P -runTests -testPlatform EditMode -testFilter "<필터>" -testResults "$env:TEMP\om-N.xml" -logFile "$env:TEMP\om-N.log"
Select-String -Path "$env:TEMP\om-N.xml" -Pattern '<test-run ' | % { $_.Line }      # total/passed/failed
Select-String -Path "$env:TEMP\om-N.log" -Pattern 'error CS' | Select-Object -First 5  # 컴파일 에러 0건이어야 함
```
  `<필터>`는 각 Step에 명시. 실패 케이스 메시지: `Select-String -Path "$env:TEMP\om-N.xml" -Pattern 'result="Failed"' -Context 0,6`.
- 새 `.cs`를 만들면 Unity가 배치 실행 때 `.meta`를 생성한다 — **커밋에 `.meta`를 반드시 포함**한다(`git add <file>.cs <file>.cs.meta`).
- 커밋은 리포 루트 `C:\Users\USERNAME\Documents\GitHub\OpenMascotAI`에서, 메시지 끝에 `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>`.
- 경로 약어: `CLIENT = OpenMascotAI_Client`, `SRC = CLIENT/Assets/Scripts/OpenMascotAI`, `TEST = CLIENT/Assets/Tests/EditMode`.

## 파일 구조

| 파일 | 책임 |
|---|---|
| `SRC/Intro/Model/SemVer.cs` (신규) | 태그/버전 파싱·비교 |
| `SRC/Intro/Model/ReleaseFeed.cs` (신규) | GitHub latest JSON → `ReleaseInfo` (의존성 없는 MiniJson 스캔) |
| `SRC/Intro/Model/UpdatePlan.cs` (신규) | 경로 상수·분류(스왑/덮어쓰기/불가침)·zip 엔트리 안전성·디스크 여유 |
| `SRC/Intro/Model/UpdateFlowModel.cs` (신규) | 물어볼지 판정·문구·적용 모드 인자 규약 |
| `SRC/Intro/Model/UpdateApplier.cs` (신규) | 파일 스왑/덮어쓰기/백업/롤백 + Run(대기·재기동 주입) |
| `SRC/Intro/Model/IntroFlowModel.cs` (수정) | `UpdateCheck` 단계·`Update` 실패 종류 |
| `SRC/Intro/UpdateChecker.cs` (신규) | API 조회·다운로드·sha256·압축 해제·적용기 기동·잔재 정리 (코루틴) |
| `SRC/Intro/IntroFlowController.cs` (수정) | `UpdateCheck` 단계 실행 |
| `SRC/Intro/IntroView.cs` (수정) | `ShowPrompt`·`SetStatus` |
| `SRC/Windows/UpdateApplyBootstrap.cs` (신규) | 적용 모드 진입점 |
| `SRC/Windows/AppRelauncher.cs` (수정) | 인자 있는 기동 오버로드 |
| `SRC/Server/FileDownloadService.cs` (수정) | SHA1 검증 생략 옵션·`ComputeSha256` |
| `SRC/Settings/AppSettings.cs` (수정) | `update` 섹션 |
| `scripts/package-release.ps1` (신규, 리포 루트) | zip + sha256 생성 |
| `TEST/Intro/{SemVer,ReleaseFeed,UpdatePlan,UpdateFlowModel,UpdateApplier}Tests.cs` (신규), `IntroFlowModelTests.cs`(수정), `TEST/Settings/AppSettingsTests.cs`(수정) | 테스트 |

---

### Task 1: SemVer

**Files:**
- Create: `SRC/Intro/Model/SemVer.cs`
- Test: `TEST/Intro/SemVerTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

`TEST/Intro/SemVerTests.cs`:
```csharp
using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    public class SemVerTests
    {
        [TestCase("v1.2.6", 1, 2, 6)]
        [TestCase("1.2.6", 1, 2, 6)]
        [TestCase("V1.2.6", 1, 2, 6)]
        [TestCase("1.2", 1, 2, 0)]
        [TestCase("v2", 2, 0, 0)]
        [TestCase("1.2.6-beta.1", 1, 2, 6)]
        [TestCase("1.2.6+build7", 1, 2, 6)]
        [TestCase(" v1.2.6 ", 1, 2, 6)]
        public void TryParse_Accepts(string text, int ma, int mi, int pa)
        {
            Assert.IsTrue(SemVer.TryParse(text, out var v), text);
            Assert.AreEqual(new SemVer(ma, mi, pa), v);
        }

        [TestCase("")] [TestCase(null)] [TestCase("abc")] [TestCase("1.2.3.4")] [TestCase("1..2")]
        [TestCase("-1.0")] [TestCase("v")] [TestCase("1.x")]
        public void TryParse_Rejects(string text) => Assert.IsFalse(SemVer.TryParse(text, out _), text ?? "null");

        [Test] public void Compare_NumericNotLexical()
        {
            Assert.IsTrue(new SemVer(1, 2, 10) > new SemVer(1, 2, 9));
            Assert.IsTrue(new SemVer(1, 10, 0) > new SemVer(1, 9, 9));
            Assert.IsTrue(new SemVer(2, 0, 0) > new SemVer(1, 99, 99));
            Assert.IsTrue(new SemVer(1, 2, 5) < new SemVer(1, 2, 6));
        }

        [Test] public void Equals_AndToString()
        {
            SemVer.TryParse("v1.2.6", out var a); SemVer.TryParse("1.2.6", out var b);
            Assert.AreEqual(a, b);
            Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
            Assert.AreEqual("1.2.6", a.ToString());
        }
    }
}
```

- [ ] **Step 2: 실패 확인**

Run: 위 실행 규칙, `-testFilter "OpenMascotAI.Intro.Tests.SemVerTests"`, N=1
Expected: 로그에 `error CS0246` (SemVer 타입 없음) — 컴파일 실패로 테스트가 돌지 않는다. 그게 "실패"다.

- [ ] **Step 3: 구현**

`SRC/Intro/Model/SemVer.cs`:
```csharp
using System;
using System.Globalization;

namespace OpenMascotAI.Intro
{
    /// <summary>릴리스 태그/앱 버전의 순수 비교 — "v1.2.6"·"1.2.6"·"1.2"(누락 자리 0).
    /// '-'/'+' 뒤(프리릴리스·빌드 메타)는 무시한다: latest 릴리스는 프리릴리스가 아니므로 쓰이지 않는다.</summary>
    public readonly struct SemVer : IComparable<SemVer>, IEquatable<SemVer>
    {
        public readonly int Major, Minor, Patch;
        public SemVer(int major, int minor, int patch) { Major = major; Minor = minor; Patch = patch; }

        public static bool TryParse(string text, out SemVer v)
        {
            v = default;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var s = text.Trim();
            if (s[0] == 'v' || s[0] == 'V') s = s.Substring(1);
            int cut = s.IndexOfAny(new[] { '-', '+' });
            if (cut >= 0) s = s.Substring(0, cut);
            if (s.Length == 0) return false;
            var parts = s.Split('.');
            if (parts.Length > 3) return false;
            var n = new int[3];
            for (int i = 0; i < parts.Length; i++)
            {
                // NumberStyles.None: 숫자만(부호·공백 거부)
                if (parts[i].Length == 0 ||
                    !int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out n[i]))
                    return false;
            }
            v = new SemVer(n[0], n[1], n[2]);
            return true;
        }

        public int CompareTo(SemVer o)
        {
            int c = Major.CompareTo(o.Major); if (c != 0) return c;
            c = Minor.CompareTo(o.Minor); if (c != 0) return c;
            return Patch.CompareTo(o.Patch);
        }
        public bool Equals(SemVer o) => CompareTo(o) == 0;
        public override bool Equals(object obj) => obj is SemVer o && Equals(o);
        public override int GetHashCode() => ((Major * 397) ^ Minor) * 397 ^ Patch;
        public override string ToString() => $"{Major}.{Minor}.{Patch}";
        public static bool operator >(SemVer a, SemVer b) => a.CompareTo(b) > 0;
        public static bool operator <(SemVer a, SemVer b) => a.CompareTo(b) < 0;
    }
}
```

- [ ] **Step 4: 통과 확인**

Run: `-testFilter "OpenMascotAI.Intro.Tests.SemVerTests"`, N=2
Expected: `passed="13" failed="0"` (TestCase 8+8 중 일부는 같은 메서드로 묶여 카운트가 다를 수 있다 — `failed="0"`이면 된다), `error CS` 0건.

- [ ] **Step 5: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/SemVer.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/SemVer.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Intro/SemVerTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Intro/SemVerTests.cs.meta
git commit -m "feat(client): SemVer — 릴리스 태그/앱 버전 파싱·비교 (자동 업데이트 1/13)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 2: ReleaseFeed (GitHub latest JSON 해석)

**Files:**
- Create: `SRC/Intro/Model/ReleaseFeed.cs`
- Test: `TEST/Intro/ReleaseFeedTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

`TEST/Intro/ReleaseFeedTests.cs`:
```csharp
using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    public class ReleaseFeedTests
    {
        // 실제 GitHub 응답의 함정을 담은 표본: 본문 문자열 안의 가짜 키·중괄호, 중첩 객체 안의 같은 이름 키, 자산 순서 뒤섞임.
        const string Json = @"{
  ""url"": ""https://api.github.com/repos/MelissaJSM/OpenMascotAI/releases/1"",
  ""tag_name"": ""v1.2.6"",
  ""name"": ""OpenMascotAI 1.2.6"",
  ""body"": ""assets: \""fake\"" {not an asset} [tag_name: v9.9.9]"",
  ""author"": { ""login"": ""x"", ""name"": ""OpenMascotAI-v9.9.9-win64.zip"" },
  ""assets"": [
    { ""name"": ""OpenMascotAI-v1.2.6-win64.zip.sha256"", ""size"": 91,
      ""browser_download_url"": ""https://example.com/d/OpenMascotAI-v1.2.6-win64.zip.sha256"" },
    { ""name"": ""Source.zip"", ""size"": 5, ""browser_download_url"": ""https://example.com/d/Source.zip"" },
    { ""name"": ""OpenMascotAI-v1.2.6-win64.zip"", ""size"": 268435456,
      ""browser_download_url"": ""https://example.com/d/OpenMascotAI-v1.2.6-win64.zip"",
      ""uploader"": { ""name"": ""{}"", ""size"": 1 } }
  ]
}";

        [Test] public void TryParse_PicksTag_Win64Zip_AndSha256Sidecar()
        {
            Assert.IsTrue(ReleaseFeed.TryParse(Json, out var r, out var err), err);
            Assert.AreEqual("v1.2.6", r.Tag);
            Assert.AreEqual("OpenMascotAI-v1.2.6-win64.zip", r.ZipName);
            Assert.AreEqual("https://example.com/d/OpenMascotAI-v1.2.6-win64.zip", r.ZipUrl);
            Assert.AreEqual(268435456L, r.ZipSize);
            Assert.AreEqual("https://example.com/d/OpenMascotAI-v1.2.6-win64.zip.sha256", r.Sha256Url);
        }

        [Test] public void TryParse_WithoutSidecar_LeavesSha256UrlEmpty()
        {
            const string j = @"{""tag_name"":""v1.0.0"",""assets"":[{""name"":""OpenMascotAI-v1.0.0-win64.zip"",""size"":10,""browser_download_url"":""https://e/x.zip""}]}";
            Assert.IsTrue(ReleaseFeed.TryParse(j, out var r, out _));
            Assert.AreEqual("", r.Sha256Url);
            Assert.AreEqual("https://e/x.zip", r.ZipUrl);
        }

        [Test] public void TryParse_NoWin64Zip_Fails()
        {
            const string j = @"{""tag_name"":""v1.0.0"",""assets"":[{""name"":""Source.zip"",""browser_download_url"":""https://e/s.zip""}]}";
            Assert.IsFalse(ReleaseFeed.TryParse(j, out _, out var err));
            StringAssert.Contains("-win64.zip", err);
        }

        [Test] public void TryParse_NoAssets_Fails()
            => Assert.IsFalse(ReleaseFeed.TryParse(@"{""tag_name"":""v1.0.0""}", out _, out _));

        [Test] public void TryParse_NoTag_Fails()
            => Assert.IsFalse(ReleaseFeed.TryParse(@"{""assets"":[]}", out _, out _));

        [TestCase("")] [TestCase(null)] [TestCase("not json")] [TestCase("{\"tag_name\": \"v1\", \"assets\": [ {\"name\": \"x")]
        public void TryParse_Garbage_FailsWithoutThrowing(string j)
            => Assert.IsFalse(ReleaseFeed.TryParse(j, out _, out _));

        [Test] public void LatestApiUrl()
            => Assert.AreEqual("https://api.github.com/repos/MelissaJSM/OpenMascotAI/releases/latest",
                ReleaseFeed.LatestApiUrl("MelissaJSM", "OpenMascotAI"));
    }
}
```

- [ ] **Step 2: 실패 확인**

Run: `-testFilter "OpenMascotAI.Intro.Tests.ReleaseFeedTests"`, N=3
Expected: `error CS0246` (ReleaseFeed 없음).

- [ ] **Step 3: 구현**

`SRC/Intro/Model/ReleaseFeed.cs`:
```csharp
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace OpenMascotAI.Intro
{
    /// <summary>latest 릴리스에서 우리가 쓰는 것만.</summary>
    public sealed class ReleaseInfo
    {
        public string Tag = "";
        public string ZipName = "";
        public string ZipUrl = "";
        public long ZipSize;
        /// <summary>사이드카가 없으면 빈 문자열 — 검증 생략.</summary>
        public string Sha256Url = "";
    }

    /// <summary>GitHub Releases API(latest) 응답 → 다운로드 대상.
    /// 자산 규약: `*-win64.zip`(필수) · `*-win64.zip.sha256`(선택). 여러 개면 첫 것.</summary>
    public static class ReleaseFeed
    {
        public const string ZipSuffix = "-win64.zip";
        public const string ShaSuffix = "-win64.zip.sha256";

        public static string LatestApiUrl(string owner, string repo) =>
            $"https://api.github.com/repos/{owner}/{repo}/releases/latest";

        public static bool TryParse(string json, out ReleaseInfo info, out string error)
        {
            info = null; error = null;
            if (string.IsNullOrWhiteSpace(json)) { error = "응답이 비어 있음"; return false; }
            try
            {
                var tag = MiniJson.FindString(json, "tag_name", 0, json.Length);
                if (string.IsNullOrEmpty(tag)) { error = "tag_name 없음"; return false; }
                if (!MiniJson.FindArray(json, "assets", out int aStart, out int aEnd)) { error = "assets 없음"; return false; }
                var r = new ReleaseInfo { Tag = tag };
                foreach (var (s, e) in MiniJson.SplitObjects(json, aStart, aEnd))
                {
                    var name = MiniJson.FindString(json, "name", s, e) ?? "";
                    var url = MiniJson.FindString(json, "browser_download_url", s, e) ?? "";
                    if (name.EndsWith(ShaSuffix, StringComparison.OrdinalIgnoreCase))
                    {
                        if (r.Sha256Url.Length == 0) r.Sha256Url = url;
                    }
                    else if (name.EndsWith(ZipSuffix, StringComparison.OrdinalIgnoreCase) && r.ZipUrl.Length == 0)
                    {
                        r.ZipUrl = url; r.ZipName = name; r.ZipSize = MiniJson.FindLong(json, "size", s, e);
                    }
                }
                if (r.ZipUrl.Length == 0) { error = $"'{ZipSuffix}' 자산 없음 (태그 {tag})"; return false; }
                info = r; return true;
            }
            catch (Exception e) { error = "JSON 해석 예외: " + e.Message; return false; }
        }
    }

    /// <summary>JSON 스캐너-lite — 문자열 안의 괄호·따옴표를 존중하며 '같은 깊이'의 키-값만 뽑는다.
    /// 우리가 만들지 않은 JSON(GitHub API)을 읽되, 엔진 비의존 어셈블리라 JsonUtility도 외부 파서도 들이지 않기 위함.</summary>
    internal static class MiniJson
    {
        /// <summary>[from,to) 구간 객체의 직속 키 "key": "value" → value(이스케이프 해제). 없으면 null.</summary>
        public static string FindString(string json, string key, int from, int to)
        {
            int i = FindKey(json, key, from, to); if (i < 0) return null;
            i = SkipWs(json, i, to);
            if (i >= to || json[i] != '"') return null;
            return ReadString(json, ref i, to);
        }

        public static long FindLong(string json, string key, int from, int to)
        {
            int i = FindKey(json, key, from, to); if (i < 0) return 0;
            i = SkipWs(json, i, to); int st = i;
            while (i < to && (char.IsDigit(json[i]) || json[i] == '-')) i++;
            return long.TryParse(json.Substring(st, i - st), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;
        }

        /// <summary>최상위 객체의 직속 키 "key": [ ... ] — 대괄호 안 구간 [start,end).</summary>
        public static bool FindArray(string json, string key, out int start, out int end)
        {
            start = end = -1;
            int i = FindKey(json, key, 0, json.Length); if (i < 0) return false;
            i = SkipWs(json, i, json.Length);
            if (i >= json.Length || json[i] != '[') return false;
            int close = MatchBracket(json, i, '[', ']'); if (close < 0) return false;
            start = i + 1; end = close; return true;
        }

        /// <summary>[from,to) 안의 최상위 { ... } 객체들의 (start,end) — start는 '{', end는 '}' 다음.</summary>
        public static IEnumerable<(int, int)> SplitObjects(string json, int from, int to)
        {
            int i = from;
            while (i < to)
            {
                char ch = json[i];
                if (ch == '{')
                {
                    int c = MatchBracket(json, i, '{', '}'); if (c < 0 || c >= to) yield break;
                    yield return (i, c + 1); i = c + 1;
                }
                else if (ch == '"') ReadString(json, ref i, to);
                else i++;
            }
        }

        // 키 탐색 — 구간이 '{'로 시작하면 그 객체의 직속(깊이 1) 키만, 아니면 깊이 0 키만 본다.
        // 값 문자열 안의 같은 단어·중첩 객체의 같은 키는 건너뛴다. 반환: ':' 다음 인덱스.
        static int FindKey(string json, string key, int from, int to)
        {
            int first = SkipWs(json, from, to);
            int target = first < to && json[first] == '{' ? 1 : 0;
            int depth = 0, i = from;
            while (i < to)
            {
                char ch = json[i];
                if (ch == '"')
                {
                    var s = ReadString(json, ref i, to);
                    int j = SkipWs(json, i, to);
                    if (depth == target && s == key && j < to && json[j] == ':') return j + 1;
                    continue;
                }
                if (ch == '{' || ch == '[') depth++;
                else if (ch == '}' || ch == ']') depth--;
                i++;
            }
            return -1;
        }

        // json[i] == '"' 에서 시작, 닫는 따옴표 다음으로 i를 옮긴다.
        static string ReadString(string json, ref int i, int to)
        {
            var sb = new StringBuilder(); i++;
            while (i < to)
            {
                char c = json[i++];
                if (c == '"') return sb.ToString();
                if (c == '\\' && i < to)
                {
                    char e = json[i++];
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 't': sb.Append('\t'); break;
                        case 'r': sb.Append('\r'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            if (i + 4 <= to && int.TryParse(json.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int cp))
                            { sb.Append((char)cp); i += 4; }
                            break;
                        default: sb.Append(e); break;   // \" \\ \/
                    }
                }
                else sb.Append(c);
            }
            return sb.ToString();   // 닫는 따옴표 없음 — 있는 데까지
        }

        static int SkipWs(string json, int i, int to) { while (i < to && char.IsWhiteSpace(json[i])) i++; return i; }

        // json[open] == o. 짝이 맞는 닫힘 인덱스, 없으면 -1. 문자열 안의 괄호는 무시.
        static int MatchBracket(string json, int open, char o, char c)
        {
            int depth = 0;
            for (int i = open; i < json.Length; i++)
            {
                char ch = json[i];
                if (ch == '"') { ReadString(json, ref i, json.Length); i--; continue; }
                if (ch == o) depth++;
                else if (ch == c) { depth--; if (depth == 0) return i; }
            }
            return -1;
        }
    }
}
```

- [ ] **Step 4: 통과 확인**

Run: `-testFilter "OpenMascotAI.Intro.Tests.ReleaseFeedTests"`, N=4
Expected: `failed="0"`, `error CS` 0건.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ReleaseFeed.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ReleaseFeed.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ReleaseFeedTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Intro/ReleaseFeedTests.cs.meta
git commit -m "feat(client): ReleaseFeed — GitHub latest 릴리스 JSON → win64 zip·sha256 자산 (자동 업데이트 2/13)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 3: UpdatePlan (경로 규약·분류·안전성)

**Files:**
- Create: `SRC/Intro/Model/UpdatePlan.cs`
- Test: `TEST/Intro/UpdatePlanTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

`TEST/Intro/UpdatePlanTests.cs`:
```csharp
using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    public class UpdatePlanTests
    {
        [TestCase("OpenMascotAI_Data/Resources/x.bin", UpdateAction.SwapData)]
        [TestCase("OpenMascotAI_Data\\x.bin", UpdateAction.SwapData)]
        [TestCase("OpenMascotAI.exe", UpdateAction.Overwrite)]
        [TestCase("GameAssembly.dll", UpdateAction.Overwrite)]
        [TestCase("D3D12/D3D12Core.dll", UpdateAction.Overwrite)]
        [TestCase("CharacterPacks/Lucia/a.moc3", UpdateAction.Overwrite)]
        [TestCase("Characters/Lucia/a.moc3", UpdateAction.Forbidden)]
        [TestCase("characters/x", UpdateAction.Forbidden)]
        [TestCase("settings.json", UpdateAction.Forbidden)]
        [TestCase("_update/stage/x", UpdateAction.Forbidden)]
        public void Classify(string rel, UpdateAction expected) => Assert.AreEqual(expected, UpdatePlan.Classify(rel));

        [Test] public void OrderForCopy_ExeLast_DataAndForbiddenExcluded_CaseInsensitiveSort()
        {
            var order = UpdatePlan.OrderForCopy(new[]
                { "OpenMascotAI.exe", "z.dll", "OpenMascotAI_Data/a", "settings.json", "A.dll", "Characters/x", "b\\c.txt" });
            CollectionAssert.AreEqual(new[] { "A.dll", "b/c.txt", "z.dll", "OpenMascotAI.exe" }, order);
        }

        [TestCase("OpenMascotAI.exe", true)]
        [TestCase("a/b/c.txt", true)]
        [TestCase("a\\b.txt", true)]
        [TestCase("../x", false)]
        [TestCase("a/../../x", false)]
        [TestCase("..", false)]
        [TestCase("/abs", false)]
        [TestCase("\\abs", false)]
        [TestCase("C:/x", false)]
        [TestCase("", false)]
        public void IsSafeZipEntry(string name, bool ok) => Assert.AreEqual(ok, UpdatePlan.IsSafeZipEntry(name));

        [Test] public void RequiredFreeBytes_Is4x() => Assert.AreEqual(400L, UpdatePlan.RequiredFreeBytes(100));

        [Test] public void Paths_AreUnderUpdateDir()
        {
            var app = System.IO.Path.Combine("C:", "App");
            StringAssert.EndsWith(System.IO.Path.Combine("_update", "stage"), UpdatePlan.StageDir(app));
            StringAssert.EndsWith(System.IO.Path.Combine("_update", "download.zip"), UpdatePlan.ZipPath(app));
            StringAssert.EndsWith(System.IO.Path.Combine("_update", "apply.log"), UpdatePlan.ApplyLogPath(app));
        }
    }
}
```

- [ ] **Step 2: 실패 확인**

Run: `-testFilter "OpenMascotAI.Intro.Tests.UpdatePlanTests"`, N=5
Expected: `error CS0246` (UpdatePlan/UpdateAction 없음).

- [ ] **Step 3: 구현**

`SRC/Intro/Model/UpdatePlan.cs`:
```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OpenMascotAI.Intro
{
    public enum UpdateAction { SwapData, Overwrite, Forbidden }

    /// <summary>교체 계획의 순수 규칙 — 경로 이름·분류·zip 안전성·디스크 여유. 실제 파일 작업은 UpdateApplier.
    ///
    /// 분류 원칙(스펙 §3): `OpenMascotAI_Data/`는 통째 스왑, 그 밖의 stage 파일은 파일 단위 덮어쓰기,
    /// 사용자 데이터(`Characters/`·`settings.json`)와 작업 폴더(`_update/`)는 zip에 들어 있어도 쓰지 않는다.
    /// 앱 폴더에 있지만 stage에 없는 것은 건드리지 않는다(불가침) — 그래서 Characters/·settings.json이 보존된다.</summary>
    public static class UpdatePlan
    {
        public const string ExeName = "OpenMascotAI.exe";
        public const string DataDirName = "OpenMascotAI_Data";
        public const string UpdateDirName = "_update";
        public const string StageDirName = "stage";
        public const string BackupDirName = "backup";
        public const string ZipFileName = "download.zip";
        public const string ApplyLogName = "apply.log";
        public const string LastLogName = "update-last.log";
        public const string DataNewSuffix = ".new";
        public const string DataOldSuffix = ".old";

        static readonly string[] ForbiddenPrefixes = { "Characters/", UpdateDirName + "/" };
        static readonly string[] ForbiddenFiles = { "settings.json" };

        /// <summary>stage 상대경로('/' 또는 '\' 구분) → 앱 폴더에 어떻게 들어가는가.</summary>
        public static UpdateAction Classify(string rel)
        {
            rel = Normalize(rel);
            if (ForbiddenFiles.Any(f => string.Equals(rel, f, StringComparison.OrdinalIgnoreCase))) return UpdateAction.Forbidden;
            if (ForbiddenPrefixes.Any(p => rel.StartsWith(p, StringComparison.OrdinalIgnoreCase))) return UpdateAction.Forbidden;
            if (rel.StartsWith(DataDirName + "/", StringComparison.OrdinalIgnoreCase)) return UpdateAction.SwapData;
            return UpdateAction.Overwrite;
        }

        /// <summary>덮어쓰기 대상만, 이름순, exe는 맨 마지막(중간 실패 시 구 exe가 남도록). 결과는 '/' 구분.</summary>
        public static List<string> OrderForCopy(IEnumerable<string> rels)
        {
            var list = rels.Select(Normalize).Where(r => Classify(r) == UpdateAction.Overwrite).ToList();
            list.Sort(StringComparer.OrdinalIgnoreCase);
            int exe = list.FindIndex(r => string.Equals(r, ExeName, StringComparison.OrdinalIgnoreCase));
            if (exe >= 0) { var e = list[exe]; list.RemoveAt(exe); list.Add(e); }
            return list;
        }

        /// <summary>zip 엔트리가 stage 밖으로 나갈 수 없는가 — '..' 세그먼트·루트/드라이브 경로 거부.</summary>
        public static bool IsSafeZipEntry(string entryName)
        {
            if (string.IsNullOrEmpty(entryName)) return false;
            var n = entryName.Replace('\\', '/');
            if (n.StartsWith("/") || n.Contains(":")) return false;
            return !n.Split('/').Any(seg => seg == "..");
        }

        /// <summary>zip 크기 × 4 — 다운로드 시 zip + 해제본(Unity 빌드는 보통 zip의 ≈2배), 적용 시 해제본 + _Data 복사본(.new) + 백업. zip은 해제 직후 지운다.</summary>
        public static long RequiredFreeBytes(long zipSize) => zipSize * 4;

        public static string Normalize(string rel) => (rel ?? "").Replace('\\', '/').TrimStart('/');

        public static string UpdateDir(string appDir) => Path.Combine(appDir, UpdateDirName);
        public static string StageDir(string appDir) => Path.Combine(UpdateDir(appDir), StageDirName);
        public static string ZipPath(string appDir) => Path.Combine(UpdateDir(appDir), ZipFileName);
        public static string ApplyLogPath(string appDir) => Path.Combine(UpdateDir(appDir), ApplyLogName);
    }
}
```

- [ ] **Step 4: 통과 확인**

Run: `-testFilter "OpenMascotAI.Intro.Tests.UpdatePlanTests"`, N=6
Expected: `failed="0"`, `error CS` 0건.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/UpdatePlan.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/UpdatePlan.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Intro/UpdatePlanTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Intro/UpdatePlanTests.cs.meta
git commit -m "feat(client): UpdatePlan — 교체 분류(_Data 스왑/덮어쓰기/불가침)·zip 경로 안전성·디스크 여유 (자동 업데이트 3/13)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 4: UpdateFlowModel (판정·문구·적용 인자)

**Files:**
- Create: `SRC/Intro/Model/UpdateFlowModel.cs`
- Test: `TEST/Intro/UpdateFlowModelTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

`TEST/Intro/UpdateFlowModelTests.cs`:
```csharp
using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    public class UpdateFlowModelTests
    {
        [Test] public void ShouldAsk_Newer_AndNotSkipped() => Assert.IsTrue(UpdateFlowModel.ShouldAsk(true, "1.2.5", "v1.2.6", ""));
        [Test] public void ShouldAsk_False_WhenDisabled() => Assert.IsFalse(UpdateFlowModel.ShouldAsk(false, "1.2.5", "v1.2.6", ""));
        [Test] public void ShouldAsk_False_WhenSameOrOlder()
        {
            Assert.IsFalse(UpdateFlowModel.ShouldAsk(true, "1.2.5", "v1.2.5", ""));
            Assert.IsFalse(UpdateFlowModel.ShouldAsk(true, "1.2.5", "v1.2.4", ""));
        }
        [Test] public void ShouldAsk_False_WhenSkippedSameVersion() => Assert.IsFalse(UpdateFlowModel.ShouldAsk(true, "1.2.5", "v1.2.6", "v1.2.6"));
        [Test] public void ShouldAsk_True_WhenSkippedIsOlderThanLatest() => Assert.IsTrue(UpdateFlowModel.ShouldAsk(true, "1.2.5", "v1.2.7", "v1.2.6"));
        [Test] public void ShouldAsk_False_WhenTagUnparseable() => Assert.IsFalse(UpdateFlowModel.ShouldAsk(true, "1.2.5", "nightly", ""));
        [Test] public void ShouldAsk_False_WhenCurrentUnparseable() => Assert.IsFalse(UpdateFlowModel.ShouldAsk(true, "dev", "v1.2.6", ""));

        [Test] public void PromptText_UsesVPrefixBothSides()
            => Assert.AreEqual("새 버전 v1.2.6을 사용할 수 있습니다 (현재 v1.2.5)", UpdateFlowModel.PromptText("1.2.5", "v1.2.6"));
        [Test] public void DownloadingStatus_MentionsVersion()
            => Assert.AreEqual("v1.2.6 빌드를 내려받고 있습니다…", UpdateFlowModel.DownloadingStatus("1.2.6"));
        [Test] public void Labels_AreFixed()
        {
            Assert.AreEqual("지금 업데이트", UpdateFlowModel.UpdateNowLabel);
            Assert.AreEqual("나중에", UpdateFlowModel.LaterLabel);
            Assert.AreEqual("업데이트 내려받는 중", UpdateFlowModel.DownloadLabel);
        }

        [Test] public void ApplyArgs_Build()
            => Assert.AreEqual("-batchmode -nographics --apply-update \"C:\\Apps\\Open Mascot\" 1234",
                UpdateFlowModel.BuildApplyArguments(@"C:\Apps\Open Mascot", 1234));

        [Test] public void ApplyArgs_Parse_AfterRuntimeUnquoting()
        {
            // 런타임(GetCommandLineArgs)은 따옴표를 벗겨 준다 — 벗겨진 형태로 파싱
            Assert.IsTrue(UpdateFlowModel.TryParseApplyArgs(
                new[] { "OpenMascotAI.exe", "-batchmode", "-nographics", "--apply-update", @"C:\Apps\Open Mascot", "1234" },
                out var dir, out var pid));
            Assert.AreEqual(@"C:\Apps\Open Mascot", dir);
            Assert.AreEqual(1234, pid);
        }
        [Test] public void ApplyArgs_MissingPid_IsFalse() => Assert.IsFalse(UpdateFlowModel.TryParseApplyArgs(new[] { "--apply-update", "C:\\x" }, out _, out _));
        [Test] public void ApplyArgs_NonNumericPid_IsFalse() => Assert.IsFalse(UpdateFlowModel.TryParseApplyArgs(new[] { "--apply-update", "C:\\x", "abc" }, out _, out _));
        [Test] public void ApplyArgs_NoFlag_IsFalse() => Assert.IsFalse(UpdateFlowModel.TryParseApplyArgs(new[] { "OpenMascotAI.exe" }, out _, out _));
        [Test] public void ApplyArgs_Null_IsFalse() => Assert.IsFalse(UpdateFlowModel.TryParseApplyArgs(null, out _, out _));
    }
}
```

- [ ] **Step 2: 실패 확인**

Run: `-testFilter "OpenMascotAI.Intro.Tests.UpdateFlowModelTests"`, N=7
Expected: `error CS0246`.

- [ ] **Step 3: 구현**

`SRC/Intro/Model/UpdateFlowModel.cs`:
```csharp
using System.Globalization;

namespace OpenMascotAI.Intro
{
    /// <summary>업데이트 확인 단계의 순수 판정·문구·적용 모드 인자 규약. 네트워크·파일은 UpdateChecker/UpdateApplier.</summary>
    public static class UpdateFlowModel
    {
        public const string UpdateNowLabel = "지금 업데이트";
        public const string LaterLabel = "나중에";
        public const string DownloadLabel = "업데이트 내려받는 중";
        public const string VerifyingStatus = "내려받은 파일을 검증하고 있습니다…";
        public const string ExtractingStatus = "업데이트 파일을 준비하고 있습니다…";
        public const string RestartingStatus = "업데이트를 적용하기 위해 다시 시작합니다…";
        public const string ApplyFlag = "--apply-update";

        /// <summary>물어볼지: 확인 켜짐 + 최신·현재 파싱 가능 + 최신 &gt; 현재 + 건너뛴 버전과 다름.</summary>
        public static bool ShouldAsk(bool checkOnStartup, string currentVersion, string latestTag, string skippedTag)
        {
            if (!checkOnStartup) return false;
            if (!SemVer.TryParse(latestTag, out var latest) || !SemVer.TryParse(currentVersion, out var current)) return false;
            if (!(latest > current)) return false;
            if (SemVer.TryParse(skippedTag, out var skipped) && skipped.Equals(latest)) return false;
            return true;
        }

        public static string PromptText(string currentVersion, string latestTag) =>
            $"새 버전 {Display(latestTag)}을 사용할 수 있습니다 (현재 {Display(currentVersion)})";

        public static string DownloadingStatus(string latestTag) => $"{Display(latestTag)} 빌드를 내려받고 있습니다…";

        /// <summary>표시용 — 파싱되면 항상 "v1.2.6" 꼴, 아니면 원문.</summary>
        public static string Display(string versionOrTag) =>
            SemVer.TryParse(versionOrTag, out var v) ? "v" + v : versionOrTag ?? "";

        /// <summary>적용 모드 기동 인자. -batchmode -nographics = 창·렌더 없이(스탠드얼론 플레이어 명령줄 옵션).</summary>
        public static string BuildApplyArguments(string appDir, int pid) =>
            $"-batchmode -nographics {ApplyFlag} \"{appDir}\" {pid.ToString(CultureInfo.InvariantCulture)}";

        /// <summary>GetCommandLineArgs()에서 적용 모드 인자 추출(런타임이 따옴표를 벗긴 상태).</summary>
        public static bool TryParseApplyArgs(string[] args, out string appDir, out int pid)
        {
            appDir = null; pid = 0;
            if (args == null) return false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] != ApplyFlag) continue;
                if (i + 2 >= args.Length) return false;
                appDir = args[i + 1];
                return !string.IsNullOrEmpty(appDir) &&
                       int.TryParse(args[i + 2], NumberStyles.Integer, CultureInfo.InvariantCulture, out pid);
            }
            return false;
        }
    }
}
```

- [ ] **Step 4: 통과 확인**

Run: `-testFilter "OpenMascotAI.Intro.Tests.UpdateFlowModelTests"`, N=8
Expected: `failed="0"`.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/UpdateFlowModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/UpdateFlowModel.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Intro/UpdateFlowModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Intro/UpdateFlowModelTests.cs.meta
git commit -m "feat(client): UpdateFlowModel — 물어볼지 판정·문구·적용 모드 인자 (자동 업데이트 4/13)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 5: UpdateApplier (파일 스왑·덮어쓰기·롤백)

**Files:**
- Create: `SRC/Intro/Model/UpdateApplier.cs`
- Test: `TEST/Intro/UpdateApplierTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

`TEST/Intro/UpdateApplierTests.cs`:
```csharp
using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    /// <summary>가짜 앱 폴더 + stage(새 빌드)로 실제 파일 작업을 검증한다. 프로세스 대기·재기동은 델리게이트로 대체.</summary>
    public class UpdateApplierTests
    {
        string _root, _app, _stage;

        [SetUp] public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "om-apply-" + Guid.NewGuid().ToString("N"));
            _app = Path.Combine(_root, "app");
            _stage = Path.Combine(_app, UpdatePlan.UpdateDirName, UpdatePlan.StageDirName);
            // 구 앱
            W(_app, UpdatePlan.ExeName, "old-exe");
            W(_app, "GameAssembly.dll", "old-dll");
            W(_app, UpdatePlan.DataDirName + "/Resources/a.bin", "old-a");
            W(_app, UpdatePlan.DataDirName + "/stale.bin", "stale");
            W(_app, "CharacterPacks/Lucia/lucia.character.json", "old-pack");
            W(_app, "Characters/Lucia/lucia.character.json", "USER-EDITED");
            W(_app, "settings.json", "USER-SETTINGS");
            // 새 빌드(stage) — zip에 사용자 데이터가 섞여 있어도 이기면 안 된다
            W(_stage, UpdatePlan.ExeName, "new-exe");
            W(_stage, "GameAssembly.dll", "new-dll");
            W(_stage, "D3D12/new.dll", "new-d3d");
            W(_stage, UpdatePlan.DataDirName + "/Resources/a.bin", "new-a");
            W(_stage, UpdatePlan.DataDirName + "/b.bin", "new-b");
            W(_stage, "CharacterPacks/Lucia/lucia.character.json", "new-pack");
            W(_stage, "Characters/Lucia/lucia.character.json", "ZIP-SHOULD-NOT-WIN");
            W(_stage, "settings.json", "ZIP-SHOULD-NOT-WIN");
        }

        [TearDown] public void TearDown() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

        static void W(string root, string rel, string text)
        {
            var p = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllText(p, text);
        }
        string R(string rel)
        {
            var p = Path.Combine(_app, rel.Replace('/', Path.DirectorySeparatorChar));
            return File.Exists(p) ? File.ReadAllText(p) : null;
        }
        string AppPath(params string[] parts) => Path.Combine(_app, Path.Combine(parts));

        [Test] public void ApplyFiles_SwapsData_OverwritesRest_KeepsUserData_CleansUp()
        {
            UpdateApplier.ApplyFiles(_stage, _app, null);

            Assert.AreEqual("new-exe", R(UpdatePlan.ExeName));
            Assert.AreEqual("new-dll", R("GameAssembly.dll"));
            Assert.AreEqual("new-d3d", R("D3D12/new.dll"));
            Assert.AreEqual("new-a", R(UpdatePlan.DataDirName + "/Resources/a.bin"));
            Assert.AreEqual("new-b", R(UpdatePlan.DataDirName + "/b.bin"));
            Assert.IsNull(R(UpdatePlan.DataDirName + "/stale.bin"), "_Data는 통째 교체 — 옛 파일이 남지 않는다");
            Assert.AreEqual("new-pack", R("CharacterPacks/Lucia/lucia.character.json"));
            Assert.AreEqual("USER-EDITED", R("Characters/Lucia/lucia.character.json"), "Characters/ 불가침");
            Assert.AreEqual("USER-SETTINGS", R("settings.json"), "settings.json 불가침");
            Assert.IsFalse(Directory.Exists(AppPath(UpdatePlan.DataDirName + UpdatePlan.DataOldSuffix)), ".old 정리");
            Assert.IsFalse(Directory.Exists(AppPath(UpdatePlan.DataDirName + UpdatePlan.DataNewSuffix)), ".new 정리");
            Assert.IsFalse(Directory.Exists(AppPath(UpdatePlan.UpdateDirName, UpdatePlan.BackupDirName)), "backup 정리");
            Assert.IsTrue(Directory.Exists(Path.Combine(_stage, UpdatePlan.DataDirName)), "stage의 _Data는 남아 있다(적용 프로세스 자신의 데이터 폴더 — 복사)");
        }

        [Test] public void ApplyFiles_SucceedsWhileStageDataFileIsHeldOpenShareRead()
        {
            // stage/_Data는 적용 프로세스(새 빌드) 자신의 데이터 폴더 — Unity 플레이어가 share-read로 열어 둔다.
            // Move는 거부되지만 읽기(복사)는 돼야 한다.
            var held = Path.Combine(_stage, UpdatePlan.DataDirName, "Resources", "a.bin");
            using (new FileStream(held, FileMode.Open, FileAccess.Read, FileShare.Read))
                UpdateApplier.ApplyFiles(_stage, _app, null);
            Assert.AreEqual("new-a", R(UpdatePlan.DataDirName + "/Resources/a.bin"));
            Assert.AreEqual("new-exe", R(UpdatePlan.ExeName));
        }

        [Test] public void ApplyFiles_WhenCopyFails_RollsBackEverything()
        {
            // GameAssembly.dll 을 잠가 덮어쓰기를 실패시킨다. 이름순 정렬이라 CharacterPacks/… · D3D12/… 가
            // 그 앞에 써지고, _Data 스왑은 이미 끝난 뒤다 — 전부 원상 복구돼야 한다.
            using (new FileStream(AppPath("GameAssembly.dll"), FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.Throws<IOException>(() => UpdateApplier.ApplyFiles(_stage, _app, null));

            Assert.AreEqual("old-exe", R(UpdatePlan.ExeName));
            Assert.AreEqual("old-dll", R("GameAssembly.dll"));
            Assert.AreEqual("old-pack", R("CharacterPacks/Lucia/lucia.character.json"), "먼저 덮어쓴 파일은 백업에서 복원");
            Assert.IsNull(R("D3D12/new.dll"), "새로 생긴 파일은 삭제");
            Assert.AreEqual("old-a", R(UpdatePlan.DataDirName + "/Resources/a.bin"), "_Data 스왑 복귀");
            Assert.AreEqual("stale", R(UpdatePlan.DataDirName + "/stale.bin"));
            Assert.IsNull(R(UpdatePlan.DataDirName + "/b.bin"));
            Assert.IsFalse(Directory.Exists(AppPath(UpdatePlan.DataDirName + UpdatePlan.DataNewSuffix)));
            Assert.IsFalse(Directory.Exists(AppPath(UpdatePlan.DataDirName + UpdatePlan.DataOldSuffix)));
            Assert.AreEqual("USER-SETTINGS", R("settings.json"));
        }

        [Test] public void ApplyFiles_RemovesLeftoversFromPreviousCrash()
        {
            W(_app, UpdatePlan.DataDirName + UpdatePlan.DataOldSuffix + "/junk.bin", "junk");
            W(_app, UpdatePlan.DataDirName + UpdatePlan.DataNewSuffix + "/junk.bin", "junk");
            UpdateApplier.ApplyFiles(_stage, _app, null);
            Assert.IsFalse(Directory.Exists(AppPath(UpdatePlan.DataDirName + UpdatePlan.DataOldSuffix)));
            Assert.IsFalse(Directory.Exists(AppPath(UpdatePlan.DataDirName + UpdatePlan.DataNewSuffix)));
            Assert.AreEqual("new-a", R(UpdatePlan.DataDirName + "/Resources/a.bin"));
        }

        [Test] public void ApplyFiles_RecoversOldDataLeftFromInterruptedSwap()
        {
            // 이전 적용이 두 rename 사이(_Data → .old 끝, .new → _Data 전)에서 죽은 상태: _Data 없음 + .old 있음.
            Directory.Delete(AppPath(UpdatePlan.DataDirName), true);
            W(_app, UpdatePlan.DataDirName + UpdatePlan.DataOldSuffix + "/Resources/a.bin", "old-a");
            UpdateApplier.ApplyFiles(_stage, _app, null);
            Assert.AreEqual("new-a", R(UpdatePlan.DataDirName + "/Resources/a.bin"));
            Assert.IsFalse(Directory.Exists(AppPath(UpdatePlan.DataDirName + UpdatePlan.DataOldSuffix)), ".old 정리");
        }

        [Test] public void Run_WaitsForExit_AppliesAndRelaunches()
        {
            var log = new List<string>(); string launched = null; int waited = -1;
            var a = new UpdateApplier
            {
                Log = log.Add,
                WaitForExit = (pid, t) => { waited = pid; return true; },
                Relaunch = exe => { launched = exe; return true; },
            };
            Assert.AreEqual(0, a.Run(_stage, _app, 4242));
            Assert.AreEqual(4242, waited);
            Assert.AreEqual(AppPath(UpdatePlan.ExeName), launched);
            Assert.AreEqual("new-exe", R(UpdatePlan.ExeName));
            Assert.IsTrue(log.Exists(l => l.Contains("apply ok")), string.Join("\n", log));
        }

        [Test] public void Run_WhenOldProcessNeverExits_DoesNothing()
        {
            var a = new UpdateApplier
            {
                WaitForExit = (_, __) => false,
                Relaunch = _ => { Assert.Fail("재기동하면 안 된다"); return false; },
            };
            Assert.AreEqual(1, a.Run(_stage, _app, 1));
            Assert.AreEqual("old-exe", R(UpdatePlan.ExeName));
            Assert.AreEqual("old-a", R(UpdatePlan.DataDirName + "/Resources/a.bin"));
        }

        [Test] public void Run_WhenAppDirHasNoExe_Aborts()
        {
            File.Delete(AppPath(UpdatePlan.ExeName));
            Assert.AreEqual(1, new UpdateApplier().Run(_stage, _app, 1));
            Assert.AreEqual("old-dll", R("GameAssembly.dll"));
        }

        [Test] public void Run_WhenStageHasNoExe_Aborts()
        {
            File.Delete(Path.Combine(_stage, UpdatePlan.ExeName));
            Assert.AreEqual(1, new UpdateApplier().Run(_stage, _app, 1));
            Assert.AreEqual("old-dll", R("GameAssembly.dll"));
        }

        [Test] public void Run_WhenApplyFails_RelaunchesOldAndReturns1()
        {
            string launched = null; var log = new List<string>();
            var a = new UpdateApplier { Log = log.Add, Relaunch = exe => { launched = exe; return true; } };
            using (new FileStream(AppPath("GameAssembly.dll"), FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.AreEqual(1, a.Run(_stage, _app, 1));
            Assert.AreEqual("old-exe", R(UpdatePlan.ExeName));
            Assert.AreEqual(AppPath(UpdatePlan.ExeName), launched);
            Assert.IsTrue(log.Exists(l => l.Contains("apply FAILED")), string.Join("\n", log));
        }

        [Test] public void Run_WhenApplied_ButRelaunchFails_Returns2()
        {
            var a = new UpdateApplier { Relaunch = _ => false };
            Assert.AreEqual(2, a.Run(_stage, _app, 1));
            Assert.AreEqual("new-exe", R(UpdatePlan.ExeName), "적용은 됐다");
        }
    }
}
```

- [ ] **Step 2: 실패 확인**

Run: `-testFilter "OpenMascotAI.Intro.Tests.UpdateApplierTests"`, N=9
Expected: `error CS0246` (UpdateApplier 없음).

- [ ] **Step 3: 구현**

`SRC/Intro/Model/UpdateApplier.cs`:
```csharp
using System;
using System.Collections.Generic;
using System.IO;

namespace OpenMascotAI.Intro
{
    /// <summary>적용 모드의 실제 파일 교체 — `OpenMascotAI_Data/` 스왑 + 나머지 덮어쓰기(백업 → 실패 시 롤백).
    /// 프로세스 종료 대기·재기동·로그는 주입한다(별 프로세스의 UpdateApplyBootstrap이 채우고, 테스트는 대체).</summary>
    public sealed class UpdateApplier
    {
        public Action<string> Log = _ => { };
        /// <summary>(pid, timeout) → 기한 안에 종료됐는가.</summary>
        public Func<int, TimeSpan, bool> WaitForExit = (_, __) => true;
        /// <summary>exePath → 기동 성공.</summary>
        public Func<string, bool> Relaunch = _ => true;
        public TimeSpan ExitTimeout = TimeSpan.FromSeconds(30);

        /// <summary>프로세스 종료 코드: 0 성공(새 버전 기동), 1 실패(롤백 후 구 버전 기동 시도 / 손대지 않음), 2 적용은 됐으나 재기동 실패.</summary>
        public int Run(string stageDir, string appDir, int oldPid)
        {
            var exe = Path.Combine(appDir, UpdatePlan.ExeName);
            Log($"apply start stage={stageDir} app={appDir} pid={oldPid}");
            if (!File.Exists(exe)) { Log("abort: appDir에 " + UpdatePlan.ExeName + " 없음"); return 1; }
            if (!File.Exists(Path.Combine(stageDir, UpdatePlan.ExeName))) { Log("abort: stage에 " + UpdatePlan.ExeName + " 없음"); return 1; }
            if (!WaitForExit(oldPid, ExitTimeout)) { Log($"abort: pid {oldPid} 가 {ExitTimeout.TotalSeconds}초 안에 종료되지 않음"); return 1; }
            try
            {
                ApplyFiles(stageDir, appDir, Log);
                Log("apply ok");
                bool relaunched = Relaunch(exe);
                Log(relaunched ? "relaunch ok" : "relaunch FAILED");
                return relaunched ? 0 : 2;
            }
            catch (Exception e)
            {
                Log("apply FAILED (rolled back): " + e);
                Log(Relaunch(exe) ? "relaunch(old) ok" : "relaunch(old) FAILED");
                return 1;
            }
        }

        /// <summary>stage → appDir. 실패 시 가능한 한 원상 복구한 뒤 예외를 다시 던진다.</summary>
        public static void ApplyFiles(string stageDir, string appDir, Action<string> log)
        {
            log = log ?? (_ => { });
            string data = Path.Combine(appDir, UpdatePlan.DataDirName);
            string dataNew = data + UpdatePlan.DataNewSuffix;
            string dataOld = data + UpdatePlan.DataOldSuffix;
            string stageData = Path.Combine(stageDir, UpdatePlan.DataDirName);
            string backup = Path.Combine(UpdatePlan.UpdateDir(appDir), UpdatePlan.BackupDirName);

            // 이전 적용이 두 rename 사이에서 죽었으면(_Data 없음 + .old 있음) 옛 것을 먼저 제자리로
            if (!Directory.Exists(data) && Directory.Exists(dataOld)) Directory.Move(dataOld, data);
            // 이전 비정상 종료 잔재
            DeleteDir(dataNew); DeleteDir(dataOld); DeleteDir(backup);

            bool swapped = false;
            var written = new List<(string rel, bool hadBackup)>();   // 덮어쓴 상대경로 — 롤백 때 백업에서 복원(백업 없던 신규 파일은 삭제)
            try
            {
                // 1) _Data 스왑: stage → .new 복사 → 기존을 .old 로 → .new 를 정식 이름으로
                //    (이동이 아니라 복사 — stage/_Data는 지금 이 적용 프로세스(새 빌드)가 열어 둔 자기 데이터 폴더라
                //     Windows가 rename을 거부한다. 읽기는 share-read라 복사는 된다. 디스크 여유는 UpdatePlan.RequiredFreeBytes가 잡는다)
                if (Directory.Exists(stageData))
                {
                    CopyDir(stageData, dataNew);
                    if (Directory.Exists(data)) Directory.Move(data, dataOld);
                    Directory.Move(dataNew, data);
                    swapped = true;
                    log("data swapped");
                }

                // 2) 나머지 덮어쓰기(exe 마지막) — 기존 파일은 backup/ 에 보관
                var rels = new List<string>();
                foreach (var f in Directory.GetFiles(stageDir, "*", SearchOption.AllDirectories))
                    rels.Add(UpdatePlan.Normalize(f.Substring(stageDir.Length)));
                foreach (var rel in UpdatePlan.OrderForCopy(rels))
                {
                    var dst = Path.Combine(appDir, rel);
                    var src = Path.Combine(stageDir, rel);
                    bool hadBackup = File.Exists(dst);
                    if (hadBackup)
                    {
                        var b = Path.Combine(backup, rel);
                        Directory.CreateDirectory(Path.GetDirectoryName(b));
                        File.Copy(dst, b, true);
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    written.Add((rel, hadBackup));   // 복사 시도 전에 기록 — 반쯤 쓰인 파일도 롤백 대상
                    File.Copy(src, dst, true);
                }
                log($"overwrote {written.Count} files");

                // 3) 성공 정리
                DeleteDir(dataOld); DeleteDir(backup);
            }
            catch
            {
                // 롤백: 덮어쓴 파일은 백업에서 복원(백업이 없던 신규 파일은 삭제), _Data는 .old 복귀. 최선 노력 — 실패는 로그로 남긴다.
                foreach (var (rel, hadBackup) in written)
                {
                    var dst = Path.Combine(appDir, rel);
                    var b = Path.Combine(backup, rel);
                    try
                    {
                        if (hadBackup && File.Exists(b)) File.Copy(b, dst, true);
                        else if (hadBackup) log($"ROLLBACK {rel}: backup missing");
                        else if (File.Exists(dst)) File.Delete(dst);
                    }
                    catch (Exception re) { log($"ROLLBACK {rel} FAILED: {re.Message}"); }
                }
                if (swapped)
                {
                    // rename 기반 복귀 — "삭제 후 이동"은 삭제가 반쯤 실패하면 이동이 막혀 _Data가 반파된 채 남는다.
                    try
                    {
                        if (Directory.Exists(data)) Directory.Move(data, dataNew);      // 새 것을 비켜 두고
                        if (Directory.Exists(dataOld)) Directory.Move(dataOld, data);   // 옛 것을 제자리로
                    }
                    catch (Exception re) { log("ROLLBACK data swap FAILED: " + re); }
                }
                DeleteDir(dataNew); DeleteDir(backup);
                throw;
            }
        }

        /// <summary>stage → .new 복사. Move가 아니라 복사인 이유: stage/_Data는 지금 이 적용 프로세스(새 빌드)가
        /// 열어 둔 자기 데이터 폴더라 Windows가 rename을 거부한다. 읽기는 공유(share-read)라 복사는 된다.</summary>
        static void CopyDir(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (var d in Directory.GetDirectories(src, "*", SearchOption.AllDirectories))
                Directory.CreateDirectory(Path.Combine(dst, d.Substring(src.Length).TrimStart('\\', '/')));
            foreach (var f in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
                File.Copy(f, Path.Combine(dst, f.Substring(src.Length).TrimStart('\\', '/')), true);
        }

        static void DeleteDir(string dir)
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            catch { /* 잠김 등 — 호출부 흐름을 막지 않는다 */ }
        }
    }
}
```

- [ ] **Step 4: 통과 확인**

Run: `-testFilter "OpenMascotAI.Intro.Tests.UpdateApplierTests"`, N=10
Expected: `passed="12" failed="0"`.

롤백 테스트가 실패하면 흔한 원인: (a) `written.Add` 위치 — 복사 **전**에 기록해야 잠긴 파일 자리도 복원 시도한다(위 코드대로), (b) 정렬이 OrdinalIgnoreCase가 아니어서 `GameAssembly.dll`이 `CharacterPacks/`보다 먼저 써짐.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/UpdateApplier.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/UpdateApplier.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Intro/UpdateApplierTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Intro/UpdateApplierTests.cs.meta
git commit -m "feat(client): UpdateApplier — _Data 스왑 + 덮어쓰기(백업→롤백) + Run(대기·재기동 주입) (자동 업데이트 5/13)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 6: IntroFlowModel — `UpdateCheck` 단계

**Files:**
- Modify: `SRC/Intro/Model/IntroFlowModel.cs`
- Modify: `TEST/Intro/IntroFlowModelTests.cs`

- [ ] **Step 1: 테스트 수정·추가**

`TEST/Intro/IntroFlowModelTests.cs` — 기존 `Next_설정로드_다음은_서버헬스`를 아래 두 개로 **교체**하고, 나머지 신규 테스트를 `// ── 폴스루 가지` 위에 추가:
```csharp
        [Test] public void Next_설정로드_다음은_업데이트확인()
            => Assert.AreEqual(IntroStep.UpdateCheck, IntroFlowModel.Next(IntroStep.LoadSettings));

        [Test] public void Next_업데이트확인_다음은_서버헬스()
            => Assert.AreEqual(IntroStep.ServerHealth, IntroFlowModel.Next(IntroStep.UpdateCheck));
```
```csharp
        // ── 업데이트 확인 단계 (2026-08-21) ──
        [Test] public void StatusText_업데이트확인()
            => Assert.AreEqual("업데이트를 확인하고 있습니다…", IntroFlowModel.StatusText(IntroStep.UpdateCheck));

        [Test] public void FailureFor_업데이트확인_실패는_Update()
            => Assert.AreEqual(IntroFailure.Update, IntroFlowModel.FailureFor(IntroStep.UpdateCheck));

        [Test] public void FailureText_업데이트()
            => Assert.AreEqual("업데이트에 실패했습니다. 네트워크 연결을 확인해 주세요.",
                IntroFlowModel.FailureText(IntroFailure.Update));

        [Test] public void ContinueLabel_업데이트는_업데이트없이()
            => Assert.AreEqual("그래도 시작 (업데이트 없이)", IntroFlowModel.ContinueLabel(IntroFailure.Update));
```

- [ ] **Step 2: 실패 확인**

Run: `-testFilter "OpenMascotAI.Intro.Tests.IntroFlowModelTests"`, N=11
Expected: `error CS0117` (`IntroStep.UpdateCheck` 없음).

- [ ] **Step 3: 구현**

`SRC/Intro/Model/IntroFlowModel.cs` — 아래처럼 바꾼다(enum 2개, Next/StatusText/FailureFor/FailureText/ContinueLabel 각 한 줄씩):
```csharp
    /// <summary>인트로 체크 단계. 순서: LoadSettings → UpdateCheck → ServerHealth → VadEnsure → Done.
    /// UpdateCheck는 설정 뒤(토글·건너뛴 버전), 서버 앞(서버가 꺼져 있어도 업데이트는 돼야 한다).</summary>
    public enum IntroStep { LoadSettings, UpdateCheck, ServerHealth, VadEnsure, Done }

    /// <summary>멈춤을 유발하는 실패 종류. LoadSettings는 실패 경로가 없다(settings.json 동기 로드 — 손상·읽기 실패도 기본값으로 기동).
    /// Update는 '확인' 실패가 아니라 사용자가 [지금 업데이트]를 누른 뒤의 실패만이다(확인 실패는 조용히 통과).</summary>
    public enum IntroFailure { None, Server, Download, Update }
```
```csharp
        public static IntroStep Next(IntroStep step) => step switch
        {
            IntroStep.LoadSettings => IntroStep.UpdateCheck,
            IntroStep.UpdateCheck  => IntroStep.ServerHealth,
            IntroStep.ServerHealth => IntroStep.VadEnsure,
            _                      => IntroStep.Done,
        };

        public static string StatusText(IntroStep step) => step switch
        {
            IntroStep.LoadSettings => "사용자 설정을 불러오고 있습니다…",
            IntroStep.UpdateCheck  => "업데이트를 확인하고 있습니다…",
            IntroStep.ServerHealth => "서버 상태를 확인하고 있습니다…",
            IntroStep.VadEnsure    => "음성 인식에 필요한 파일을 확인하고 있습니다…",
            _                      => "시작합니다…",
        };

        public static IntroFailure FailureFor(IntroStep step) => step switch
        {
            IntroStep.UpdateCheck  => IntroFailure.Update,
            IntroStep.ServerHealth => IntroFailure.Server,
            IntroStep.VadEnsure    => IntroFailure.Download,
            _                      => IntroFailure.None,
        };

        public static string FailureText(IntroFailure failure) => failure switch
        {
            IntroFailure.Server   => "서버에 연결할 수 없습니다. 서버가 켜져 있는지 확인해 주세요.",
            IntroFailure.Download => "VAD 모델을 내려받지 못했습니다. 네트워크 연결을 확인해 주세요.",
            IntroFailure.Update   => "업데이트에 실패했습니다. 네트워크 연결을 확인해 주세요.",
            _                     => "",
        };

        public static string ContinueLabel(IntroFailure failure) => failure switch
        {
            IntroFailure.Download => "그래도 시작 (음성 인식 꺼짐)",
            IntroFailure.Update   => "그래도 시작 (업데이트 없이)",
            _                     => "그래도 시작",
        };
```

- [ ] **Step 4: 통과 확인**

Run: `-testFilter "OpenMascotAI.Intro.Tests.IntroFlowModelTests"`, N=12
Expected: `failed="0"`. (이 시점에 `IntroFlowController`의 `switch`는 `UpdateCheck` case가 없어도 컴파일된다 — default 없이 `success=false`로 떨어지지만 Task 10에서 채운다.)

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/IntroFlowModel.cs OpenMascotAI_Client/Assets/Tests/EditMode/Intro/IntroFlowModelTests.cs
git commit -m "feat(client): IntroFlowModel — UpdateCheck 단계·Update 실패 종류·문구 (자동 업데이트 6/13)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 7: AppSettings `update` 섹션

**Files:**
- Modify: `SRC/Settings/AppSettings.cs`
- Modify: `TEST/Settings/AppSettingsTests.cs`

- [ ] **Step 1: 테스트 추가**

`TEST/Settings/AppSettingsTests.cs` 클래스 안에 추가:
```csharp
        [Test]
        public void Update_Defaults_CheckOn_NothingSkipped_NoOverride()
        {
            var s = new AppSettings();
            Assert.IsTrue(s.update.checkOnStartup);
            Assert.AreEqual("", s.update.skippedVersion);
            Assert.AreEqual("", s.update.feedUrlOverride);
        }

        [Test]
        public void Update_MissingInOldJson_FallsBackToDefaults()
        {
            // 기존 사용자의 settings.json에는 update 섹션이 없다 — 기본값으로 채워져야 한다(마이그레이션 불필요).
            var s = JsonUtility.FromJson<AppSettings>("{\"version\":3,\"misc\":{\"debug\":true}}");
            Assert.IsTrue(s.misc.debug);
            Assert.IsNotNull(s.update);
            Assert.IsTrue(s.update.checkOnStartup);
            Assert.AreEqual("", s.update.skippedVersion);
        }

        [Test]
        public void Update_RoundTripsThroughJson()
        {
            var s = new AppSettings();
            s.update.checkOnStartup = false; s.update.skippedVersion = "v1.2.6"; s.update.feedUrlOverride = "file:///C:/t/latest.json";
            var back = JsonUtility.FromJson<AppSettings>(JsonUtility.ToJson(s));
            Assert.IsFalse(back.update.checkOnStartup);
            Assert.AreEqual("v1.2.6", back.update.skippedVersion);
            Assert.AreEqual("file:///C:/t/latest.json", back.update.feedUrlOverride);
        }
```

- [ ] **Step 2: 실패 확인**

Run: `-testFilter "OpenMascotAI.Settings.Tests.AppSettingsTests"`, N=13
Expected: `error CS1061` (`update` 없음).

- [ ] **Step 3: 구현**

`SRC/Settings/AppSettings.cs` — `MiscSettings` 클래스 바로 뒤에 추가:
```csharp
    [Serializable]
    public class UpdateSettings
    {
        /// <summary>인트로에서 GitHub Release 최신 버전 확인(설정창 UI 토글은 후속 — settings.json 편집으로만 끈다).</summary>
        public bool checkOnStartup = true;
        /// <summary>[나중에]를 누른 태그(예 "v1.2.6") — 같은 버전은 다시 묻지 않는다. 더 새 버전이 나오면 다시 묻는다.</summary>
        public string skippedVersion = "";
        /// <summary>개발용: latest API URL 대체(file:///… 로컬 JSON·프리릴리스 URL 등). 비면 정식 URL.</summary>
        public string feedUrlOverride = "";
    }
```
`AppSettings` 클래스의 `public CharactersSettings characters = new CharactersSettings();` 다음 줄에:
```csharp
        public UpdateSettings update = new UpdateSettings();
```

- [ ] **Step 4: 통과 확인**

Run: `-testFilter "OpenMascotAI.Settings.Tests.AppSettingsTests"`, N=14
Expected: `failed="0"`.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/AppSettingsTests.cs
git commit -m "feat(client): settings.update — checkOnStartup·skippedVersion·feedUrlOverride (자동 업데이트 7/13)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 8: FileDownloadService(검증 생략·SHA-256) + AppRelauncher(인자)

**Files:**
- Modify: `SRC/Server/FileDownloadService.cs`
- Modify: `SRC/Windows/AppRelauncher.cs`

순수 로직이 아니라 단위 테스트 없음 — 컴파일로 확인(호출부는 Task 9).

- [ ] **Step 1: FileDownloadService — `expectedSha1`이 비면 검증 생략, `ComputeSha256` 추가**

`Download(...)` 요약 주석을 아래로 교체:
```csharp
        /// <summary>url을 fullPath로 내려받고 SHA1을 검증한다. 실패 시 파일은 삭제된다.
        /// expectedSha1이 null/빈 문자열이면 해시 검증을 생략한다 — 호출부가 다른 해시(예: 릴리스 zip의 SHA-256 사이드카)로 검증할 때.
        /// onProgress: (진행률 0~1, 경과 초). 5xx는 백오프로 최대 2회 재시도.</summary>
```
검증 블록을 아래로 교체(기존 `string actual = ComputeSha1(fullPath);` … `else { … SHA1 불일치 … }` 전체):
```csharp
                if (string.IsNullOrEmpty(expectedSha1))
                {
                    onProgress?.Invoke(1f, Time.time - startTime);
                    Finish(handle, true, null);   // 검증 생략 — 호출부 책임
                    yield break;
                }

                string actual = ComputeSha1(fullPath);
                if (DownloadMath.Sha1Matches(actual, expectedSha1))
                {
                    onProgress?.Invoke(1f, Time.time - startTime);
                    Finish(handle, true, null);
                }
                else
                {
                    SafeDeleteFile(fullPath);
                    Finish(handle, false, $"SHA1 불일치 (예상 {expectedSha1}, 실제 {actual})");
                }
```
`ComputeSha1` 메서드 바로 뒤에 추가:
```csharp
        /// <summary>파일 SHA-256 소문자 hex. 실패 시 null. (릴리스 zip 사이드카 검증용)</summary>
        public static string ComputeSha256(string path)
        {
            try
            {
                using var sha = SHA256.Create();
                using var stream = File.OpenRead(path);
                var hash = sha.ComputeHash(stream);
                var sb = new StringBuilder();
                foreach (var b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
            catch (Exception e)
            {
                if (S.Current.misc.debug) Debug.LogError($"SHA-256 계산 실패: {path}\n{e}");
                return null;
            }
        }
```
(`using System.Security.Cryptography;`는 이미 있다 — SHA1이 쓰인다.)

- [ ] **Step 2: AppRelauncher — 인자 오버로드**

`Relaunch(string exePath)`를 아래 두 메서드로 교체:
```csharp
        /// <summary>새 인스턴스를 띄웠으면 true. 실패하면 현 프로세스를 종료해선 안 된다.</summary>
        public static bool Relaunch(string exePath) => Relaunch(exePath, null);

        /// <summary>인자와 함께 기동 — 업데이트 적용 모드(`--apply-update …`)가 쓴다.</summary>
        public static bool Relaunch(string exePath, string arguments)
        {
            if (string.IsNullOrWhiteSpace(exePath))
            {
                Debug.LogError("[Relaunch] 실행 파일 경로가 비어 있다");
                return false;
            }
            if (!File.Exists(exePath))
            {
                Debug.LogError("[Relaunch] 실행 파일을 찾을 수 없다: " + exePath);
                return false;
            }
            return TryManaged(exePath, arguments) || TryShellExecute(exePath, arguments);
        }
```
`TryManaged(string exePath)` → `TryManaged(string exePath, string arguments)`, `ProcessStartInfo` 초기화에 `Arguments = arguments ?? string.Empty,` 추가(`UseShellExecute = false,` 다음 줄).
`TryShellExecute(string exePath)` → `TryShellExecute(string exePath, string arguments)`, `ShellExecute(IntPtr.Zero, "open", exePath, null, dir, ShowNormal)`의 4번째 인자 `null` → `arguments`.

- [ ] **Step 3: DownloadMath.FallbackUrl — http(s)가 아니면 그대로 (테스트 먼저)**

로컬 E2E(Task 13)는 `file:///` URL을 쓴다. 리다이렉트 미해석 폴백이 `?download=1`을 덧붙이면 파일 경로가 깨진다.

`TEST/Intro/DownloadMathTests.cs`의 `FallbackUrl_쿼리있으면_앰퍼샌드로_붙인다` 뒤에 추가:
```csharp
        [Test] public void FallbackUrl_http가_아니면_그대로()
            => Assert.AreEqual("file:///C:/t/a.zip", DownloadMath.FallbackUrl("file:///C:/t/a.zip"));
```
Run: `-testFilter "OpenMascotAI.Intro.Tests.DownloadMathTests"`, N=15 → Expected: 그 테스트 1건 `Failed`.

`SRC/Intro/Model/DownloadMath.cs`의 `FallbackUrl`을 교체:
```csharp
        /// <summary>리다이렉트 미해석 시 최종 URL 폴백 (구 ResolveFinalUrl 규칙). http(s)가 아니면(file:// 등) 그대로.</summary>
        public static string FallbackUrl(string url)
        {
            if (url == null || !url.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return url;
            return url.Contains("?") ? url + "&download=1" : url + "?download=1";
        }
```
Run: `-testFilter "OpenMascotAI.Intro.Tests.DownloadMathTests"`, N=16 → Expected: `failed="0"`.

- [ ] **Step 4: 컴파일 확인**

Run: `-testFilter "OpenMascotAI.Intro.Tests.SemVerTests"`, N=17 (아무 필터나 — 컴파일만 본다)
Expected: `error CS` 0건, `failed="0"`.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/FileDownloadService.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/AppRelauncher.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/DownloadMath.cs OpenMascotAI_Client/Assets/Tests/EditMode/Intro/DownloadMathTests.cs
git commit -m "feat(client): FileDownloadService 해시 검증 생략 옵션·SHA-256, AppRelauncher 인자 오버로드, FallbackUrl은 http만 (자동 업데이트 8/13)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 9: UpdateChecker(코루틴) + IntroView `ShowPrompt`/`SetStatus`

**Files:**
- Create: `SRC/Intro/UpdateChecker.cs` (Assembly-CSharp — `Intro/Model/` 밖)
- Modify: `SRC/Intro/IntroView.cs`

- [ ] **Step 1: IntroView 추가**

`ShowFailure(...)` 메서드 안, `continueButtonLabel.text = continueLabel;` 앞에 한 줄:
```csharp
            SetRetryLabel(DefaultRetryLabel);
```
`ShowFailure` 메서드 뒤에 추가:
```csharp
        /// <summary>두 버튼 질문 — primary(재시도 버튼 자리)·secondary(계속 버튼 자리). 바는 중립(비어 있음).</summary>
        public void ShowPrompt(string message, string primaryLabel, string secondaryLabel)
        {
            StopIndeterminate();
            SetFill(0f);
            barFillImage.color = UiTheme.Accent;
            statusText.text = message;
            statusText.color = UiTheme.TextPrimary;
            SetDownloadMetaVisible(false);
            SetRetryLabel(primaryLabel);
            continueButtonLabel.text = secondaryLabel;
            buttonRow.SetActive(true);
        }

        /// <summary>상태 문구만 갱신(바·버튼 유지) — 다운로드 뒤 검증·압축 해제 단계용.</summary>
        public void SetStatus(string status)
        {
            statusText.text = status;
        }

        private const string DefaultRetryLabel = "재시도";

        /// <summary>재시도 버튼 라벨 — 베이크가 라벨 참조를 따로 결선하지 않아(IntroSceneBaker: continueButtonLabel만) 자식 TMP를 찾는다.</summary>
        private void SetRetryLabel(string label)
        {
            var t = retryButton != null ? retryButton.GetComponentInChildren<TMP_Text>(true) : null;
            if (t != null) t.text = label;
        }
```

- [ ] **Step 2: UpdateChecker 작성**

`SRC/Intro/UpdateChecker.cs`:
```csharp
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using OpenMascotAI.Server;
using OpenMascotAI.Windows;
using UnityEngine;
using UnityEngine.Networking;
using Debug = UnityEngine.Debug;
using S = OpenMascotAI.Settings.SettingsService;

namespace OpenMascotAI.Intro
{
    /// <summary>업데이트 확인·다운로드·스테이징·적용기 기동·잔재 정리 — 인트로 코루틴이 쓰는 정적 서비스(FileDownloadService와 같은 꼴).
    /// 판정·문구는 UpdateFlowModel, 경로 규약은 UpdatePlan, 실제 교체는 UpdateApplier(새 빌드의 별 프로세스).</summary>
    public static class UpdateChecker
    {
        public const string Owner = "MelissaJSM";
        public const string Repo = "OpenMascotAI";
        const int ApiTimeoutSec = 5;
        const int ShaTimeoutSec = 15;

        /// <summary>exe가 있는 폴더(= 포터블 루트). Application.dataPath = &lt;앱&gt;/OpenMascotAI_Data.</summary>
        public static string AppDir => Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath;
        public static int CurrentPid => Process.GetCurrentProcess().Id;

        public static string ApiUrl(string overrideUrl) =>
            string.IsNullOrWhiteSpace(overrideUrl) ? ReleaseFeed.LatestApiUrl(Owner, Repo) : overrideUrl.Trim();

        /// <summary>latest 릴리스 1회 조회. 실패는 (null, 이유) — 호출부는 조용히 통과한다.</summary>
        public static IEnumerator FetchLatest(string apiUrl, Action<ReleaseInfo, string> done)
        {
            using var req = UnityWebRequest.Get(apiUrl);
            req.timeout = ApiTimeoutSec;
            req.SetRequestHeader("Accept", "application/vnd.github+json");
            req.SetRequestHeader("User-Agent", "OpenMascotAI/" + Application.version);
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) { done(null, $"API 실패: {req.responseCode} {req.error}"); yield break; }
            if (!ReleaseFeed.TryParse(req.downloadHandler.text, out var info, out var err)) { done(null, "응답 해석 실패: " + err); yield break; }
            done(info, null);
        }

        /// <summary>zip 내려받기 → (sha256 사이드카 검증) → stage 압축 해제 → stage exe 확인. done(성공, 오류).
        /// onStatus: 다운로드 뒤 단계 문구(검증/준비).</summary>
        public static IEnumerator DownloadAndStage(ReleaseInfo info, string appDir,
            Action<float, float> onProgress, Action<string> onStatus, Action<bool, string> done)
        {
            string updateDir = UpdatePlan.UpdateDir(appDir);
            string zipPath = UpdatePlan.ZipPath(appDir);
            string stageDir = UpdatePlan.StageDir(appDir);

            string prepErr = null;
            try
            {
                if (Directory.Exists(updateDir)) Directory.Delete(updateDir, true);
                Directory.CreateDirectory(updateDir);
            }
            catch (Exception e) { prepErr = "작업 폴더 준비 실패: " + e.Message; }
            if (prepErr != null) { done(false, prepErr); yield break; }

            // 디스크 여유 (확인 자체가 실패하면 경고만 하고 진행)
            string spaceErr = null;
            try
            {
                var drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(appDir)));
                long need = UpdatePlan.RequiredFreeBytes(info.ZipSize);
                if (info.ZipSize > 0 && drive.AvailableFreeSpace < need)
                    spaceErr = $"디스크 여유 부족 (필요 {need / 1048576}MB, 남음 {drive.AvailableFreeSpace / 1048576}MB)";
            }
            catch (Exception e) { if (S.Current.misc.debug) Debug.LogWarning("[Update] 디스크 여유 확인 실패 — 계속: " + e.Message); }
            if (spaceErr != null) { done(false, spaceErr); yield break; }

            // zip — SHA1 검증 없음(null): 아래 sha256 사이드카로 대신한다
            var handle = new FileDownloadService.Handle();
            yield return FileDownloadService.Download(info.ZipUrl, zipPath, null, null, onProgress, handle);
            if (!handle.Success) { done(false, handle.Error); yield break; }

            // sha256 사이드카(있을 때만)
            if (!string.IsNullOrEmpty(info.Sha256Url))
            {
                onStatus?.Invoke(UpdateFlowModel.VerifyingStatus);
                string expected = null;
                using (var req = UnityWebRequest.Get(info.Sha256Url))
                {
                    req.timeout = ShaTimeoutSec;
                    req.redirectLimit = 16;
                    req.SetRequestHeader("User-Agent", "OpenMascotAI/" + Application.version);
                    yield return req.SendWebRequest();
                    if (req.result == UnityWebRequest.Result.Success) expected = FirstToken(req.downloadHandler.text);
                }
                if (string.IsNullOrEmpty(expected)) { done(false, "sha256 파일을 내려받지 못함"); yield break; }
                yield return null;   // 문구가 그려진 뒤 동기 해시
                string actual = FileDownloadService.ComputeSha256(zipPath);
                if (!DownloadMath.Sha1Matches(actual, expected))   // 대소문자 무시 동등 비교 — 해시 종류와 무관
                { done(false, $"SHA-256 불일치 (예상 {expected}, 실제 {actual})"); yield break; }
            }

            // 압축 해제(경로 탈출 방어) → stage 루트에 exe가 있어야 한다
            onStatus?.Invoke(UpdateFlowModel.ExtractingStatus);
            yield return null;
            string extractErr = null;
            try { ExtractSafely(zipPath, stageDir); }
            catch (Exception e) { extractErr = "압축 해제 실패: " + e.Message; }
            if (extractErr != null) { done(false, extractErr); yield break; }
            if (!File.Exists(Path.Combine(stageDir, UpdatePlan.ExeName)))
            { done(false, "zip 루트에 " + UpdatePlan.ExeName + " 가 없음"); yield break; }

            FileDownloadService.SafeDeleteFile(zipPath);
            done(true, null);
        }

        /// <summary>stage 안의 새 exe를 적용 모드로 기동. true면 호출부가 현 프로세스를 종료한다.</summary>
        public static bool LaunchApplier(string appDir, int pid)
        {
            string stageExe = Path.Combine(UpdatePlan.StageDir(appDir), UpdatePlan.ExeName);
            return AppRelauncher.Relaunch(stageExe, UpdateFlowModel.BuildApplyArguments(appDir, pid));
        }

        /// <summary>정상 부팅 시 `_update/` 잔재 정리 — apply.log 는 앱 폴더의 update-last.log 로 한 장 보존.
        /// stage exe가 아직 종료 중이라 잠겨 있으면 다음 부팅에 다시 시도한다.</summary>
        public static void CleanupLeftovers(string appDir)
        {
            string updateDir = UpdatePlan.UpdateDir(appDir);
            if (!Directory.Exists(updateDir)) return;
            try
            {
                string log = UpdatePlan.ApplyLogPath(appDir);
                if (File.Exists(log)) File.Copy(log, Path.Combine(appDir, UpdatePlan.LastLogName), true);
                Directory.Delete(updateDir, true);
            }
            catch (Exception e)
            {
                if (S.Current.misc.debug) Debug.LogWarning("[Update] 잔재 정리 보류(다음 부팅에 재시도): " + e.Message);
            }
        }

        static void ExtractSafely(string zipPath, string stageDir)
        {
            Directory.CreateDirectory(stageDir);
            string root = Path.GetFullPath(stageDir + Path.DirectorySeparatorChar);
            using var zip = ZipFile.OpenRead(zipPath);
            foreach (var entry in zip.Entries)
            {
                if (!UpdatePlan.IsSafeZipEntry(entry.FullName)) throw new IOException("안전하지 않은 zip 경로: " + entry.FullName);
                string dst = Path.GetFullPath(Path.Combine(stageDir, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
                if (!dst.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new IOException("zip 경로 탈출: " + entry.FullName);
                if (entry.FullName.EndsWith("/")) { Directory.CreateDirectory(dst); continue; }   // 디렉터리 엔트리
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                entry.ExtractToFile(dst, true);
            }
        }

        /// <summary>"&lt;hex&gt;  &lt;파일명&gt;"(sha256sum 형식) 또는 hex 한 줄 → 소문자 hex.</summary>
        static string FirstToken(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            var parts = text.Trim().Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            return parts.Length > 0 ? parts[0].ToLowerInvariant() : null;
        }
    }
}
```

- [ ] **Step 3: 컴파일 확인**

Run: `-testFilter "OpenMascotAI.Intro.Tests.UpdatePlanTests"`, N=16
Expected: `error CS` 0건.
`System.IO.Compression.ZipFile`이 해석되지 않으면(`CS0103 ZipFile` 또는 `CS0234 Compression`): `CLIENT/Assets/csc.rsp`에 `-r:System.IO.Compression.FileSystem.dll` 한 줄을 추가하고 다시 컴파일한다(.NET Standard 2.1 프로필에선 보통 불필요).

- [ ] **Step 4: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/UpdateChecker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/UpdateChecker.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroView.cs
git commit -m "feat(client): UpdateChecker — latest 조회·zip 다운로드·sha256·안전 압축 해제·적용기 기동·잔재 정리; IntroView ShowPrompt/SetStatus (자동 업데이트 9/13)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 10: IntroFlowController — `UpdateCheck` 단계 실행

**Files:**
- Modify: `SRC/Intro/IntroFlowController.cs`

- [ ] **Step 1: 단계 분기 추가**

`Run()`의 `switch (step)`에 `LoadSettings` case 다음으로:
```csharp
                    case IntroStep.UpdateCheck:
                        yield return RunUpdateCheck(ok => success = ok);
                        break;
```
클래스 요약 주석의 흐름 설명을 `페이드인 → 설정 로드 → 업데이트 확인(새 버전이면 묻고, 동의 시 내려받아 적용 모드로 재기동) → 서버 /health 1회 → VAD 확보 …`로 갱신.

- [ ] **Step 2: RunUpdateCheck 메서드 추가** (`CheckServerHealth` 앞에)

```csharp
        /// <summary>업데이트 확인(스펙 §2). 확인 실패·오프라인·최신·건너뛴 버전 → 조용히 통과.
        /// 새 버전이면 [지금 업데이트]/[나중에] — 나중에는 그 태그를 기억해 다시 묻지 않는다.
        /// 지금 업데이트 뒤의 실패만 onDone(false) → 일반 실패 화면([재시도]=이 단계 재실행, [그래도 시작]=업데이트 없이 부팅).
        /// 성공하면 적용 모드 프로세스를 띄우고 현 프로세스를 종료한다(이 코루틴은 돌아오지 않는다).</summary>
        private IEnumerator RunUpdateCheck(System.Action<bool> onDone)
        {
            string appDir = UpdateChecker.AppDir;
            UpdateChecker.CleanupLeftovers(appDir);   // 직전 업데이트의 _update/ 잔재 (apply.log → update-last.log)

            var u = S.Current.update;
            if (!u.checkOnStartup) { onDone(true); yield break; }
            // 에디터: 프로젝트 루트가 '앱 폴더'가 되므로 override를 일부러 준 경우에만 흐름을 태운다(적용 단계는 아래서 차단).
            if (Application.isEditor && string.IsNullOrWhiteSpace(u.feedUrlOverride)) { onDone(true); yield break; }

            ReleaseInfo info = null; string err = null;
            yield return UpdateChecker.FetchLatest(UpdateChecker.ApiUrl(u.feedUrlOverride), (i, e) => { info = i; err = e; });
            if (info == null)
            {
                if (S.Current.misc.debug) Debug.Log("[Intro] 업데이트 확인 건너뜀: " + err);
                onDone(true); yield break;
            }
            if (!UpdateFlowModel.ShouldAsk(true, Application.version, info.Tag, u.skippedVersion)) { onDone(true); yield break; }

            view.ShowPrompt(UpdateFlowModel.PromptText(Application.version, info.Tag),
                UpdateFlowModel.UpdateNowLabel, UpdateFlowModel.LaterLabel);
            _decision = Decision.None;
            yield return new WaitUntil(() => _decision != Decision.None);
            if (_decision == Decision.Continue)   // 나중에
            {
                u.skippedVersion = info.Tag;
                S.Save();
                onDone(true); yield break;
            }

            // 지금 업데이트
            view.ShowDownload(UpdateFlowModel.DownloadLabel, UpdateFlowModel.DownloadingStatus(info.Tag));
            bool staged = false; string stageErr = null;
            yield return UpdateChecker.DownloadAndStage(info, appDir,
                onProgress: (p, elapsed) => view.SetDownloadProgress(p,
                    DownloadMath.ProgressMeta(p, DownloadMath.EstimateRemainingSeconds(p, elapsed))),
                onStatus: view.SetStatus,
                done: (ok, e) => { staged = ok; stageErr = e; });
            if (!staged)
            {
                Debug.LogWarning("[Intro] 업데이트 실패: " + stageErr);
                onDone(false); yield break;
            }
            if (Application.isEditor)
            {
                Debug.Log("[Intro] 에디터 — 적용 단계 생략(스테이징까지만): " + UpdatePlan.StageDir(appDir));
                onDone(true); yield break;
            }
            if (!UpdateChecker.LaunchApplier(appDir, UpdateChecker.CurrentPid))
            {
                Debug.LogWarning("[Intro] 적용기 기동 실패");
                onDone(false); yield break;
            }

            view.ShowLoading(UpdateFlowModel.RestartingStatus);
            Application.Quit();
            yield return new WaitForSeconds(10f);   // Quit은 프레임 끝에 처리 — 그동안 다음 단계로 넘어가지 않게 붙잡는다
            onDone(false);
        }
```

- [ ] **Step 3: 컴파일 확인 + 인트로 테스트**

Run: `-testFilter "OpenMascotAI.Intro.Tests"`, N=17
Expected: `error CS` 0건, `failed="0"`.

- [ ] **Step 4: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/IntroFlowController.cs
git commit -m "feat(client): 인트로 UpdateCheck 단계 — 확인·프롬프트·다운로드·적용기 기동·잔재 정리 (자동 업데이트 10/13)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 11: UpdateApplyBootstrap (적용 모드 진입점)

**Files:**
- Create: `SRC/Windows/UpdateApplyBootstrap.cs`

- [ ] **Step 1: 작성**

```csharp
using System;
using System.Diagnostics;
using System.IO;
using OpenMascotAI.Intro;
using UnityEngine;

namespace OpenMascotAI.Windows
{
    /// <summary>적용 모드 진입점 — `-batchmode -nographics --apply-update &lt;appDir&gt; &lt;pid&gt;` 로 기동된 새 빌드
    /// (= &lt;appDir&gt;/_update/stage/ 안의 exe)가 씬이 돌기 전에 파일 교체를 끝내고 프로세스를 끝낸다.
    /// 정상 기동에선 인자가 없어 아무 일도 하지 않는다. 로그는 &lt;appDir&gt;/_update/apply.log
    /// (배치모드라 Unity 로그가 보이지 않는다; 정상 부팅의 CleanupLeftovers가 update-last.log로 보존).</summary>
    public static class UpdateApplyBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
#if !UNITY_EDITOR
            var args = Environment.GetCommandLineArgs();
            if (!UpdateFlowModel.HasApplyFlag(args)) return;   // 정상 부팅

            string stageDir = Directory.GetParent(Application.dataPath)?.FullName;   // 이 exe의 폴더 = stage
            if (!UpdateFlowModel.TryParseApplyArgs(args, out var appDir, out var pid))
            {
                // 플래그는 있는데 인자가 깨짐(리뷰: 드라이브 루트 설치의 끝 백슬래시 등) — 절대 일반 부팅으로 흘러가면 안 된다.
                // 그대로 두면 stage의 새 exe가 창 없는 유령 프로세스로 남고 구 앱은 이미 종료돼 있다.
                try { File.AppendAllText(Path.Combine(stageDir ?? ".", "apply-args-error.log"), string.Join(" | ", args) + "\n"); } catch { /* ignored */ }
                Environment.Exit(1);
                return;
            }
            string logPath = UpdatePlan.ApplyLogPath(appDir);
            int code = 1;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(logPath));
                var applier = new UpdateApplier
                {
                    Log = line => { try { File.AppendAllText(logPath, $"[{DateTime.Now:HH:mm:ss}] {line}\n"); } catch { /* ignored */ } },
                    WaitForExit = WaitForProcessExit,
                    Relaunch = exe => AppRelauncher.Relaunch(exe),
                };
                code = applier.Run(stageDir, appDir, pid);
            }
            catch (Exception e)
            {
                try { File.AppendAllText(logPath, "bootstrap exception: " + e + "\n"); } catch { /* ignored */ }
            }
            // 씬·설정 로드 전에 끝낸다 — Application.Quit은 프레임 끝이라 그 사이 씬 Awake가 _update/ 안에 뭔가 쓸 수 있다.
            Environment.Exit(code);
#endif
        }

        static bool WaitForProcessExit(int pid, TimeSpan timeout)
        {
            try
            {
                using var p = Process.GetProcessById(pid);
                return p.WaitForExit((int)timeout.TotalMilliseconds);
            }
            catch (ArgumentException) { return true; }   // 이미 없는 프로세스
            catch (Exception) { return false; }
        }
    }
}
```

- [ ] **Step 2: 컴파일 확인**

Run: `-testFilter "OpenMascotAI.Intro.Tests.SemVerTests"`, N=18
Expected: `error CS` 0건. (에디터에선 본문이 `#if !UNITY_EDITOR`로 빠져 `WaitForProcessExit` 미사용 경고만 날 수 있다 — 경고는 허용.)

- [ ] **Step 3: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/UpdateApplyBootstrap.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/UpdateApplyBootstrap.cs.meta
git commit -m "feat(client): UpdateApplyBootstrap — --apply-update 진입점(씬 전 동기 적용·apply.log·Exit) (자동 업데이트 11/13)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 12: `scripts/package-release.ps1` (zip + sha256)

**Files:**
- Create: `scripts/package-release.ps1` (리포 루트 `C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\scripts\`)

- [ ] **Step 1: 작성**

```powershell
<#
.SYNOPSIS
  Builds/ 포터블 빌드 → GitHub Release 첨부용 zip + .sha256 (스펙 2026-08-21 §1).
.DESCRIPTION
  zip 루트에 OpenMascotAI.exe 가 오도록 빌드 폴더를 그대로 담되, dev 전용 폴더·옛 산출물·
  사용자 데이터·업데이트 작업 폴더·로그는 뺀다. 엔트리 이름은 UTF-8(한글 캐릭터 파일명 보존).
.EXAMPLE
  .\scripts\package-release.ps1                     # 버전 = ProjectSettings.asset 의 bundleVersion
  .\scripts\package-release.ps1 -Version 1.2.6      # 버전 지정
#>
param(
  [string]$BuildDir = (Join-Path $PSScriptRoot "..\OpenMascotAI_Client\Builds"),
  [string]$OutDir   = (Join-Path $PSScriptRoot "..\dist"),
  [string]$Version  = ""
)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression.FileSystem

if (-not $Version) {
  $ps = Join-Path $PSScriptRoot "..\OpenMascotAI_Client\ProjectSettings\ProjectSettings.asset"
  $m = Select-String -Path $ps -Pattern '^\s*bundleVersion:\s*(\S+)' | Select-Object -First 1
  if (-not $m) { throw "bundleVersion을 찾지 못함: $ps" }
  $Version = $m.Matches[0].Groups[1].Value
}
$Version  = $Version.TrimStart('v','V')
$BuildDir = (Resolve-Path $BuildDir).Path
if (-not (Test-Path (Join-Path $BuildDir "OpenMascotAI.exe"))) { throw "OpenMascotAI.exe 없음: $BuildDir" }

# 제외 — 이름 기준(robocopy /XD /XF). dev 전용·옛 산출물·사용자 데이터·업데이트 작업 폴더·로그.
$excludeDirs  = @('*_BackUpThisFolder_ButDontShipItWithYourGame','*_BurstDebugInformation_DoNotShip','LuciaProject*','Characters','_update','Captures','dist')
$excludeFiles = @('LuciaProject*','settings.json','*.log')

New-Item -ItemType Directory -Force $OutDir | Out-Null
$OutDir  = (Resolve-Path $OutDir).Path
$zipName = "OpenMascotAI-v$Version-win64.zip"
$zipPath = Join-Path $OutDir $zipName
$staging = Join-Path $env:TEMP ("om-release-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory $staging | Out-Null
try {
  # 1) 필터 복사 (빈 폴더 포함). robocopy 종료 코드 8 이상만 실패.
  & robocopy $BuildDir $staging /E /NFL /NDL /NJH /NJS /NP /XD @excludeDirs /XF @excludeFiles | Out-Null
  if ($LASTEXITCODE -ge 8) { throw "robocopy 실패 (코드 $LASTEXITCODE)" }
  if (-not (Test-Path (Join-Path $staging "OpenMascotAI.exe"))) { throw "스테이징에 exe가 없음 — 제외 규칙 확인" }

  # 2) zip — exe가 zip 루트. UTF-8 엔트리명.
  if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
  [System.IO.Compression.ZipFile]::CreateFromDirectory($staging, $zipPath,
      [System.IO.Compression.CompressionLevel]::Optimal, $false, [System.Text.Encoding]::UTF8)

  # 3) sha256 — sha256sum 형식 "<hex>  <파일명>" (클라이언트는 첫 토큰만 읽는다)
  $hash = (Get-FileHash $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
  [System.IO.File]::WriteAllText("$zipPath.sha256", "$hash  $zipName`n", (New-Object System.Text.UTF8Encoding($false)))
}
finally {
  Remove-Item $staging -Recurse -Force -ErrorAction SilentlyContinue
}
$size = [math]::Round((Get-Item $zipPath).Length / 1MB)
Write-Host "OK  $zipPath  (${size}MB)"
Write-Host "    $zipPath.sha256  $hash"
Write-Host "다음: GitHub Release 'v$Version' 을 만들고 두 파일을 첨부한다 (테스트는 프리릴리스로 — latest 에 안 잡힌다)."
```

- [ ] **Step 2: 실행해 산출물 검증**

```powershell
cd C:\Users\USERNAME\Documents\GitHub\OpenMascotAI
.\scripts\package-release.ps1 -Version 0.0.0-test
# 검증: zip 루트에 exe, 제외 대상 없음, sha256 일치
Add-Type -AssemblyName System.IO.Compression.FileSystem
$z = [System.IO.Compression.ZipFile]::OpenRead("dist\OpenMascotAI-v0.0.0-test-win64.zip")
$names = $z.Entries | % FullName; $z.Dispose()
$names -contains "OpenMascotAI.exe"                                   # True
($names | ? { $_ -like "*BackUpThisFolder*" -or $_ -like "LuciaProject*" -or $_ -like "Characters/*" -or $_ -eq "settings.json" }).Count   # 0
($names | ? { $_ -like "OpenMascotAI_Data/*" }).Count -gt 0           # True
($names | ? { $_ -like "CharacterPacks/Lucia/*" }).Count -gt 0        # True (한글 파일명 포함)
(Get-FileHash "dist\OpenMascotAI-v0.0.0-test-win64.zip" -Algorithm SHA256).Hash.ToLower() -eq (Get-Content "dist\OpenMascotAI-v0.0.0-test-win64.zip.sha256").Split(' ')[0]   # True
```
Expected: 위 주석대로. 끝나면 `Remove-Item dist -Recurse -Force`(산출물은 커밋하지 않는다).

- [ ] **Step 3: `.gitignore`에 dist 추가 + 커밋**

리포 루트 `.gitignore` 끝에:
```
# 릴리스 패키징 산출물 (scripts/package-release.ps1)
/dist/
```
```bash
git add scripts/package-release.ps1 .gitignore
git commit -m "chore: package-release.ps1 — Builds/ → Release용 win64 zip + sha256 (자동 업데이트 12/13)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 13: 전체 테스트 + 수동 E2E(로컬 피드) + 스펙 갱신

**Files:**
- Modify: `CLIENT/docs/superpowers/specs/2026-08-21-github-release-auto-update-design.md` (E2E 결과·발견 사항 추기)

- [ ] **Step 1: 전체 EditMode 실행**

Run: `-testFilter` 없이, N=19
Expected: 기존 695 + 신규(약 60) 전부 통과, 실패는 기존과 동일한 `Microsoft.ML.OnnxRuntime.Unity.Tests.OrtUnityEnvTest.GetOrtLibPathExists` 1건뿐. 다른 실패가 있으면 그 Task로 돌아가 고친다.

- [ ] **Step 2: 빌드 2개 준비 (수동)**

1. `ProjectSettings.asset`의 `bundleVersion`은 그대로(1.2.5) 두고 Unity에서 Windows 빌드 → `Builds/`. 이것이 "구 앱". 이 폴더를 `C:\om-e2e\app\`로 복사한다(실험용 — 원본 `Builds/`는 건드리지 않는다).
2. `bundleVersion`을 `1.2.6`으로 바꿔 한 번 더 빌드 → `.\scripts\package-release.ps1 -Version 1.2.6` → `dist\OpenMascotAI-v1.2.6-win64.zip(.sha256)`. 빌드 후 `bundleVersion`은 1.2.5로 되돌린다(커밋하지 않는다).
3. 로컬 피드 `C:\om-e2e\latest.json` (경로 구분자 `/`, `file:///` URL):
```json
{ "tag_name": "v1.2.6",
  "assets": [
    { "name": "OpenMascotAI-v1.2.6-win64.zip", "size": 300000000,
      "browser_download_url": "file:///C:/om-e2e/dist/OpenMascotAI-v1.2.6-win64.zip" },
    { "name": "OpenMascotAI-v1.2.6-win64.zip.sha256", "size": 100,
      "browser_download_url": "file:///C:/om-e2e/dist/OpenMascotAI-v1.2.6-win64.zip.sha256" } ] }
```
   `dist\` 두 파일을 `C:\om-e2e\dist\`로 옮긴다.
4. `C:\om-e2e\app\OpenMascotAI.exe`를 한 번 실행해 `settings.json`이 생기게 한 뒤 종료하고, `settings.json`의 `"update"` 섹션에 `"feedUrlOverride": "file:///C:/om-e2e/latest.json"`을 넣는다. `Characters\Lucia\lucia.character.json`에 표시 이름을 고쳐 두면(예 `"displayName": "E2E-KEEP"`) 보존 여부를 눈으로 확인할 수 있다.

- [ ] **Step 2-1: 적용 모드 단독 확인 (E2E 전 필수 — 단위 테스트로 재현 불가한 실패 모드)**

`C:\om-e2e\dist\OpenMascotAI-v1.2.6-win64.zip`을 `C:\om-e2epp\_update\stage\`에 수동으로 풀고, 구 앱이 **꺼진** 상태에서 PowerShell로:
```powershell
& "C:\om-e2epp\_update\stage\OpenMascotAI.exe" -batchmode -nographics --apply-update "C:\om-e2epp" 1
Start-Sleep 20; Get-Content "C:\om-e2epp\_updatepply.log"
```
Expected: 창 없이 수 초 안에 끝나고 `apply.log`에 `data swapped` · `overwrote N files` · `apply ok` · `relaunch ok`, 새 앱이 정식 경로에서 뜬다(pid 1은 존재하지 않는 프로세스라 대기가 즉시 통과). `apply FAILED`가 찍히면 로그의 예외로 원인을 잡고 Task 5로 돌아간다(예: stage/_Data 복사 중 공유 위반).

- [ ] **Step 3: E2E 시나리오 체크리스트**

- [ ] **나중에**: 앱 실행 → 인트로에 "새 버전 v1.2.6을 사용할 수 있습니다 (현재 v1.2.5)" + [지금 업데이트][나중에] → [나중에] → 정상 부팅. `settings.json`에 `"skippedVersion": "v1.2.6"`. 재실행하면 묻지 않는다. (`skippedVersion`을 비우고 다음으로)
- [ ] **지금 업데이트**: 진행률 바 → "검증" → "준비" → "다시 시작합니다…" → 앱이 내려가고 수 초 뒤 새 앱이 뜬다(창 깜빡임 없음 — stage exe는 배치모드). 새 앱 About/로그의 버전이 1.2.6. `C:\om-e2e\app\update-last.log`에 `data swapped` · `overwrote N files` · `apply ok` · `relaunch ok`. `_update\`는 사라짐(첫 부팅에 잠겨 있었으면 두 번째 부팅 후). `Characters\Lucia\lucia.character.json`의 `E2E-KEEP` 보존, `settings.json` 보존.
- [ ] **실패 화면**: `latest.json`의 zip URL을 없는 파일로 바꾸고 [지금 업데이트] → "업데이트에 실패했습니다…" + [재시도][그래도 시작 (업데이트 없이)] → [그래도 시작] → 정상 부팅.
- [ ] **sha 불일치**: `.sha256` 파일의 hex 한 글자를 바꾸고 [지금 업데이트] → 실패 화면(로그에 `SHA-256 불일치`).
- [ ] **오프라인/API 실패**: `feedUrlOverride`를 `file:///C:/om-e2e/none.json`으로 → 프롬프트 없이 정상 부팅(5초 안).
- [ ] **확인 끄기**: `"checkOnStartup": false` → 피드를 읽지 않고 바로 부팅.

- [ ] **Step 4: 스펙에 결과 추기 + 커밋**

스펙 문서 끝에 `## 구현 결과 (2026-08-21)` 절을 추가해 E2E 통과 항목·발견된 차이(예: csc.rsp 참조 필요 여부, 첫 부팅에 `_update/` 정리가 미뤄졌는지)를 적는다.
```bash
git add OpenMascotAI_Client/docs/superpowers/specs/2026-08-21-github-release-auto-update-design.md
git commit -m "docs(client): 자동 업데이트 스펙 — 구현 결과·E2E 체크리스트 기록 (자동 업데이트 13/13)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

## 자체 점검 결과

- **스펙 커버리지**: §1 릴리스 규약 → Task 2(자산 규약)·12(패키징) / §2 인트로 흐름 → Task 6·9·10(프롬프트·다운로드·실패 화면·잔재 정리·나중에) / §3 적용 모드 → Task 5·11(스왑·롤백·로그·batchmode·Exit) / §4 코드 배치 → 파일 구조 표와 1:1 / §5 테스트 → Task 1~7 단위, Task 13 E2E / §6 보안 → Task 3(IsSafeZipEntry)·9(HTTPS는 URL 출처상, 경로 탈출·sha256·appDir exe 확인은 5·9·11) / 비범위(UI 토글) → 없음(의도).
- **타입 일관성**: `ReleaseInfo{Tag,ZipName,ZipUrl,ZipSize,Sha256Url}` · `UpdatePlan.{ExeName,DataDirName,UpdateDirName,StageDirName,BackupDirName,ZipFileName,ApplyLogName,LastLogName,DataNewSuffix,DataOldSuffix,Classify,OrderForCopy,IsSafeZipEntry,RequiredFreeBytes,Normalize,UpdateDir,StageDir,ZipPath,ApplyLogPath}` · `UpdateFlowModel.{ShouldAsk,PromptText,DownloadingStatus,Display,BuildApplyArguments,TryParseApplyArgs,UpdateNowLabel,LaterLabel,DownloadLabel,VerifyingStatus,ExtractingStatus,RestartingStatus}` · `UpdateApplier{Log,WaitForExit,Relaunch,ExitTimeout,Run,ApplyFiles}` · `UpdateChecker.{Owner,Repo,AppDir,CurrentPid,ApiUrl,FetchLatest,DownloadAndStage,LaunchApplier,CleanupLeftovers}` · `IntroView.{ShowPrompt,SetStatus}` · `AppSettings.update{checkOnStartup,skippedVersion,feedUrlOverride}` · `FileDownloadService.ComputeSha256` · `AppRelauncher.Relaunch(exe, args)` — 모든 Task에서 같은 이름을 쓴다.
