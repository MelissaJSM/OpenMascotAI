# 자비스 반복 알림·포모도로 + 되돌리기(undo) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 자비스에 반복 알림(`repeat`)·포모도로(`start_pomodoro`)와 세션 되돌리기(`undo_last`/`list_undo`)를 넣는다. 스펙: `docs/superpowers/specs/2026-09-11-jarvis-recurring-undo-design.md`.

**Architecture:** 서버는 카탈로그(`Core/ai/jarvis_tools.py`)에 도구 3개·인자 1종만 추가한다(LoRA·프롬프트 불변). 클라이언트는 `TimerStore`가 반복·포모도로를 재예약하고, `ToolOutcome`에 역연산(`Undo`)을 실어 디스패처가 `JarvisUndoJournal`(세션 메모리, 20건)에 쌓는다. 되돌릴 수 있는 도구(파일 9종·배경·테마·볼륨·음소거·밝기)가 성공 시 역연산을 함께 돌려준다.

**Tech Stack:** Python 3.13 + pytest(서버, conda `projectLucia`), Unity 6000.3.5f2 C# NUnit EditMode(클라). 순수 로직은 `OpenMascotAI.Jarvis` asmdef(Unity 의존 없음).

---

## 공통 사항

- 브랜치: 리포 루트에서 `git checkout -b feature/jarvis-recurring-undo`. **작업 트리에 이전 세션의 미커밋 변경(서버 의존성 정리·setup 삭제·`error.png`)이 있다. 절대 `git add -A`/`git add .`를 쓰지 말고 이 계획이 명시한 파일만 `git add`한다.**
- 서버 테스트(작업 디렉터리 `OpenMascotAI_Server/`):
  `/c/Users/USERNAME/.conda/envs/projectLucia/python.exe -m pytest tests/ai -q`
- 클라 컴파일/테스트(작업 디렉터리 `OpenMascotAI_Client/`, Bash 도구, Unity 배치는 동시에 1개, `-runTests`에는 `-quit` 금지):
  ```bash
  U="/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe"
  "$U" -batchmode -quit -projectPath . -logFile build.log; grep -c "error CS" build.log
  "$U" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Jarvis.Tests.<클래스>" -testResults results.xml -logFile test.log; grep -c "error CS" test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1; grep -o '<test-case[^>]*result="Failed"[^>]*' results.xml | grep -o 'fullname="[^"]*"'
  ```
  기준선(2026-09-10): EditMode 1699/1700(서드파티 `OrtUnityEnvTest.GetOrtLibPathExists` 1건 기존 실패).
- 새 `.cs` 파일을 만들면 Unity가 `.meta`를 생성한다 — 컴파일 1회 뒤 `.meta`도 함께 커밋한다.
- 커밋 메시지 끝에 붙일 꼬리:
  ```
  Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_01NdSBHiY3eqzLD2KLLkMZ12
  ```

## 파일 구조

| 파일 | 책임 |
|---|---|
| `OpenMascotAI_Server/Core/ai/jarvis_tools.py` | 카탈로그: `repeat` 인자, `start_pomodoro`, `undo_last`, `list_undo` |
| `OpenMascotAI_Server/tests/ai/test_web_tools.py`, `test_jarvis_tools.py` | 개수·계약·토큰 예산 테스트 |
| `Jarvis/Tools/TimerStore.cs` | 반복·포모도로 상태·재예약·표시 문구 |
| `Jarvis/Tools/TimerTools.cs` | `repeat` 전달, `start_pomodoro`, 포모도로 토스트 |
| `Jarvis/IJarvisTool.cs` | `ToolOutcome.Undo`/`UndoDescription`/`WithUndo` |
| `Jarvis/JarvisUndoJournal.cs` (신규) | 세션 저널 |
| `Jarvis/JarvisDispatcher.cs` | 성공 시 저널 push |
| `Jarvis/Tools/UndoTools.cs` (신규) | `undo_last`·`list_undo` |
| `Jarvis/Tools/RecycleBinIndex.cs` (신규) | `$I` 파싱·휴지통 복원 |
| `Jarvis/Tools/FileTools.cs` | 파일 도구 9종 역연산 |
| `Jarvis/Tools/Native/Win32.cs` | `SPI_GETDESKWALLPAPER` |
| `Jarvis/Tools/SystemTools.cs`, `DisplayTools.cs` | 배경·테마·볼륨·음소거·밝기 역연산 |
| `Jarvis/Tools/JarvisToolSet.cs`, `JarvisHost/JarvisHost.cs` | 저널 배선 |
| `GUI/SettingsUi/JarvisTabController.cs` | 예문 2개 |
| `Tests/EditMode/Jarvis/*` | 신규·갱신 테스트 |

클라 경로는 모두 `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/` 아래, 테스트는 `OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/`.

---

### Task 0: 브랜치

- [ ] **Step 1: 브랜치 생성**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI && git checkout -b feature/jarvis-recurring-undo && git status --short | head -5
```
Expected: 브랜치 전환, 기존 미커밋 변경은 그대로 남아 있음(건드리지 않는다).

---

### Task 1: 서버 카탈로그 — repeat 인자·start_pomodoro·undo_last·list_undo

**Files:**
- Modify: `OpenMascotAI_Server/Core/ai/jarvis_tools.py` (4.10 timer·4.14 self 구역)
- Test: `OpenMascotAI_Server/tests/ai/test_web_tools.py`, `OpenMascotAI_Server/tests/ai/test_jarvis_tools.py`

- [ ] **Step 1: 실패하는 테스트 — 개수 갱신 + 신규 계약**

`tests/ai/test_web_tools.py`의 `test_server_tools_set_and_catalog_entries`에서 두 숫자를 바꾼다:

```python
    assert len(jt.CATALOG) == 92
    assert len([s for s in jt.CATALOG if not s.server_side]) == 90, "클라이언트 구현 도구 수"
```

같은 파일 끝에 추가:

```python
def test_recurring_and_undo_tools_contract():
    """2026-09-11 1차 보강 — repeat 인자·포모도로·되돌리기. 전부 클라 실행·risk 없음(safe)."""
    for name in ("set_alarm", "add_reminder"):
        spec = jt.get_tool(name)
        assert spec.parameters["repeat"]["enum"] == ["none", "daily", "weekdays", "weekly"]
        assert "repeat" not in spec.required
    pomo = jt.get_tool("start_pomodoro")
    assert pomo.category == "timer" and pomo.server_side is False
    assert pomo.risk_group is None and pomo.dynamic_risk is None and pomo.required == ()
    assert pomo.parameters["work_min"]["maximum"] == 180
    assert pomo.parameters["break_min"]["maximum"] == 60
    assert pomo.parameters["cycles"]["maximum"] == 12
    for name in ("undo_last", "list_undo"):
        spec = jt.get_tool(name)
        assert spec.category == "self" and spec.server_side is False
        assert spec.risk_group is None and spec.dynamic_risk is None
    assert jt.get_tool("undo_last").parameters["steps"]["maximum"] == 5
    assert jt.get_tool("list_undo").parameters == {}
```

- [ ] **Step 2: 실패 확인**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Server && /c/Users/USERNAME/.conda/envs/projectLucia/python.exe -m pytest tests/ai/test_web_tools.py -q -k "catalog_entries or recurring_and_undo"
```
Expected: 2 failed (`89 != 92`, `get_tool("start_pomodoro")`가 None).

- [ ] **Step 3: 카탈로그 수정**

`Core/ai/jarvis_tools.py`에서 `LEVEL = _i("0-100", 0, 100)` 줄 아래에 추가:

```python
REPEAT = _s("none|daily|weekdays|weekly (default none) — recurring alarm/reminder", enum=["none", "daily", "weekdays", "weekly"])
```

4.10 timer 구역의 두 항목을 교체하고 `start_pomodoro`를 `add_reminder` 바로 뒤에 넣는다:

```python
    ToolSpec("set_alarm", "timer", "Set an alarm at HH:MM today/tomorrow; repeat=daily/weekdays/weekly for recurring",
             {"time": _s("HH:MM"), "label": _s(), "repeat": REPEAT}, ("time",)),
    ToolSpec("add_reminder", "timer", "Remind at a date-time (persists across restarts); repeat=daily/weekdays/weekly for recurring",
             {"datetime": _s("YYYY-MM-DD HH:MM"), "text": _s(), "repeat": REPEAT}, ("datetime", "text")),
    ToolSpec("start_pomodoro", "timer",
             "Start a pomodoro: focus/break cycles, the character announces each switch. Cancel with cancel_timer('포모도로')",
             {"work_min": _i("default 25", 1, 180), "break_min": _i("default 5", 1, 60), "cycles": _i("default 4", 1, 12)}),
```

4.14 self 구역의 `mascot_status` 뒤에 추가:

```python
    ToolSpec("undo_last", "self",
             "Undo the most recent reversible action(s) the assistant did this session: file rename/move/copy/write/recycle, "
             "wallpaper, theme, volume, mute, brightness",
             {"steps": _i("default 1", 1, 5)}),
    ToolSpec("list_undo", "self", "List recent reversible actions that undo_last can revert"),
```

`SERVER_TOOLS` 위 주석의 숫자도 고친다: `# 서버가 직접 실행하는 도구 — 나머지(90개)는 클라이언트가 구현·실행한다.` / `# 카탈로그는 92개지만 클라이언트 디스패처가 아는 이름은 90개다(이 둘은 클라로 내려가지 않는다).`

- [ ] **Step 4: 테스트 실행(토큰 예산 포함)**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Server && /c/Users/USERNAME/.conda/envs/projectLucia/python.exe -m pytest tests/ai/test_web_tools.py tests/ai/test_jarvis_tools.py -q
```
Expected: 새 테스트 2건 통과. `test_full_catalog_token_budget_heuristic`(상한 8100)이 실패하면 아래 명령으로 실측값을 찍는다:

```bash
/c/Users/USERNAME/.conda/envs/projectLucia/python.exe -c "from Core.ai import jarvis_tools as jt; print(jt.estimate_tools_tokens(jt.build_tools({f'allow_{c}': True for c in jt.CATEGORIES}), None))"
```
그 값 + 150 여유를 새 상한으로 `assert ... <= <값>`에 넣고, docstring 이력 끝에 `→ 2026-09-11 repeat·start_pomodoro·undo_last·list_undo 추가로 <실측값> + 여유분`을 덧붙인다. 다시 실행해 전부 통과.

- [ ] **Step 5: 서버 ai 전체**

```bash
/c/Users/USERNAME/.conda/envs/projectLucia/python.exe -m pytest tests/ai -q
```
Expected: 전부 통과(다른 곳에서 89/87을 세는 단언이 있으면 92/90으로 같이 고친다).

- [ ] **Step 6: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI && git add OpenMascotAI_Server/Core/ai/jarvis_tools.py OpenMascotAI_Server/tests/ai/test_web_tools.py OpenMascotAI_Server/tests/ai/test_jarvis_tools.py && git commit -q -m "feat(jarvis): 카탈로그에 repeat 인자·start_pomodoro·undo_last·list_undo 추가(92/90)" -m "Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01NdSBHiY3eqzLD2KLLkMZ12"
```

---

### Task 2: TimerStore — 반복 재예약·포모도로

**Files:**
- Modify: `Jarvis/Tools/TimerStore.cs`
- Test: `Tests/EditMode/Jarvis/TimerStoreRepeatTests.cs` (신규)

- [ ] **Step 1: 실패하는 테스트**

`Tests/EditMode/Jarvis/TimerStoreRepeatTests.cs`:

