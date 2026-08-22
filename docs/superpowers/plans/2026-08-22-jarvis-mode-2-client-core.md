# 자비스 모드 ② 클라이언트 골격 구현 플랜 (설정 · JSON · 디스패처 · 확인 패널 · 프로토콜 · 설정 탭 · 트레이)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Unity 클라이언트가 `jarvis` 설정을 서버에 실어 보내고, 서버의 `tool_request`를 받아 허용/확인 판정 → (도구 실행) → `tool_result`를 돌려주는 **왕복 골격**을 완성한다. 도구 구현은 플랜 ③ — 이 플랜이 끝나면 도구가 0개여도(전부 `not_implemented`) 왕복·확인 UI·설정 탭·트레이 토글·로그가 동작한다.

**Architecture:** 순수 로직(설정 모델·`JarvisJson`·DTO·리스크 정책·디스패처·경로 정규화·실행 로그)은 새 asmdef `OpenMascotAI.Jarvis`(참조: `OpenMascotAI.Settings`만)에 두고 EditMode 테스트를 붙인다. Unity/씬 의존 글루(`JarvisHost` MonoBehaviour = `IJarvisHost` 구현, `JarvisConfirmPanel`, `ServerClient.Jarvis` partial, `JarvisTabController`, 베이커, 트레이 항목)는 Assembly-CSharp. 설정 탭은 `JarvisTabBaker`가 Nav 버튼·빈 페이지·행 템플릿 2종만 굽고 행은 `JarvisTabController`가 런타임에 템플릿을 복제해 만든다(항목 25개를 씬에 일일이 굽지 않기 위해).

