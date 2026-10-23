// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/WidgetAdapters.cs
// Unity UI 위젯(TMP_Dropdown·Toggle·Scrollbar·TMP_InputField)을 Settings.IValueWidget<T>로 감싸는 어댑터 모음.
// SettingsBindingInstaller·각 탭 컨트롤러가 BindingSet.Add에 넘긴다. 정수 순환 버튼은 CycleButtonWidget(별도 파일).
// EN: Adapters that wrap Unity UI widgets as Settings.IValueWidget<T> so the pure BindingSet can load/observe them;
//     handed to BindingSet.Add by SettingsBindingInstaller and the tab controllers.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using TMPro;
using UnityEngine.UI;
using OpenMascotAI.Settings;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>TMP_Dropdown의 인덱스 값 어댑터.</summary>
    public sealed class DropdownWidget : IValueWidget<int>
    {
        readonly TMP_Dropdown _dd;
        /// <summary>사용자가 항목을 고를 때만 발화.</summary>
        public event Action<int> Changed;
        /// <summary>onValueChanged를 Changed로 중계한다.</summary>
        public DropdownWidget(TMP_Dropdown dd)
        {
            _dd = dd;
            _dd.onValueChanged.AddListener(v => Changed?.Invoke(v));
        }
        /// <summary>현재 선택 인덱스.</summary>
        public int Value => _dd.value;
        /// <summary>이벤트 없이 인덱스 반영(로드 경로).</summary>
        public void SetSilently(int value) => _dd.SetValueWithoutNotify(value);
    }

    /// <summary>TMP_Dropdown의 "옵션 텍스트" 어댑터 — 마이크 장치처럼 저장값이 인덱스가 아니라 옵션 글인 경우. 목록에 없으면 0번으로 폴백(구 동작).
    /// 리얼톡 '화면 읽는 해상도'는 이것을 쓰지 않는다 — 선택지 글(쉬운 말)과 저장값(옛 영어 이름)이 달라 인덱스 어댑터 + Settings/GeneralTabModel로 바꾼다
    /// (C4cd 검토 후속 M7, 캐릭터 앱 C9 — 옛 주석은 '리얼톡 픽셀처럼'이라 적었다).</summary>
    public sealed class DropdownTextWidget : IValueWidget<string>
    {
        readonly TMP_Dropdown _dd;
        /// <summary>사용자가 항목을 고를 때만 발화(값은 원문 또는 표시 라벨).</summary>
        public event Action<string> Changed;
        /// <summary>onValueChanged를 인덱스→문자열로 바꿔 Changed로 중계한다.</summary>
        public DropdownTextWidget(TMP_Dropdown dd)
        {
            _dd = dd;
            _dd.onValueChanged.AddListener(i =>
            {
                if (i >= 0 && i < _dd.options.Count) Changed?.Invoke(ValueAt(i));
            });
        }
        /// <summary>현재 선택의 저장값 문자열(옵션이 없으면 빈 문자열).</summary>
        public string Value
            => _dd.options.Count > 0 && _dd.value < _dd.options.Count
                ? ValueAt(_dd.value) : "";
        /// <summary>저장값과 같은 항목을 이벤트 없이 선택 — 원문 목록이 있으면 원문으로, 없으면 표시 라벨로 찾고 없으면 0번.</summary>
        public void SetSilently(string value)
        {
            int idx = DropdownRawOptions.TryGet(_dd, out var raw)
                ? raw.IndexOf(value)
                : _dd.options.FindIndex(o => o.text == value);
            _dd.SetValueWithoutNotify(idx == -1 ? 0 : idx);
        }

        /// <summary>원문 목록이 등록돼 있으면 원문(저장값), 아니면 표시 라벨 — DropdownRawOptions.</summary>
        string ValueAt(int i)
            => DropdownRawOptions.TryGet(_dd, out var raw) && i < raw.Count ? raw[i] : _dd.options[i].text;
    }

    /// <summary>Toggle의 isOn 어댑터.</summary>
    public sealed class ToggleWidget : IValueWidget<bool>
    {
        readonly Toggle _toggle;
        /// <summary>사용자가 스위치를 바꿀 때만 발화.</summary>
        public event Action<bool> Changed;
        /// <summary>onValueChanged를 Changed로 중계한다.</summary>
        public ToggleWidget(Toggle toggle)
        {
            _toggle = toggle;
            _toggle.onValueChanged.AddListener(v => Changed?.Invoke(v));
        }
        /// <summary>현재 켜짐 여부.</summary>
        public bool Value => _toggle.isOn;
        /// <summary>이벤트 없이 반영(로드 경로).</summary>
        public void SetSilently(bool value) => _toggle.SetIsOnWithoutNotify(value);
    }

    /// <summary>Scrollbar의 0~1 값 어댑터(슬라이더 설정 전부가 이 형태).</summary>
    public sealed class ScrollbarWidget : IValueWidget<float>
    {
        readonly Scrollbar _bar;
        /// <summary>사용자가 손잡이를 움직일 때만 발화(드래그 중 매 프레임).</summary>
        public event Action<float> Changed;
        /// <summary>onValueChanged를 Changed로 중계한다.</summary>
        public ScrollbarWidget(Scrollbar bar)
        {
            _bar = bar;
            _bar.onValueChanged.AddListener(v => Changed?.Invoke(v));
        }
        /// <summary>현재 값(0~1).</summary>
        public float Value => _bar.value;
        /// <summary>이벤트 없이 반영(로드 경로).</summary>
        public void SetSilently(float value) => _bar.SetValueWithoutNotify(value);
    }

    /// <summary>TMP_InputField 어댑터 — 확정은 onEndEdit(타이핑 중 매 글자 반영 방지).</summary>
    public sealed class InputWidget : IValueWidget<string>
    {
        readonly TMP_InputField _input;
        /// <summary>입력을 마쳤을 때(onEndEdit)만 발화.</summary>
        public event Action<string> Changed;
        /// <summary>onEndEdit을 Changed로 중계한다.</summary>
        public InputWidget(TMP_InputField input)
        {
            _input = input;
            _input.onEndEdit.AddListener(v => Changed?.Invoke(v));
        }
        /// <summary>현재 입력 문자열.</summary>
        public string Value => _input.text;
        /// <summary>이벤트 없이 반영(로드 경로).</summary>
        public void SetSilently(string value) => _input.SetTextWithoutNotify(value);
    }
}