```csharp
using System;
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class TimerStoreRepeatTests
    {
        string _file;
        [SetUp] public void SetUp() => _file = Path.Combine(Path.GetTempPath(), "jarvis-timers-rep-" + Guid.NewGuid().ToString("N") + ".json");
        [TearDown] public void TearDown() { if (File.Exists(_file)) File.Delete(_file); }

        static readonly DateTime Fri = new DateTime(2026, 9, 11, 8, 0, 0);   // 2026-09-11 금요일

        [Test]
        public void Daily_RescheduledAfterPop_AndAnnouncedOnce()
        {
            var s = new TimerStore(_file);
            var e = s.AddReminder("2026-09-11 09:00", "물", "daily", Fri);
            Assert.AreEqual(TimerStore.RepeatDaily, e.Repeat);
            var due = s.PopDue(Fri.AddHours(1));                   // 09:00 도달
            Assert.AreEqual(1, due.Count);
            Assert.AreEqual(new DateTime(2026, 9, 11, 9, 0, 0), due[0].Due, "통보 복사본은 그 회차 시각");
            Assert.AreEqual(1, s.Entries.Count, "반복 항목은 남는다");
            Assert.AreEqual(new DateTime(2026, 9, 12, 9, 0, 0), s.Entries[0].Due);
        }

        [Test]
        public void Daily_MissedSeveralDays_SkipsToFuture_OneAnnouncement()
        {
            var s = new TimerStore(_file);
            s.AddReminder("2026-09-11 09:00", "물", "daily", Fri);
            var due = s.PopDue(new DateTime(2026, 9, 14, 12, 0, 0));   // 사흘 뒤 정오에 켬
            Assert.AreEqual(1, due.Count);
            Assert.AreEqual(new DateTime(2026, 9, 15, 9, 0, 0), s.Entries[0].Due);
        }

        [Test]
        public void Weekdays_FridaySkipsToMonday_AndSaturdayStartMovesToMonday()
        {
            var s = new TimerStore(_file);
            s.AddAlarm("09:00", "출근", "weekdays", Fri);
            s.PopDue(Fri.AddHours(1));
            Assert.AreEqual(new DateTime(2026, 9, 14, 9, 0, 0), s.Entries[0].Due, "금 → 월");

            var sat = new DateTime(2026, 9, 12, 8, 0, 0);
            var e = s.AddAlarm("10:00", "주간", "weekdays", sat);
            Assert.AreEqual(new DateTime(2026, 9, 14, 10, 0, 0), e.Due, "토요일 시작은 월요일로");
        }

        [Test]
        public void Weekly_PlusSevenDays()
        {
            var s = new TimerStore(_file);
            s.AddAlarm("09:00", "주간회의", "weekly", Fri);
            s.PopDue(Fri.AddHours(1));
            Assert.AreEqual(new DateTime(2026, 9, 18, 9, 0, 0), s.Entries[0].Due);
        }

        [Test]
        public void None_RemovedAsBefore_AndBadRepeatThrows()
        {
            var s = new TimerStore(_file);
            s.AddAlarm("09:00", "한번", null, Fri);
            Assert.AreEqual(1, s.PopDue(Fri.AddHours(1)).Count);
            Assert.AreEqual(0, s.Entries.Count);
            Assert.Throws<ArgumentException>(() => s.AddAlarm("09:00", "x", "monthly", Fri));
        }

        [Test]
        public void Repeat_PersistsAndLoads_OldFileWithoutKeyIsNone()
        {
            var s = new TimerStore(_file);
            s.AddReminder("2026-09-11 09:00", "물", "weekdays", Fri);
            var s2 = new TimerStore(_file);
            Assert.AreEqual(TimerStore.RepeatWeekdays, s2.Entries[0].Repeat);

            File.WriteAllText(_file, "[{\"id\":\"7\",\"kind\":\"alarm\",\"label\":\"옛날\",\"due\":\"2026-09-11T09:00:00.0000000\"}]");
            var s3 = new TimerStore(_file);
            Assert.AreEqual(TimerStore.RepeatNone, s3.Entries[0].Repeat);
            Assert.IsFalse(s3.Entries[0].IsRepeating);
        }

        [Test]
        public void Format_And_Announcement_CarryRepeatTag()
        {
            var s = new TimerStore(_file);
            var d = s.AddReminder("2026-09-11 09:00", "물", "daily", Fri);
            var w = s.AddAlarm("09:00", "주간", "weekly", Fri);
            var text = s.Format(Fri);
            StringAssert.Contains("(매일)", text);
            StringAssert.Contains("(매주 금요일)", text);
            StringAssert.Contains(", 매일)", TimerStore.DueAnnouncement(d));
            StringAssert.Contains(", 매주 금요일)", TimerStore.DueAnnouncement(w));
        }

        [Test]
        public void Pomodoro_WorkBreakCycles_ThenRemoved_OnlyOneAtATime()
        {
            var s = new TimerStore(_file);
            s.AddPomodoro(25, 5, 2, Fri);
            var p = s.AddPomodoro(25, 5, 2, Fri);                  // 두 번 시작해도 하나
            Assert.AreEqual(1, s.Entries.Count);
            Assert.AreEqual(Fri.AddMinutes(25), p.Due);

            var d1 = s.PopDue(Fri.AddMinutes(25));                 // 1번째 집중 끝
            StringAssert.Contains("집중 끝났어요, 5분 쉬세요 (1/2 사이클)", TimerStore.DueAnnouncement(d1[0]));
            Assert.AreEqual(Fri.AddMinutes(30), s.Entries[0].Due);

            var d2 = s.PopDue(Fri.AddMinutes(30));                 // 휴식 끝
            StringAssert.Contains("휴식 끝, 25분 집중 시작이에요 (2/2 사이클)", TimerStore.DueAnnouncement(d2[0]));
            Assert.AreEqual(Fri.AddMinutes(55), s.Entries[0].Due);

            s.PopDue(Fri.AddMinutes(55));                          // 2번째 집중 끝
            var d4 = s.PopDue(Fri.AddMinutes(60));                 // 마지막 휴식 끝 → 종료
            StringAssert.Contains("2사이클 모두 끝났어요", TimerStore.DueAnnouncement(d4[0]));
            Assert.AreEqual(0, s.Entries.Count);
        }

        [Test]
        public void Pomodoro_FormatShowsPhase_AndCancelByLabel()
        {
            var s = new TimerStore(_file);
            s.AddPomodoro(25, 5, 4, Fri);
            StringAssert.Contains("포모도로 — 집중 1/4", s.Format(Fri));
            Assert.IsTrue(s.Cancel("포모도로"));
            Assert.AreEqual(0, s.Entries.Count);
        }
    }
}
```

- [ ] **Step 2: 실패 확인(컴파일 오류)**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client && "/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -projectPath . -logFile build.log; grep -c "error CS" build.log
```
Expected: 0보다 큰 수(`AddReminder`에 4인자 오버로드 없음 등).

- [ ] **Step 3: TimerStore 구현**

`Jarvis/Tools/TimerStore.cs`를 다음처럼 고친다.

`TimerEntry`:

```csharp
    public sealed class TimerEntry
    {
        public string Id;
        /// <summary>timer | alarm | reminder | pomodoro</summary>
        public string Kind;
        public string Label;
        public DateTime Due;
        /// <summary>예약한 시각 — 타이머 길이(Due - Created) 계산용. 구 저장 파일에는 없어서 MinValue일 수 있다.</summary>
        public DateTime Created;
        /// <summary>none | daily | weekdays | weekly — 알람·리마인더만. 구 저장 파일은 none.</summary>
        public string Repeat = TimerStore.RepeatNone;
        public bool IsRepeating => !string.IsNullOrEmpty(Repeat) && Repeat != TimerStore.RepeatNone;
        // ── 포모도로 전용 ──
        public int WorkMin, BreakMin, Cycles, CyclesLeft;
        /// <summary>true = 지금 휴식 단계(다음 만료가 "휴식 끝"). PopDue가 돌려주는 복사본에서는 "방금 끝난 단계"가 휴식인지.</summary>
        public bool InBreak;

        public TimerEntry Clone() => (TimerEntry)MemberwiseClone();
    }
```

`TimerStore` 상수·추가 메서드(기존 `KindTimer…` 줄을 교체하고 아래를 클래스 안에 넣는다):

```csharp
        public const string KindTimer = "timer", KindAlarm = "alarm", KindReminder = "reminder", KindPomodoro = "pomodoro";
        public const string RepeatNone = "none", RepeatDaily = "daily", RepeatWeekdays = "weekdays", RepeatWeekly = "weekly";
        public const string PomodoroLabel = "포모도로";
        static readonly string[] KoreanWeekdays = { "일", "월", "화", "수", "목", "금", "토" };
```

`AddAlarm`/`AddReminder`를 교체(기존 3인자 시그니처는 호환용으로 남긴다):

```csharp
        public TimerEntry AddAlarm(string time, string label, DateTime now) => AddAlarm(time, label, null, now);

        /// <summary>"HH:mm"·"H:mm"·"HHmm" 시각. 오늘 그 시각이 이미 지났으면 내일로. repeat(daily/weekdays/weekly)는 만료 뒤 재예약된다.</summary>
        public TimerEntry AddAlarm(string time, string label, string repeat, DateTime now)
        {
            ParseHourMinute(time, out int h, out int m);
            var rep = NormalizeRepeat(repeat);
            var due = new DateTime(now.Year, now.Month, now.Day, h, m, 0, now.Kind);
            if (due <= now) due = due.AddDays(1);
            due = FirstOccurrence(due, rep);
            lock (_gate) return Add(KindAlarm, Label(label, "알람"), due, now, rep);
        }

        public TimerEntry AddReminder(string when, string text, DateTime now) => AddReminder(when, text, null, now);

        /// <summary>"yyyy-MM-dd HH:mm"(T 구분자·초 포함 허용) 또는 연도 없는 "MM-dd HH:mm"(지났으면 내년). repeat는 AddAlarm과 같다.</summary>
        public TimerEntry AddReminder(string when, string text, string repeat, DateTime now)
        {
            var due = ParseDateTime(when, now);   // 파싱 예외는 락 밖에서 던진다
            var rep = NormalizeRepeat(repeat);
            due = FirstOccurrence(due, rep);
            lock (_gate) return Add(KindReminder, Label(text, "알림"), due, now, rep);
        }

        /// <summary>포모도로 시작 — 한 번에 하나만(기존 것은 지운다). 첫 만료 = 집중 끝.</summary>
        public TimerEntry AddPomodoro(int workMin, int breakMin, int cycles, DateTime now)
        {
            if (workMin <= 0 || breakMin <= 0 || cycles <= 0) throw new ArgumentException("포모도로 시간·횟수는 1 이상이어야 해요");
            lock (_gate)
            {
                _entries.RemoveAll(x => x.Kind == KindPomodoro);
                var e = new TimerEntry
                {
                    Kind = KindPomodoro, Label = PomodoroLabel, Due = now.AddMinutes(workMin), Created = now,
                    WorkMin = workMin, BreakMin = breakMin, Cycles = cycles, CyclesLeft = cycles, InBreak = false,
                };
                return Insert(e);
            }
        }

        /// <summary>빈 값·null은 none. 대소문자 무시. 모르는 값은 ArgumentException(도구가 bad_arg로 돌려준다).</summary>
        public static string NormalizeRepeat(string raw)
        {
            var r = (raw ?? "").Trim().ToLowerInvariant();
            switch (r)
            {
                case "": case RepeatNone: return RepeatNone;
                case RepeatDaily: case RepeatWeekdays: case RepeatWeekly: return r;
                default: throw new ArgumentException("반복 주기를 알아듣지 못했어요: " + raw + " (daily / weekdays / weekly)");
            }
        }

        /// <summary>weekdays인데 첫 시각이 토·일이면 다음 월요일 같은 시각으로.</summary>
        static DateTime FirstOccurrence(DateTime due, string repeat)
        {
            if (repeat != RepeatWeekdays) return due;
            while (due.DayOfWeek == DayOfWeek.Saturday || due.DayOfWeek == DayOfWeek.Sunday) due = due.AddDays(1);
            return due;
        }

        /// <summary>due 다음 회차 중 now보다 뒤인 첫 시각 — 여러 회차를 놓쳤어도 한 번만 통보하고 미래로 건너뛴다.</summary>
        public static DateTime NextOccurrence(DateTime due, string repeat, DateTime now)
        {
            var d = due;
            do
            {
                d = repeat == RepeatWeekly ? d.AddDays(7) : d.AddDays(1);
                if (repeat == RepeatWeekdays)
                    while (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday) d = d.AddDays(1);
            } while (d <= now);
            return d;
        }

        /// <summary>목록 표시·성공 문구용 반복 표식: " (매일)" / " (평일)" / " (매주 금요일)". 반복 아니면 빈 문자열.</summary>
        public static string RepeatTag(TimerEntry e)
        {
            if (e == null || !e.IsRepeating) return "";
            switch (e.Repeat)
            {
                case RepeatDaily: return " (매일)";
                case RepeatWeekdays: return " (평일)";
                case RepeatWeekly: return " (매주 " + KoreanWeekdays[(int)e.Due.DayOfWeek] + "요일)";
                default: return "";
            }
        }
```

`Add`를 교체하고 `Insert`를 추가:

```csharp
        /// <summary>락을 잡은 채로만 부른다.</summary>
        TimerEntry Add(string kind, string label, DateTime due, DateTime now, string repeat = RepeatNone)
            => Insert(new TimerEntry { Kind = kind, Label = label, Due = due, Created = now, Repeat = repeat ?? RepeatNone });

        /// <summary>id 부여·추가·정렬·저장. 락을 잡은 채로만 부른다.</summary>
        TimerEntry Insert(TimerEntry e)
        {
            e.Id = _nextId++.ToString(CultureInfo.InvariantCulture);
            _entries.Add(e);
            Sort();
            Save();
            return e;
        }