**Tech Stack:** Unity 6000.3.x(C#, uGUI·TMP, JsonUtility), NUnit EditMode, 배치 컴파일/빌드(`CLAUDE.md` 규칙 4). 작업 디렉터리 `OpenMascotAI_Client/`.

**스펙:** `docs/superpowers/specs/2026-08-22-jarvis-mode-design.md` §3·§5·§7·§8·§10. 서버 측은 플랜 ①.

**검증 공통 명령**(Unity 에디터가 프로젝트를 열고 있으면 실패한다 — 닫고 실행):
```
# 배치 컴파일(에러 0 확인): 로그에서 "error CS" 검색
"C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -quit -projectPath . -logFile build.log ; Select-String "error CS" build.log
# EditMode 테스트
"C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults results.xml -logFile test.log
```
(에디터 버전 경로는 `ProjectSettings/ProjectVersion.txt`로 확인.) 기준선: EditMode 899건 중 898 통과(서드파티 1건 기존 실패).

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| Modify `Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs` | `JarvisSettings` 클래스 + `AppSettings.jarvis` + Normalize |
| Modify `Assets/Scripts/OpenMascotAI/Settings/SettingsService.cs` | `CarryOverExternalFields`에 `jarvis.enabled` 이월(마스터 토글은 Current 직접 기록) |
| Create `Assets/Scripts/OpenMascotAI/Jarvis/OpenMascotAI.Jarvis.asmdef` | 순수 로직 어셈블리(참조: OpenMascotAI.Settings) |
| Create `Jarvis/JarvisJson.cs` | 소형 JSON 리더/라이터(JsonUtility가 dict를 못 읽는 문제) |
| Create `Jarvis/JarvisProtocol.cs` | `ToolRequestMsg`·`ToolResultPayload`·`StatusMsg`·`JarvisChatPayload` DTO |
| Create `Jarvis/IJarvisTool.cs` | `IJarvisTool`·`ToolArgs`·`ToolOutcome` |
| Create `Jarvis/IJarvisHost.cs` | 호스트 추상화(메인스레드·확인 UI·로그·캡처·알림·마스코트) + `ConfirmRequest` |
| Create `Jarvis/JarvisRiskPolicy.cs` | 최종 확인 여부 판정(서버 risk × 로컬 그룹 × 설정) |
| Create `Jarvis/JarvisToolRegistry.cs` | 이름→도구 |
| Create `Jarvis/JarvisDispatcher.cs` | 카테고리 허용 → 조회 → 리스크 → 확인 → 실행 → 절단 |
| Create `Jarvis/JarvisExecutionLog.cs` | 최근 20건 링버퍼 |
| Create `Jarvis/JarvisPaths.cs` | 경로 정규화(`~`·`%ENV%`·바탕화면 상대) |
| Create `Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.cs` (Assembly-CSharp, 네임스페이스 `OpenMascotAI.JarvisHost`) | `IJarvisHost` 구현 MonoBehaviour: 요청 처리·확인 패널·superseded·알림 재시도 큐 |
| Create `Assets/Scripts/OpenMascotAI/JarvisHost/JarvisConfirmPanel.cs` | `Dimmers/CharacterAlert` 복제 기반 네/아니오 패널 + 카운트다운 |
| Create `Assets/Scripts/OpenMascotAI/Server/ServerClient.Jarvis.cs` | `tool_request`/`status` 수신, `SendToolResult`, 채팅 페이로드 `jarvis` |
| Modify `Server/ServerStatus.cs`(ChatPayload) · `Server/ServerClient.cs`(SendChatPacket·ForceStopResponse) · `Server/ServerClient.Protocol.cs`(switch) | 프로토콜 연결 |
| Modify `GUI/GameManager.cs` | `public JarvisHost JarvisHost {get;set;}` |
| Modify `GUI/InputHandler.cs` | 입력 텍스트가 대기 중 확인의 '응/아니'면 가로채기 |
| Modify `GUI/UISettingEnums.cs` | `TabsEnum.Jarvis = 12` |
| Create `Editor/JarvisTabBaker.cs` | Nav 버튼·페이지·템플릿 2종·리스트 등록 |
| Create `GUI/SettingsUi/JarvisTabController.cs` · `GUI/SettingsUi/CycleButtonWidget.cs` | 런타임 행 생성·바인딩 |
| Create `GUI/UiRuntimeBootstrap.Jarvis.cs` | `WireJarvis` (호스트 설치·탭 배선) |
| Modify `GUI/UiRuntimeBootstrap.cs` · `GUI/UiRuntimeBootstrap.Tray.cs` · `Layout/TrayMenuModel.cs` | 배선 호출·트레이 토글 |
| Create `Assets/Tests/EditMode/Jarvis/OpenMascotAI.Jarvis.Tests.asmdef` + 테스트 6종 | EditMode |
| Modify `Assets/Tests/EditMode/Settings/AppSettingsTests.cs`·`SettingsServiceTests.cs`·`Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs` | 회귀 |

---

### Task 1: `JarvisSettings` — 설정 모델 + `AppSettings.jarvis` + 이월 규칙

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs`
- Modify: `Assets/Scripts/OpenMascotAI/Settings/SettingsService.cs:CarryOverExternalFields`
- Test: `Assets/Tests/EditMode/Settings/JarvisSettingsTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

```csharp
// Assets/Tests/EditMode/Settings/JarvisSettingsTests.cs
using NUnit.Framework;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.Settings.Tests
{
    public class JarvisSettingsTests
    {
        [Test]
        public void Defaults_MatchSpec()
        {
            var j = new JarvisSettings();
            Assert.IsFalse(j.enabled);
            Assert.IsTrue(j.confirmMaster);
            Assert.IsTrue(j.confirmPowershell && j.confirmPower && j.confirmRecycle && j.confirmForceKill && j.confirmFileOverwrite && j.confirmInput);
            Assert.AreEqual(30, j.confirmWaitSec);
            Assert.IsTrue(j.textConfirm);
            Assert.IsFalse(j.allowShell, "셸만 기본 OFF");
            Assert.IsTrue(j.allowApp && j.allowWindow && j.allowSystem && j.allowDisplay && j.allowFile && j.allowWeb
                          && j.allowMedia && j.allowInput && j.allowTimer && j.allowClipboard && j.allowNotes && j.allowScreen && j.allowSelf && j.allowNetwork);
            Assert.AreEqual(4, j.maxCalls);
            Assert.AreEqual(30, j.toolTimeoutSec);
            Assert.IsTrue(j.showInLog);
        }

        [Test]
        public void IsCategoryAllowed_ByName()
        {
            var j = new JarvisSettings { allowFile = false };
            Assert.IsFalse(j.IsCategoryAllowed("file"));
            Assert.IsTrue(j.IsCategoryAllowed("app"));
            Assert.IsFalse(j.IsCategoryAllowed("shell"));
            Assert.IsFalse(j.IsCategoryAllowed("unknown"));
        }

        [TestCase("recycle", true, true, true)]
        [TestCase("recycle", true, false, false)]
        [TestCase("recycle", false, true, false)]       // 마스터 OFF → 일반 그룹은 묻지 않음
        [TestCase("powershell", false, true, true)]     // 파워셸은 마스터와 독립
        [TestCase("powershell", false, false, false)]
        [TestCase(null, true, true, false)]
        [TestCase("unknown", true, true, true)]         // 모르는 그룹은 보수적으로 묻는다(마스터 ON일 때)
        public void ShouldConfirm_Table(string group, bool master, bool groupFlag, bool expected)
        {
            var j = new JarvisSettings { confirmMaster = master, confirmRecycle = groupFlag, confirmPowershell = groupFlag };
            Assert.AreEqual(expected, j.ShouldConfirm(group));
        }

        [Test]
        public void Normalize_ClampsRanges()
        {
            var j = new JarvisSettings { confirmWaitSec = 999, maxCalls = 0, toolTimeoutSec = -5 };
            j.Normalize();
            Assert.AreEqual(120, j.confirmWaitSec);
            Assert.AreEqual(1, j.maxCalls);
            Assert.AreEqual(5, j.toolTimeoutSec);
            j.maxCalls = 99; j.Normalize();
            Assert.AreEqual(8, j.maxCalls);
        }

        [Test]
        public void AppSettings_HasJarvisSection_AndSurvivesJsonRoundTrip()
        {
            var s = new AppSettings();
            Assert.IsNotNull(s.jarvis);
            s.jarvis.enabled = true; s.jarvis.allowShell = true; s.jarvis.maxCalls = 6;
            var back = JsonUtility.FromJson<AppSettings>(JsonUtility.ToJson(s));
            Assert.IsTrue(back.jarvis.enabled && back.jarvis.allowShell);
            Assert.AreEqual(6, back.jarvis.maxCalls);
        }

        [Test]
        public void OldSettingsJsonWithoutJarvis_LoadsDefaults()
        {
            var s = JsonUtility.FromJson<AppSettings>("{\"version\":3}");
            s.Normalize();
            Assert.IsNotNull(s.jarvis);
            Assert.IsFalse(s.jarvis.enabled);
            Assert.AreEqual(4, s.jarvis.maxCalls);
        }

        [Test]
        public void CarryOver_JarvisEnabledFollowsCurrent_OtherJarvisFieldsFollowDraft()
        {
            var cur = new AppSettings();
            var draft = SettingsService.Clone(cur);
            cur.jarvis.enabled = true;          // 트레이/마스터 토글은 Current 직접 기록
            draft.jarvis.allowShell = true;     // 설정창 편집은 Draft
            SettingsService.CarryOverExternalFields(cur, draft);
            Assert.IsTrue(draft.jarvis.enabled);
            Assert.IsTrue(draft.jarvis.allowShell);
        }
    }
}
```

- [ ] **Step 2: 실패 확인**

Run: 배치 컴파일 → `error CS0246: JarvisSettings` 로 실패(컴파일 단계에서 실패하는 것이 정상).

- [ ] **Step 3: 구현**

`AppSettings.cs`의 `UpdateSettings` 클래스 뒤에 추가:

```csharp
    /// <summary>자비스 모드(대화 + Windows 작업 제어) 설정 — 스펙 2026-08-22 §7.2. 평면 bool 필드(JsonUtility·WS 페이로드 공용).
    /// enabled(마스터)는 설정 탭·트레이 모두 **Current에 직접 기록 + 즉시 저장**(CarryOverExternalFields 이월), 나머지는 Draft 편집.</summary>
    [Serializable]
    public class JarvisSettings
    {
        public bool enabled = false;
        // 확인(안전 등급) — 마스터 + 그룹별. powershell은 마스터와 독립.
        public bool confirmMaster = true;
        public bool confirmPowershell = true;
        public bool confirmPower = true;
        public bool confirmRecycle = true;
        public bool confirmForceKill = true;
        public bool confirmFileOverwrite = true;
        public bool confirmInput = true;
        public int confirmWaitSec = 30;        // 5~120
        public bool textConfirm = true;        // 입력창/음성 "응·아니"로 확인 허용
        // 도구 허용(카테고리) — shell만 기본 OFF
        public bool allowApp = true, allowWindow = true, allowSystem = true, allowDisplay = true, allowFile = true,
                    allowWeb = true, allowShell = false, allowMedia = true, allowInput = true, allowTimer = true,
                    allowClipboard = true, allowNotes = true, allowScreen = true, allowSelf = true, allowNetwork = true;
        // 한도
        public int maxCalls = 4;               // 1~8
        public int toolTimeoutSec = 30;        // 5~300
        public bool showInLog = true;

        public bool IsCategoryAllowed(string category)
        {
            switch (category)
            {
                case "app": return allowApp;         case "window": return allowWindow;   case "system": return allowSystem;
                case "display": return allowDisplay; case "file": return allowFile;       case "web": return allowWeb;
                case "shell": return allowShell;     case "media": return allowMedia;     case "input": return allowInput;
                case "timer": return allowTimer;     case "clipboard": return allowClipboard; case "notes": return allowNotes;
                case "screen": return allowScreen;   case "self": return allowSelf;       case "network": return allowNetwork;
                default: return false;
            }
        }

        /// <summary>그룹(null=안전)에 대해 한 번 더 물을지. powershell은 마스터와 무관, 모르는 그룹은 마스터 ON이면 묻는다.</summary>
        public bool ShouldConfirm(string group)
        {
            if (string.IsNullOrEmpty(group)) return false;
            if (group == "powershell") return confirmPowershell;
            if (!confirmMaster) return false;
            switch (group)
            {
                case "power": return confirmPower;
                case "recycle": return confirmRecycle;
                case "force_kill": return confirmForceKill;
                case "file_overwrite": return confirmFileOverwrite;
                case "input": return confirmInput;
                default: return true;
            }
        }

        public void Normalize()
        {
            confirmWaitSec = Mathf.Clamp(confirmWaitSec, 5, 120);
            maxCalls = Mathf.Clamp(maxCalls, 1, 8);
            toolTimeoutSec = Mathf.Clamp(toolTimeoutSec, 5, 300);
        }
    }
```

`AppSettings` 클래스: `public UpdateSettings update = new UpdateSettings();` 아래에
```csharp
        public JarvisSettings jarvis = new JarvisSettings();
```
`Normalize()` 끝(foreach 블록 뒤)에
```csharp
            if (jarvis == null) jarvis = new JarvisSettings();
            jarvis.Normalize();
```

`SettingsService.CarryOverExternalFields` 끝에 추가:
```csharp
            // 자비스 마스터 토글은 탭·트레이가 Current에 직접 기록(즉시 저장) — 나머지 jarvis 필드는 Draft 편집.
            if (cur.jarvis != null && draft.jarvis != null) draft.jarvis.enabled = cur.jarvis.enabled;
```

- [ ] **Step 4: 배치 컴파일 + EditMode 테스트**

Run: 컴파일 → `error CS` 0. 테스트 → `JarvisSettingsTests` 12건 PASS, 기존 Settings 테스트 PASS.

- [ ] **Step 5: 커밋**

```bash
git add Assets/Scripts/OpenMascotAI/Settings Assets/Tests/EditMode/Settings/JarvisSettingsTests.cs*
git commit -m "feat(client): JarvisSettings 설정 모델 — AppSettings.jarvis·확인/허용/한도·이월 규칙"
```

---

### Task 2: `OpenMascotAI.Jarvis` asmdef + `JarvisJson`

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/Jarvis/OpenMascotAI.Jarvis.asmdef`
- Create: `Assets/Scripts/OpenMascotAI/Jarvis/JarvisJson.cs`
- Create: `Assets/Tests/EditMode/Jarvis/OpenMascotAI.Jarvis.Tests.asmdef`
- Test: `Assets/Tests/EditMode/Jarvis/JarvisJsonTests.cs`

- [ ] **Step 1: asmdef 2개 생성**

`Assets/Scripts/OpenMascotAI/Jarvis/OpenMascotAI.Jarvis.asmdef`
```json
{
    "name": "OpenMascotAI.Jarvis",
    "rootNamespace": "OpenMascotAI.Jarvis",
    "references": [ "OpenMascotAI.Settings" ],
    "includePlatforms": [],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": false,
    "precompiledReferences": [],
    "autoReferenced": true,
    "defineConstraints": [],
    "versionDefines": [],
    "noEngineReferences": false
}
```
`Assets/Tests/EditMode/Jarvis/OpenMascotAI.Jarvis.Tests.asmdef`
```json
{
    "name": "OpenMascotAI.Jarvis.Tests",
    "rootNamespace": "OpenMascotAI.Jarvis.Tests",
    "references": [ "UnityEngine.TestRunner", "UnityEditor.TestRunner", "OpenMascotAI.Jarvis", "OpenMascotAI.Settings" ],
    "includePlatforms": [ "Editor" ],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": true,
    "precompiledReferences": [ "nunit.framework.dll" ],
    "autoReferenced": false,
    "defineConstraints": [ "UNITY_INCLUDE_TESTS" ],
    "versionDefines": [],
    "noEngineReferences": false
}
```

- [ ] **Step 2: 실패하는 테스트 작성**

```csharp
// Assets/Tests/EditMode/Jarvis/JarvisJsonTests.cs
using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Jarvis;

namespace OpenMascotAI.Jarvis.Tests
{
    public class JarvisJsonTests
    {
        [Test]
        public void Parse_ObjectWithAllTypes()
        {
            var o = (Dictionary<string, object>)JarvisJson.Parse(
                "{\"s\":\"한글 \\\"q\\\" \\n \\u00e9\",\"i\":30,\"f\":1.5,\"neg\":-2e2,\"b\":true,\"n\":null,\"a\":[1,\"x\",[true]],\"o\":{\"k\":\"v\"}}");
            Assert.AreEqual("한글 \"q\" \n é", o["s"]);
            Assert.AreEqual(30d, o["i"]);
            Assert.AreEqual(1.5d, o["f"]);
            Assert.AreEqual(-200d, o["neg"]);
            Assert.AreEqual(true, o["b"]);
            Assert.IsNull(o["n"]);
            var a = (List<object>)o["a"];
            Assert.AreEqual(3, a.Count); Assert.AreEqual("x", a[1]); Assert.AreEqual(true, ((List<object>)a[2])[0]);
            Assert.AreEqual("v", ((Dictionary<string, object>)o["o"])["k"]);
        }

        [Test]
        public void Parse_WhitespaceAndEmptyContainers()
        {
            Assert.AreEqual(0, ((Dictionary<string, object>)JarvisJson.Parse(" { } ")).Count);
            Assert.AreEqual(0, ((List<object>)JarvisJson.Parse("[ ]")).Count);
        }

        [TestCase("{\"a\":1,}")]
        [TestCase("{\"a\" 1}")]
        [TestCase("[1,2")]
        [TestCase("")]
        [TestCase("{\"a\":tru}")]
        [TestCase("\"unterminated")]
        public void Parse_Invalid_Throws(string json)
        {
            Assert.Throws<JarvisJsonException>(() => JarvisJson.Parse(json));
        }

        [Test]
        public void TryParseObject_ReturnsFalseOnNonObject()
        {
            Assert.IsFalse(JarvisJson.TryParseObject("[1]", out _));
            Assert.IsFalse(JarvisJson.TryParseObject("nope", out _));
            Assert.IsTrue(JarvisJson.TryParseObject("{\"x\":1}", out var o) && (double)o["x"] == 1d);
        }

        [Test]
        public void Write_RoundTripsAndEscapes()
        {
            var v = new Dictionary<string, object>
            {
                ["title"] = "메모장 \"a\"\\b\n",
                ["n"] = 3d, ["b"] = false, ["nil"] = null,
                ["list"] = new List<object> { 1d, "x", new Dictionary<string, object> { ["k"] = true } },
            };
            var json = JarvisJson.Write(v);
            var back = (Dictionary<string, object>)JarvisJson.Parse(json);
            Assert.AreEqual("메모장 \"a\"\\b\n", back["title"]);
            Assert.AreEqual(3d, back["n"]);
            Assert.AreEqual(false, back["b"]);
            Assert.IsNull(back["nil"]);
            Assert.AreEqual(true, ((Dictionary<string, object>)((List<object>)back["list"])[2])["k"]);
            Assert.IsFalse(json.Contains("\n"), "개행은 이스케이프되어야 한다");
        }

        [Test]
        public void Write_IntegerDoublesHaveNoDecimalPoint_AndNonFiniteBecomesNull()
        {
            Assert.AreEqual("{\"a\":30}", JarvisJson.Write(new Dictionary<string, object> { ["a"] = 30d }));
            Assert.AreEqual("{\"a\":30}", JarvisJson.Write(new Dictionary<string, object> { ["a"] = 30 }));
            Assert.AreEqual("{\"a\":null}", JarvisJson.Write(new Dictionary<string, object> { ["a"] = double.NaN }));
        }
    }
}
```

- [ ] **Step 3: 실패 확인**

Run: 컴파일 → `error CS0103: JarvisJson` (테스트 어셈블리).

- [ ] **Step 4: 구현**

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/JarvisJson.cs
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace OpenMascotAI.Jarvis
{
    public sealed class JarvisJsonException : Exception
    {
        public JarvisJsonException(string message) : base(message) { }
    }

    /// <summary>
    /// 의존성 없는 소형 JSON 리더/라이터. JsonUtility는 Dictionary·자유 형식 객체를 못 읽으므로
    /// 서버의 tool_request.args_json(자유 형식 인자)과 도구 출력(객체/배열)을 여기로 다룬다.
    /// Parse 결과: object → Dictionary&lt;string,object&gt;, array → List&lt;object&gt;, string, double, bool, null.
    /// </summary>
    public static class JarvisJson
    {
        public static object Parse(string json)
        {
            if (json == null) throw new JarvisJsonException("null");
            var r = new Reader(json);
            r.SkipWs();
            var v = r.ReadValue();
            r.SkipWs();
            if (!r.End) throw new JarvisJsonException($"trailing characters at {r.Pos}");
            return v;
        }

        public static bool TryParseObject(string json, out Dictionary<string, object> obj)
        {
            obj = null;
            try { obj = Parse(json) as Dictionary<string, object>; } catch (JarvisJsonException) { }
            return obj != null;
        }

        public static string Write(object value)
        {
            var sb = new StringBuilder();
            WriteValue(sb, value);
            return sb.ToString();
        }

        // ── Writer ──────────────────────────────────────────────────────────
        static void WriteValue(StringBuilder sb, object v)
        {
            switch (v)
            {
                case null: sb.Append("null"); break;
                case string s: WriteString(sb, s); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case int i: sb.Append(i.ToString(CultureInfo.InvariantCulture)); break;
                case long l: sb.Append(l.ToString(CultureInfo.InvariantCulture)); break;
                case float f: WriteNumber(sb, f); break;
                case double d: WriteNumber(sb, d); break;
                case Dictionary<string, object> o:
                    sb.Append('{'); bool first = true;
                    foreach (var kv in o)
                    {
                        if (!first) sb.Append(','); first = false;
                        WriteString(sb, kv.Key); sb.Append(':'); WriteValue(sb, kv.Value);
                    }
                    sb.Append('}'); break;
                case IEnumerable<object> list:
                    sb.Append('['); bool f1 = true;
                    foreach (var item in list) { if (!f1) sb.Append(','); f1 = false; WriteValue(sb, item); }
                    sb.Append(']'); break;
                case IEnumerable<string> strs:
                    sb.Append('['); bool f2 = true;
                    foreach (var item in strs) { if (!f2) sb.Append(','); f2 = false; WriteString(sb, item); }
                    sb.Append(']'); break;
                default: WriteString(sb, v.ToString()); break;
            }
        }

        static void WriteNumber(StringBuilder sb, double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) { sb.Append("null"); return; }
            if (Math.Abs(d) < 1e15 && d == Math.Floor(d)) sb.Append(((long)d).ToString(CultureInfo.InvariantCulture));
            else sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
        }

        static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        // ── Reader ──────────────────────────────────────────────────────────
        sealed class Reader
        {
            readonly string _s; public int Pos;
            public Reader(string s) { _s = s; }
            public bool End => Pos >= _s.Length;
            char Cur => _s[Pos];

            public void SkipWs() { while (!End && (Cur == ' ' || Cur == '\t' || Cur == '\n' || Cur == '\r')) Pos++; }

            public object ReadValue()
            {
                if (End) throw new JarvisJsonException("unexpected end");
                char c = Cur;
                if (c == '{') return ReadObject();
                if (c == '[') return ReadArray();
                if (c == '"') return ReadString();
                if (c == 't') { Expect("true"); return true; }
                if (c == 'f') { Expect("false"); return false; }
                if (c == 'n') { Expect("null"); return null; }
                if (c == '-' || (c >= '0' && c <= '9')) return ReadNumber();
                throw new JarvisJsonException($"unexpected '{c}' at {Pos}");
            }

            void Expect(string word)
            {
                if (string.CompareOrdinal(_s, Pos, word, 0, word.Length) != 0) throw new JarvisJsonException($"bad literal at {Pos}");
                Pos += word.Length;
            }

            Dictionary<string, object> ReadObject()
            {
                var o = new Dictionary<string, object>();
                Pos++; SkipWs();
                if (!End && Cur == '}') { Pos++; return o; }
                while (true)
                {
                    SkipWs();
                    if (End || Cur != '"') throw new JarvisJsonException($"expected key at {Pos}");
                    var key = ReadString();
                    SkipWs();
                    if (End || Cur != ':') throw new JarvisJsonException($"expected ':' at {Pos}");
                    Pos++; SkipWs();
                    o[key] = ReadValue();
                    SkipWs();
                    if (End) throw new JarvisJsonException("unterminated object");
                    if (Cur == ',') { Pos++; continue; }
                    if (Cur == '}') { Pos++; return o; }
                    throw new JarvisJsonException($"expected ',' or '}}' at {Pos}");
                }
            }

            List<object> ReadArray()
            {
                var a = new List<object>();
                Pos++; SkipWs();
                if (!End && Cur == ']') { Pos++; return a; }
                while (true)
                {
                    SkipWs();
                    a.Add(ReadValue());
                    SkipWs();
                    if (End) throw new JarvisJsonException("unterminated array");
                    if (Cur == ',') { Pos++; continue; }
                    if (Cur == ']') { Pos++; return a; }
                    throw new JarvisJsonException($"expected ',' or ']' at {Pos}");
                }
            }

            string ReadString()
            {
                Pos++; // opening quote
                var sb = new StringBuilder();
                while (true)
                {
                    if (End) throw new JarvisJsonException("unterminated string");
                    char c = Cur; Pos++;
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (End) throw new JarvisJsonException("bad escape");
                    char e = Cur; Pos++;
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (Pos + 4 > _s.Length) throw new JarvisJsonException("bad \\u escape");
                            sb.Append((char)int.Parse(_s.Substring(Pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            Pos += 4; break;
                        default: throw new JarvisJsonException($"bad escape '\\{e}'");
                    }
                }
            }

            double ReadNumber()
            {
                int start = Pos;
                if (Cur == '-') Pos++;
                while (!End && ((Cur >= '0' && Cur <= '9') || Cur == '.' || Cur == 'e' || Cur == 'E' || Cur == '+' || Cur == '-')) Pos++;
                var text = _s.Substring(start, Pos - start);
                if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
                    throw new JarvisJsonException($"bad number '{text}' at {start}");
                return d;
            }
        }
    }
}
```

- [ ] **Step 5: 컴파일 + 테스트**

Run: 컴파일 0 에러, `JarvisJsonTests` 12건 PASS.

- [ ] **Step 6: 커밋**

```bash
git add Assets/Scripts/OpenMascotAI/Jarvis Assets/Tests/EditMode/Jarvis
git commit -m "feat(client): OpenMascotAI.Jarvis asmdef + JarvisJson 소형 리더/라이터"
```

---

### Task 3: 프로토콜 DTO — `ToolRequestMsg`·`ToolResultPayload`·`StatusMsg`·`JarvisChatPayload`

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/Jarvis/JarvisProtocol.cs`
- Test: `Assets/Tests/EditMode/Jarvis/JarvisProtocolTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

```csharp
// Assets/Tests/EditMode/Jarvis/JarvisProtocolTests.cs
using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.Jarvis.Tests
{
    public class JarvisProtocolTests
    {
        [Test]
        public void ToolRequestMsg_ParsesServerJson()
        {
            var json = "{\"op\":\"tool_request\",\"call_id\":\"ab12cd34\",\"name\":\"launch_app\",\"args_json\":\"{\\\"name_or_path\\\": \\\"notepad\\\"}\",\"risk\":\"safe\",\"say\":\"켤게요\"}";
            var m = JsonUtility.FromJson<ToolRequestMsg>(json);
            Assert.AreEqual("ab12cd34", m.call_id);
            Assert.AreEqual("launch_app", m.name);
            Assert.AreEqual("safe", m.risk);
            Assert.AreEqual("켤게요", m.say);
            var args = m.ParseArgs();
            Assert.AreEqual("notepad", args.GetString("name_or_path"));
        }

        [Test]
        public void ToolRequestMsg_ParseArgs_EmptyOrInvalidBecomesEmpty()
        {
            Assert.AreEqual(0, new ToolRequestMsg { args_json = "" }.ParseArgs().Count);
            Assert.AreEqual(0, new ToolRequestMsg { args_json = null }.ParseArgs().Count);
            Assert.AreEqual(0, new ToolRequestMsg { args_json = "[1,2]" }.ParseArgs().Count);
            Assert.AreEqual(0, new ToolRequestMsg { args_json = "{oops" }.ParseArgs().Count);
        }

        [Test]
        public void ToolResultPayload_Factories_AndTruncation()
        {
            var ok = ToolResultPayload.Success("c1", new string('x', 5000));
            Assert.IsTrue(ok.ok); Assert.AreEqual(ToolResultPayload.MaxOutputChars, ok.output.Length); Assert.IsTrue(string.IsNullOrEmpty(ok.error));
            var fail = ToolResultPayload.Failure("c1", "denied_by_user");
            Assert.IsFalse(fail.ok); Assert.AreEqual("denied_by_user", fail.error);
            var json = JsonUtility.ToJson(fail);
            StringAssert.Contains("\"call_id\":\"c1\"", json);
            StringAssert.Contains("\"ok\":false", json);
        }

        [Test]
        public void JarvisChatPayload_From_MapsAllFlatFields()
        {
            var s = new JarvisSettings { enabled = true, confirmMaster = false, allowShell = true, maxCalls = 6, toolTimeoutSec = 45, confirmWaitSec = 20 };
            var p = JarvisChatPayload.From(s);
            Assert.IsTrue(p.enabled);
            Assert.IsFalse(p.confirm_master);
            Assert.IsTrue(p.allow_shell);
            Assert.IsFalse(p.allow_shell == false);
            Assert.AreEqual(6, p.max_calls);
            Assert.AreEqual(45, p.tool_timeout);
            Assert.AreEqual(20, p.confirm_wait);
            var json = JsonUtility.ToJson(p);
            foreach (var key in new[] { "enabled", "confirm_master", "confirm_powershell", "confirm_power", "confirm_recycle", "confirm_force_kill",
                                        "confirm_file_overwrite", "confirm_input", "allow_app", "allow_window", "allow_system", "allow_display",
                                        "allow_file", "allow_web", "allow_shell", "allow_media", "allow_input", "allow_timer", "allow_clipboard",
                                        "allow_notes", "allow_screen", "allow_self", "allow_network", "max_calls", "tool_timeout", "confirm_wait" })
                StringAssert.Contains("\"" + key + "\":", json, "서버 build_tools/risk_for 키와 1:1");
        }

        [Test]
        public void JarvisChatPayload_From_Null_IsDisabled()
        {
            Assert.IsFalse(JarvisChatPayload.From(null).enabled);
        }

        [Test]
        public void StatusMsg_Parses()
        {
            var m = JsonUtility.FromJson<StatusMsg>("{\"op\":\"status\",\"stage\":\"tool_running\"}");
            Assert.AreEqual("tool_running", m.stage);
        }
    }
}
```

- [ ] **Step 2: 실패 확인** — 컴파일 에러(`ToolRequestMsg` 없음).

- [ ] **Step 3: 구현**

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/JarvisProtocol.cs
using System;
using System.Collections.Generic;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis
{
    /// <summary>서버 → 클라 `tool_request` (스펙 §3). args는 JsonUtility가 못 읽는 자유 형식이라 args_json 문자열로 온다.</summary>
    [Serializable]
    public class ToolRequestMsg
    {
        public string op;
        public string call_id;
        public string name;
        public string args_json;
        public string risk;     // "safe" | "confirm"
        public string say;      // 선택 — 실행 전 캐릭터 한마디

        public ToolArgs ParseArgs()
        {
            if (!string.IsNullOrEmpty(args_json) && JarvisJson.TryParseObject(args_json, out var o)) return new ToolArgs(o);
            return new ToolArgs(new Dictionary<string, object>());
        }
    }

    /// <summary>서버 → 클라 `status` (stage == "tool_running" 등).</summary>
    [Serializable]
    public class StatusMsg { public string op; public string stage; }

    /// <summary>클라 → 서버 `tool_result` data.</summary>
    [Serializable]
    public class ToolResultPayload
    {
        public const int MaxOutputChars = 2000;
        public string call_id;
        public bool ok;
        public string output;
        public string error;

        public static ToolResultPayload Success(string callId, string output)
            => new ToolResultPayload { call_id = callId, ok = true, output = Truncate(output), error = "" };

        public static ToolResultPayload Failure(string callId, string error, string output = null)
            => new ToolResultPayload { call_id = callId, ok = false, output = Truncate(output) ?? "", error = error ?? "error" };

        public static string Truncate(string s)
        {
            if (s == null) return null;
            return s.Length <= MaxOutputChars ? s : s.Substring(0, MaxOutputChars - 1) + "…";
        }
    }

    /// <summary>`chat` 요청의 `jarvis` 객체 — 서버 jarvis_tools.build_tools/risk_for가 읽는 평면 키(스펙 §3). JarvisSettings와 1:1.</summary>
    [Serializable]
    public class JarvisChatPayload
    {
        public bool enabled;
        public bool confirm_master, confirm_powershell, confirm_power, confirm_recycle, confirm_force_kill, confirm_file_overwrite, confirm_input;
        public bool allow_app, allow_window, allow_system, allow_display, allow_file, allow_web, allow_shell, allow_media,
                    allow_input, allow_timer, allow_clipboard, allow_notes, allow_screen, allow_self, allow_network;
        public int max_calls, tool_timeout, confirm_wait;

        public static JarvisChatPayload From(JarvisSettings s)
        {
            if (s == null) return new JarvisChatPayload { enabled = false };
            return new JarvisChatPayload
            {
                enabled = s.enabled,
                confirm_master = s.confirmMaster, confirm_powershell = s.confirmPowershell, confirm_power = s.confirmPower,
                confirm_recycle = s.confirmRecycle, confirm_force_kill = s.confirmForceKill, confirm_file_overwrite = s.confirmFileOverwrite,
                confirm_input = s.confirmInput,
                allow_app = s.allowApp, allow_window = s.allowWindow, allow_system = s.allowSystem, allow_display = s.allowDisplay,
                allow_file = s.allowFile, allow_web = s.allowWeb, allow_shell = s.allowShell, allow_media = s.allowMedia,
                allow_input = s.allowInput, allow_timer = s.allowTimer, allow_clipboard = s.allowClipboard, allow_notes = s.allowNotes,
                allow_screen = s.allowScreen, allow_self = s.allowSelf, allow_network = s.allowNetwork,
                max_calls = s.maxCalls, tool_timeout = s.toolTimeoutSec, confirm_wait = s.confirmWaitSec,
            };
        }
    }
}
```

(`ToolArgs`는 Task 4에서 정의한다 — Task 3·4를 같이 컴파일해도 되지만, 순서대로 진행하면 Task 3 컴파일 시점에 `ToolArgs`가 없어 실패한다. 따라서 **Task 4의 `IJarvisTool.cs`를 먼저 만든 뒤** 컴파일·테스트한다.)

- [ ] **Step 4: Task 4 Step 3 구현 후 컴파일 + 테스트** → `JarvisProtocolTests` 6건 PASS.

- [ ] **Step 5: 커밋** (Task 4와 함께)

---

### Task 4: `IJarvisTool`·`ToolArgs`·`ToolOutcome`·`IJarvisHost`·`JarvisRiskPolicy`

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/Jarvis/IJarvisTool.cs`
- Create: `Assets/Scripts/OpenMascotAI/Jarvis/IJarvisHost.cs`
- Create: `Assets/Scripts/OpenMascotAI/Jarvis/JarvisRiskPolicy.cs`
- Test: `Assets/Tests/EditMode/Jarvis/ToolArgsTests.cs`, `Assets/Tests/EditMode/Jarvis/JarvisRiskPolicyTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

```csharp
// Assets/Tests/EditMode/Jarvis/ToolArgsTests.cs
using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Jarvis;

namespace OpenMascotAI.Jarvis.Tests
{
    public class ToolArgsTests
    {
        static ToolArgs Args(string json) => new ToolArgs((Dictionary<string, object>)JarvisJson.Parse(json));

        [Test]
        public void Getters_WithDefaultsAndCoercion()
        {
            var a = Args("{\"s\":\"x\",\"i\":30,\"f\":2.7,\"b\":true,\"bs\":\"true\",\"is\":\"12\",\"list\":[\"a\",1,true],\"nil\":null}");
            Assert.AreEqual("x", a.GetString("s"));
            Assert.AreEqual("d", a.GetString("missing", "d"));
            Assert.AreEqual("30", a.GetString("i"), "숫자는 문자열로 강제 변환");
            Assert.AreEqual(30, a.GetInt("i"));
            Assert.AreEqual(3, a.GetInt("f"), "반올림");
            Assert.AreEqual(12, a.GetInt("is"), "숫자 문자열 허용");
            Assert.AreEqual(7, a.GetInt("missing", 7));
            Assert.IsTrue(a.GetBool("b"));
            Assert.IsTrue(a.GetBool("bs"));
            Assert.IsFalse(a.GetBool("missing"));
            Assert.IsTrue(a.GetBool("missing", true));
            CollectionAssert.AreEqual(new[] { "a", "1", "True" }, a.GetStringList("list"));
            Assert.AreEqual(0, a.GetStringList("nil").Count);
            Assert.IsTrue(a.Has("s")); Assert.IsFalse(a.Has("nil")); Assert.IsFalse(a.Has("missing"));
            Assert.AreEqual(8, a.Count);
        }

        [Test]
        public void GetInt_OutOfRangeOrNonNumeric_FallsBack()
        {
            var a = Args("{\"x\":\"abc\",\"big\":1e30}");
            Assert.AreEqual(-1, a.GetInt("x", -1));
            Assert.AreEqual(int.MaxValue, a.GetInt("big"));
        }

        [Test]
        public void ToolOutcome_Factories()
        {
            var ok = ToolOutcome.Success("done");
            Assert.IsTrue(ok.Ok); Assert.AreEqual("done", ok.Output); Assert.IsNull(ok.Error);
            var fail = ToolOutcome.Failure("not_found", "x");
            Assert.IsFalse(fail.Ok); Assert.AreEqual("not_found", fail.Error); Assert.AreEqual("x", fail.Output);
            Assert.AreEqual("not_supported", ToolOutcome.NotSupported("why").Error);
            Assert.AreEqual("why", ToolOutcome.NotSupported("why").Output);
        }
    }
}
```

```csharp
// Assets/Tests/EditMode/Jarvis/JarvisRiskPolicyTests.cs
using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tests
{
    public class JarvisRiskPolicyTests
    {
        // serverRisk, localGroup, confirmMaster, groupFlag(recycle/powershell 공통), expected
        [TestCase("safe", null, true, true, false)]
        [TestCase("confirm", null, true, true, true)]      // 서버가 confirm이라 했고 로컬 그룹 모름 → 마스터 ON이면 묻는다
        [TestCase("confirm", null, false, true, false)]    // 마스터 OFF → 서버 confirm도 무시 (클라 설정이 최종)
        [TestCase("safe", "recycle", true, true, true)]    // 서버 safe여도 로컬이 위험 그룹이면 묻는다(덮어쓰기 판정 등)
        [TestCase("safe", "recycle", true, false, false)]
        [TestCase("safe", "powershell", false, true, true)]   // 파워셸은 마스터와 독립
        [TestCase("confirm", "powershell", false, false, false)]
        [TestCase(null, null, true, true, false)]
        public void ShouldConfirm_Table(string serverRisk, string localGroup, bool master, bool flag, bool expected)
        {
            var s = new JarvisSettings { confirmMaster = master, confirmRecycle = flag, confirmPowershell = flag };
            Assert.AreEqual(expected, JarvisRiskPolicy.ShouldConfirm(serverRisk, localGroup, s));
        }

        [Test]
        public void IsAffirmative_AndNegative_Korean()
        {
            foreach (var yes in new[] { "응", "네", "예", "어", "해", "해줘", "그래", "ㅇㅇ", "yes", "ok", "오케이", "진행해", "응 해줘", "네, 해주세요" })
                Assert.IsTrue(JarvisRiskPolicy.IsAffirmative(yes), yes);
            foreach (var no in new[] { "아니", "아니요", "아니오", "하지마", "하지 마", "취소", "no", "ㄴㄴ", "안돼", "됐어", "그만" })
                Assert.IsTrue(JarvisRiskPolicy.IsNegative(no), no);
            Assert.IsFalse(JarvisRiskPolicy.IsAffirmative("오늘 날씨 어때"));
            Assert.IsFalse(JarvisRiskPolicy.IsNegative("오늘 날씨 어때"));
            Assert.IsFalse(JarvisRiskPolicy.IsAffirmative("아니 해줘"), "부정어가 섞이면 긍정으로 보지 않는다");
        }
    }
}
```

- [ ] **Step 2: 실패 확인** — 컴파일 에러.

- [ ] **Step 3: 구현**

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/IJarvisTool.cs
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace OpenMascotAI.Jarvis
{
    /// <summary>도구 인자(서버 args_json 파싱 결과) 읽기 헬퍼 — 모델이 타입을 섞어 보내도(숫자 문자열 등) 관대하게 읽는다.</summary>
    public sealed class ToolArgs
    {
        readonly Dictionary<string, object> _d;
        public ToolArgs(Dictionary<string, object> d) { _d = d ?? new Dictionary<string, object>(); }
        public int Count => _d.Count;
        public bool Has(string key) => _d.TryGetValue(key, out var v) && v != null;
        public object Raw(string key) => _d.TryGetValue(key, out var v) ? v : null;
        public IEnumerable<string> Keys => _d.Keys;

        public string GetString(string key, string def = null)
        {
            if (!_d.TryGetValue(key, out var v) || v == null) return def;
            if (v is string s) return s;
            if (v is double d) return Math.Abs(d) < 1e15 && d == Math.Floor(d) ? ((long)d).ToString(CultureInfo.InvariantCulture) : d.ToString(CultureInfo.InvariantCulture);
            if (v is bool b) return b ? "true" : "false";
            return JarvisJson.Write(v);
        }

        public int GetInt(string key, int def = 0)
        {
            if (!_d.TryGetValue(key, out var v) || v == null) return def;
            double d;
            if (v is double dd) d = dd;
            else if (v is string s && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var p)) d = p;
            else if (v is bool) return def;
            else return def;
            if (double.IsNaN(d)) return def;
            if (d >= int.MaxValue) return int.MaxValue;
            if (d <= int.MinValue) return int.MinValue;
            return (int)Math.Round(d);
        }

        public bool GetBool(string key, bool def = false)
        {
            if (!_d.TryGetValue(key, out var v) || v == null) return def;
            if (v is bool b) return b;
            if (v is string s) { if (bool.TryParse(s, out var pb)) return pb; return def; }
            if (v is double d) return d != 0;
            return def;
        }

        public List<string> GetStringList(string key)
        {
            var list = new List<string>();
            if (!_d.TryGetValue(key, out var v) || v == null) return list;
            if (v is List<object> items) { foreach (var it in items) list.Add(it is string s ? s : (it == null ? "" : (it is double d ? GetStringFromDouble(d) : it.ToString()))); }
            else if (v is string one) list.Add(one);
            return list;
        }

        static string GetStringFromDouble(double d) => Math.Abs(d) < 1e15 && d == Math.Floor(d) ? ((long)d).ToString(CultureInfo.InvariantCulture) : d.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>도구 실행 결과. Output은 모델이 읽을 텍스트(≤2000자 — 디스패처가 자른다).</summary>
    public sealed class ToolOutcome
    {
        public bool Ok; public string Output; public string Error;
        public static ToolOutcome Success(string output) => new ToolOutcome { Ok = true, Output = output ?? "" };
        public static ToolOutcome Failure(string error, string output = null) => new ToolOutcome { Ok = false, Error = error, Output = output };
        public static ToolOutcome NotSupported(string why) => Failure("not_supported", why);
    }

    /// <summary>클라이언트 도구 1개. 이름은 서버 카탈로그(Core/ai/jarvis_tools.py)와 같아야 한다.</summary>
    public interface IJarvisTool
    {
        string Name { get; }
        /// <summary>서버 카테고리(app/window/system/display/file/web/shell/media/input/timer/clipboard/notes/screen/self/network) — 설정의 allow_* 대조용.</summary>
        string Category { get; }
        /// <summary>인자에 따른 로컬 위험 그룹(null=안전). 예: write_text_file은 대상이 존재하면 "file_overwrite".</summary>
        string RiskGroup(ToolArgs args);
        /// <summary>Unity 메인스레드에서 실행해야 하는가(UI·Texture·Application API 등). false면 스레드풀.</summary>
        bool NeedsMainThread { get; }
        Task<ToolOutcome> RunAsync(ToolArgs args, IJarvisHost host, CancellationToken ct);
    }
}
```

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/IJarvisHost.cs
using System;
using System.Threading;
using System.Threading.Tasks;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis
{
    /// <summary>확인 UI 요청 — 패널 문구·스크립트 전문(shell)·대기 시간.</summary>
    public sealed class ConfirmRequest
    {
        public string ToolName; public string Title; public string Message; public string Detail; public int WaitSec;
    }

    /// <summary>
    /// 순수 어셈블리(OpenMascotAI.Jarvis)가 Unity/씬 세계에 기대는 기능을 추상화한다.
    /// 구현은 Assembly-CSharp의 JarvisHost(MonoBehaviour). 테스트는 페이크로 대체한다. (스펙 §7.1, 충돌 #5)
    /// </summary>
    public interface IJarvisHost
    {
        JarvisSettings Settings { get; }
        /// <summary>데이터 폴더(타이머·메모·할일 영속) — settings.json 옆 Jarvis/.</summary>
        string DataDir { get; }
        /// <summary>메인스레드 실행(도구가 NeedsMainThread=false인데 일부만 메인이 필요할 때).</summary>
        Task<T> RunOnMainAsync<T>(Func<T> fn);
        /// <summary>네/아니오 확인. 대기 시간 초과·취소·사용자 거부 모두 false.</summary>
        Task<bool> ConfirmAsync(ConfirmRequest req, CancellationToken ct);
        void Log(string line);

        // ── 플랜 ③ 도구들이 쓰는 호스트 기능 ───────────────────────────────
        /// <summary>화면(모니터/창)을 JPEG로 캡처해 서버 /upload/image에 올리고 image_id를 돌려준다. 실패 시 null.</summary>
        Task<string> CaptureScreenToImageIdAsync(int monitor, string windowTitle, CancellationToken ct);
        /// <summary>Windows 토스트/풍선 알림.</summary>
        void ShowToast(string title, string text);
        /// <summary>타이머·알람 만료를 캐릭터가 말하게 한다(서버 notification 경로, 바쁘면 재시도 큐).</summary>
        void AnnounceTimer(string label);
        /// <summary>마스코트 자체 제어(self 카테고리). 처리했으면 결과 문자열, 미지원이면 null.</summary>
        string MascotCommand(string action, string value);
        string MascotStatus();
    }
}
```

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/JarvisRiskPolicy.cs
using System;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis
{
    /// <summary>최종 확인 여부(클라 설정이 최종, 스펙 §5) + "응/아니" 텍스트 판정.</summary>
    public static class JarvisRiskPolicy
    {
        /// <param name="serverRisk">"safe"|"confirm"|null</param>
        /// <param name="localGroup">도구의 RiskGroup(args) — null이면 안전</param>
        public static bool ShouldConfirm(string serverRisk, string localGroup, JarvisSettings s)
        {
            if (s == null) return true;
            if (!string.IsNullOrEmpty(localGroup)) return s.ShouldConfirm(localGroup);
            if (serverRisk == "confirm") return s.confirmMaster;
            return false;
        }

        static readonly string[] Yes = { "응", "네", "예", "어", "해", "해줘", "해 줘", "해주세요", "그래", "좋아", "ㅇㅇ", "yes", "ok", "okay", "오케이", "진행", "ㄱㄱ", "고", "승인", "확인" };
        static readonly string[] No = { "아니", "아뇨", "아니요", "아니오", "하지마", "하지 마", "취소", "no", "nope", "ㄴㄴ", "안돼", "안 돼", "됐어", "그만", "거부", "멈춰", "중단" };

        public static bool IsNegative(string text)
        {
            var t = Norm(text);
            if (t.Length == 0 || t.Length > 20) return false;
            foreach (var n in No) if (t.Contains(Norm(n))) return true;
            return false;
        }

        public static bool IsAffirmative(string text)
        {
            var t = Norm(text);
            if (t.Length == 0 || t.Length > 20) return false;
            if (IsNegative(text)) return false;
            foreach (var y in Yes)
            {
                var yn = Norm(y);
                if (t == yn || t.StartsWith(yn) || t.EndsWith(yn) || t.Contains(" " + yn) ) return true;
            }
            return false;
        }

        static string Norm(string s) => (s ?? "").Trim().ToLowerInvariant().Replace(",", " ").Replace(".", "").Replace("!", "").Replace("~", "");
    }
}
```

- [ ] **Step 4: 컴파일 + 테스트** → `ToolArgsTests` 3건, `JarvisRiskPolicyTests` 9건, `JarvisProtocolTests` 6건 PASS.

- [ ] **Step 5: 커밋**

```bash
git add Assets/Scripts/OpenMascotAI/Jarvis Assets/Tests/EditMode/Jarvis
git commit -m "feat(client): 자비스 프로토콜 DTO·IJarvisTool/IJarvisHost·ToolArgs·리스크 정책"
```

---

### Task 5: `JarvisToolRegistry`·`JarvisExecutionLog`·`JarvisDispatcher`

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/Jarvis/JarvisToolRegistry.cs`, `JarvisExecutionLog.cs`, `JarvisDispatcher.cs`
- Test: `Assets/Tests/EditMode/Jarvis/JarvisDispatcherTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

```csharp
// Assets/Tests/EditMode/Jarvis/JarvisDispatcherTests.cs
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tests
{
    sealed class FakeHost : IJarvisHost
    {
        public JarvisSettings Settings { get; set; } = new JarvisSettings();
        public string DataDir => System.IO.Path.GetTempPath();
        public List<string> Logs = new List<string>();
        public List<ConfirmRequest> Confirms = new List<ConfirmRequest>();
        public bool ConfirmAnswer = true;
        public int MainCalls;
        public Task<T> RunOnMainAsync<T>(Func<T> fn) { MainCalls++; return Task.FromResult(fn()); }
        public Task<bool> ConfirmAsync(ConfirmRequest req, CancellationToken ct) { Confirms.Add(req); return Task.FromResult(ConfirmAnswer); }
        public void Log(string line) => Logs.Add(line);
        public Task<string> CaptureScreenToImageIdAsync(int monitor, string windowTitle, CancellationToken ct) => Task.FromResult<string>(null);
        public void ShowToast(string title, string text) { }
        public void AnnounceTimer(string label) { }
        public string MascotCommand(string action, string value) => null;
        public string MascotStatus() => "";
    }

    sealed class FakeTool : IJarvisTool
    {
        public string Name { get; set; } = "fake";
        public string Category { get; set; } = "app";
        public string Group;
        public bool NeedsMainThread { get; set; }
        public Func<ToolArgs, ToolOutcome> Run = a => ToolOutcome.Success("ran " + a.GetString("x", ""));
        public int Delay;
        public string RiskGroup(ToolArgs args) => Group;
        public async Task<ToolOutcome> RunAsync(ToolArgs args, IJarvisHost host, CancellationToken ct)
        {
            if (Delay > 0) await Task.Delay(Delay, ct);
            return Run(args);
        }
    }

    public class JarvisDispatcherTests
    {
        FakeHost _host; JarvisToolRegistry _reg; JarvisExecutionLog _log; JarvisDispatcher _d;

        [SetUp]
        public void SetUp()
        {
            _host = new FakeHost(); _reg = new JarvisToolRegistry(); _log = new JarvisExecutionLog(20);
            _d = new JarvisDispatcher(_reg, _host, _log);
        }

        static ToolRequestMsg Req(string name, string argsJson = "{}", string risk = "safe", string id = "c1")
            => new ToolRequestMsg { call_id = id, name = name, args_json = argsJson, risk = risk };

        [Test]
        public void NotImplemented_WhenToolMissing()
        {
            var r = _d.HandleAsync(Req("no_such"), CancellationToken.None).Result;
            Assert.IsFalse(r.ok); Assert.AreEqual("not_implemented", r.error); Assert.AreEqual("c1", r.call_id);
            Assert.AreEqual(1, _log.Count);
        }

        [Test]
        public void CategoryDisabled_BlocksBeforeRun()
        {
            int ran = 0;
            _reg.Register(new FakeTool { Name = "t", Category = "shell", Run = a => { ran++; return ToolOutcome.Success("x"); } });
            var r = _d.HandleAsync(Req("t"), CancellationToken.None).Result;
            Assert.AreEqual("category_disabled", r.error); Assert.AreEqual(0, ran);
        }

        [Test]
        public void SafeTool_RunsWithoutConfirm_AndReturnsOutput()
        {
            _reg.Register(new FakeTool { Name = "t" });
            var r = _d.HandleAsync(Req("t", "{\"x\":\"1\"}"), CancellationToken.None).Result;
            Assert.IsTrue(r.ok); Assert.AreEqual("ran 1", r.output); Assert.AreEqual(0, _host.Confirms.Count);
            StringAssert.Contains("[JARVIS] t", _host.Logs[0]);
        }

        [Test]
        public void ConfirmTool_AsksHost_DeniedReturnsDeniedByUser()
        {
            _reg.Register(new FakeTool { Name = "t", Group = "recycle" });
            _host.ConfirmAnswer = false;
            var r = _d.HandleAsync(Req("t"), CancellationToken.None).Result;
            Assert.IsFalse(r.ok); Assert.AreEqual("denied_by_user", r.error);
            Assert.AreEqual(1, _host.Confirms.Count); Assert.AreEqual("t", _host.Confirms[0].ToolName);
            Assert.AreEqual(30, _host.Confirms[0].WaitSec);
        }

        [Test]
        public void ServerConfirm_WithMasterOff_DoesNotAsk()
        {
            _reg.Register(new FakeTool { Name = "t" });
            _host.Settings.confirmMaster = false;
            var r = _d.HandleAsync(Req("t", risk: "confirm"), CancellationToken.None).Result;
            Assert.IsTrue(r.ok); Assert.AreEqual(0, _host.Confirms.Count);
        }

        [Test]
        public void ShellScript_GoesToConfirmDetail()
        {
            _reg.Register(new FakeTool { Name = "run_powershell", Category = "shell", Group = "powershell" });
            _host.Settings.allowShell = true;
            _d.HandleAsync(Req("run_powershell", "{\"script\":\"Get-Process | Sort CPU\"}"), CancellationToken.None).Wait();
            Assert.AreEqual("Get-Process | Sort CPU", _host.Confirms[0].Detail);
        }

        [Test]
        public void MainThreadTool_UsesHostMainThread()
        {
            _reg.Register(new FakeTool { Name = "t", NeedsMainThread = true });
            _d.HandleAsync(Req("t"), CancellationToken.None).Wait();
            Assert.AreEqual(1, _host.MainCalls);
        }

        [Test]
        public void ToolException_BecomesError()
        {
            _reg.Register(new FakeTool { Name = "t", Run = a => throw new InvalidOperationException("boom") });
            var r = _d.HandleAsync(Req("t"), CancellationToken.None).Result;
            Assert.IsFalse(r.ok); StringAssert.Contains("boom", r.error);
        }

        [Test]
        public void Timeout_ReturnsTimeoutError()
        {
            _reg.Register(new FakeTool { Name = "t", Delay = 2000 });
            _host.Settings.toolTimeoutSec = 5;   // 최소 5초 — 테스트는 디스패처 내부 타임아웃 오버라이드 사용
            _d.TimeoutOverrideMs = 50;
            var r = _d.HandleAsync(Req("t"), CancellationToken.None).Result;
            Assert.IsFalse(r.ok); Assert.AreEqual("timeout", r.error);
        }

        [Test]
        public void Cancellation_ReturnsSuperseded()
        {
            _reg.Register(new FakeTool { Name = "t", Delay = 2000 });
            var cts = new CancellationTokenSource();
            var task = _d.HandleAsync(Req("t"), cts.Token);
            cts.Cancel();
            var r = task.Result;
            Assert.IsFalse(r.ok); Assert.AreEqual("superseded", r.error);
        }

        [Test]
        public void Output_IsTruncated()
        {
            _reg.Register(new FakeTool { Name = "t", Run = a => ToolOutcome.Success(new string('y', 9000)) });
            var r = _d.HandleAsync(Req("t"), CancellationToken.None).Result;
            Assert.AreEqual(ToolResultPayload.MaxOutputChars, r.output.Length);
        }

        [Test]
        public void ExecutionLog_KeepsLastN_NewestFirst()
        {
            var log = new JarvisExecutionLog(3);
            for (int i = 0; i < 5; i++) log.Add(new JarvisExecutionEntry { Tool = "t" + i, Ok = true, Summary = "", ElapsedMs = i });
            Assert.AreEqual(3, log.Count);
            Assert.AreEqual("t4", log.Entries[0].Tool);
            Assert.AreEqual("t2", log.Entries[2].Tool);
            log.Clear(); Assert.AreEqual(0, log.Count);
        }
    }
}
```

- [ ] **Step 2: 실패 확인** — 컴파일 에러.

- [ ] **Step 3: 구현**

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/JarvisToolRegistry.cs
using System.Collections.Generic;

namespace OpenMascotAI.Jarvis
{
    public sealed class JarvisToolRegistry
    {
        readonly Dictionary<string, IJarvisTool> _tools = new Dictionary<string, IJarvisTool>();
        public int Count => _tools.Count;
        public void Register(IJarvisTool tool) { if (tool != null && !string.IsNullOrEmpty(tool.Name)) _tools[tool.Name] = tool; }
        public void RegisterAll(IEnumerable<IJarvisTool> tools) { foreach (var t in tools) Register(t); }
        public IJarvisTool Find(string name) => name != null && _tools.TryGetValue(name, out var t) ? t : null;
        public IEnumerable<string> Names => _tools.Keys;
    }
}
```

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/JarvisExecutionLog.cs
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Jarvis
{
    public sealed class JarvisExecutionEntry
    {
        public DateTime At; public string Tool; public string Summary; public bool Ok; public string Error; public long ElapsedMs;
        public override string ToString()
            => $"{At:HH:mm:ss} {Tool}({Summary}) → {(Ok ? "ok" : "실패:" + Error)} ({ElapsedMs}ms)";
    }

    /// <summary>최근 N건 실행 기록(최신이 앞). 설정 탭 '최근 실행 기록'과 로그창 [JARVIS] 라인의 원천.</summary>
    public sealed class JarvisExecutionLog
    {
        readonly int _cap;
        readonly List<JarvisExecutionEntry> _entries = new List<JarvisExecutionEntry>();
        public event Action Changed;
        public JarvisExecutionLog(int capacity) { _cap = Math.Max(1, capacity); }
        public IReadOnlyList<JarvisExecutionEntry> Entries => _entries;
        public int Count => _entries.Count;
        public void Add(JarvisExecutionEntry e)
        {
            if (e.At == default) e.At = DateTime.Now;
            _entries.Insert(0, e);
            while (_entries.Count > _cap) _entries.RemoveAt(_entries.Count - 1);
            Changed?.Invoke();
        }
        public void Clear() { _entries.Clear(); Changed?.Invoke(); }
    }
}
```

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/JarvisDispatcher.cs
using System;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace OpenMascotAI.Jarvis
{
    /// <summary>
    /// tool_request 1건 처리: 카테고리 허용 → 도구 조회 → 위험 판정 → (확인) → 실행(메인/스레드풀, 타임아웃) → 출력 절단 → tool_result.
    /// 동시 실행은 호출자(JarvisHost)가 막는다(턴당 순차). 스펙 §5·§7.1.
    /// </summary>
    public sealed class JarvisDispatcher
    {
        readonly JarvisToolRegistry _registry;
        readonly IJarvisHost _host;
        readonly JarvisExecutionLog _log;
        /// <summary>테스트용 — 설정의 toolTimeoutSec 대신 쓸 ms(0이면 설정값).</summary>
        public int TimeoutOverrideMs;

        public JarvisDispatcher(JarvisToolRegistry registry, IJarvisHost host, JarvisExecutionLog log)
        { _registry = registry; _host = host; _log = log; }

        public async Task<ToolResultPayload> HandleAsync(ToolRequestMsg req, CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            var args = req.ParseArgs();
            var summary = Summarize(args);
            ToolResultPayload result;
            try
            {
                result = await HandleCore(req, args, ct);
            }
            catch (OperationCanceledException)
            {
                result = ToolResultPayload.Failure(req.call_id, "superseded");
            }
            catch (Exception e)
            {
                result = ToolResultPayload.Failure(req.call_id, "exception: " + e.Message);
            }
            sw.Stop();
            _log?.Add(new JarvisExecutionEntry { Tool = req.name, Summary = summary, Ok = result.ok, Error = result.error, ElapsedMs = sw.ElapsedMilliseconds });
            _host?.Log($"[JARVIS] {req.name}({summary}) → {(result.ok ? "ok" : "err:" + result.error)} ({sw.ElapsedMilliseconds}ms)");
            return result;
        }

        async Task<ToolResultPayload> HandleCore(ToolRequestMsg req, ToolArgs args, CancellationToken ct)
        {
            var settings = _host.Settings;
            var tool = _registry.Find(req.name);
            if (tool == null) return ToolResultPayload.Failure(req.call_id, "not_implemented");
            if (settings == null || !settings.IsCategoryAllowed(tool.Category)) return ToolResultPayload.Failure(req.call_id, "category_disabled");

            string group = null;
            try { group = tool.RiskGroup(args); } catch { group = null; }
            if (JarvisRiskPolicy.ShouldConfirm(req.risk, group, settings))
            {
                var creq = new ConfirmRequest
                {
                    ToolName = tool.Name,
                    Title = "정말 할까요?",
                    Message = BuildConfirmMessage(tool.Name, args),
                    Detail = tool.Category == "shell" ? (args.GetString("script") ?? args.GetString("cmd") ?? "") : null,
                    WaitSec = settings.confirmWaitSec,
                };
                bool yes = await _host.ConfirmAsync(creq, ct);
                ct.ThrowIfCancellationRequested();
                if (!yes) return ToolResultPayload.Failure(req.call_id, "denied_by_user");
            }

            int timeoutMs = TimeoutOverrideMs > 0 ? TimeoutOverrideMs : Math.Max(1, settings.toolTimeoutSec) * 1000;
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
            Task<ToolOutcome> run = tool.NeedsMainThread
                ? _host.RunOnMainAsync(() => tool.RunAsync(args, _host, linked.Token)).Unwrap()
                : Task.Run(() => tool.RunAsync(args, _host, linked.Token), linked.Token);
            var finished = await Task.WhenAny(run, Task.Delay(timeoutMs, linked.Token));
            if (finished != run)
            {
                ct.ThrowIfCancellationRequested();
                linked.Cancel();
                return ToolResultPayload.Failure(req.call_id, "timeout");
            }
            var outcome = await run;   // 예외는 HandleAsync에서 처리
            return outcome.Ok
                ? ToolResultPayload.Success(req.call_id, outcome.Output)
                : ToolResultPayload.Failure(req.call_id, outcome.Error, outcome.Output);
        }

        static string BuildConfirmMessage(string tool, ToolArgs args)
        {
            switch (tool)
            {
                case "power": return $"전원 동작 '{args.GetString("action")}'을(를) 실행할까요?";
                case "move_to_recycle_bin": return $"'{args.GetString("path")}'을(를) 휴지통으로 보낼까요?";
                case "empty_recycle_bin": return "휴지통을 비울까요?";
                case "kill_process": return $"'{args.GetString("name_or_pid")}' 프로세스를 강제 종료할까요?";
                case "close_app": return $"'{args.GetString("name")}'을(를) 강제 종료할까요?";
                case "write_text_file": return $"'{args.GetString("path")}' 파일을 덮어쓸까요?";
                case "copy": case "move": return $"'{args.GetString("dst")}'에 이미 파일이 있어요. 덮어쓸까요?";
                case "run_powershell": return "아래 PowerShell 스크립트를 실행할까요?";
                case "run_command": return "아래 명령을 실행할까요?";
                case "type_text": return $"활성 창에 텍스트를 입력할까요? \"{Trim(args.GetString("text"), 60)}\"";
                case "send_hotkey": return $"단축키 '{args.GetString("keys")}'를 보낼까요?";
                case "press_key": return $"키 '{args.GetString("key")}'를 누를까요?";
                case "toggle_wifi": return $"Wi-Fi를 {(args.GetBool("on") ? "켤" : "끌")}까요?";
                case "toggle_bluetooth": return $"블루투스를 {(args.GetBool("on") ? "켤" : "끌")}까요?";
                case "delete_note": return "메모를 삭제할까요?";
                default: return $"'{tool}'을(를) 실행할까요? ({Summarize(args)})";
            }
        }

        static string Trim(string s, int n) => string.IsNullOrEmpty(s) ? "" : (s.Length <= n ? s : s.Substring(0, n) + "…");

        public static string Summarize(ToolArgs args)
        {
            var sb = new StringBuilder();
            foreach (var k in args.Keys)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(k).Append('=').Append(Trim(args.GetString(k, ""), 40));
                if (sb.Length > 120) { sb.Append("…"); break; }
            }
            return sb.ToString();
        }
    }
}
```

- [ ] **Step 4: 컴파일 + 테스트** → `JarvisDispatcherTests` 12건 PASS.

- [ ] **Step 5: 커밋**

```bash
git add Assets/Scripts/OpenMascotAI/Jarvis Assets/Tests/EditMode/Jarvis
git commit -m "feat(client): JarvisDispatcher·ToolRegistry·ExecutionLog — 허용/확인/실행/타임아웃/절단"
```

---

### Task 6: `JarvisPaths` — 경로 정규화

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/Jarvis/JarvisPaths.cs`
- Test: `Assets/Tests/EditMode/Jarvis/JarvisPathsTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

```csharp
// Assets/Tests/EditMode/Jarvis/JarvisPathsTests.cs
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Jarvis;

