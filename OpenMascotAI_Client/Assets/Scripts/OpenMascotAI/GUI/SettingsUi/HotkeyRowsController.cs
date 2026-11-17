// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/HotkeyRowsController.cs
// 설정창 기타 탭 '단축키' 카드(보고서 F8/C9)의 런타임 행 — 베이커(Editor/QuietHotkeyUiBaker)가 굽은 행 자리(HotkeyRows)와 비활성 행 템플릿을 복제해
// 동작 다섯(화면 캡처·영역 캡처·마이크 켜기·끄기·말 멈추기·입력창 열기)의 행을 만든다. 행의 버튼을 누르면 "키를 누르세요…" 상태가 되어 새로 눌린 키를
// GetAsyncKeyState로 훑어(포커스·IME 무관, 눌려 있음과 그 사이 눌림 두 비트 — Pause는 뒤의 것으로만 잡힌다) Settings.HotkeyRules.ScanPress로 해석한다 —
// Esc 취소, Backspace/Delete 비우기, 수식키만이면 기다림, 거절·충돌은
// 아래 안내 줄에 사람 말로. 받아들인 조합은 설정 바인딩(Draft)에 쓰고 확인(Save) 뒤 Capture/GlobalHotkey가 다시 등록한다. 행마다 상태 줄(등록 실패 사유·
// "확인을 누르면 적용돼요", HotkeyRules.RowStatus). 키를 입력받는 동안은 전역 핫키를 멈추고(GlobalHotkey.Suspended) Esc 라우터가 Esc를 양보한다(OwnsEscape).
// UiRuntimeBootstrap.QuietHotkeys가 카드에 붙인다(Attach).
// EN: Runtime rows of the Etc tab's "Shortcuts" card: clones the baked row template into the baked slot for the five hotkey actions.
//     Clicking a row's button captures the next key press via GetAsyncKeyState (focus/IME independent; both the held and the
//     pressed-since-last-read bits, so the instant Pause press is caught), interprets it with
//     HotkeyRules (Esc cancels, Backspace/Delete clears, refusals and conflicts are explained), writes the Draft binding, and shows
//     per-row registration status. While capturing, global hotkeys are suspended and the Esc router stands aside.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using OpenMascotAI.Capture;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>단축키 카드의 행 조립·키 입력받기. 카드 오브젝트에 붙는다(Attach).</summary>
    public sealed class HotkeyRowsController : MonoBehaviour
    {
        /// <summary>기타 탭의 카드 이름 — 베이커와 런타임의 경로 계약.</summary>
        public const string CardName = "HotkeyCard";
        /// <summary>런타임이 행을 쌓는 자리(세로 레이아웃, 베이커가 다섯 줄 높이로 굽는다).</summary>
        public const string RowsName = "HotkeyRows";
        /// <summary>비활성 행 템플릿(라벨 + 상태 줄 + 버튼).</summary>
        public const string RowTemplateName = "HotkeyRowTemplate";
        /// <summary>행 안의 오브젝트 이름 — 라벨·상태 줄·버튼(자비스 탭 행 템플릿과 같은 이름).</summary>
        public const string LabelName = "Label", StatusName = "Status", ButtonName = "ResetButton";
        /// <summary>카드 아래 안내 줄(거절·충돌 안내도 잠깐 여기에).</summary>
        public const string HintName = "HotkeyHint";
        /// <summary>카드 머리(번역 키).</summary>
        public const string HeaderText = "단축키";   // loc-key
        /// <summary>안내 줄 기본 문구(번역 키) — 씬에 구운 글이기도 하다(옛 QuietHotkeyUiBaker가 이 상수로 대조한다 — 바꾸지 않는다).</summary>
        public const string HintText = "줄의 버튼을 누른 다음 쓸 키를 누르세요. Esc는 취소, Backspace·Delete는 지우기예요. 바꾼 키는 확인을 누르면 적용돼요.";   // loc-key
        /// <summary>
        /// 안내 줄 둘째 줄(번역 키) — '화면 캡처'가 무엇을 하는지(점검 2026-11-17 CU-12: 파일로 저장하는 기능으로 읽혔고, 기본 키 Pause가 없는 키보드에서는 트레이·우클릭
        /// 메뉴가 길이다). 런타임이 첫 줄 뒤에 붙여 쓴다(DefaultHint — 칸 높이는 글을 따라 커진다, GUI/Widgets/TextHeightFit).
        /// </summary>
        public const string CaptureHintText = "화면 캡처·영역 캡처는 다음 메시지에 붙일 그림을 찍어요. 화면 캡처는 트레이·우클릭 메뉴에서도 할 수 있어요.";   // loc-key

        /// <summary>안내 줄에 평소 보이는 글(번역 적용) — 첫 줄(키 바꾸는 법) + 둘째 줄(캡처가 하는 일).</summary>
        static string DefaultHint => Loc.T(HintText) + "\n" + Loc.T(CaptureHintText);

        /// <summary>키를 기다리는 최대 시간(초) — 지나면 바꾸지 않고 끝낸다.</summary>
        const float CaptureTimeoutSec = 15f;
        /// <summary>Esc로 끝낸 뒤 Esc 라우터가 Esc를 양보하는 시간(초) — 키 상태 폴링과 Unity 키 이벤트가 한 프레임 어긋나 같은 Esc로 설정창까지 닫히지 않게.</summary>
        const float EscapeGuardSec = 0.5f;
        /// <summary>키 상태 읽기(GetAsyncKeyState) — 훑기(HotkeyRules.PrimeScan·ScanPress)에 넘기는 대리자, 매 프레임 새로 만들지 않게 한 번만.</summary>
        static readonly Func<int, short> s_readKeyState = ReadKeyState;
        /// <summary>가상 키 하나의 GetAsyncKeyState 값(최상위 비트 = 눌려 있음, 최하위 비트 = 직전 호출 뒤 눌림).</summary>
        static short ReadKeyState(int vk) => OpenMascotAI.Native.Win32.GetAsyncKeyState(vk);

        /// <summary>지금 키를 입력받는 카드(없으면 null).</summary>
        static HotkeyRowsController s_capturing;
        /// <summary>이 시각까지는 Esc를 이 카드가 가진 것으로 본다(Esc로 끝낸 직후).</summary>
        static float s_escapeGuardUntil = float.NegativeInfinity;

        /// <summary>Esc를 이 카드가 처리하는 중인가 — 키 입력받는 중이거나 Esc로 끝낸 직후. GUI/Widgets/EscapeKeyRouter가 본다.</summary>
        public static bool OwnsEscape => s_capturing != null || Time.unscaledTime < s_escapeGuardUntil;

        /// <summary>행 하나 — 설정 바인딩의 위젯이기도 하다(값 = 행에 보이는 조합).</summary>
        sealed class Row : IValueWidget<HotkeyCombo>
        {
            public HotkeyAction Action;
            public int Index;
            public TMP_Text Label, Status, ButtonLabel;
            public Button Button;
            public HotkeyCombo Shown;
            public HotkeyRowsController Owner;

            /// <summary>사용자가 조합을 정했을 때만 발화.</summary>
            public event Action<HotkeyCombo> Changed;
            /// <summary>행에 보이는 조합.</summary>
            public HotkeyCombo Value => Shown;
            /// <summary>이벤트 없이 반영(설정창 열기·취소의 LoadAll).</summary>
            public void SetSilently(HotkeyCombo value)
            {
                Shown = value;
                Owner.Paint(this);
            }
            /// <summary>사용자가 정한 조합 — 보이는 값을 바꾸고 바인딩에 알린다(Draft에 쓴다).</summary>
            public void Commit(HotkeyCombo value)
            {
                Shown = value;
                Changed?.Invoke(value);
                Owner.Paint(this);
            }
        }

        readonly List<Row> _rows = new List<Row>();
        readonly bool[] _held = new bool[256];   // 지난 훑기의 키 눌림(새로 눌린 키 판정, HotkeyRules.ScanPress)
        TMP_Text _hint;
        Row _capturing;
        float _captureStartedAt;

        /// <summary>
        /// 카드에 붙여 행을 만들고 바인딩에 등록한다(이미 붙어 있으면 그대로 돌려준다). 행 자리·템플릿이 없으면(베이커 미실행) 경고 후 null.
        /// bindings는 설정창 공용 BindingSet — 열기·취소·LoadAll을 함께 탄다.
        /// </summary>
        public static HotkeyRowsController Attach(Transform card, BindingSet bindings)
        {
            if (card == null || bindings == null) return null;
            var existing = card.GetComponent<HotkeyRowsController>();
            if (existing != null) return existing;
            var rows = card.Find(RowsName);
            var template = card.Find(RowTemplateName) as RectTransform;
            if (rows == null || template == null)
            {
                Debug.LogWarning($"[HotkeyRows] 단축키 카드 결손(QuietHotkeyUiBaker 재실행 필요) — 행 자리 {rows != null}, 템플릿 {template != null}");
                return null;
            }
            var c = card.gameObject.AddComponent<HotkeyRowsController>();
            c._hint = card.Find(HintName)?.GetComponent<TMP_Text>();
            for (int i = 0; i < HotkeyRules.Actions.Length; i++) c.AddRow(template, rows, HotkeyRules.Actions[i], i, bindings);
            c.ShowHint(DefaultHint, false);
            return c;
        }

        /// <summary>템플릿을 복제해 행 하나를 만들고 바인딩(Draft의 hotkeys)에 등록한다.</summary>
        void AddRow(RectTransform template, Transform rows, HotkeyAction action, int index, BindingSet bindings)
        {
            var go = Instantiate(template.gameObject, rows);
            go.name = "Hotkey_" + action;
            go.SetActive(true);
            var t = go.transform;
            var row = new Row
            {
                Action = action, Index = index, Owner = this,
                Label = t.Find(LabelName)?.GetComponent<TMP_Text>(),
                Status = t.Find(StatusName)?.GetComponent<TMP_Text>(),
                Button = t.Find(ButtonName)?.GetComponent<Button>(),
            };
            row.ButtonLabel = row.Button != null ? row.Button.GetComponentInChildren<TMP_Text>(true) : null;
            if (row.Button != null) row.Button.onClick.AddListener(() => BeginCapture(row));
            _rows.Add(row);
            bindings.Add(row, () => SettingsService.Active.hotkeys.Get(action), v => SettingsService.Active.hotkeys.Set(action, v));
            Paint(row);
        }

        /// <summary>탭이 보이면 상태 줄을 다시 칠한다 — 확인 뒤 다시 등록한 결과가 그사이 바뀌었을 수 있다.</summary>
        void OnEnable()
        {
            foreach (var r in _rows) Paint(r);
        }

        /// <summary>탭을 떠나거나 설정창을 닫으면 입력받기를 그만둔다(바꾸지 않는다).</summary>
        void OnDisable()
        {
            if (_capturing != null) EndCapture(false);
        }

        /// <summary>파괴 — 입력받던 중이면 전역 핫키를 되살린다.</summary>
        void OnDestroy()
        {
            if (s_capturing == this) { s_capturing = null; GlobalHotkey.Suspended = false; }
        }

        // ── 키 입력받기 ───────────────────────────────────────────────────────

        /// <summary>행의 버튼 — 그 행을 "키를 누르세요…" 상태로. 다른 행이 기다리는 중이면 그것을 먼저 끝낸다. 버튼 선택을 풀어 Enter·Space가 다시 누르지 않게 한다.</summary>
        void BeginCapture(Row row)
        {
            if (_capturing != null) EndCapture(false);
            _capturing = row;
            s_capturing = this;
            GlobalHotkey.Suspended = true;
            _captureStartedAt = Time.unscaledTime;
            HotkeyRules.PrimeScan(s_readKeyState, _held);   // 이미 누르고 있던 키·전에 눌렸던 키(최하위 비트)는 새 입력이 아니다
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            ShowHint(DefaultHint, false);
            Paint(row);
        }

        /// <summary>입력받기 끝 — byEscape면 잠깐 Esc를 계속 가진다(같은 Esc가 설정창까지 닫지 않게). 전역 핫키를 되살린다.</summary>
        void EndCapture(bool byEscape)
        {
            var row = _capturing;
            _capturing = null;
            if (s_capturing == this) s_capturing = null;
            GlobalHotkey.Suspended = false;
            if (byEscape) s_escapeGuardUntil = Time.unscaledTime + EscapeGuardSec;
            if (row != null) Paint(row);
        }

        /// <summary>입력받는 동안 매 프레임 — 앱이 포커스를 잃었거나 시간이 지나면 끝내고, 아니면 새로 눌린 키 하나를 해석한다.</summary>
        void Update()
        {
            if (_capturing == null) return;
            if (!Application.isFocused || Time.unscaledTime - _captureStartedAt > CaptureTimeoutSec)
            {
                EndCapture(false);
                return;
            }
            // 눌려 있음(최상위 비트)만 보면 Pause·Shift+Pause를 못 받는다 — Pause는 눌림·뗌이 한꺼번에 처리돼 프레임 사이에 끝난다(K9 검토).
            // 그 사이 눌림(최하위 비트)도 함께 본다(HotkeyRules.ScanPress — 순수, EditMode 테스트).
            var press = HotkeyRules.ScanPress(s_readKeyState, _held);
            if (press.Kind == HotkeyPressKind.Ignore) return;
            Handle(_capturing, press);
        }

        /// <summary>해석 결과대로 — 취소·비우기·받아들이기(다른 동작과 겹치면 거절)·거절 안내·무시.</summary>
        void Handle(Row row, HotkeyPress press)
        {
            switch (press.Kind)
            {
                case HotkeyPressKind.Cancel:
                    EndCapture(true);
                    ShowHint(DefaultHint, false);
                    return;
                case HotkeyPressKind.Clear:
                    EndCapture(false);
                    row.Commit(default);
                    ShowHint(DefaultHint, false);
                    return;
                case HotkeyPressKind.Reject:
                    ShowHint(HotkeyRules.Format(press.Combo) + " — " + HotkeyRules.RejectText(press.Reason), true);
                    return;
                case HotkeyPressKind.Accept:
                    var draft = SettingsService.Active != null ? SettingsService.Active.hotkeys : null;
                    if (HotkeyRules.TryFindConflict(draft, row.Action, press.Combo, out var other))
                    {
                        ShowHint(HotkeyRules.Format(press.Combo) + " — " + HotkeyRules.ConflictText(other), true);
                        return;
                    }
                    EndCapture(false);
                    row.Commit(press.Combo);
                    ShowHint(DefaultHint, false);
                    return;
            }
        }



        // ── 칠하기 ───────────────────────────────────────────────────────────

        /// <summary>행을 칠한다 — 라벨(동작 이름), 버튼(조합 또는 "키를 누르세요…"), 상태 줄(등록 실패·확인 대기).</summary>
        void Paint(Row row)
        {
            if (row.Label != null) row.Label.text = HotkeyRules.ActionName(row.Action);
            bool capturing = ReferenceEquals(_capturing, row);
            if (row.ButtonLabel != null)
            {
                row.ButtonLabel.text = capturing ? Loc.T("키를 누르세요…") : HotkeyRules.ComboLabel(row.Shown);
                row.ButtonLabel.color = capturing ? UiTheme.Accent : UiTheme.TextPrimary;
            }
            if (row.Status == null) return;
            var regs = GlobalHotkey.Registrations;
            bool known = GlobalHotkey.HasRegistrations && row.Index < regs.Count;
            var reg = known ? regs[row.Index] : default;
            string status = HotkeyRules.RowStatus(row.Shown, known, reg, out bool warning);
            row.Status.text = status;
            row.Status.color = warning ? UiTheme.Warning : UiTheme.TextSecondary;
        }

        /// <summary>안내 줄 문구·색(경고면 Warning).</summary>
        void ShowHint(string text, bool warning)
        {
            if (_hint == null) return;
            _hint.text = text;
            _hint.color = warning ? UiTheme.Warning : UiTheme.TextSecondary;
        }
    }
}