```

`PopDue`를 교체:

```csharp
        /// <summary>
        /// 만료된 항목을 돌려준다(빠른 순서대로). 호출자가 알림을 띄운다.
        /// 일회성은 목록에서 빠지고, 반복 알림·포모도로는 남은 채 다음 시각으로 옮겨진다 — 돌려주는 것은
        /// 그 회차의 복사본(Due·단계가 통보 시점 값)이다.
        /// </summary>
        public List<TimerEntry> PopDue(DateTime now)
        {
            lock (_gate)
            {
                var due = new List<TimerEntry>();
                for (int i = _entries.Count - 1; i >= 0; i--)
                {
                    var e = _entries[i];
                    if (e.Due > now) continue;
                    if (e.Kind == KindPomodoro)
                    {
                        due.Add(AdvancePomodoro(e, now, out bool finished));
                        if (finished) _entries.RemoveAt(i);
                    }
                    else if (e.IsRepeating)
                    {
                        due.Add(e.Clone());
                        e.Due = NextOccurrence(e.Due, e.Repeat, now);
                    }
                    else
                    {
                        due.Add(e);
                        _entries.RemoveAt(i);
                    }
                }
                if (due.Count > 0) { due.Reverse(); Sort(); Save(); }
                return due;
            }
        }

        /// <summary>
        /// 포모도로 단계 전환. 돌려주는 복사본의 InBreak = "방금 끝난 단계가 휴식이었나", CyclesLeft = 전환 뒤 값
        /// (DueAnnouncement가 이 둘로 문구를 만든다). 마지막 휴식이 끝나면 finished=true.
        /// </summary>
        static TimerEntry AdvancePomodoro(TimerEntry e, DateTime now, out bool finished)
        {
            var fired = e.Clone();
            finished = false;
            if (!e.InBreak)
            {
                e.InBreak = true;
                e.Due = now.AddMinutes(e.BreakMin);
            }
            else
            {
                e.CyclesLeft--;
                if (e.CyclesLeft <= 0) finished = true;
                else { e.InBreak = false; e.Due = now.AddMinutes(e.WorkMin); }
            }
            fired.CyclesLeft = e.CyclesLeft;
            return fired;
        }
```

`Format` 안의 항목 한 줄 만드는 부분을 교체:

```csharp
                    var e = _entries[i];
                    if (i > 0) sb.Append('\n');
                    if (e.Kind == KindPomodoro)
                    {
                        sb.Append('[').Append(e.Id).Append("] 포모도로 — ").Append(e.InBreak ? "휴식" : "집중").Append(' ')
                          .Append(e.Cycles - e.CyclesLeft + 1).Append('/').Append(e.Cycles)
                          .Append(" (").Append(e.Due.ToString("HH:mm", CultureInfo.InvariantCulture)).Append("에 ")
                          .Append(e.InBreak ? "집중" : "휴식").Append(", ").Append(Remaining(e.Due - now)).Append(" 남음)");
                        continue;
                    }
                    sb.Append('[').Append(e.Id).Append("] ").Append(KindName(e.Kind)).Append(' ').Append(e.Label)
                      .Append(" — ").Append(e.Due.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture))
                      .Append(" (").Append(Remaining(e.Due - now)).Append(" 남음)").Append(RepeatTag(e));
```

`DueAnnouncement`를 교체:

```csharp
        public static string DueAnnouncement(TimerEntry e)
        {
            if (e == null) return "";
            if (e.Kind == KindPomodoro)
            {
                int cycle = e.Cycles - e.CyclesLeft + 1;
                if (!e.InBreak) return $"'{PomodoroLabel}' 집중 끝났어요, {e.BreakMin}분 쉬세요 ({cycle}/{e.Cycles} 사이클)";
                if (e.CyclesLeft <= 0) return $"'{PomodoroLabel}' {e.Cycles}사이클 모두 끝났어요";
                return $"'{PomodoroLabel}' 휴식 끝, {e.WorkMin}분 집중 시작이에요 ({cycle}/{e.Cycles} 사이클)";
            }
            string label = string.IsNullOrEmpty(e.Label) ? KindName(e.Kind) : e.Label;
            return "'" + label + "' 시간이 됐어요 (" + DueDetail(e) + RepeatSuffix(e) + ")";
        }

        /// <summary>통보 괄호 안 반복 표기 — 모델이 "매일인지"를 지어내지 않게 실어 보낸다.</summary>
        static string RepeatSuffix(TimerEntry e)
        {
            var tag = RepeatTag(e);   // " (매일)" → ", 매일"
            return tag.Length == 0 ? "" : ", " + tag.Substring(2, tag.Length - 3);
        }
```

`KindName`에 `case KindPomodoro: return "포모도로";` 추가.

`Load`에서 `Created` 읽는 블록 뒤에 추가:

```csharp
                    e.Repeat = Str(o, "repeat") is string rp && rp.Length > 0 ? rp : RepeatNone;
                    e.WorkMin = Num(o, "work_min"); e.BreakMin = Num(o, "break_min");
                    e.Cycles = Num(o, "cycles"); e.CyclesLeft = Num(o, "cycles_left");
                    e.InBreak = o.TryGetValue("in_break", out var ib) && ib is bool b && b;
```

`Str` 옆에 헬퍼:

```csharp
        static int Num(Dictionary<string, object> o, string key) => o.TryGetValue(key, out var v) && v is double d ? (int)d : 0;
```

`Save`의 딕셔너리에 키 추가:

```csharp
                        ["repeat"] = e.Repeat ?? RepeatNone,
                        ["work_min"] = (double)e.WorkMin, ["break_min"] = (double)e.BreakMin,
                        ["cycles"] = (double)e.Cycles, ["cycles_left"] = (double)e.CyclesLeft,
                        ["in_break"] = e.InBreak,
```

- [ ] **Step 4: 테스트 통과 확인**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client && "/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Jarvis.Tests.TimerStore" -testResults results.xml -logFile test.log; grep -c "error CS" test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1; grep -o '<test-case[^>]*result="Failed"[^>]*' results.xml | grep -o 'fullname="[^"]*"'
```
Expected: `error CS` 0, `TimerStoreTests` 기존 + `TimerStoreRepeatTests` 9건 전부 통과, failed="0".

- [ ] **Step 5: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI && git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/Tools/TimerStore.cs OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/TimerStoreRepeatTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/TimerStoreRepeatTests.cs.meta && git commit -q -m "feat(jarvis): TimerStore 반복(daily/weekdays/weekly) 재예약·포모도로 단계 전환·통보 문구" -m "Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01NdSBHiY3eqzLD2KLLkMZ12"
```

---

### Task 3: TimerTools — repeat 전달·start_pomodoro·포모도로 토스트

**Files:**
- Modify: `Jarvis/Tools/TimerTools.cs`
- Test: `Tests/EditMode/Jarvis/TimerToolsTests.cs` (신규)

- [ ] **Step 1: 실패하는 테스트**

`Tests/EditMode/Jarvis/TimerToolsTests.cs`:

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class TimerToolsTests
    {
        string _dir; TimerTools.Service _svc; Dictionary<string, IJarvisTool> _tools;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "jarvis-timertools-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _svc = new TimerTools.Service(_dir);
            _tools = TimerTools.Create(() => _svc).ToDictionary(t => t.Name);
        }

        [TearDown] public void TearDown() { try { Directory.Delete(_dir, true); } catch { } }

        static ToolArgs Args(params object[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return new ToolArgs(d);
        }

        ToolOutcome Run(string name, ToolArgs a) => _tools[name].RunAsync(a, null, CancellationToken.None).GetAwaiter().GetResult();

        [Test]
        public void AddReminder_PassesRepeat_AndMentionsItInOutput()
        {
            var when = DateTime.Now.AddDays(1).ToString("yyyy-MM-dd HH:mm");
            var r = Run("add_reminder", Args("datetime", when, "text", "물", "repeat", "daily"));
            Assert.IsTrue(r.Ok, r.Output);
            StringAssert.Contains("(매일)", r.Output);
            Assert.AreEqual(TimerStore.RepeatDaily, _svc.Store.Entries[0].Repeat);
        }

        [Test]
        public void SetAlarm_BadRepeat_IsBadArg()
        {
            var r = Run("set_alarm", Args("time", "09:00", "repeat", "monthly"));
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("bad_arg", r.Error);
        }

        [Test]
        public void StartPomodoro_ClampsAndCreatesEntry()
        {
            var r = Run("start_pomodoro", Args("work_min", 999.0, "break_min", 0.0, "cycles", 3.0));
            Assert.IsTrue(r.Ok, r.Output);
            var e = _svc.Store.Entries[0];
            Assert.AreEqual(TimerStore.KindPomodoro, e.Kind);
            Assert.AreEqual(180, e.WorkMin); Assert.AreEqual(1, e.BreakMin); Assert.AreEqual(3, e.Cycles);
            StringAssert.Contains("180분 집중 / 1분 휴식 × 3", r.Output);
        }

        [Test]
        public void StartPomodoro_Defaults_25_5_4()
        {
            Run("start_pomodoro", Args());
            var e = _svc.Store.Entries[0];
            Assert.AreEqual(25, e.WorkMin); Assert.AreEqual(5, e.BreakMin); Assert.AreEqual(4, e.Cycles);
        }
    }
}
```

- [ ] **Step 2: 실패 확인**

컴파일(위 공통 명령). Expected: 컴파일은 되지만(도구 목록에 `start_pomodoro`가 없어 `_tools["start_pomodoro"]`가 KeyNotFoundException) 테스트 실행 시 `StartPomodoro_*` 2건·`AddReminder_PassesRepeat`(출력에 "(매일)" 없음) 실패.

- [ ] **Step 3: 구현**

`Jarvis/Tools/TimerTools.cs`에서 `set_alarm`·`add_reminder`를 교체하고 `start_pomodoro`를 `add_reminder` 뒤에 추가:

```csharp
            yield return new LambdaTool("set_alarm", JarvisCategories.Timer, (a, h, ct) => With(svc, s =>
            {
                var e = s.Store.AddAlarm(a.GetString("time"), a.GetString("label"), a.GetString("repeat"), DateTime.Now);
                return ToolOutcome.Success($"[{e.Id}] {e.Label} 알람 — {e.Due.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture)}{TimerStore.RepeatTag(e)}");
            }));

            yield return new LambdaTool("add_reminder", JarvisCategories.Timer, (a, h, ct) => With(svc, s =>
            {
                var e = s.Store.AddReminder(a.GetString("datetime"), a.GetString("text"), a.GetString("repeat"), DateTime.Now);
                return ToolOutcome.Success($"[{e.Id}] {e.Label} — {e.Due.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture)}에 알려드릴게요{TimerStore.RepeatTag(e)}");
            }));

            // 포모도로 — 한 번에 하나. 단계 전환 통보는 Service.Tick → TimerStore.DueAnnouncement.
            yield return new LambdaTool("start_pomodoro", JarvisCategories.Timer, (a, h, ct) => With(svc, s =>
            {
                int work = Clamp(a.GetInt("work_min", 25), 1, 180);
                int brk = Clamp(a.GetInt("break_min", 5), 1, 60);
                int cycles = Clamp(a.GetInt("cycles", 4), 1, 12);
                var e = s.Store.AddPomodoro(work, brk, cycles, DateTime.Now);
                return ToolOutcome.Success($"[{e.Id}] 포모도로 시작 — {work}분 집중 / {brk}분 휴식 × {cycles}. 멈추려면 '포모도로 취소'");
            }));
```

클래스 하단 `With` 옆에:

```csharp
        static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;
```

`Service.Tick`의 토스트 줄을 교체(포모도로는 단계 문구로):

```csharp
                    var label = string.IsNullOrEmpty(e.Label) ? TimerStore.KindName(e.Kind) : e.Label;
                    var toast = e.Kind == TimerStore.KindPomodoro ? TimerStore.DueAnnouncement(e) : $"{label} 시간이에요";
                    host?.ShowToast(AppInfo.DisplayName, toast);
```

- [ ] **Step 4: 테스트 통과 확인**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client && "/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Jarvis.Tests.TimerToolsTests" -testResults results.xml -logFile test.log; grep -c "error CS" test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1
```
Expected: total 4, failed 0.

- [ ] **Step 5: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI && git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/Tools/TimerTools.cs OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/TimerToolsTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/TimerToolsTests.cs.meta && git commit -q -m "feat(jarvis): set_alarm/add_reminder repeat 전달·start_pomodoro 도구·포모도로 토스트" -m "Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01NdSBHiY3eqzLD2KLLkMZ12"
```

---

### Task 4: ToolOutcome.Undo + JarvisUndoJournal + 디스패처 push

**Files:**
- Modify: `Jarvis/IJarvisTool.cs`, `Jarvis/JarvisDispatcher.cs`
- Create: `Jarvis/JarvisUndoJournal.cs`
- Test: `Tests/EditMode/Jarvis/JarvisUndoJournalTests.cs` (신규), `Tests/EditMode/Jarvis/JarvisDispatcherTests.cs` (추가)