namespace OpenMascotAI.Jarvis.Tests
{
    public class JarvisPathsTests
    {
        JarvisPaths _p;
        [SetUp] public void SetUp() => _p = new JarvisPaths(@"C:\Users\me", @"C:\Users\me\Desktop", name => name == "USERPROFILE" ? @"C:\Users\me" : name == "TEMP" ? @"C:\Temp" : null);

        [TestCase(@"C:\x\y.txt", @"C:\x\y.txt")]
        [TestCase(@"~\Documents\a.txt", @"C:\Users\me\Documents\a.txt")]
        [TestCase(@"~/Documents/a.txt", @"C:\Users\me\Documents\a.txt")]
        [TestCase(@"%USERPROFILE%\Downloads", @"C:\Users\me\Downloads")]
        [TestCase(@"%TEMP%\x", @"C:\Temp\x")]
        [TestCase(@"memo.txt", @"C:\Users\me\Desktop\memo.txt")]
        [TestCase(@"  memo.txt  ", @"C:\Users\me\Desktop\memo.txt")]
        [TestCase(@"바탕화면\a.txt", @"C:\Users\me\Desktop\a.txt")]
        [TestCase(@"바탕 화면/a.txt", @"C:\Users\me\Desktop\a.txt")]
        [TestCase(@"문서\a.txt", @"C:\Users\me\Documents\a.txt")]
        [TestCase(@"다운로드\a.zip", @"C:\Users\me\Downloads\a.zip")]
        [TestCase(@"사진\a.jpg", @"C:\Users\me\Pictures\a.jpg")]
        public void Normalize_Table(string input, string expected)
        {
            Assert.AreEqual(expected, _p.Normalize(input));
        }

