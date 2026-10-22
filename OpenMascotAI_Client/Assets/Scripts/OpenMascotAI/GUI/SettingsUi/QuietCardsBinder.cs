// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/QuietCardsBinder.cs
// 설정창 기타 탭 '방해 금지'(보고서 F13)·'알림 필터'(F14) 카드의 이름 계약과 런타임 바인딩 — 카드·행·입력칸은 Editor/QuietHotkeyUiBaker가 굽고, 여기서
// 이름으로 찾아 설정(Draft)에 묶는다: 시간대 토글·시작/끝 시각("23:00" — 잘못 적으면 저장값으로 되돌린다)·앞 창 프로그램 목록, 허용·차단 목록·최소 간격(초,
// 0~3600, 숫자가 아니면 되돌린다)·바쁠 때 모으기 토글. 확인을 누르면 다른 설정처럼 저장되고, 판정은 다음 리얼톡 캡처·알림부터 새 값을 쓴다.
// UiRuntimeBootstrap.QuietHotkeys(WireQuietHotkeyCards)가 설정 바인딩 설치 직후·LoadAll 전에 부른다.
// EN: Name contract and runtime bindings for the Etc tab's "Do not disturb" (F13) and "Notification filter" (F14) cards: finds the baked
//     widgets by name and binds them to the Draft settings, re-formatting invalid time/number input back to the stored value.
// ──────────────────────────────────────────────────────────────────────────────
using System.Globalization;
using OpenMascotAI.Notifications;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>방해 금지·알림 필터 카드 — 베이커와 런타임의 이름 계약 + 바인딩.</summary>
    public static class QuietCardsBinder
    {
        // ── 방해 금지 카드 ───────────────────────────────────────────────────
        /// <summary>카드 이름.</summary>
        public const string DndCardName = "DoNotDisturbCard";
        /// <summary>시간대 토글 행·시각 행(라벨·시작·구분자·끝)·프로그램 목록 행(라벨·입력칸)·안내 줄 이름.</summary>
        public const string DndScheduleToggle = "DndScheduleToggle",
                            DndTimeRow = "DndTimeRow", DndTimeLabel = "DndTimeText", DndStartInput = "DndStartInput", DndTimeSeparator = "DndTimeSeparator", DndEndInput = "DndEndInput",
                            DndAppsRow = "DndAppsRow", DndAppsLabel = "DndAppsText", DndAppsInput = "DndAppsInput",
                            DndHint = "DndHint";
        /// <summary>문구(번역 키) — 카드 머리·행 라벨·자리표시·안내.</summary>
        public const string DndHeader = "방해 금지";   // loc-key
        public const string DndScheduleLabel = "정해 둔 시간에는 먼저 말 걸지 않기";   // loc-key
        public const string DndTimeLabelText = "시간";   // loc-key
        public const string DndAppsLabelText = "이 프로그램을 쓰는 동안";   // loc-key
        public const string DndAppsPlaceholder = "예: game.exe, obs64";   // loc-key
        /// <summary>안내 — 씬 글자 표(SettingsLayoutSpec.DndHintText — 트레이 새 이름, 캐릭터 앱 C7)와 같은 글. 옛 QuietHotkeyUiBaker(재실행 금지)가 이 상수로 대조한다.</summary>
        public const string DndHintText = SettingsLayoutSpec.DndHintText;

        // ── 알림 필터 카드 ───────────────────────────────────────────────────
        /// <summary>카드 이름.</summary>
        public const string FilterCardName = "NotificationFilterCard";
        /// <summary>허용·차단·간격 행(라벨·입력칸)·모으기 토글 행·안내 줄 이름.</summary>
        public const string AllowRow = "NotiAllowRow", AllowLabel = "NotiAllowText", AllowInput = "NotiAllowInput",
                            BlockRow = "NotiBlockRow", BlockLabel = "NotiBlockText", BlockInput = "NotiBlockInput",
                            IntervalRow = "NotiIntervalRow", IntervalLabel = "NotiIntervalText", IntervalInput = "NotiIntervalInput",
                            CollectToggle = "NotiCollectToggle",
                            FilterHint = "NotiHint";
        /// <summary>문구(번역 키).</summary>
        public const string FilterHeader = "알림 필터";   // loc-key
        public const string AllowLabelText = "이 앱 알림만 듣기";   // loc-key
        public const string AllowPlaceholder = "비우면 모든 앱";   // loc-key
        public const string BlockLabelText = "이 앱 알림은 듣지 않기";   // loc-key
        public const string BlockPlaceholder = "예: Slack, 광고";   // loc-key
        public const string IntervalLabelText = "같은 앱 알림 사이 최소 간격(초)";   // loc-key
        public const string IntervalPlaceholder = "0 = 제한 없음";   // loc-key
        public const string CollectLabel = "바쁠 때 온 알림은 모았다가 한 번에 듣기";   // loc-key
        public const string FilterHintText = "앱 이름(exe 이름도 돼요)이나 알림 제목에 든 낱말을 쉼표로 적어요. 차단이 허용보다 먼저예요. 모은 알림은 최대 10건이고 두 시간이 지나면 버려요(카톡 그림은 마지막 한 장만).";   // loc-key

        /// <summary>목록 입력칸 글자 수 상한.</summary>
        public const int ListMaxChars = 300;
        /// <summary>시각 입력칸 글자 수 상한("23:00").</summary>
        public const int TimeMaxChars = 5;
        /// <summary>간격 입력칸 글자 수 상한(3600까지).</summary>
        public const int IntervalMaxChars = 4;

        /// <summary>바인딩 대상 — 설정창 편집 중엔 Draft.</summary>
        static AppSettings A => SettingsService.Active;

        /// <summary>
        /// 기타 탭에서 두 카드를 찾아 바인딩에 등록한다. 카드가 없으면(베이커 미실행) 경고만 남기고 넘어간다(기능은 저장값대로 동작한다).
        /// </summary>
        public static void Wire(Transform etcPage, BindingSet bindings)
        {
            if (etcPage == null || bindings == null) return;
            var dnd = Find(etcPage, DndCardName);
            var filter = Find(etcPage, FilterCardName);
            if (dnd == null || filter == null)
            {
                Debug.LogWarning($"[QuietCards] 기타 탭 카드 결손(QuietHotkeyUiBaker 재실행 필요) — 방해 금지 {dnd != null}, 알림 필터 {filter != null}");
            }

            if (dnd != null)
            {
                BindToggle(bindings, Find(dnd, DndScheduleToggle), () => A.doNotDisturb.scheduleOn, v => A.doNotDisturb.scheduleOn = v);
                BindTime(bindings, InputOf(dnd, DndStartInput), () => A.doNotDisturb.startMinute, v => A.doNotDisturb.startMinute = v);
                BindTime(bindings, InputOf(dnd, DndEndInput), () => A.doNotDisturb.endMinute, v => A.doNotDisturb.endMinute = v);
                BindText(bindings, InputOf(dnd, DndAppsInput), () => A.doNotDisturb.apps, v => A.doNotDisturb.apps = v);
            }
            if (filter != null)
            {
                BindText(bindings, InputOf(filter, AllowInput), () => A.notificationFilter.allowApps, v => A.notificationFilter.allowApps = v);
                BindText(bindings, InputOf(filter, BlockInput), () => A.notificationFilter.blockApps, v => A.notificationFilter.blockApps = v);
                BindSeconds(bindings, InputOf(filter, IntervalInput), () => A.notificationFilter.minIntervalSec, v => A.notificationFilter.minIntervalSec = v);
                BindToggle(bindings, Find(filter, CollectToggle), () => A.notificationFilter.collectWhenBusy, v => A.notificationFilter.collectWhenBusy = v);
            }
        }

        /// <summary>토글 행(Toggle) 바인딩.</summary>
        static void BindToggle(BindingSet bindings, Transform row, System.Func<bool> get, System.Action<bool> set)
        {
            var toggle = row != null ? row.GetComponent<Toggle>() : null;
            if (toggle == null) { Debug.LogWarning("[QuietCards] 토글 행 결손: " + (row != null ? row.name : "(없음)")); return; }
            bindings.Add(new ToggleWidget(toggle), get, set);
        }

        /// <summary>목록 입력칸 바인딩 — 앞뒤 공백만 걷는다(쉼표 구분 해석은 판정 쪽이 한다).</summary>
        static void BindText(BindingSet bindings, TMP_InputField input, System.Func<string> get, System.Action<string> set)
        {
            if (input == null) return;
            bindings.Add(new InputWidget(input), get, v => set((v ?? "").Trim()));
        }

        /// <summary>
        /// 시각 입력칸 바인딩 — "23:00"·"7:30"·"0730"·"7"을 받아 분으로 저장하고, 표시는 늘 "HH:mm"으로 맞춘다. 알아듣지 못하면 저장값을 그대로 두고
        /// 입력칸도 저장값으로 되돌린다(onChanged — 로드 때도 같은 값으로 다시 쓴다).
        /// </summary>
        static void BindTime(BindingSet bindings, TMP_InputField input, System.Func<int> get, System.Action<int> set)
        {
            if (input == null) return;
            bindings.Add(new InputWidget(input),
                () => DoNotDisturbRules.FormatTime(get()),
                v => { if (DoNotDisturbRules.TryParseTime(v, out int m)) set(m); },
                _ => input.SetTextWithoutNotify(DoNotDisturbRules.FormatTime(get())));
        }

        /// <summary>초 입력칸 바인딩 — 0~NotificationFilterSettings.MaxIntervalSec 정수만 저장하고, 아니면 저장값으로 되돌린다.</summary>
        static void BindSeconds(BindingSet bindings, TMP_InputField input, System.Func<int> get, System.Action<int> set)
        {
            if (input == null) return;
            bindings.Add(new InputWidget(input),
                () => get().ToString(CultureInfo.InvariantCulture),
                v =>
                {
                    if (int.TryParse((v ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)
                        && n >= 0 && n <= NotificationFilterSettings.MaxIntervalSec) set(n);
                },
                _ => input.SetTextWithoutNotify(get().ToString(CultureInfo.InvariantCulture)));
        }

        /// <summary>이름으로 비활성 자식까지 찾는다(첫 번째).</summary>
        static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        /// <summary>이름의 입력칸(TMP_InputField) — 없으면 경고 후 null.</summary>
        static TMP_InputField InputOf(Transform card, string name)
        {
            var t = Find(card, name);
            var input = t != null ? t.GetComponent<TMP_InputField>() : null;
            if (input == null) Debug.LogWarning("[QuietCards] 입력칸 결손: " + name);
            return input;
        }
    }
}