- [ ] **Step 1: 실패하는 테스트**

`Tests/EditMode/Jarvis/JarvisUndoJournalTests.cs`:

```csharp
using System;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenMascotAI.Jarvis;

namespace OpenMascotAI.Jarvis.Tests
{
    public class JarvisUndoJournalTests
    {
        static UndoEntry E(string d) => new UndoEntry { Tool = "t", Description = d, Revert = () => Task.FromResult(ToolOutcome.Success(d)) };

        [Test]
        public void Push_NewestFirst_TakeRemovesInOrder()
        {
            var j = new JarvisUndoJournal(20);
            j.Push(E("a")); j.Push(E("b")); j.Push(E("c"));
            CollectionAssert.AreEqual(new[] { "c", "b", "a" }, j.Entries.Select(e => e.Description));
            var taken = j.Take(2);
            CollectionAssert.AreEqual(new[] { "c", "b" }, taken.Select(e => e.Description));
            Assert.AreEqual(1, j.Count);
            Assert.AreEqual(1, j.Take(5).Count, "남은 1건만 나온다");
            Assert.AreEqual(0, j.Count);
        }

        [Test]
        public void Cap_DropsOldest_AndNullRevertIgnored()
        {
            var j = new JarvisUndoJournal(2);
            j.Push(E("a")); j.Push(E("b")); j.Push(E("c"));
            CollectionAssert.AreEqual(new[] { "c", "b" }, j.Entries.Select(e => e.Description));
            j.Push(new UndoEntry { Description = "no-revert" });
            Assert.AreEqual(2, j.Count);
            Assert.AreNotEqual(default(DateTime), j.Entries[0].At, "At은 push 때 채워진다");
        }

        [Test]
        public void Concurrent_PushAndTake_DoesNotThrow()
        {
            var j = new JarvisUndoJournal(20);
            var writers = Enumerable.Range(0, 4).Select(_ => Task.Run(() => { for (int i = 0; i < 200; i++) j.Push(E("x")); }));
            var readers = Enumerable.Range(0, 2).Select(_ => Task.Run(() => { for (int i = 0; i < 200; i++) { j.Take(1); _ = j.Entries; } }));
            Task.WaitAll(writers.Concat(readers).ToArray());
            Assert.LessOrEqual(j.Count, 20);
        }
    }
}
```

`Tests/EditMode/Jarvis/JarvisDispatcherTests.cs` 클래스 안에 테스트 추가(기존 `SetUp`·`Run`·`Req` 헬퍼 사용):

```csharp
        [Test]
        public void Success_WithUndo_IsPushedToJournal_FailureIsNot()
        {
            var journal = new JarvisUndoJournal(20);
            var d = new JarvisDispatcher(_reg, _host, _log, journal);
            var undone = 0;
            _reg.Register(new FakeTool
            {
                Name = "rev", Category = "file",
                Run = a => a.GetString("x") == "fail"
                    ? ToolOutcome.Failure("boom")
                    : ToolOutcome.Success("ok").WithUndo("되돌리기 설명", () => { undone++; return Task.FromResult(ToolOutcome.Success("reverted")); })
            });
            _reg.Register(new FakeTool { Name = "plain", Category = "file" });

            Assert.IsTrue(Run(() => d.HandleAsync(Req("rev", "{\"x\":\"ok\"}"), CancellationToken.None)).ok);
            Assert.IsFalse(Run(() => d.HandleAsync(Req("rev", "{\"x\":\"fail\"}"), CancellationToken.None)).ok);
            Assert.IsTrue(Run(() => d.HandleAsync(Req("plain"), CancellationToken.None)).ok);

            Assert.AreEqual(1, journal.Count, "성공 + Undo 있는 것만");
            Assert.AreEqual("rev", journal.Entries[0].Tool);
            Assert.AreEqual("되돌리기 설명", journal.Entries[0].Description);
            journal.Take(1)[0].Revert().GetAwaiter().GetResult();
            Assert.AreEqual(1, undone);
        }

        [Test]
        public void NoJournal_StillWorks()
        {
            _reg.Register(new FakeTool { Name = "rev", Category = "file", Run = a => ToolOutcome.Success("ok").WithUndo("d", () => Task.FromResult(ToolOutcome.Success("r"))) });
            Assert.IsTrue(Run(() => _d.HandleAsync(Req("rev"), CancellationToken.None)).ok);
        }
```

(`_reg.Register(IJarvisTool)`은 기존 테스트가 쓰는 메서드다.)

- [ ] **Step 2: 실패 확인**

컴파일(공통 명령). Expected: `error CS` > 0 (`JarvisUndoJournal`·`UndoEntry`·`WithUndo` 없음).

- [ ] **Step 3: 구현**

`Jarvis/IJarvisTool.cs`의 `ToolOutcome`을 교체:

```csharp
    /// <summary>도구 실행 결과. Output은 모델이 읽을 텍스트(≤2000자 — 디스패처가 자른다).
    /// Undo가 있으면 디스패처가 JarvisUndoJournal에 넣어 undo_last가 되돌릴 수 있다(성공 결과에만 의미 있음).</summary>
    public sealed class ToolOutcome
    {
        public bool Ok; public string Output; public string Error;
        /// <summary>사람이 읽을 되돌리기 설명("이름 변경: a.txt → b.txt"). list_undo·undo_last 보고에 쓴다.</summary>
        public string UndoDescription;
        /// <summary>역연산. 전제 조건이 어긋나면 Failure("undo_stale", …)를 돌려준다. null = 되돌릴 수 없는 작업.</summary>
        public Func<Task<ToolOutcome>> Undo;
        public static ToolOutcome Success(string output) => new ToolOutcome { Ok = true, Output = output ?? "" };
        public static ToolOutcome Failure(string error, string output = null) => new ToolOutcome { Ok = false, Error = error, Output = output };
        public static ToolOutcome NotSupported(string why) => Failure("not_supported", why);
        public ToolOutcome WithUndo(string description, Func<Task<ToolOutcome>> undo) { UndoDescription = description; Undo = undo; return this; }
    }
```

`Jarvis/JarvisUndoJournal.cs`(신규):

```csharp
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace OpenMascotAI.Jarvis
{
    /// <summary>되돌릴 수 있는 작업 1건 — 디스패처가 성공한 ToolOutcome.Undo에서 만든다.</summary>
    public sealed class UndoEntry
    {
        public DateTime At;
        public string Tool;
        public string Description;
        public Func<Task<ToolOutcome>> Revert;
    }

    /// <summary>
    /// 세션 되돌리기 저널(최신이 앞, 상한 N). 앱을 껐다 켜면 비어 있다 — 재시작 뒤엔 파일 상태를 다시 검증해야 해
    /// 오탐이 늘고 실사용 요구도 아직 없다(스펙 2026-09-11 §7). 도구(스레드풀)와 디스패처가 함께 만지므로 락으로 감싼다.
    /// </summary>
    public sealed class JarvisUndoJournal
    {
        readonly int _cap;
        readonly object _gate = new object();
        readonly List<UndoEntry> _entries = new List<UndoEntry>();

        public JarvisUndoJournal(int capacity) { _cap = Math.Max(1, capacity); }

        public int Count { get { lock (_gate) return _entries.Count; } }
        /// <summary>최신이 앞인 스냅샷.</summary>
        public IReadOnlyList<UndoEntry> Entries { get { lock (_gate) return _entries.ToArray(); } }

        public void Push(UndoEntry e)
        {
            if (e == null || e.Revert == null) return;
            if (e.At == default) e.At = DateTime.Now;
            lock (_gate)
            {
                _entries.Insert(0, e);
                while (_entries.Count > _cap) _entries.RemoveAt(_entries.Count - 1);
            }
        }

        /// <summary>최신부터 n개를 빼서 돌려준다(있는 만큼만).</summary>
        public List<UndoEntry> Take(int n)
        {
            lock (_gate)
            {
                n = Math.Max(0, Math.Min(n, _entries.Count));
                var taken = _entries.GetRange(0, n);
                _entries.RemoveRange(0, n);
                return taken;
            }
        }

        public void Clear() { lock (_gate) _entries.Clear(); }
    }
}
```

`Jarvis/JarvisDispatcher.cs`: 필드·생성자 교체

```csharp
        readonly JarvisToolRegistry _registry;
        readonly IJarvisHost _host;
        readonly JarvisExecutionLog _log;
        readonly JarvisUndoJournal _undo;
        /// <summary>테스트용 — 설정의 toolTimeoutSec 대신 쓸 ms(0이면 설정값).</summary>
        public int TimeoutOverrideMs;

        public JarvisDispatcher(JarvisToolRegistry registry, IJarvisHost host, JarvisExecutionLog log, JarvisUndoJournal undo = null)
        { _registry = registry; _host = host; _log = log; _undo = undo; }
```

`HandleCore`의 성공 분기 교체:

```csharp
                    var outcome = await run.ConfigureAwait(false);   // 예외는 HandleAsync에서 처리
                    if (outcome.Ok && outcome.Undo != null)
                        _undo?.Push(new UndoEntry { Tool = tool.Name, Description = outcome.UndoDescription ?? tool.Name, Revert = outcome.Undo });
                    return outcome.Ok
                        ? ToolResultPayload.Success(req.call_id, outcome.Output)
                        : ToolResultPayload.Failure(req.call_id, outcome.Error, outcome.Output);
```

- [ ] **Step 4: 테스트 통과 확인**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client && "/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Jarvis.Tests.JarvisUndoJournalTests|OpenMascotAI.Jarvis.Tests.JarvisDispatcherTests" -testResults results.xml -logFile test.log; grep -c "error CS" test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1; grep -o '<test-case[^>]*result="Failed"[^>]*' results.xml | grep -o 'fullname="[^"]*"'
```
Expected: failed 0(저널 3건 + 디스패처 기존 + 신규 2건).

- [ ] **Step 5: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI && git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/IJarvisTool.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/JarvisUndoJournal.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/JarvisUndoJournal.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/JarvisDispatcher.cs OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/JarvisUndoJournalTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/JarvisUndoJournalTests.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/JarvisDispatcherTests.cs && git commit -q -m "feat(jarvis): ToolOutcome.Undo·JarvisUndoJournal(세션 20건)·디스패처가 성공 결과의 역연산을 저널에 기록" -m "Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01NdSBHiY3eqzLD2KLLkMZ12"
```

---

### Task 5: UndoTools — undo_last·list_undo

**Files:**
- Create: `Jarvis/Tools/UndoTools.cs`
- Test: `Tests/EditMode/Jarvis/UndoToolsTests.cs` (신규)

- [ ] **Step 1: 실패하는 테스트**