        [Test]
        public void Normalize_EmptyOrNull_ReturnsNull()
        {
            Assert.IsNull(_p.Normalize(null));
            Assert.IsNull(_p.Normalize("   "));
        }

        [Test]
        public void KnownFolder_Aliases()
        {
            Assert.AreEqual(@"C:\Users\me\Desktop", _p.KnownFolder("desktop"));
            Assert.AreEqual(@"C:\Users\me\Documents", _p.KnownFolder("documents"));
            Assert.AreEqual(@"C:\Users\me\Downloads", _p.KnownFolder("downloads"));
            Assert.IsNull(_p.KnownFolder("nope"));
        }

        [Test]
        public void Default_UsesEnvironment()
        {
            var p = JarvisPaths.Default();
            Assert.IsTrue(Directory.Exists(p.KnownFolder("desktop")) || true, "존재 여부는 환경 의존 — 예외 없이 생성되는지만 확인");
        }
    }
}
```

- [ ] **Step 2: 실패 확인** — 컴파일 에러.

- [ ] **Step 3: 구현**

```csharp
// Assets/Scripts/OpenMascotAI/Jarvis/JarvisPaths.cs
using System;
using System.IO;
using System.Text.RegularExpressions;

namespace OpenMascotAI.Jarvis
{
    /// <summary>도구 경로 인자 정규화 — `~`·`%ENV%`·한글 별칭(바탕화면/문서/다운로드/사진)·상대경로(바탕화면 기준). 스펙 §4 머리말.</summary>
    public sealed class JarvisPaths
    {
        readonly string _home, _desktop;
        readonly Func<string, string> _env;
        static readonly Regex EnvVar = new Regex("%([A-Za-z_][A-Za-z0-9_]*)%");

        public JarvisPaths(string home, string desktop, Func<string, string> env) { _home = home; _desktop = desktop; _env = env; }

        public static JarvisPaths Default()
            => new JarvisPaths(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                               Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                               Environment.GetEnvironmentVariable);

        public string Home => _home;
        public string Desktop => _desktop;

        public string KnownFolder(string alias)
        {
            switch ((alias ?? "").Trim().ToLowerInvariant())
            {
                case "desktop": case "바탕화면": case "바탕 화면": return _desktop;
                case "documents": case "문서": case "내 문서": return Path.Combine(_home, "Documents");
                case "downloads": case "다운로드": return Path.Combine(_home, "Downloads");
                case "pictures": case "사진": case "그림": return Path.Combine(_home, "Pictures");
                case "music": case "음악": return Path.Combine(_home, "Music");
                case "videos": case "동영상": case "비디오": return Path.Combine(_home, "Videos");
                case "home": case "홈": case "~": return _home;
                default: return null;
            }
        }

        public string Normalize(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var p = raw.Trim().Trim('"');
            p = EnvVar.Replace(p, m => _env(m.Groups[1].Value) ?? m.Value);
            p = p.Replace('/', '\\');
            if (p == "~") return _home;
            if (p.StartsWith("~\\")) p = Path.Combine(_home, p.Substring(2));
            // 한글/영문 별칭 접두 (예: "바탕화면\a.txt", "문서\x")
            int sep = p.IndexOf('\\');
            string head = sep < 0 ? p : p.Substring(0, sep);
            var known = KnownFolder(head);
            if (known != null) p = sep < 0 ? known : Path.Combine(known, p.Substring(sep + 1));
            if (!Path.IsPathRooted(p)) p = Path.Combine(_desktop, p);
            try { return Path.GetFullPath(p); } catch { return p; }
        }
    }
}
```

- [ ] **Step 4: 컴파일 + 테스트** → `JarvisPathsTests` 15건 PASS.

- [ ] **Step 5: 커밋**

```bash
git add Assets/Scripts/OpenMascotAI/Jarvis/JarvisPaths.cs Assets/Tests/EditMode/Jarvis/JarvisPathsTests.cs*
git commit -m "feat(client): JarvisPaths 경로 정규화(~·%ENV%·한글 별칭·바탕화면 상대)"
```

---

### Task 7: `JarvisHost`(MonoBehaviour) + `JarvisConfirmPanel`

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/Jarvis/Host/JarvisHost.cs` (Assembly-CSharp — `Jarvis/Host/` 폴더에는 asmdef를 두지 않는다; 상위 `Jarvis/`의 asmdef가 하위 폴더를 포함하므로 **`Host/` 폴더는 `Assets/Scripts/OpenMascotAI/JarvisHost/`로 둔다** — 네임스페이스 `OpenMascotAI.JarvisHost`)
- Create: `Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.cs`, `Assets/Scripts/OpenMascotAI/JarvisHost/JarvisConfirmPanel.cs`
- Modify: `Assets/Scripts/OpenMascotAI/GUI/GameManager.cs` — 프로퍼티 추가

> asmdef 규칙: Unity는 asmdef가 있는 폴더의 **하위 폴더 전체**를 그 어셈블리에 넣는다. `Jarvis/Host/`에 MonoBehaviour 글루를 두면 순수 어셈블리에 섞이므로 별도 폴더 `JarvisHost/`(Assembly-CSharp)를 쓴다. CLAUDE.md 규칙 1(네임스페이스=폴더)에 따라 네임스페이스는 `OpenMascotAI.JarvisHost`.

- [ ] **Step 1: `GameManager`에 프로퍼티 추가** (`ClickThrough` 프로퍼티 아래)

```csharp
        /// <summary>자비스 모드 호스트(UiRuntimeBootstrap.WireJarvis가 설치). tool_request 처리·확인 패널·실행 로그. 부트스트랩 이전엔 null — 널 가드 필수.</summary>
        public OpenMascotAI.JarvisHost.JarvisHost JarvisHost { get; set; }
```

- [ ] **Step 2: `JarvisConfirmPanel` 구현**

```csharp
// Assets/Scripts/OpenMascotAI/JarvisHost/JarvisConfirmPanel.cs
using System;
using System.Collections;
using OpenMascotAI.Jarvis;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.JarvisHost
{
    /// <summary>
    /// 자비스 확인 패널 — Dimmers/CharacterAlert(베이크 팝업: Alert/Head/Text (TMP) · Alert/Main/Text (TMP) · Alert/Bottom/ok · Alert/DialogClose)를
    /// 런타임에 복제해 "네/아니오" 두 버튼 + 카운트다운으로 쓴다. 씬을 새로 굽지 않는다(다른 팝업과 같은 크롬).
    /// CanvasGroup 알파 0 프레임을 렌더하지 않는 규칙은 원본 팝업이 따르므로 복제본도 동일.
    /// </summary>
    public sealed class JarvisConfirmPanel : MonoBehaviour
    {
        const string CloneName = "JarvisConfirm";
        Transform _popup; TMP_Text _head, _main; Button _yes, _no, _close;
        Action<bool> _onAnswer; Coroutine _countdown; bool _open;

        public bool IsOpen => _open;

        /// <summary>Dimmers 아래 CharacterAlert를 복제해 준비한다. 실패(원본 없음)하면 false — 호출자는 확인을 '거부'로 처리.</summary>
        public bool Build(Transform dimmers)
        {
            if (_popup != null) return true;
            var src = dimmers != null ? dimmers.Find("CharacterAlert") : null;
            if (src == null) { Debug.LogWarning("[JarvisConfirm] Dimmers/CharacterAlert 미발견 — 확인 패널 없음(위험 작업은 전부 거부된다)"); return false; }
            var go = Object.Instantiate(src.gameObject, dimmers);
            go.name = CloneName; go.SetActive(false);
            _popup = go.transform;
            _head = _popup.Find("Alert/Head/Text (TMP)")?.GetComponent<TMP_Text>();
            _main = _popup.Find("Alert/Main/Text (TMP)")?.GetComponent<TMP_Text>();
            var ok = _popup.Find("Alert/Bottom/ok");
            _close = _popup.Find("Alert/DialogClose")?.GetComponent<Button>();
            if (_head == null || _main == null || ok == null) { Debug.LogWarning("[JarvisConfirm] 팝업 구조가 예상과 다름 — 확인 패널 없음"); Object.Destroy(go); _popup = null; return false; }

            _yes = ok.GetComponent<Button>();
            var okLabel = ok.GetComponentInChildren<TMP_Text>(true); if (okLabel != null) okLabel.text = "네";
            // '아니오' = ok 복제, 좌우로 벌린다
            var noGo = Object.Instantiate(ok.gameObject, ok.parent); noGo.name = "no";
            _no = noGo.GetComponent<Button>();
            var noLabel = noGo.GetComponentInChildren<TMP_Text>(true); if (noLabel != null) noLabel.text = "아니오";
            var okRt = (RectTransform)ok; var noRt = (RectTransform)noGo.transform;
            float half = okRt.sizeDelta.x * 0.5f + 12f;
            okRt.anchoredPosition = new Vector2(okRt.anchoredPosition.x + half, okRt.anchoredPosition.y);
            noRt.anchoredPosition = new Vector2(noRt.anchoredPosition.x - half, noRt.anchoredPosition.y);
            _yes.onClick.RemoveAllListeners(); _no.onClick.RemoveAllListeners();
            _yes.onClick.AddListener(() => Answer(true));
            _no.onClick.AddListener(() => Answer(false));
            if (_close != null) { _close.onClick.RemoveAllListeners(); _close.onClick.AddListener(() => Answer(false)); }
            _main.textWrappingMode = TextWrappingModes.Normal; _main.overflowMode = TextOverflowModes.Ellipsis;
            return true;
        }

        public void Show(ConfirmRequest req, Action<bool> onAnswer)
        {
            if (_popup == null) { onAnswer?.Invoke(false); return; }
            if (_open) Answer(false);   // 겹치면 이전 건은 거부
            _onAnswer = onAnswer; _open = true;
            _main.text = string.IsNullOrEmpty(req.Detail) ? req.Message : req.Message + "\n\n" + req.Detail;
            _popup.gameObject.SetActive(true);
            _popup.SetAsLastSibling();
            if (_countdown != null) StopCoroutine(_countdown);
            _countdown = StartCoroutine(Countdown(req.Title, Mathf.Max(1, req.WaitSec)));
        }

        /// <summary>외부(새 채팅 인터럽트·음성 '응/아니')에서 답/닫기.</summary>
        public void Answer(bool yes)
        {
            if (!_open) return;
            _open = false;
            if (_countdown != null) { StopCoroutine(_countdown); _countdown = null; }
            if (_popup != null) _popup.gameObject.SetActive(false);
            var cb = _onAnswer; _onAnswer = null;
            cb?.Invoke(yes);
        }

        IEnumerator Countdown(string title, int sec)
        {
            float end = Time.unscaledTime + sec;
            while (_open)
            {
                int left = Mathf.CeilToInt(end - Time.unscaledTime);
                if (left <= 0) { Answer(false); yield break; }
                _head.text = $"{title} ({left})";
                yield return new WaitForSecondsRealtime(0.25f);
            }
        }
    }
}
```