`Tests/EditMode/Jarvis/UndoToolsTests.cs`:

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Jarvis.Tools;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tests
{
    public class UndoToolsTests
    {
        JarvisUndoJournal _j; Dictionary<string, IJarvisTool> _tools;

        [SetUp]
        public void SetUp()
        {
            _j = new JarvisUndoJournal(20);
            _tools = UndoTools.Create(() => _j).ToDictionary(t => t.Name);
        }

        static ToolArgs Args(params object[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return new ToolArgs(d);
        }

        ToolOutcome Run(string name, ToolArgs a) => Task.Run(() => _tools[name].RunAsync(a, null, CancellationToken.None)).GetAwaiter().GetResult();

        UndoEntry E(string d, bool ok = true, List<string> log = null) => new UndoEntry
        {
            Tool = "t", Description = d, At = new DateTime(2026, 9, 11, 14, 2, 0),
            Revert = () => { log?.Add(d); return Task.FromResult(ok ? ToolOutcome.Success("r") : ToolOutcome.Failure("undo_stale", "그 뒤에 바뀌어서 되돌릴 수 없어요: x")); },
        };

        [Test]
        public void Categories_AreSelf_AndNoRisk()
        {
            foreach (var t in _tools.Values) { Assert.AreEqual(JarvisCategories.Self, t.Category); Assert.IsNull(t.RiskGroup(Args())); }
        }

        [Test]
        public void UndoLast_Empty_IsNothingToUndo()
        {
            var r = Run("undo_last", Args());
            Assert.IsFalse(r.Ok); Assert.AreEqual("nothing_to_undo", r.Error);
        }

        [Test]
        public void UndoLast_Steps2_RevertsNewestFirst_AndHasNoUndoItself()
        {
            var log = new List<string>();
            _j.Push(E("a", log: log)); _j.Push(E("b", log: log)); _j.Push(E("c", log: log));
            var r = Run("undo_last", Args("steps", 2.0));
            Assert.IsTrue(r.Ok, r.Output);
            CollectionAssert.AreEqual(new[] { "c", "b" }, log);
            StringAssert.Contains("되돌림: c", r.Output); StringAssert.Contains("되돌림: b", r.Output);
            Assert.AreEqual(1, _j.Count);
            Assert.IsNull(r.Undo, "undo_last 자신은 저널에 들어가면 안 된다");
        }

        [Test]
        public void UndoLast_StopsAtFirstFailure_AndPutsRemainingBack()
        {
            var log = new List<string>();
            _j.Push(E("a", log: log)); _j.Push(E("b", ok: false, log: log)); _j.Push(E("c", log: log));
            var r = Run("undo_last", Args("steps", 3.0));
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("undo_failed", r.Error);
            CollectionAssert.AreEqual(new[] { "c", "b" }, log, "b에서 멈춘다");
            StringAssert.Contains("되돌림: c", r.Output); StringAssert.Contains("실패: b", r.Output); StringAssert.Contains("되돌릴 수 없어요", r.Output);
            Assert.AreEqual(1, _j.Count, "a는 저널에 남는다");
            Assert.AreEqual("a", _j.Entries[0].Description);
        }

        [Test]
        public void ListUndo_Format_NewestFirst_OrEmptyNote()
        {
            StringAssert.Contains("되돌릴 작업이 없어요", Run("list_undo", Args()).Output);
            _j.Push(E("이름 변경: a → b")); _j.Push(E("복사: c"));
            var r = Run("list_undo", Args());
            Assert.IsTrue(r.Ok);
            var lines = r.Output.Split('\n');
            Assert.AreEqual("[1] 14:02 복사: c", lines[0]);
            Assert.AreEqual("[2] 14:02 이름 변경: a → b", lines[1]);
        }
    }
}
```

- [ ] **Step 2: 실패 확인**

컴파일. Expected: `error CS` > 0 (`UndoTools` 없음).

- [ ] **Step 3: 구현**

`Jarvis/Tools/UndoTools.cs`(신규):

```csharp
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// 되돌리기 도구(undo_last·list_undo). 저널은 호스트가 들고 디스패처가 채운다 — 여기서는 꺼내 실행만 한다.
    /// 둘 다 safe: 역연산이 무언가를 지울 때는 각 도구가 휴지통으로 보내도록 만들어져 있다(스펙 §3.3).
    /// </summary>
    public static class UndoTools
    {
        public static IEnumerable<IJarvisTool> Create(Func<JarvisUndoJournal> journal)
        {
            yield return new LambdaTool("undo_last", JarvisCategories.Self, async (a, h, ct) =>
            {
                var j = Get(journal);
                if (j == null) return ToolOutcome.Failure("not_ready", "되돌리기 기록이 아직 준비되지 않았어요");
                int steps = Math.Max(1, Math.Min(5, a.GetInt("steps", 1)));
                var taken = j.Take(steps);
                if (taken.Count == 0) return ToolOutcome.Failure("nothing_to_undo", "되돌릴 작업이 없어요");

                var sb = new StringBuilder();
                for (int i = 0; i < taken.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    var e = taken[i];
                    ToolOutcome r;
                    try { r = await e.Revert().ConfigureAwait(false); }
                    catch (Exception ex) { r = ToolOutcome.Failure("undo_failed", ex.Message); }
                    if (sb.Length > 0) sb.Append('\n');
                    if (r != null && r.Ok) { sb.Append("되돌림: ").Append(e.Description); continue; }

                    // 실패 — 여기서 멈추고, 아직 손대지 않은 더 오래된 항목은 저널에 되돌려 놓는다(오래된 것부터 push해야 최신이 앞).
                    sb.Append("실패: ").Append(e.Description).Append(" — ").Append(r?.Output ?? r?.Error ?? "알 수 없는 오류");
                    for (int k = taken.Count - 1; k > i; k--) j.Push(taken[k]);
                    return ToolOutcome.Failure("undo_failed", sb.ToString());
                }
                return ToolOutcome.Success(sb.ToString());
            });

            yield return new LambdaTool("list_undo", JarvisCategories.Self, (a, h, ct) =>
            {
                var j = Get(journal);
                if (j == null) return Task.FromResult(ToolOutcome.Failure("not_ready", "되돌리기 기록이 아직 준비되지 않았어요"));
                var entries = j.Entries;
                if (entries.Count == 0) return Task.FromResult(ToolOutcome.Success("(되돌릴 작업이 없어요)"));
                var sb = new StringBuilder();
                for (int i = 0; i < entries.Count; i++)
                {
                    if (i > 0) sb.Append('\n');
                    sb.Append('[').Append(i + 1).Append("] ").Append(entries[i].At.ToString("HH:mm")).Append(' ').Append(entries[i].Description);
                }
                return Task.FromResult(ToolOutcome.Success(sb.ToString()));
            });
        }

        static JarvisUndoJournal Get(Func<JarvisUndoJournal> getter)
        {
            try { return getter?.Invoke(); } catch (Exception) { return null; }
        }
    }
}
```

- [ ] **Step 4: 테스트 통과 확인**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client && "/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Jarvis.Tests.UndoToolsTests" -testResults results.xml -logFile test.log; grep -c "error CS" test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1
```
Expected: total 5, failed 0.

- [ ] **Step 5: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI && git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/Tools/UndoTools.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/Tools/UndoTools.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/UndoToolsTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/UndoToolsTests.cs.meta && git commit -q -m "feat(jarvis): undo_last·list_undo 도구 — 최신부터 되돌리고 실패 시 멈춤·남은 항목 복귀" -m "Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01NdSBHiY3eqzLD2KLLkMZ12"
```

---

### Task 6: RecycleBinIndex — `$I` 파싱·휴지통 복원

**Files:**
- Create: `Jarvis/Tools/RecycleBinIndex.cs`
- Modify: `Jarvis/Tools/Native/Win32.cs` (`LongPath`)
- Test: `Tests/EditMode/Jarvis/RecycleBinIndexTests.cs` (신규)

- [ ] **Step 1: 실패하는 테스트**

`Tests/EditMode/Jarvis/RecycleBinIndexTests.cs`:

```csharp
using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class RecycleBinIndexTests
    {
        static byte[] V2(string path)
        {
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write(2L); w.Write(123L); w.Write(DateTime.Now.ToFileTime());
            w.Write(path.Length + 1);
            w.Write(Encoding.Unicode.GetBytes(path + "\0"));
            return ms.ToArray();
        }

        static byte[] V1(string path)
        {
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write(1L); w.Write(123L); w.Write(DateTime.Now.ToFileTime());
            var buf = new byte[520];
            Encoding.Unicode.GetBytes(path, 0, path.Length, buf, 0);
            w.Write(buf);
            return ms.ToArray();
        }

        [Test]
        public void Parse_Version2_Windows10()
        {
            Assert.IsTrue(RecycleBinIndex.TryParse(V2(@"C:\Users\me\Desktop\보고서.docx"), out var p));
            Assert.AreEqual(@"C:\Users\me\Desktop\보고서.docx", p);
        }

        [Test]
        public void Parse_Version1_Vista()
        {
            Assert.IsTrue(RecycleBinIndex.TryParse(V1(@"D:\old\a.txt"), out var p));
            Assert.AreEqual(@"D:\old\a.txt", p);
        }

        [Test]
        public void Parse_Garbage_Fails()
        {
            Assert.IsFalse(RecycleBinIndex.TryParse(null, out _));
            Assert.IsFalse(RecycleBinIndex.TryParse(new byte[10], out _));
            var bad = V2(@"C:\x"); bad[0] = 9;   // 모르는 버전
            Assert.IsFalse(RecycleBinIndex.TryParse(bad, out _));
            var trunc = V2(@"C:\long\path\file.txt"); Array.Resize(ref trunc, 30);
            Assert.IsFalse(RecycleBinIndex.TryParse(trunc, out _));
        }

        [Test]
        public void Restore_WhenOriginalExists_IsStale()
        {
            var tmp = Path.Combine(Path.GetTempPath(), "rb-" + Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllText(tmp, "x");
            try
            {
                var r = RecycleBinIndex.Restore(tmp);
                Assert.IsFalse(r.Ok); Assert.AreEqual("undo_stale", r.Error);
            }
            finally { File.Delete(tmp); }
        }
    }
}
```

- [ ] **Step 2: 실패 확인**

컴파일. Expected: `error CS` > 0.

- [ ] **Step 3: 구현**

`Jarvis/Tools/Native/Win32.cs` — 휴지통 헬퍼 구역(`MoveToRecycleBin` 위)에 추가(`using System.IO;`가 없으면 파일 머리에 추가):

```csharp
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetLongPathNameW")]
        static extern uint GetLongPathNameW(string lpszShortPath, StringBuilder lpszLongPath, uint cchBuffer);

        /// <summary>
        /// 8.3 짧은 이름(C:\Users\RPIO_D~1\…)을 긴 이름으로. GetLongPathName은 존재하는 경로만 받으므로,
        /// 지워진 파일은 존재하는 부모까지 올라가 긴 이름을 얻고 파일 이름을 다시 붙인다. 실패하면 입력 그대로.
        /// </summary>
        public static string LongPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            try
            {
                var sb = new StringBuilder(1024);
                uint n = GetLongPathNameW(path, sb, (uint)sb.Capacity);
                if (n > 0 && n < sb.Capacity) return sb.ToString();
                var parent = Path.GetDirectoryName(path);
                if (string.IsNullOrEmpty(parent) || parent == path) return path;
                return Path.Combine(LongPath(parent), Path.GetFileName(path));
            }
            catch { return path; }
        }
```

`Jarvis/Tools/RecycleBinIndex.cs`(신규):

```csharp
using System;
using System.IO;
using System.Text;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// 휴지통 복원 — Explorer가 `$Recycle.Bin\<SID>\` 아래에 두는 `$I…`(메타: 원래 경로)·`$R…`(본체) 쌍을 직접 다룬다.
    /// Shell COM 동사("복원"/"Restore")는 로캘마다 이름이 달라 PowerShell 왕복까지 필요하므로 쓰지 않는다.
    /// $I 형식: [0..8) 버전(1=Vista~8.1, 2=Win10+), [8..16) 크기, [16..24) 삭제 FILETIME,
    /// 버전 1: [24..544) 고정 260자 UTF-16 경로(널 종료) / 버전 2: [24..28) 글자 수(널 포함) + UTF-16 경로.
    /// </summary>
    public static class RecycleBinIndex
    {
        public static bool TryParse(byte[] data, out string originalPath)
        {
            originalPath = null;
            if (data == null || data.Length < 24) return false;
            long version = BitConverter.ToInt64(data, 0);
            string path;
            if (version == 1)
            {
                if (data.Length < 24 + 520) return false;
                path = Encoding.Unicode.GetString(data, 24, 520);
                int z = path.IndexOf('\0');
                if (z >= 0) path = path.Substring(0, z);
            }
            else if (version == 2)
            {
                if (data.Length < 28) return false;
                int chars = BitConverter.ToInt32(data, 24);
                if (chars <= 0 || chars > 32768 || data.Length < 28 + chars * 2) return false;
                path = Encoding.Unicode.GetString(data, 28, chars * 2).TrimEnd('\0');
            }
            else return false;
            if (path.Length == 0) return false;
            originalPath = path;
            return true;
        }

        /// <summary>
        /// originalPath로 지워진 항목을 휴지통에서 찾아 제자리로 옮긴다. 같은 드라이브의 `$Recycle.Bin` 아래
        /// 읽을 수 있는 SID 폴더를 전부 훑는다(다른 사용자 폴더는 접근 거부라 자연히 건너뛴다).
        /// </summary>
        public static ToolOutcome Restore(string originalPath)
        {
            if (string.IsNullOrWhiteSpace(originalPath)) return ToolOutcome.Failure("undo_stale", "그 뒤에 바뀌어서 되돌릴 수 없어요: 경로가 비었어요");
            if (File.Exists(originalPath) || Directory.Exists(originalPath))
                return ToolOutcome.Failure("undo_stale", "그 뒤에 바뀌어서 되돌릴 수 없어요: 원래 자리에 이미 파일이 있어요");
            // %TEMP%처럼 8.3 짧은 이름(RPIO_D~1)으로 온 경로는 $I의 긴 경로와 글자가 다르다 — 양쪽을 긴 이름으로 맞춘다.
            var wanted = Native.Win32.LongPath(originalPath);
            string root;
            try { root = Path.GetPathRoot(originalPath); } catch (Exception) { root = null; }
            if (string.IsNullOrEmpty(root)) return ToolOutcome.Failure("undo_stale", "휴지통 위치를 찾지 못했어요: " + originalPath);
            var bin = Path.Combine(root, "$Recycle.Bin");
            if (!Directory.Exists(bin)) return ToolOutcome.Failure("undo_stale", "이 드라이브에는 휴지통이 없어요: " + root);

            string[] sidDirs;
            try { sidDirs = Directory.GetDirectories(bin); } catch (Exception) { sidDirs = Array.Empty<string>(); }
            foreach (var dir in sidDirs)
            {
                string[] metas;
                try { metas = Directory.GetFiles(dir, "$I*"); } catch (Exception) { continue; }   // 남의 SID 폴더는 접근 거부
                foreach (var iFile in metas)
                {
                    byte[] data;
                    try { data = File.ReadAllBytes(iFile); } catch (Exception) { continue; }
                    if (!TryParse(data, out var orig)) continue;
                    if (!string.Equals(orig, originalPath, StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(Native.Win32.LongPath(orig), wanted, StringComparison.OrdinalIgnoreCase)) continue;
                    var rFile = Path.Combine(dir, "$R" + Path.GetFileName(iFile).Substring(2));
                    try
                    {
                        var parent = Path.GetDirectoryName(originalPath);
                        if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                        if (File.Exists(rFile)) File.Move(rFile, originalPath);
                        else if (Directory.Exists(rFile)) Directory.Move(rFile, originalPath);
                        else continue;
                    }
                    catch (Exception e) { return ToolOutcome.Failure("undo_failed", "휴지통에서 꺼내지 못했어요: " + e.Message); }
                    try { File.Delete(iFile); } catch (Exception) { /* 메타만 남아도 Explorer가 무시한다 */ }
                    return ToolOutcome.Success("휴지통에서 되돌렸어요: " + originalPath);
                }
            }
            return ToolOutcome.Failure("undo_stale", "휴지통에서 찾지 못했어요: " + originalPath);
        }
    }
}
```

- [ ] **Step 4: 테스트 통과 확인**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client && "/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Jarvis.Tests.RecycleBinIndexTests" -testResults results.xml -logFile test.log; grep -c "error CS" test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1
```
Expected: total 4, failed 0.