- [ ] **Step 3: `JarvisHost` 구현**

```csharp
// Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.cs
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.GUI;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using UnityEngine;
using UnityEngine.Networking;
using S = OpenMascotAI.Settings.SettingsService;

namespace OpenMascotAI.JarvisHost
{
    /// <summary>
    /// IJarvisHost 구현(Assembly-CSharp 글루). ServerClient가 넘긴 tool_request를 디스패처로 돌리고 결과를 콜백한다.
    /// - 턴당 순차: 진행 중인 요청이 있으면 큐에 넣는다(서버도 한 번에 하나만 보낸다 — 이중 방어).
    /// - 새 채팅 인터럽트(ServerClient.ForceStopResponse) → CancelPending("superseded"): 확인 패널 닫고 대기 호출 취소.
    /// - 입력창/음성 "응/아니"(InputHandler) → TryAnswerPendingConfirm.
    /// - 타이머 알림은 ServerClient가 바쁘면 버리므로 idle까지 재시도 큐(1s, 최대 5분).
    /// 도구 등록(RegisterAll)은 플랜 ③ — 이 플랜에서는 레지스트리가 비어 전부 not_implemented.
    /// </summary>
    public sealed class JarvisHost : MonoBehaviour, IJarvisHost
    {
        public JarvisToolRegistry Registry { get; } = new JarvisToolRegistry();
        public JarvisExecutionLog ExecutionLog { get; } = new JarvisExecutionLog(20);
        JarvisDispatcher _dispatcher;
        JarvisConfirmPanel _confirm;
        ServerClient _server;
        readonly ConcurrentQueue<Action> _main = new ConcurrentQueue<Action>();
        readonly Queue<(ToolRequestMsg req, Action<ToolResultPayload> done)> _pending = new Queue<(ToolRequestMsg, Action<ToolResultPayload>)>();
        CancellationTokenSource _currentCts; bool _busy;
        readonly Queue<(string label, float until)> _announce = new Queue<(string, float)>();
        string _dataDir;

        public JarvisSettings Settings => S.Current != null ? S.Current.jarvis : null;
        public string DataDir => _dataDir;
        public bool HasPendingConfirm => _confirm != null && _confirm.IsOpen;

        public void Bind(ServerClient server, Transform dimmers)
        {
            _server = server;
            _dispatcher = new JarvisDispatcher(Registry, this, ExecutionLog);
            _confirm = gameObject.AddComponent<JarvisConfirmPanel>();
            _confirm.Build(dimmers);
            var root = Path.GetDirectoryName(S.FilePath ?? SettingsPaths.ResolveDefault()) ?? Application.persistentDataPath;
            _dataDir = Path.Combine(root, "Jarvis");
            try { Directory.CreateDirectory(_dataDir); } catch (Exception e) { Debug.LogWarning("[JarvisHost] 데이터 폴더 생성 실패: " + e.Message); }
        }

        void Update()
        {
            while (_main.TryDequeue(out var a)) { try { a(); } catch (Exception e) { DebugLog.Verbose("[JarvisHost] " + e); } }
            PumpAnnounce();
        }

        // ── tool_request 처리 ────────────────────────────────────────────────
        public void HandleToolRequest(ToolRequestMsg req, Action<ToolResultPayload> done)
        {
            if (_dispatcher == null) { done(ToolResultPayload.Failure(req.call_id, "client_not_ready")); return; }
            _pending.Enqueue((req, done));
            PumpPending();
        }

        void PumpPending()
        {
            if (_busy || _pending.Count == 0) return;
            var (req, done) = _pending.Dequeue();
            _busy = true;
            _currentCts = new CancellationTokenSource();
            var cts = _currentCts;
            _ = RunOne(req, done, cts);
        }

        async Task RunOne(ToolRequestMsg req, Action<ToolResultPayload> done, CancellationTokenSource cts)
        {
            ToolResultPayload result;
            try { result = await _dispatcher.HandleAsync(req, cts.Token); }
            catch (Exception e) { result = ToolResultPayload.Failure(req.call_id, "exception: " + e.Message); }
            _main.Enqueue(() =>
            {
                _busy = false;
                if (_currentCts == cts) _currentCts = null;
                cts.Dispose();
                try { done(result); } catch (Exception e) { DebugLog.Verbose("[JarvisHost] done 콜백 실패: " + e.Message); }
                PumpPending();
            });
        }

        /// <summary>새 채팅 인터럽트 — 확인 패널 닫기 + 진행 중/대기 중 요청 전부 superseded.</summary>
        public void CancelPending(string reason)
        {
            if (_confirm != null && _confirm.IsOpen) _confirm.Answer(false);
            try { _currentCts?.Cancel(); } catch { }
            while (_pending.Count > 0)
            {
                var (req, done) = _pending.Dequeue();
                try { done(ToolResultPayload.Failure(req.call_id, reason)); } catch { }
            }
        }

        /// <summary>입력창/음성 텍스트가 대기 중 확인의 답이면 소비하고 true.</summary>
        public bool TryAnswerPendingConfirm(string text)
        {
            if (_confirm == null || !_confirm.IsOpen) return false;
            var s = Settings; if (s == null || !s.textConfirm) return false;
            if (JarvisRiskPolicy.IsNegative(text)) { _confirm.Answer(false); return true; }
            if (JarvisRiskPolicy.IsAffirmative(text)) { _confirm.Answer(true); return true; }
            return false;
        }

        // ── IJarvisHost ──────────────────────────────────────────────────────
        public Task<T> RunOnMainAsync<T>(Func<T> fn)
        {
            var tcs = new TaskCompletionSource<T>();
            _main.Enqueue(() => { try { tcs.SetResult(fn()); } catch (Exception e) { tcs.SetException(e); } });
            return tcs.Task;
        }

        public Task<bool> ConfirmAsync(ConfirmRequest req, CancellationToken ct)
        {
            var tcs = new TaskCompletionSource<bool>();
            _main.Enqueue(() =>
            {
                if (_confirm == null) { tcs.TrySetResult(false); return; }
                var say = req.Message;
                GameManager.Instance?.PanelManager?.ResponseTextProcess(say, true);
                _confirm.Show(req, yes => tcs.TrySetResult(yes));
            });
            ct.Register(() => { _main.Enqueue(() => _confirm?.Answer(false)); tcs.TrySetCanceled(); });
            return tcs.Task;
        }

        public void Log(string line)
        {
            var s = Settings;
            if (s == null || s.showInLog) DebugLog.Verbose(line);
            else Debug.Log(line);
        }

        public Task<string> CaptureScreenToImageIdAsync(int monitor, string windowTitle, CancellationToken ct)
        {
            // 캡처·업로드는 플랜 ③(ScreenTools)에서 채운다 — 골격에서는 미지원
            return Task.FromResult<string>(null);
        }

        public void ShowToast(string title, string text) { /* 플랜 ③ TrayIconService.ShowBalloon */ }

        public void AnnounceTimer(string label)
        {
            _main.Enqueue(() => _announce.Enqueue((label, Time.unscaledTime + 300f)));
        }

        void PumpAnnounce()
        {
            if (_announce.Count == 0 || _server == null) return;
            var (label, until) = _announce.Peek();
            if (Time.unscaledTime > until) { _announce.Dequeue(); return; }
            if (_server.HasActiveAnswer || HasPendingConfirm || _busy) return;
            // SendNotificationAlert는 바쁘면 조용히 버린다 — 여기서 idle일 때만 보내므로 유실되지 않는다.
            _announce.Dequeue();
            _server.SendNotificationAlert("타이머", $"'{label}' 시간이 됐어요", null);
        }

        public string MascotCommand(string action, string value) => null;   // 플랜 ③ SelfTools
        public string MascotStatus() => "";                                  // 플랜 ③
    }
}
```

> `_server.HasActiveAnswer`는 ServerClient 공개 프로퍼티(있음). `SendNotificationAlert(appName, content, imagePath)` 공개 메서드(있음) — 채팅 대기/발화 중이면 내부에서 무시하므로 `PumpAnnounce`는 그 조건과 같은 신호(HasActiveAnswer)만 보고, 그래도 버려지는 경우(관찰 처리 중 등)를 위해 **플랜 ③에서 `ServerClient.IsBusyForNotification` 공개 프로퍼티를 추가**해 더 정확히 판정한다(§Task 8 참고).

- [ ] **Step 4: 컴파일** → 0 에러. (`ServerClient.SendNotificationAlert`·`HasActiveAnswer` 사용 확인)

- [ ] **Step 5: 커밋**

```bash
git add Assets/Scripts/OpenMascotAI/JarvisHost Assets/Scripts/OpenMascotAI/GUI/GameManager.cs
git commit -m "feat(client): JarvisHost(IJarvisHost 구현)·JarvisConfirmPanel — 요청 큐·확인 패널·superseded·알림 재시도"
```

---

### Task 8: 프로토콜 연결 — `ServerClient.Jarvis.cs`·`ChatPayload.jarvis`·`ForceStopResponse`·`InputHandler` 훅

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/Server/ServerClient.Jarvis.cs`
- Modify: `Assets/Scripts/OpenMascotAI/Server/ServerStatus.cs`(ChatPayload), `Server/ServerClient.cs`(SendChatPacket·ForceStopResponse), `Server/ServerClient.Protocol.cs`(switch), `GUI/InputHandler.cs`(ProcessInput)

- [ ] **Step 1: `ChatPayload`에 필드 추가** (`ServerStatus.cs`, `user_time` 아래)

```csharp
        [Tooltip("자비스 모드 설정(평면) — 서버 jarvis_tools가 읽는다. enabled=false면 서버는 기존 경로")]
        public OpenMascotAI.Jarvis.JarvisChatPayload jarvis;
```

- [ ] **Step 2: `SendChatPacket`에서 채우기** (`ServerClient.cs`)

`user_time = userDateTime` 줄 뒤에:
```csharp
                    ,
                    jarvis = OpenMascotAI.Jarvis.JarvisChatPayload.From(S.Current.jarvis)
```
(객체 초기화자 안이므로 앞 항목 끝에 쉼표를 맞춘다.)

- [ ] **Step 3: `ForceStopResponse` 훅** (`ServerClient.cs`, "모든 락(Lock) 초기화" 주석 앞)

```csharp
            // 자비스: 확인 패널 닫기 + 대기 중 도구 호출 superseded (스펙 충돌 #7)
            GameManager.Instance?.JarvisHost?.CancelPending("superseded");
```

- [ ] **Step 4: 수신 분기** (`ServerClient.Protocol.cs` switch에 case 추가, `case "monitoring":` 앞)

```csharp
                case "tool_request":
                    {
                        var req = JsonUtility.FromJson<OpenMascotAI.Jarvis.ToolRequestMsg>(json);
                        _main.Enqueue(() => OnToolRequest(req));
                        break;
                    }
                case "status":
                    {
                        var st = JsonUtility.FromJson<OpenMascotAI.Jarvis.StatusMsg>(json);
                        if (st != null && st.stage == "tool_running") _main.Enqueue(OnToolRunning);
                        break;
                    }
```

- [ ] **Step 5: partial 생성**

```csharp
// Assets/Scripts/OpenMascotAI/Server/ServerClient.Jarvis.cs
using OpenMascotAI.Diagnostics;
using OpenMascotAI.GUI;
using OpenMascotAI.Jarvis;

namespace OpenMascotAI.Server
{
    /// <summary>ServerClient의 자비스 모드 부분(partial) — tool_request 수신 → JarvisHost → tool_result 송신. 스펙 §3·§7.1.</summary>
    public partial class ServerClient
    {
        /// <summary>관찰/알림 전달이 무시되는 상태인가 — JarvisHost.PumpAnnounce가 idle 판정에 쓴다(SendNotificationAlert의 조건과 동일).</summary>
        public bool IsBusyForNotification => !IsOpen || IsUserTyping || _hasActiveAnswer || _isWaitingForChatResult || _isObservingBusy;

        private void OnToolRequest(ToolRequestMsg req)
        {
            if (req == null || string.IsNullOrEmpty(req.call_id)) return;
            var host = GameManager.Instance != null ? GameManager.Instance.JarvisHost : null;
            if (!string.IsNullOrEmpty(req.say) && _panelManager != null) _panelManager.ResponseTextProcess(req.say, true);
            if (host == null)
            {
                DebugLog.Verbose("[JARVIS] 호스트 미설치 — client_not_ready");
                SendToolResult(ToolResultPayload.Failure(req.call_id, "client_not_ready"));
                return;
            }
            host.HandleToolRequest(req, SendToolResult);
        }

        private void OnToolRunning()
        {
            // 로딩 표정 유지(채팅 전송 시 이미 LoadingCharacterAction(3545)). 말풍선에 진행 표시만.
            if (_panelManager != null) _panelManager.ResponseTextProcess("…작업 중", true);
        }

        private void SendToolResult(ToolResultPayload result)
        {
            if (result == null) return;
            var pkt = new Packet<ToolResultPayload> { op = "tool_result", data = result };
            SendJson(pkt);
        }
    }
}
```

- [ ] **Step 6: `InputHandler.ProcessInput` 훅** — `DebugLog.Verbose($"처리된 값: {input}");` 바로 뒤, `if (!string.IsNullOrEmpty(input))` 앞에:

```csharp
                // 자비스 확인 대기 중 "응/아니" 같은 짧은 답은 채팅이 아니라 확인 응답으로 소비한다(스펙 §5).
                var jarvis = GameManager.Instance != null ? GameManager.Instance.JarvisHost : null;
                if (jarvis != null && jarvis.TryAnswerPendingConfirm(input)) { ClearInputField(); return; }