- [ ] **Step 5: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI && git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/Tools/RecycleBinIndex.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/Tools/RecycleBinIndex.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/Tools/Native/Win32.cs OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/RecycleBinIndexTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/RecycleBinIndexTests.cs.meta && git commit -q -m "feat(jarvis): RecycleBinIndex — \$I 메타 파싱(v1/v2)·원래 경로로 휴지통 복원" -m "Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01NdSBHiY3eqzLD2KLLkMZ12"
```

---

### Task 7: FileTools — 파일 도구 9종 역연산

**Files:**
- Modify: `Jarvis/Tools/FileTools.cs`
- Test: `Tests/EditMode/Jarvis/FileToolsUndoTests.cs` (신규)

- [ ] **Step 1: 실패하는 테스트**

`Tests/EditMode/Jarvis/FileToolsUndoTests.cs`:

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class FileToolsUndoTests
    {
        string _dir; Dictionary<string, IJarvisTool> _tools;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "jarvis-undo-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _tools = FileTools.Create(JarvisPaths.Default()).ToDictionary(t => t.Name);
        }

        [TearDown] public void TearDown() { try { Directory.Delete(_dir, true); } catch { } }

        static ToolArgs Args(params object[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return new ToolArgs(d);
        }

        ToolOutcome Run(string name, ToolArgs a) => Task.Run(() => _tools[name].RunAsync(a, null, CancellationToken.None)).GetAwaiter().GetResult();
        static ToolOutcome Undo(ToolOutcome r) => Task.Run(r.Undo).GetAwaiter().GetResult();
        string P(string name) => Path.Combine(_dir, name);

        [Test]
        public void Rename_Undo_RestoresName_AndStaleWhenMovedAway()
        {
            File.WriteAllText(P("a.txt"), "1");
            var r = Run("rename", Args("path", P("a.txt"), "new_name", "b.txt"));
            Assert.IsTrue(r.Ok, r.Output); Assert.IsNotNull(r.Undo); StringAssert.Contains("a.txt → b.txt", r.UndoDescription);
            Assert.IsTrue(Undo(r).Ok);
            Assert.IsTrue(File.Exists(P("a.txt"))); Assert.IsFalse(File.Exists(P("b.txt")));

            var r2 = Run("rename", Args("path", P("a.txt"), "new_name", "c.txt"));
            File.Move(P("c.txt"), P("elsewhere.txt"));
            var u = Undo(r2);
            Assert.IsFalse(u.Ok); Assert.AreEqual("undo_stale", u.Error);
        }

        [Test]
        public void Move_Undo_MovesBack_DescriptionNotesOverwrite()
        {
            Directory.CreateDirectory(P("sub"));
            File.WriteAllText(P("a.txt"), "1");
            var r = Run("move", Args("src", P("a.txt"), "dst", P("sub\\a.txt")));
            Assert.IsTrue(r.Ok, r.Output); StringAssert.DoesNotContain("복구 불가", r.UndoDescription);
            Assert.IsTrue(Undo(r).Ok); Assert.IsTrue(File.Exists(P("a.txt")));

            File.WriteAllText(P("sub\\a.txt"), "old");
            var r2 = Run("move", Args("src", P("a.txt"), "dst", P("sub\\a.txt")));
            Assert.IsTrue(r2.Ok, r2.Output); StringAssert.Contains("복구 불가", r2.UndoDescription);
        }

        [Test]
        public void Copy_Undo_OnlyWhenNew()
        {
            File.WriteAllText(P("a.txt"), "1");
            var r = Run("copy", Args("src", P("a.txt"), "dst", P("b.txt")));
            Assert.IsNotNull(r.Undo);
            Assert.IsTrue(Undo(r).Ok);
            Assert.IsFalse(File.Exists(P("b.txt")), "복사본은 휴지통으로");
            Assert.IsTrue(File.Exists(P("a.txt")));

            File.WriteAllText(P("b.txt"), "old");
            var r2 = Run("copy", Args("src", P("a.txt"), "dst", P("b.txt")));
            Assert.IsTrue(r2.Ok); Assert.IsNull(r2.Undo, "덮어쓴 복사는 되돌릴 수 없다");
        }

        [Test]
        public void CreateFolder_Undo_OnlyWhenEmpty()
        {
            var r = Run("create_folder", Args("path", P("new")));
            Assert.IsNotNull(r.Undo);
            File.WriteAllText(P("new\\x.txt"), "1");
            var u = Undo(r);
            Assert.IsFalse(u.Ok); Assert.AreEqual("undo_stale", u.Error);
            File.Delete(P("new\\x.txt"));
            var r2 = Run("create_folder", Args("path", P("new2")));
            Assert.IsTrue(Undo(r2).Ok); Assert.IsFalse(Directory.Exists(P("new2")));
            var r3 = Run("create_folder", Args("path", P("new")));
            Assert.IsNull(r3.Undo, "이미 있던 폴더는 되돌릴 게 없다");
        }

        [Test]
        public void WriteTextFile_Undo_New_Overwrite_Append()
        {
            var r1 = Run("write_text_file", Args("path", P("n.txt"), "text", "hello"));
            Assert.IsNotNull(r1.Undo); Assert.IsTrue(Undo(r1).Ok); Assert.IsFalse(File.Exists(P("n.txt")));

            File.WriteAllText(P("o.txt"), "원래");
            var r2 = Run("write_text_file", Args("path", P("o.txt"), "text", "새것"));
            Assert.IsTrue(Undo(r2).Ok); Assert.AreEqual("원래", File.ReadAllText(P("o.txt")));

            File.WriteAllText(P("p.txt"), "ab");
            var r3 = Run("write_text_file", Args("path", P("p.txt"), "text", "cd", "append", true));
            Assert.AreEqual("abcd", File.ReadAllText(P("p.txt")));
            Assert.IsTrue(Undo(r3).Ok); Assert.AreEqual("ab", File.ReadAllText(P("p.txt")));
        }

        [Test]
        public void Zip_And_Unzip_Undo_WhenNew()
        {
            File.WriteAllText(P("a.txt"), "1");
            var z = Run("zip", Args("paths", new List<object> { P("a.txt") }, "dst", P("out.zip")));
            Assert.IsTrue(z.Ok, z.Output); Assert.IsNotNull(z.Undo);
            var u = Run("unzip", Args("src", P("out.zip"), "dst", P("unz")));
            Assert.IsTrue(u.Ok, u.Output); Assert.IsNotNull(u.Undo);
            Assert.IsTrue(Undo(u).Ok); Assert.IsFalse(Directory.Exists(P("unz")));
            Assert.IsTrue(Undo(z).Ok); Assert.IsFalse(File.Exists(P("out.zip")));
        }

        [Test]
        public void MoveToRecycleBin_HasUndo_WithRestoreDescription()
        {
            File.WriteAllText(P("r.txt"), "1");
            var r = Run("move_to_recycle_bin", Args("path", P("r.txt")));
            Assert.IsTrue(r.Ok, r.Output); Assert.IsNotNull(r.Undo); StringAssert.Contains("휴지통", r.UndoDescription);
            var u = Undo(r);   // 실제 휴지통 복원 — 임시 폴더 파일도 $Recycle.Bin에 들어가므로 되돌아와야 한다
            Assert.IsTrue(u.Ok, u.Output); Assert.IsTrue(File.Exists(P("r.txt")));
        }
    }
}
```

- [ ] **Step 2: 실패 확인**

EditMode `FileToolsUndoTests` 실행(공통 명령). Expected: 컴파일은 되고(`Undo`가 null이라 `Undo(r)`에서 NullReference) 7건 실패.

- [ ] **Step 3: 구현**

`Jarvis/Tools/FileTools.cs` — 헬퍼 4개를 `Outcome`/`Do` 옆에 추가:

```csharp
        // ── 되돌리기 헬퍼 ────────────────────────────────────────────────
        static ToolOutcome Stale(string why) => ToolOutcome.Failure("undo_stale", "그 뒤에 바뀌어서 되돌릴 수 없어요: " + why);
        static Task<ToolOutcome> UndoDo(Func<ToolOutcome> f) => Task.FromResult(Outcome(f));

        /// <summary>되돌리기가 지우는 건 언제나 휴지통으로 — 되돌리기가 새로운 되돌릴 수 없는 작업이 되면 안 된다.</summary>
        static Task<ToolOutcome> Recycle(string p, string what) => UndoDo(() =>
        {
            if (!File.Exists(p) && !Directory.Exists(p)) return Stale($"{what}이(가) 이미 없어요: {p}");
            return Win32.MoveToRecycleBin(p) ? ToolOutcome.Success($"{what}을(를) 휴지통으로 보냈어요: {p}") : ToolOutcome.Failure("recycle_failed", p);
        });

        /// <summary>rename·move 역연산 — from이 그대로 있고 to 자리가 비어 있을 때만.</summary>
        static ToolOutcome MoveBack(JarvisPaths P, string from, string to)
        {
            if (!File.Exists(from) && !Directory.Exists(from)) return Stale($"{from}이(가) 없어요");
            if (File.Exists(to) || Directory.Exists(to)) return Stale($"{to}에 이미 다른 파일이 있어요");
            var g = Guard(P, from, to); if (g != null) return g;
            Directory.CreateDirectory(Path.GetDirectoryName(to) ?? P.Desktop);
            if (File.Exists(from)) File.Move(from, to); else Directory.Move(from, to);
            return ToolOutcome.Success($"되돌렸어요: {to}");
        }
```

도구 본문 교체(각 도구의 `Do(() => { … })` 안):

`write_text_file`:

```csharp
                var p = Need(P, a, "path"); var g = Guard(P, p); if (g != null) return g;
                bool append = a.GetBool("append");
                bool existed = File.Exists(p);
                long prevLen = existed ? new FileInfo(p).Length : 0;
                byte[] prev = existed && !append && prevLen <= 1_000_000 ? File.ReadAllBytes(p) : null;
                Directory.CreateDirectory(Path.GetDirectoryName(p) ?? P.Desktop);
                if (append) File.AppendAllText(p, a.GetString("text", "")); else File.WriteAllText(p, a.GetString("text", ""));
                var ok = ToolOutcome.Success("written " + p);
                if (!existed) return ok.WithUndo($"파일 작성: {p}", () => Recycle(p, "파일"));
                if (append) return ok.WithUndo($"파일 추가: {p}", () => UndoDo(() =>
                {
                    if (!File.Exists(p)) return Stale($"{p}이(가) 없어요");
                    using (var fs = new FileStream(p, FileMode.Open, FileAccess.ReadWrite))
                    {
                        if (fs.Length < prevLen) return Stale("파일이 그 뒤에 더 줄었어요");
                        fs.SetLength(prevLen);
                    }
                    return ToolOutcome.Success($"추가한 내용을 지웠어요: {p}");
                }));
                if (prev != null) return ok.WithUndo($"파일 덮어쓰기: {p}", () => UndoDo(() =>
                {
                    if (!File.Exists(p)) return Stale($"{p}이(가) 없어요");
                    File.WriteAllBytes(p, prev);
                    return ToolOutcome.Success($"이전 내용으로 되돌렸어요: {p}");
                }));
                return ok;   // 1MB 초과 덮어쓰기는 되돌리지 않는다(메모리에 안 담는다)
```