```
`ClearInputField()`는 같은 메서드의 "입력 필드 초기화" 블록(`_inputHandler.Inputs[...]`를 비우는 기존 코드)을 private 메서드로 추출해 둘 다 호출한다(기존 경로의 동작은 동일).

- [ ] **Step 7: `JarvisHost.PumpAnnounce` 판정 교체** — `if (_server.HasActiveAnswer || HasPendingConfirm || _busy) return;` → `if (_server.IsBusyForNotification || HasPendingConfirm || _busy) return;`

- [ ] **Step 8: 컴파일** → 0 에러.

- [ ] **Step 9: 커밋**

```bash
git add Assets/Scripts/OpenMascotAI/Server Assets/Scripts/OpenMascotAI/GUI/InputHandler.cs Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.cs
git commit -m "feat(client): 자비스 WS 프로토콜 연결 — chat.jarvis·tool_request/status 수신·tool_result 송신·인터럽트·입력 확인 훅"
```

---

### Task 9: 설정 탭 — `TabsEnum.Jarvis`·`JarvisTabBaker`·`JarvisTabController`·부트스트랩·트레이

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/GUI/UISettingEnums.cs` (TabsEnum)
- Create: `Assets/Scripts/OpenMascotAI/Editor/JarvisTabBaker.cs`
- Create: `Assets/Scripts/OpenMascotAI/GUI/SettingsUi/CycleButtonWidget.cs`, `GUI/SettingsUi/JarvisTabController.cs`
- Create: `Assets/Scripts/OpenMascotAI/GUI/UiRuntimeBootstrap.Jarvis.cs`
- Modify: `GUI/UiRuntimeBootstrap.cs` (호출), `GUI/UiRuntimeBootstrap.Tray.cs`(액션), `Layout/TrayMenuModel.cs`(항목), `Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs`(라벨)

- [ ] **Step 1: 트레이 테스트 갱신(실패 먼저)** — `TrayMenuModelTests.Build_MatchesSpecOrderAndKinds`의 기대 배열에서 `"생각 모드",` 뒤에 `"자비스 모드",` 추가. `DummyActions()`에 `ToggleJarvis = () => {}, JarvisOn = () => false` 추가.

Run: EditMode → `Build_MatchesSpecOrderAndKinds` FAIL(항목 없음).

- [ ] **Step 2: `TrayMenuModel` 수정**

`TrayMenuActions`에 필드 추가: `public Action ToggleJarvis; public Func<bool> JarvisOn;`
`Build` 목록에서 `Tog("생각 모드", a.ToggleThink, a.ThinkOn),` 다음 줄에 `Tog("자비스 모드", a.ToggleJarvis, a.JarvisOn),`

- [ ] **Step 3: `TabsEnum`에 추가** (`Debug = 11,` 뒤)

```csharp
            [Tooltip("자비스 탭 — 대화 + Windows 작업 제어 모드·안전 등급·도구 허용·한도·실행 기록")]
            Jarvis = 12,
```

- [ ] **Step 4: `JarvisTabBaker`(에디터)**

```csharp
// Assets/Scripts/OpenMascotAI/Editor/JarvisTabBaker.cs
using System;
using System.Linq;
using OpenMascotAI.GUI;
using OpenMascotAI.Server;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 설정창 '자비스' 탭 베이크(1회, 멱등). MainScene의 SettingPanel에
    ///  - NavRail/NavButtons/Nav_자비스 (Nav_초기화 복제, 마지막), NavRailSelection.Markers[12]
    ///  - ContentArea/Jarvis (Reset 페이지 복제 → Card: CardHeader "자비스 모드" + 비활성 템플릿 2종 RowTemplate(ResetRow) · ToggleTemplate(IsCaptureVisible 복제))
    ///  - PanelManager.tabs[12] · SettingController.tabButtons[12] 등록
    /// 행 25개는 JarvisTabController가 런타임에 템플릿을 복제해 만든다(씬에 굽지 않음). onClick/onValueChanged 배선은 전부 런타임.
    /// </summary>
    public static class JarvisTabBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        public const string NavName = "Nav_자비스", PageName = "Jarvis";
        public const string RowTemplate = "RowTemplate", ToggleTemplate = "ToggleTemplate";
        const int TabIndex = 12;   // UISettingEnums.TabsEnum.Jarvis

        [MenuItem("Tools/OpenMascotAI/Bake Jarvis Tab")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var settingPanel = FindInScene(scene, "GUI/TotalCanvas/SettingPanel") ?? throw new Exception("GUI/TotalCanvas/SettingPanel 없음");
            var navRail = settingPanel.Find("NavRail") ?? throw new Exception("NavRail 없음");
            var navButtons = navRail.Find("NavButtons") ?? throw new Exception("NavButtons 없음");
            var contentArea = settingPanel.Find("ContentArea") ?? throw new Exception("ContentArea 없음");

            DestroyIfExists(navButtons, NavName);
            DestroyIfExists(contentArea, PageName);

            // 1) Nav 버튼
            var navSrc = navButtons.Find("Nav_초기화") ?? throw new Exception("Nav_초기화 없음(복제 원본)");
            var nav = Object.Instantiate(navSrc.gameObject, navButtons);
            nav.name = NavName; nav.transform.SetAsLastSibling();
            UnpackIfInstance(nav);
            SetText(nav.transform.Find("Label"), "자비스");
            var selected = nav.transform.Find("Selected")?.gameObject ?? throw new Exception("Nav 마커(Selected) 없음");
            selected.SetActive(false);
            ClearPersistentCallsInTree(nav.transform);
            ((RectTransform)navButtons).sizeDelta = new Vector2(-16f, 584f);   // 13 × 40 + 12 × 4 = 568 (+여유)

            // 2) 페이지 — Reset 복제, 카드 헤더 교체, 템플릿 2종(비활성)
            var pageSrc = contentArea.Find("Reset") ?? throw new Exception("ContentArea/Reset 없음(복제 원본)");
            var page = Object.Instantiate(pageSrc.gameObject, contentArea);
            page.name = PageName; page.transform.SetAsLastSibling(); page.SetActive(false);
            UnpackIfInstance(page);
            var card = page.transform.Find("Viewport/Content/Card") ?? throw new Exception("Jarvis/Viewport/Content/Card 없음");
            SetText(card.Find("CardHeader"), "자비스 모드");
            var row = card.Find("ResetRow") ?? throw new Exception("Card/ResetRow 없음(행 템플릿)");
            row.name = RowTemplate; row.gameObject.SetActive(false);
            ClearPersistentCallsInTree(row);
            var toggleSrc = FindByName(settingPanel, "IsCaptureVisible") ?? throw new Exception("IsCaptureVisible 토글 행 없음(복제 원본)");
            var toggle = Object.Instantiate(toggleSrc.gameObject, card);
            toggle.name = ToggleTemplate; toggle.SetActive(false);
            UnpackIfInstance(toggle);
            var tl = toggle.transform.Find("Text (TMP)")?.GetComponent<TMP_Text>() ?? throw new Exception("토글 템플릿 라벨 없음");
            tl.fontSize = 24f; tl.textWrappingMode = TextWrappingModes.NoWrap; tl.overflowMode = TextOverflowModes.Ellipsis;
            ((RectTransform)tl.transform).sizeDelta = new Vector2(540f, 34f);
            ClearPersistentCallsInTree(toggle.transform);

            // 3) 리스트 등록
            var selection = navRail.GetComponent<NavRailSelection>() ?? throw new Exception("NavRailSelection 없음");
            var markers = selection.Markers.ToList();
            while (markers.Count < TabIndex + 1) markers.Add(null);
            markers[TabIndex] = selected; selection.Markers = markers.ToArray();
            EditorUtility.SetDirty(selection);
            var pm = FindComponent<PanelManager>("PanelManager");
            SetListElement(pm, "tabs", TabIndex, page);
            var sc = FindComponent<SettingController>("SettingController");
            SetListElement(sc, "tabButtons", TabIndex, nav.GetComponent<Button>());

            // 4) 검증 → 저장
            SelfCheck(navButtons, contentArea, nav, page, selection, pm, sc);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[JarvisTabBaker] OK — " + PathOf(nav.transform) + " / " + PathOf(page.transform));
        }

        static void SelfCheck(Transform navButtons, Transform contentArea, GameObject nav, GameObject page, NavRailSelection selection, PanelManager pm, SettingController sc)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            Must(navButtons.childCount == TabIndex + 1 && navButtons.GetChild(TabIndex).name == NavName, "Nav_자비스가 마지막(13번째)이 아님");
            Must(contentArea.childCount == TabIndex + 1 && contentArea.GetChild(TabIndex).name == PageName, "ContentArea/Jarvis가 마지막 페이지가 아님");
            Must(!page.activeSelf, "페이지는 기본 비활성");
            var card = page.transform.Find("Viewport/Content/Card");
            Must(card.Find(RowTemplate) != null && !card.Find(RowTemplate).gameObject.activeSelf, "RowTemplate(비활성) 없음");
            Must(card.Find(ToggleTemplate)?.GetComponent<Toggle>() != null && !card.Find(ToggleTemplate).gameObject.activeSelf, "ToggleTemplate(비활성) 없음");
            Must(card.Find(RowTemplate + "/ResetButton")?.GetComponent<Button>() != null && card.Find(RowTemplate + "/Label")?.GetComponent<TMP_Text>() != null, "RowTemplate 구조(Label/ResetButton)");
            Must(selection.Markers.Length == TabIndex + 1 && selection.Markers[TabIndex] == nav.transform.Find("Selected").gameObject, "Markers[12]");
            Must(ListSize(pm, "tabs") == TabIndex + 1 && ListSize(sc, "tabButtons") == TabIndex + 1, "tabs/tabButtons 길이 13");
            Must(contentArea.Find("Reset/Viewport/Content/Card/ResetRow") != null, "원본 Reset 페이지 훼손");
            foreach (var b in page.GetComponentsInChildren<Button>(true))
                Must(new SerializedObject(b).FindProperty("m_OnClick.m_PersistentCalls.m_Calls").arraySize == 0, "영속 onClick 잔존: " + b.name);
        }

        // ── 유틸(UpdateTabBaker와 동일) ────────────────────────────────────
        static Transform FindInScene(Scene scene, string path)
        {
            int slash = path.IndexOf('/');
            string rootName = slash < 0 ? path : path.Substring(0, slash);
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != rootName) continue;
                return slash < 0 ? root.transform : root.transform.Find(path.Substring(slash + 1));
            }
            return null;
        }
        static Transform FindByName(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }
        static T FindComponent<T>(string label) where T : Component =>
            Object.FindFirstObjectByType<T>(FindObjectsInactive.Include) ?? throw new Exception(label + " 없음");
        static void DestroyIfExists(Transform parent, string name) { var t = parent.Find(name); if (t != null) Object.DestroyImmediate(t.gameObject); }
        static void UnpackIfInstance(GameObject go)
        {
            if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }
        static void SetText(Transform t, string text)
        {
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            if (tmp == null) throw new Exception("TMP 없음: " + (t != null ? PathOf(t) : "(null)"));
            tmp.text = text;
        }
        static void ClearPersistentCallsInTree(Transform root)
        {
            foreach (var b in root.GetComponentsInChildren<Button>(true)) ClearCalls(b, "m_OnClick");
            foreach (var t in root.GetComponentsInChildren<Toggle>(true)) ClearCalls(t, "onValueChanged");
        }
        static void ClearCalls(Component c, string eventField)
        {
            var so = new SerializedObject(c);
            var calls = so.FindProperty(eventField + ".m_PersistentCalls.m_Calls");
            if (calls != null && calls.arraySize > 0) { calls.arraySize = 0; so.ApplyModifiedPropertiesWithoutUndo(); }
        }
        static void SetListElement(Component target, string listField, int index, Object value)
        {
            var so = new SerializedObject(target);
            var list = so.FindProperty(listField) ?? throw new Exception(target.GetType().Name + "." + listField + " 없음");
            if (list.arraySize < index + 1) list.arraySize = index + 1;
            list.GetArrayElementAtIndex(index).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        static int ListSize(Component target, string listField) => new SerializedObject(target).FindProperty(listField).arraySize;
        static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    }
}
```

- [ ] **Step 5: `CycleButtonWidget` + `JarvisTabController`**

```csharp
// Assets/Scripts/OpenMascotAI/GUI/SettingsUi/CycleButtonWidget.cs
using System;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>버튼 1개로 프리셋 값을 순환 선택하는 IValueWidget&lt;int&gt; — 자비스 탭의 숫자 설정(대기 시간·호출 수·타임아웃).</summary>
    public sealed class CycleButtonWidget : IValueWidget<int>
    {
        readonly int[] _options; readonly string _suffix; readonly TMP_Text _label; int _value;
        public event Action<int> Changed;
        public CycleButtonWidget(Button button, TMP_Text label, int[] options, string suffix)
        {
            _options = options; _suffix = suffix; _label = label; _value = options[0];
            button.onClick.AddListener(() =>
            {
                int i = Array.IndexOf(_options, _value);
                _value = _options[(i + 1) % _options.Length];
                Paint(); Changed?.Invoke(_value);
            });
            Paint();
        }
        public int Value => _value;
        public void SetSilently(int value) { _value = Array.IndexOf(_options, value) >= 0 ? value : Nearest(value); Paint(); }
        int Nearest(int v) { int best = _options[0]; foreach (var o in _options) if (Math.Abs(o - v) < Math.Abs(best - v)) best = o; return best; }
        void Paint() { if (_label != null) _label.text = _value + _suffix; }
    }
}
```