`create_folder`:

```csharp
            yield return new LambdaTool("create_folder", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var p = Need(P, a, "path");
                bool existed = Directory.Exists(p);
                Directory.CreateDirectory(p);
                var ok = ToolOutcome.Success("created " + p);
                if (existed) return ok;
                return ok.WithUndo($"폴더 만들기: {p}", () => UndoDo(() =>
                {
                    if (!Directory.Exists(p)) return Stale($"{p}이(가) 없어요");
                    if (Directory.EnumerateFileSystemEntries(p).Any()) return Stale("폴더가 비어 있지 않아요");
                    Directory.Delete(p);
                    return ToolOutcome.Success($"폴더를 지웠어요: {p}");
                }));
            }));
```

`rename` — `File.Move…` 줄 뒤 `return` 교체:

```csharp
                if (File.Exists(p)) File.Move(p, dst); else if (Directory.Exists(p)) Directory.Move(p, dst); else return ToolOutcome.Failure("not_found", p);
                return ToolOutcome.Success($"renamed to {dst}")
                    .WithUndo($"이름 변경: {Path.GetFileName(p)} → {name.Trim()}", () => UndoDo(() => MoveBack(P, dst, p)));
```

`copy`:

```csharp
                var s = Need(P, a, "src"); var d = Need(P, a, "dst");
                var g = Guard(P, d); if (g != null) return g;
                bool existed = File.Exists(d) || Directory.Exists(d);
                if (File.Exists(s)) { Directory.CreateDirectory(Path.GetDirectoryName(d)); File.Copy(s, d, true); }
                else if (Directory.Exists(s)) CopyDir(s, d); else return ToolOutcome.Failure("not_found", s);
                var ok = ToolOutcome.Success($"copied to {d}");
                return existed ? ok : ok.WithUndo($"복사: {d}", () => Recycle(d, "복사본"));
```

`move`:

```csharp
                var s = Need(P, a, "src"); var d = Need(P, a, "dst");
                var g = Guard(P, s, d); if (g != null) return g;
                bool overwrote = File.Exists(d);
                if (File.Exists(s)) { Directory.CreateDirectory(Path.GetDirectoryName(d)); if (File.Exists(d)) File.Delete(d); File.Move(s, d); }
                else if (Directory.Exists(s)) Directory.Move(s, d); else return ToolOutcome.Failure("not_found", s);
                return ToolOutcome.Success($"moved to {d}")
                    .WithUndo($"이동: {s} → {d}" + (overwrote ? " (덮어쓴 파일은 복구 불가)" : ""), () => UndoDo(() => MoveBack(P, d, s)));
```

`move_to_recycle_bin`:

```csharp
                var p = Need(P, a, "path"); var g = Guard(P, p); if (g != null) return g;
                if (!File.Exists(p) && !Directory.Exists(p)) return ToolOutcome.Failure("not_found", p);
                if (!Win32.MoveToRecycleBin(p)) return ToolOutcome.Failure("recycle_failed", p);
                return ToolOutcome.Success("recycled " + p).WithUndo($"휴지통: {p}", () => UndoDo(() => RecycleBinIndex.Restore(p)));
```

`zip` — `var dst = ZipTarget(P, a); …` 뒤:

```csharp
                var dst = ZipTarget(P, a); var g = Guard(P, dst); if (g != null) return g;
                bool existed = File.Exists(dst);
                // 이미 있는 zip을 지우는 건 덮어쓰기다 — risk 델리게이트가 file_overwrite로 확인을 받은 뒤에만 여기 온다.
                if (existed) File.Delete(dst);
                … (기존 압축 루프 그대로) …
                var ok = ToolOutcome.Success($"zipped {n} files → {dst}");
                return existed ? ok : ok.WithUndo($"압축: {dst}", () => Recycle(dst, "압축 파일"));
```

`unzip`:

```csharp
                var src = Need(P, a, "src"); if (!File.Exists(src)) return ToolOutcome.Failure("not_found", src);
                var dst = UnzipTarget(P, a, src); var g = Guard(P, dst); if (g != null) return g;
                bool existed = Directory.Exists(dst);
                ZipFile.ExtractToDirectory(src, dst, true);
                var ok = ToolOutcome.Success("extracted to " + dst);
                return existed ? ok : ok.WithUndo($"압축 풀기: {dst}", () => Recycle(dst, "풀린 폴더"));
```

- [ ] **Step 4: 테스트 통과 확인**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client && "/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Jarvis.Tests.FileToolsUndoTests" -testResults results.xml -logFile test.log; grep -c "error CS" test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1; grep -o '<test-case[^>]*result="Failed"[^>]*' results.xml | grep -o 'fullname="[^"]*"'
```
Expected: total 7, failed 0. (`MoveToRecycleBin_HasUndo_WithRestoreDescription`가 이 머신에서 실패하면 `$Recycle.Bin` 접근 문제다 — `test.log`의 실패 메시지를 확인하고, 임시 폴더 드라이브에 휴지통이 없는 환경이면 그 테스트에 `[Explicit("실기 휴지통 필요")]`를 붙이고 사유를 주석으로 남긴다.)

- [ ] **Step 5: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI && git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/Tools/FileTools.cs OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/FileToolsUndoTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/FileToolsUndoTests.cs.meta && git commit -q -m "feat(jarvis): 파일 도구 9종에 역연산(Undo) — rename/move 되돌림, copy/zip/unzip/새 파일은 휴지통, write 이전 내용 복원, 휴지통 복원" -m "Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01NdSBHiY3eqzLD2KLLkMZ12"
```

---

### Task 8: 시스템·디스플레이 역연산 — 배경·테마·볼륨·음소거·밝기

**Files:**
- Modify: `Jarvis/Tools/Native/Win32.cs`, `Jarvis/Tools/SystemTools.cs`, `Jarvis/Tools/DisplayTools.cs`
- Test: `Tests/EditMode/Jarvis/SystemToolsUndoTests.cs` (신규 — 순수 파서만)

실기 장치(오디오·WMI·레지스트리)에 의존하는 부분은 EditMode에서 검증하지 않는다(스펙 §6 수동 실측 7). 테스트는 이전 값 파서만 잡는다.

- [ ] **Step 1: 실패하는 테스트**

`Tests/EditMode/Jarvis/SystemToolsUndoTests.cs`:

```csharp
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class SystemToolsUndoTests
    {
        [Test]
        public void ParseFirstInt_ReadsPowerShellOutput()
        {
            Assert.AreEqual(1, SystemTools.ParseFirstInt("1\r\n"));
            Assert.AreEqual(0, SystemTools.ParseFirstInt(" 0 "));
            Assert.AreEqual(75, SystemTools.ParseFirstInt("75"));
            Assert.IsNull(SystemTools.ParseFirstInt(""));
            Assert.IsNull(SystemTools.ParseFirstInt("Get-ItemProperty : Cannot find path"));
        }
    }
}
```

- [ ] **Step 2: 실패 확인**

컴파일. Expected: `error CS` > 0 (`ParseFirstInt` 없음).

- [ ] **Step 3: 구현**

`Jarvis/Tools/Native/Win32.cs` — `SPI_SETDESKWALLPAPER` 상수 줄 아래와 `SystemParametersInfo` 선언 아래에 추가:

```csharp
        public const uint SPI_GETDESKWALLPAPER = 0x0073;
```

```csharp
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(uint uiAction, uint uiParam, StringBuilder pvParam, uint fWinIni);

        /// <summary>현재 배경화면 파일 경로(없거나 실패면 null) — set_wallpaper 되돌리기용.</summary>
        public static string GetWallpaperPath()
        {
            try
            {
                var sb = new StringBuilder(1024);
                if (!SystemParametersInfo(SPI_GETDESKWALLPAPER, (uint)sb.Capacity, sb, 0)) return null;
                var s = sb.ToString();
                return s.Length == 0 ? null : s;
            }
            catch { return null; }
        }
```

`Jarvis/Tools/SystemTools.cs`:

`set_volume`·`set_mute` 교체:

```csharp
            yield return new LambdaTool("set_volume", JarvisCategories.System, (a, h, ct) => Task.FromResult(Audio(() =>
            {
                int level = Math.Max(0, Math.Min(100, a.GetInt("level", 50)));
                int prev = CoreAudio.GetMasterVolume();
                CoreAudio.SetMasterVolume(level);
                return ToolOutcome.Success($"volume: {level}%")
                    .WithUndo($"볼륨: {level}%", () => Task.FromResult(Audio(() => { CoreAudio.SetMasterVolume(prev); return $"볼륨을 {prev}%로 되돌렸어요"; })));
            })));

            yield return new LambdaTool("get_volume", JarvisCategories.System, (a, h, ct) => Task.FromResult(Audio(()
                => $"volume: {CoreAudio.GetMasterVolume()}%{(CoreAudio.GetMute() ? " (muted)" : "")}")));

            yield return new LambdaTool("set_mute", JarvisCategories.System, (a, h, ct) => Task.FromResult(Audio(() =>
            {
                bool on = a.GetBool("on", true);
                bool prev = CoreAudio.GetMute();
                CoreAudio.SetMute(on);
                return ToolOutcome.Success(on ? "muted" : "unmuted")
                    .WithUndo(on ? "음소거" : "음소거 해제", () => Task.FromResult(Audio(() => { CoreAudio.SetMute(prev); return prev ? "다시 음소거했어요" : "음소거를 풀었어요"; })));
            })));
```

`toggle_dark_mode`·`set_wallpaper` 교체:

```csharp
            yield return new LambdaTool("toggle_dark_mode", JarvisCategories.System, (a, h, ct) =>
            {
                bool on = a.GetBool("on", true);
                // 이전 값 — 못 읽으면 되돌리기를 등록하지 않는다(있는 척하지 않는다).
                var read = PsRunner.Run($"(Get-ItemProperty -Path '{ThemeKey}' -Name AppsUseLightTheme).AppsUseLightTheme", 15);
                int? prevLight = read.ExitCode == 0 && read.Stderr.Length == 0 ? ParseFirstInt(read.Stdout) : (int?)null;
                var r = ApplyTheme(on);
                if (!r.Ok || prevLight == null) return Task.FromResult(r);
                bool prevDark = prevLight.Value == 0;
                if (prevDark == on) return Task.FromResult(r);
                return Task.FromResult(r.WithUndo(on ? "테마: 어두운 모드" : "테마: 밝은 모드", () => Task.FromResult(ApplyTheme(prevDark))));
            });

            yield return new LambdaTool("set_wallpaper", JarvisCategories.System, (a, h, ct) =>
            {
                string path = paths.Normalize(a.GetString("path"));
                if (string.IsNullOrEmpty(path)) return Task.FromResult(ToolOutcome.Failure("missing path"));
                if (!File.Exists(path)) return Task.FromResult(ToolOutcome.Failure("not_found", path));
                // SystemParametersInfo는 그림이 아닌 파일에도 true를 돌려주고 배경을 검게 만든다 — 확장자를 먼저 거른다.
                if (Array.IndexOf(WallpaperExt, Path.GetExtension(path).ToLowerInvariant()) < 0)
                    return Task.FromResult(ToolOutcome.Failure("not_image", "배경화면은 jpg·png·bmp 그림만 쓸 수 있어요"));
                string prev = Win32.GetWallpaperPath();
                var r = ApplyWallpaper(path);
                if (!r.Ok || string.IsNullOrEmpty(prev) || !File.Exists(prev) || string.Equals(prev, path, StringComparison.OrdinalIgnoreCase))
                    return Task.FromResult(r);
                return Task.FromResult(r.WithUndo($"배경화면: {Path.GetFileName(path)}", () => Task.FromResult(
                    File.Exists(prev) ? ApplyWallpaper(prev) : ToolOutcome.Failure("undo_stale", "그 뒤에 바뀌어서 되돌릴 수 없어요: 이전 배경 파일이 없어요"))));
            });
```

클래스 헬퍼 구역(`Audio` 옆)에 추가:

```csharp
        const string ThemeKey = @"HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        /// <summary>앱·시스템 테마를 함께 바꾼다. PowerShell은 Set-ItemProperty가 실패해도 종료 코드 0일 수 있어 오류 스트림도 본다.</summary>
        static ToolOutcome ApplyTheme(bool dark)
        {
            int light = dark ? 0 : 1;   // AppsUseLightTheme=0 이면 어두운 모드
            var r = PsRunner.Run($"Set-ItemProperty -Path '{ThemeKey}' -Name AppsUseLightTheme -Value {light} -Type DWord; " +
                                 $"Set-ItemProperty -Path '{ThemeKey}' -Name SystemUsesLightTheme -Value {light} -Type DWord", 15);
            return r.ExitCode == 0 && r.Stderr.Length == 0
                ? ToolOutcome.Success(dark ? "어두운 모드로 바꿨어요" : "밝은 모드로 바꿨어요")
                : ToolOutcome.Failure("theme_failed", r.Combined);
        }

        static ToolOutcome ApplyWallpaper(string path)
        {
            try
            {
                bool ok = Win32.SystemParametersInfo(Win32.SPI_SETDESKWALLPAPER, 0, path, Win32.SPIF_UPDATEINIFILE | Win32.SPIF_SENDWININICHANGE);
                return ok ? ToolOutcome.Success("배경화면을 바꿨어요: " + Path.GetFileName(path)) : ToolOutcome.Failure("wallpaper_failed", path);
            }
            catch (Exception e) { return ToolOutcome.Failure("wallpaper_failed", e.Message); }
        }

        /// <summary>PowerShell 출력 첫 줄의 정수(없으면 null) — 테마·밝기 이전 값 읽기.</summary>
        public static int? ParseFirstInt(string stdout)
        {
            var line = (stdout ?? "").Trim();
            int nl = line.IndexOfAny(new[] { '\r', '\n' });
            if (nl >= 0) line = line.Substring(0, nl).Trim();
            return int.TryParse(line, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : (int?)null;
        }

        /// <summary>Core Audio COM 호출을 한 겹 감싼다 — 오디오 장치가 없거나 COM이 막힌 환경에서 도구가 죽지 않게.</summary>
        static ToolOutcome Audio(Func<string> act)
        {
            try { return ToolOutcome.Success(act()); }
            catch (Exception e) { return ToolOutcome.Failure("audio_failed", e.Message); }
        }

        /// <summary>결과에 Undo를 실어야 하는 오디오 도구용 — 람다가 ToolOutcome을 직접 만든다.</summary>
        static ToolOutcome Audio(Func<ToolOutcome> act)
        {
            try { return act(); }
            catch (Exception e) { return ToolOutcome.Failure("audio_failed", e.Message); }
        }
```

(`using System.Globalization;`은 이미 있다. `set_wallpaper`의 옛 본문에서 쓰던 SystemParametersInfo 호출은 `ApplyWallpaper`로 옮겨졌다.)

`Jarvis/Tools/DisplayTools.cs` — `set_brightness` 교체 + 헬퍼:

```csharp
            yield return new LambdaTool("set_brightness", JarvisCategories.Display, (a, h, ct) =>
            {
                int level = Math.Max(0, Math.Min(100, a.GetInt("level", 50)));
                // 이전 값 — 못 읽으면 되돌리기를 등록하지 않는다.
                int? prev = null;
                try
                {
                    var read = PsRunner.Run("Get-WmiObject -Namespace root/WMI -Class WmiMonitorBrightness | Select-Object -First 1 -ExpandProperty CurrentBrightness", 15);
                    if (read.ExitCode == 0 && read.Stderr.Length == 0) prev = SystemTools.ParseFirstInt(read.Stdout);
                }
                catch (Exception) { prev = null; }
                var r = ApplyBrightness(level);
                if (!r.Ok || prev == null || prev.Value == level) return Task.FromResult(r);
                int p = prev.Value;
                return Task.FromResult(r.WithUndo($"밝기: {level}%", () => Task.FromResult(ApplyBrightness(p))));
            });
```

```csharp
        static ToolOutcome ApplyBrightness(int level)
        {
            try
            {
                // 인스턴스가 없으면 (…) 는 $null이 되고 .WmiSetBrightness 호출이 조용히 죽는다(패널이 여럿일 때도 첫 개만).
                // ForEach-Object로 돌리면 0개일 때는 아무 일도 없고, 여러 개면 전부 적용된다.
                var r = PsRunner.Run($"Get-WmiObject -Namespace root/WMI -Class WmiMonitorBrightnessMethods | ForEach-Object {{ $_.WmiSetBrightness(1,{level}) }}", 15);
                if (r.ExitCode != 0 || r.Stderr.Length > 0)
                    return ToolOutcome.NotSupported("이 모니터는 밝기 조절을 지원하지 않아요 — 노트북 내장 화면만 됩니다");
                return ToolOutcome.Success($"brightness: {level}%");
            }
            catch (Exception e) { return ToolOutcome.NotSupported("밝기 조절을 못 했어요: " + e.Message); }
        }
```

- [ ] **Step 4: 컴파일·테스트**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client && "/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Jarvis.Tests.SystemToolsUndoTests" -testResults results.xml -logFile test.log; grep -c "error CS" test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1
```
Expected: `error CS` 0, total 1, failed 0.

- [ ] **Step 5: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI && git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/Tools/Native/Win32.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/Tools/SystemTools.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/Tools/DisplayTools.cs OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/SystemToolsUndoTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/SystemToolsUndoTests.cs.meta && git commit -q -m "feat(jarvis): 배경화면·테마·볼륨·음소거·밝기 역연산(이전 값을 못 읽으면 미등록)" -m "Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01NdSBHiY3eqzLD2KLLkMZ12"
```

---

### Task 9: 배선 — JarvisToolSet·JarvisHost·도구 개수·예문

**Files:**
- Modify: `Jarvis/Tools/JarvisToolSet.cs`, `JarvisHost/JarvisHost.cs`, `GUI/SettingsUi/JarvisTabController.cs`
- Test: `Tests/EditMode/Jarvis/JarvisToolSetTests.cs`

- [ ] **Step 1: 실패하는 테스트 — 개수 90·신규 도구 존재**

`JarvisToolSetTests.cs`에서 `const int ExpectedToolCount = 87;` → `90;`, `CreateAll(paths, () => null, () => null)` → `CreateAll(paths, () => null, () => null, () => null)`. 그리고 테스트 추가:

```csharp
        [Test]
        public void NewTools_Exist_WithCategories()
        {
            var all = All();
            Assert.AreEqual(JarvisCategories.Timer, all.Find(t => t.Name == "start_pomodoro")?.Category, "start_pomodoro");
            Assert.AreEqual(JarvisCategories.Self, all.Find(t => t.Name == "undo_last")?.Category, "undo_last");
            Assert.AreEqual(JarvisCategories.Self, all.Find(t => t.Name == "list_undo")?.Category, "list_undo");
        }
```
(`All()`은 이 테스트 파일에 이미 있는 헬퍼다 — `CreateAll` 호출만 4인자로 바꾼다.)

- [ ] **Step 2: 실패 확인**

컴파일. Expected: `error CS` > 0 (`CreateAll` 4인자 없음).

- [ ] **Step 3: 구현**

`Jarvis/Tools/JarvisToolSet.cs`:

```csharp
        public static IEnumerable<IJarvisTool> CreateAll(JarvisPaths paths, Func<TimerTools.Service> timers, Func<NotesStore> notes, Func<JarvisUndoJournal> undo)
        {
            var list = new List<IJarvisTool>();
            list.AddRange(AppTools.Create(paths));
            list.AddRange(WindowTools.Create());
            list.AddRange(SystemTools.Create(paths));
            list.AddRange(DisplayTools.Create());
            list.AddRange(FileTools.Create(paths));
            list.AddRange(WebTools.Create());
            list.AddRange(ShellTools.Create());
            list.AddRange(MediaTools.Create(paths));
            list.AddRange(InputTools.Create());
            list.AddRange(TimerTools.Create(timers));
            list.AddRange(ClipboardTools.Create());
            list.AddRange(NotesTools.Create(notes));
            list.AddRange(ScreenTools.Create(paths));
            list.AddRange(SelfTools.Create());
            list.AddRange(UndoTools.Create(undo));      // self 카테고리 — 마스코트 자신의 작업 이력
            list.AddRange(NetworkTools.Create());
            return list;
        }
```
(주석의 "15개 카테고리 전부" 문장은 그대로 두되 `UndoTools`가 self에 속한다는 한 줄을 붙인다.)

`JarvisHost/JarvisHost.cs`: `ExecutionLog` 프로퍼티 아래에

```csharp
        /// <summary>세션 되돌리기 저널(스펙 2026-09-11 §3) — 디스패처가 채우고 undo_last가 꺼낸다. 재시작하면 비어 있다.</summary>
        public JarvisUndoJournal UndoJournal { get; } = new JarvisUndoJournal(20);
```

`Bind`에서 두 줄 교체:

```csharp
            _dispatcher = new JarvisDispatcher(Registry, this, ExecutionLog, UndoJournal);
```
```csharp
            Registry.RegisterAll(OpenMascotAI.Jarvis.Tools.JarvisToolSet.CreateAll(JarvisPaths.Default(), () => _timers, () => _notes, () => UndoJournal));
```

`GUI/SettingsUi/JarvisTabController.cs` 예문 리터럴 끝에 두 예문 추가:

```csharp
            NoteText("“메모장 켜줘” · “크롬 창 왼쪽으로 붙여” · “볼륨 30으로” · “바탕화면 보고서 찾아줘” · "
                     + "“이 폴더 zip으로 묶어” · “유튜브 열어줘” · “10분 타이머” · “지금 화면에 뭐 떠 있어?” · "
                     + "“클립보드 내용 메모해 둬” · “컴퓨터 잠가” · “매일 아침 9시에 물 마시라고 알려줘” · “방금 한 거 취소해”");
```

- [ ] **Step 4: 자비스 테스트 전체**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client && "/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Jarvis.Tests" -testResults results.xml -logFile test.log; grep -c "error CS" test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1; grep -o '<test-case[^>]*result="Failed"[^>]*' results.xml | grep -o 'fullname="[^"]*"'
```
Expected: failed 0.

- [ ] **Step 5: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI && git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Jarvis/Tools/JarvisToolSet.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/JarvisTabController.cs OpenMascotAI_Client/Assets/Tests/EditMode/Jarvis/JarvisToolSetTests.cs && git commit -q -m "feat(jarvis): 저널 배선(JarvisHost·디스패처·UndoTools 조립)·도구 90개·자비스 탭 예문 2개" -m "Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01NdSBHiY3eqzLD2KLLkMZ12"
```

---

### Task 10: 전체 검증·병합

- [ ] **Step 1: 서버 전체 pytest**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Server && /c/Users/USERNAME/.conda/envs/projectLucia/python.exe -m pytest tests -q 2>&1 | tail -5
```
Expected: 실패 0(기존에 main에서 이미 실패 중인 `test_supervisor` 2건은 제외 — 이 브랜치에서 새로 실패하는 게 없어야 한다). 이전 세션의 미커밋 서버 변경이 트리에 있으므로, 실패가 있으면 `git stash` 없이 실패 테스트가 이 계획 파일과 관련 있는지부터 본다.

- [ ] **Step 2: 클라 EditMode 전체·플레이어 빌드**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client && "/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults results.xml -logFile test.log; grep -c "error CS" test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1; grep -o '<test-case[^>]*result="Failed"[^>]*' results.xml | grep -o 'fullname="[^"]*"'
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -projectPath . -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir Builds -logFile playerbuild.log; grep -c "error CS" playerbuild.log; tail -3 playerbuild.log
```
Expected: 기준선 1699 + 신규(TimerStoreRepeat 9·TimerTools 4·UndoJournal 3·Dispatcher 2·UndoTools 5·RecycleBinIndex 4·FileToolsUndo 7·SystemToolsUndo 1·ToolSet 1 = 36) 통과, 실패는 기존 `OrtUnityEnvTest` 1건만. 빌드 `error CS` 0.

- [ ] **Step 3: 스펙에 검증 결과 기록**

`docs/superpowers/specs/2026-09-11-jarvis-recurring-undo-design.md` 끝에 절 추가:

```markdown
## 9. 구현 결과 (2026-09-11)
- 브랜치 `feature/jarvis-recurring-undo`, 서버 pytest <통과 수> / 클라 EditMode <통과>/<총> (기존 OrtUnityEnvTest 1건 제외) / PlayerBuild.Win64 OK.
- 카탈로그 92(클라 90). 토큰 예산 휴리스틱 <실측값>(상한 <새 상한>).
- 남은 것 = §6 수동 실측 10항목, LoRA 배터리 신규 그룹(§8)은 2·3차 뒤 일괄.
```
(꺾쇠는 실측값으로 채운다.)

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI && git add docs/superpowers/specs/2026-09-11-jarvis-recurring-undo-design.md && git commit -q -m "docs(jarvis): 1차 보강 스펙에 구현·검증 결과 기록" -m "Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01NdSBHiY3eqzLD2KLLkMZ12"
```

- [ ] **Step 4: main에 ff 병합**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI && git checkout main && git merge --ff-only feature/jarvis-recurring-undo && git log --oneline -1
```
Expected: fast-forward. 미커밋 서버 변경은 그대로 트리에 남는다(이 작업과 무관, 사용자 결정 대기).