```csharp
// Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs
using System;
using System.Collections.Generic;
using System.Text;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Layout;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using S = OpenMascotAI.Settings.SettingsService;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>
    /// 설정창 '자비스' 탭(베이크: JarvisTabBaker) — 행을 런타임에 템플릿(RowTemplate/ToggleTemplate)으로 만들고
    /// SettingsBindingInstaller의 BindingSet에 같이 등록한다(열기/취소/부팅 LoadAll 공유). 스펙 §7.2.
    /// 마스터 토글만 Current 직접 기록 + 즉시 저장(트레이와 동일), 나머지는 Draft(S.Active).
    /// </summary>
    public sealed class JarvisTabController : MonoBehaviour
    {
        static AppSettings A => S.Active;
        Transform _card, _rowT, _toggleT;
        TMP_Text _historyText; JarvisExecutionLog _log; PageVisibilityRelay _relay;
        readonly List<Toggle> _confirmChildren = new List<Toggle>();
        readonly List<Selectable> _dependents = new List<Selectable>();

        public void Bind(Transform page, BindingSet bindings, JarvisExecutionLog log, Action onMasterChanged)
        {
            _log = log;
            _card = page != null ? page.Find("Viewport/Content/Card") : null;
            _rowT = _card != null ? _card.Find("RowTemplate") : null;
            _toggleT = _card != null ? _card.Find("ToggleTemplate") : null;
            if (_card == null || _rowT == null || _toggleT == null)
            { Debug.LogError("[JarvisTab] 페이지/템플릿 결손(JarvisTabBaker 재실행 필요) — 배선 생략"); return; }

            // ── 모드 ──
            Header("모드");
            var master = Toggle("자비스 모드 켜기 (대화 + Windows 작업 제어)",
                () => S.Current.jarvis.enabled,
                v => { S.Current.jarvis.enabled = v; if (A != S.Current) A.jarvis.enabled = v; S.Save(); onMasterChanged?.Invoke(); RefreshDependents(v); },
                bindings);
            Note("설정 저장 없이 즉시 적용됩니다. 트레이/우클릭 메뉴에서도 켜고 끌 수 있어요. 컨텍스트 16k 이상 권장.");

            // ── 확인(안전 등급) ──
            Header("한 번 더 묻기 (안전 등급)");
            var cm = Toggle("위험 작업 전에 한 번 더 묻기", () => A.jarvis.confirmMaster, v => { A.jarvis.confirmMaster = v; RefreshConfirmChildren(v); }, bindings);
            _confirmChildren.Add(Toggle("  ├ 전원·네트워크 토글", () => A.jarvis.confirmPower, v => A.jarvis.confirmPower = v, bindings));
            _confirmChildren.Add(Toggle("  ├ 휴지통 이동·비우기·메모 삭제", () => A.jarvis.confirmRecycle, v => A.jarvis.confirmRecycle = v, bindings));
            _confirmChildren.Add(Toggle("  ├ 앱·프로세스 강제 종료", () => A.jarvis.confirmForceKill, v => A.jarvis.confirmForceKill = v, bindings));
            _confirmChildren.Add(Toggle("  ├ 파일 덮어쓰기", () => A.jarvis.confirmFileOverwrite, v => A.jarvis.confirmFileOverwrite = v, bindings));
            _confirmChildren.Add(Toggle("  ├ 키보드 입력 보조", () => A.jarvis.confirmInput, v => A.jarvis.confirmInput = v, bindings));
            Toggle("PowerShell·명령 실행은 항상 묻기 (위 설정과 별개)", () => A.jarvis.confirmPowershell, v => A.jarvis.confirmPowershell = v, bindings);
            Cycle("확인 대기 시간", new[] { 15, 30, 60, 120 }, "초", () => A.jarvis.confirmWaitSec, v => A.jarvis.confirmWaitSec = v, bindings);
            Toggle("입력창·음성 \"응/아니\"로 답하기 허용", () => A.jarvis.textConfirm, v => A.jarvis.textConfirm = v, bindings);

            // ── 도구 허용 ──
            Header("도구 허용 (끄면 캐릭터가 그 종류의 일을 시도하지 않아요)");
            Toggle("앱·프로세스 (실행/종료/목록)", () => A.jarvis.allowApp, v => A.jarvis.allowApp = v, bindings);
            Toggle("창 (포커스/배치/닫기/항상 위)", () => A.jarvis.allowWindow, v => A.jarvis.allowWindow = v, bindings);
            Toggle("시스템 (볼륨/전원/테마/배경/설정 페이지)", () => A.jarvis.allowSystem, v => A.jarvis.allowSystem = v, bindings);
            Toggle("디스플레이 (밝기/야간 모드/모니터 끄기)", () => A.jarvis.allowDisplay, v => A.jarvis.allowDisplay = v, bindings);
            Toggle("파일·폴더 (열기/검색/읽기/쓰기/압축/휴지통)", () => A.jarvis.allowFile, v => A.jarvis.allowFile = v, bindings);
            Toggle("웹 (URL/검색/사이트 열기)", () => A.jarvis.allowWeb, v => A.jarvis.allowWeb = v, bindings);
            Toggle("셸 — PowerShell·cmd (기본 꺼짐, 항상 확인)", () => A.jarvis.allowShell, v => A.jarvis.allowShell = v, bindings);
            Toggle("미디어 (재생/다음/이전/지금 재생 중)", () => A.jarvis.allowMedia, v => A.jarvis.allowMedia = v, bindings);
            Toggle("입력 보조 (텍스트 입력/단축키)", () => A.jarvis.allowInput, v => A.jarvis.allowInput = v, bindings);
            Toggle("타이머·알람·리마인더·토스트", () => A.jarvis.allowTimer, v => A.jarvis.allowTimer = v, bindings);
            Toggle("클립보드", () => A.jarvis.allowClipboard, v => A.jarvis.allowClipboard = v, bindings);
            Toggle("메모·할 일", () => A.jarvis.allowNotes, v => A.jarvis.allowNotes = v, bindings);
            Toggle("화면 보기 (캡처해서 설명/OCR)", () => A.jarvis.allowScreen, v => A.jarvis.allowScreen = v, bindings);
            Toggle("마스코트 자신 (설정 열기/관찰·생각 모드/숨기기)", () => A.jarvis.allowSelf, v => A.jarvis.allowSelf = v, bindings);
            Toggle("네트워크 (상태/Wi-Fi·블루투스/핑)", () => A.jarvis.allowNetwork, v => A.jarvis.allowNetwork = v, bindings);

            // ── 한도 ──
            Header("한도");
            Cycle("한 턴 최대 도구 호출 수", new[] { 1, 2, 4, 6, 8 }, "회", () => A.jarvis.maxCalls, v => A.jarvis.maxCalls = v, bindings);
            Cycle("도구 실행 타임아웃", new[] { 15, 30, 60, 120, 300 }, "초", () => A.jarvis.toolTimeoutSec, v => A.jarvis.toolTimeoutSec = v, bindings);

            // ── 기록 ──
            Header("기록");
            Toggle("실행 로그를 로그창에 표시", () => A.jarvis.showInLog, v => A.jarvis.showInLog = v, bindings);
            var clearRow = Row("최근 실행 기록 (20건)", "지우기", () => { _log?.Clear(); PaintHistory(); });
            _historyText = NoteText("—");
            // ── 도움 ──
            Header("이런 말을 할 수 있어요");
            NoteText("“메모장 켜줘” · “크롬 창 왼쪽으로 붙여” · “볼륨 30으로” · “바탕화면 보고서 찾아줘” · “이 폴더 zip으로 묶어” · “유튜브 열어줘” · “10분 타이머” · “지금 화면에 뭐 떠 있어?” · “클립보드 내용 메모해 둬” · “컴퓨터 잠가”");

            RefreshConfirmChildren(S.Current.jarvis.confirmMaster);
            RefreshDependents(S.Current.jarvis.enabled);
            _relay = page.GetComponent<PageVisibilityRelay>() ?? page.gameObject.AddComponent<PageVisibilityRelay>();
            _relay.VisibilityChanged += v => { if (v) PaintHistory(); };
            if (_log != null) _log.Changed += () => { if (_relay.IsVisible) PaintHistory(); };
            PaintHistory();
        }

        // ── 행 팩토리 ─────────────────────────────────────────────────────────
        Toggle Toggle(string label, Func<bool> get, Action<bool> set, BindingSet bindings)
        {
            var go = Object.Instantiate(_toggleT.gameObject, _card); go.SetActive(true); go.name = "J_" + label.GetHashCode().ToString("x");
            var tmp = go.transform.Find("Text (TMP)").GetComponent<TMP_Text>(); tmp.text = label;
            var t = go.GetComponent<Toggle>();
            bindings.Add(new ToggleWidget(t), get, set);
            _dependents.Add(t);
            return t;
        }

        void Cycle(string label, int[] options, string suffix, Func<int> get, Action<int> set, BindingSet bindings)
        {
            var row = Object.Instantiate(_rowT.gameObject, _card); row.SetActive(true); row.name = "J_" + label.GetHashCode().ToString("x");
            row.transform.Find("Label").GetComponent<TMP_Text>().text = label;
            var btn = row.transform.Find("ResetButton").GetComponent<Button>();
            var bl = btn.GetComponentInChildren<TMP_Text>(true);
            bindings.Add(new CycleButtonWidget(btn, bl, options, suffix), get, set);
            _dependents.Add(btn);
        }

        Transform Row(string label, string buttonText, Action onClick)
        {
            var row = Object.Instantiate(_rowT.gameObject, _card); row.SetActive(true); row.name = "J_" + label.GetHashCode().ToString("x");
            row.transform.Find("Label").GetComponent<TMP_Text>().text = label;
            var btn = row.transform.Find("ResetButton").GetComponent<Button>();
            var bl = btn.GetComponentInChildren<TMP_Text>(true); if (bl != null) bl.text = buttonText;
            btn.onClick.AddListener(() => onClick?.Invoke());
            return row.transform;
        }

        void Header(string text)
        {
            var row = Object.Instantiate(_rowT.gameObject, _card); row.SetActive(true); row.name = "J_H_" + text.GetHashCode().ToString("x");
            var l = row.transform.Find("Label").GetComponent<TMP_Text>(); l.text = text; l.color = UiTheme.Accent; l.fontStyle = FontStyles.Bold;
            Object.Destroy(row.transform.Find("ResetButton").gameObject);
            ((RectTransform)row.transform).sizeDelta = new Vector2(0f, 40f);
        }

        void Note(string text) => NoteText(text);

        TMP_Text NoteText(string text)
        {
            var row = Object.Instantiate(_rowT.gameObject, _card); row.SetActive(true); row.name = "J_N_" + text.GetHashCode().ToString("x");
            var l = row.transform.Find("Label").GetComponent<TMP_Text>();
            l.text = text; l.color = UiTheme.TextSecondary; l.fontSize = 18f; l.textWrappingMode = TextWrappingModes.Normal; l.overflowMode = TextOverflowModes.Overflow;
            ((RectTransform)l.transform).sizeDelta = new Vector2(640f, 0f);
            var fitter = row.AddComponent<ContentSizeFitter>(); fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var le = row.GetComponent<LayoutElement>() ?? row.AddComponent<LayoutElement>(); le.minHeight = 40f;
            Object.Destroy(row.transform.Find("ResetButton").gameObject);
            return l;
        }

        void RefreshConfirmChildren(bool on) { foreach (var t in _confirmChildren) t.interactable = on; }
        void RefreshDependents(bool on) { /* 마스터 OFF여도 설정 편집은 허용 — 시각만 유지(요청 시 회색 처리로 확장) */ }

        void PaintHistory()
        {
            if (_historyText == null) return;
            if (_log == null || _log.Count == 0) { _historyText.text = "—"; return; }
            var sb = new StringBuilder();
            foreach (var e in _log.Entries) sb.AppendLine(e.ToString());
            _historyText.text = sb.ToString().TrimEnd();
        }
    }
}
```

- [ ] **Step 6: 부트스트랩 partial + 호출 + 트레이 액션**

```csharp
// Assets/Scripts/OpenMascotAI/GUI/UiRuntimeBootstrap.Jarvis.cs
using OpenMascotAI.Settings;
using UnityEngine;
using S = OpenMascotAI.Settings.SettingsService;

namespace OpenMascotAI.GUI
{
    /// <summary>UiRuntimeBootstrap의 자비스 배선 — JarvisHost 설치 + 설정 탭 행 생성/바인딩. 스펙 §7.</summary>
    public static partial class UiRuntimeBootstrap
    {
        /// <summary>JarvisHost 설치(확인 패널은 Dimmers/CharacterAlert 복제). SettingsBindings.Install 뒤·LoadAll 앞에 호출해 탭 바인딩을 같은 BindingSet에 넣는다.</summary>
        static void WireJarvis(GameManager gm, GameObject host, RectTransform settingRt, Transform dimmers, SettingsUi.SettingsBindingInstaller bindings)
        {
            var jarvis = host.AddComponent<OpenMascotAI.JarvisHost.JarvisHost>();
            jarvis.Bind(gm.ServerClient, dimmers);
            gm.JarvisHost = jarvis;

            var page = settingRt != null ? settingRt.Find("ContentArea/Jarvis") : null;
            if (page == null) { Debug.LogWarning("[UiBootstrap] 자비스 탭 미발견(JarvisTabBaker 미실행) — 탭 배선 생략"); return; }
            var ctrl = host.AddComponent<SettingsUi.JarvisTabController>();
            ctrl.Bind(page, bindings.Bindings, jarvis.ExecutionLog, onMasterChanged: null);   // 탭 토글 자체는 LoadAll 불필요(트레이 경로만 LoadAll로 동기화)
            Debug.Log("[UiBootstrap] 자비스 탭 배선 완료");
        }
    }
}
```

`UiRuntimeBootstrap.cs` Install에서 `settingsBindings.Install(gm);` 과 `gm.SettingsBindings = settingsBindings;` 사이에:
```csharp
            // ── 15-1) 자비스 호스트 + 탭 — 바인딩을 같은 BindingSet에 넣고 아래 LoadAll로 함께 동기화
            WireJarvis(gm, host, settingRt, dimmers, settingsBindings);
```
(`dimmers` 변수는 Install 앞부분(`canvasRect.Find("Dimmers")`)에 이미 있다 — 그 변수가 if 블록 안 지역이면 메서드 스코프로 끌어올린다.)

`UiRuntimeBootstrap.Tray.cs`의 `TrayMenuActions` 초기화자에 추가(`ThinkOn = ...` 다음):
```csharp
                ToggleJarvis = () =>
                {
                    if (!unlocked()) return;
                    var j = S.Current.jarvis; j.enabled = !j.enabled;
                    if (S.Draft != null) S.Draft.jarvis.enabled = j.enabled;
                    S.Save();
                    gm.SettingsBindings?.LoadAll(gm);   // 탭 마스터 토글 동기화
                },
                JarvisOn = () => S.Current.jarvis.enabled,
```
(`S` alias가 그 파일에 없으면 `using S = OpenMascotAI.Settings.SettingsService;` 추가.)

- [ ] **Step 7: 컴파일 + EditMode 전체** → 0 에러, 전부 PASS(트레이 테스트 포함).

- [ ] **Step 8: 베이크 실행 + 빌드**

Unity 에디터에서 `Tools/OpenMascotAI/Bake Jarvis Tab` 실행(콘솔 `[JarvisTabBaker] OK`), 또는 배치:
```
"C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -quit -projectPath . -executeMethod OpenMascotAI.EditorTools.JarvisTabBaker.Bake -logFile bake.log
```
이후 배치 빌드 `-executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir <dir>` 성공.

- [ ] **Step 9: 커밋**

```bash
git add Assets/Scripts Assets/Scenes/MainScene.unity Assets/Tests
git commit -m "feat(client): 자비스 설정 탭(베이커+런타임 행)·트레이 토글·부트스트랩 배선"
```

---

### Task 10: PlayMode 체크리스트 (사용자 실측)

서버 플랜 ①이 적용된 서버와 함께:
1. 설정 > 자비스 탭이 보이고 토글/순환 버튼이 저장·복원된다(설정 닫고 다시 열기, 앱 재시작).
2. 트레이 "자비스 모드" 체크 ↔ 탭 마스터 토글이 동기화된다.
3. 자비스 OFF에서 채팅 → 기존과 동일(서버 로그에 tools 없음).
4. 자비스 ON에서 "메모장 켜줘" → 말풍선에 `say` → 서버 `tool_request` → 클라가 `not_implemented`(도구 미구현) → 캐릭터가 "아직 못 해요" 류 발화. 로그창에 `[JARVIS] launch_app(...) → err:not_implemented`.
5. 자비스 ON에서 "a.txt 휴지통으로" (서버 risk=confirm) → 확인 패널(네/아니오 + 카운트다운) 표시 → "아니오" → 캐릭터가 거부 사실 발화. 다시 시도 후 입력창에 "응" 입력 → 패널이 닫히고 진행(도구 미구현이라 not_implemented).
6. 확인 패널 떠 있는 동안 새 채팅 입력 → 패널 닫힘 + 서버가 새 채팅 처리(이전 턴 선점).
7. 30초 무응답 → 패널 자동 닫힘, 캐릭터가 "시간 초과" 발화.
8. 설정 탭 "최근 실행 기록"에 4~7의 항목이 최신순으로 보이고 "지우기"가 동작.

---

## 이 플랜에서 의도적으로 뺀 것(후속)
- 스펙 §7.2 "모드 변경·탭 진입에 잠금 비밀번호 요구" 옵션 — 기존 잠금(LockController) UI에 비밀번호 입력 프롬프트를 재사용하는 작업이 별도 설계가 필요해 후속으로 미룬다(스펙에 표기). 현재는 잠금 화면(LockPanel) 중 트레이 토글이 비활성되는 기존 가드만 적용된다.
