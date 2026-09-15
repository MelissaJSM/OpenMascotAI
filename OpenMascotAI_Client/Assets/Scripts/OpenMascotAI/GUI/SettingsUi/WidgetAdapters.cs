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
        public event Action<int> Changed;
        public DropdownWidget(TMP_Dropdown dd)
        {
            _dd = dd;
            _dd.onValueChanged.AddListener(v => Changed?.Invoke(v));
        }
        public int Value => _dd.value;
        public void SetSilently(int value) => _dd.SetValueWithoutNotify(value);
    }

    /// <summary>TMP_Dropdown의 "옵션 텍스트" 어댑터 — 마이크 장치·리얼톡 픽셀처럼
    /// 저장값이 인덱스가 아니라 문자열인 경우. 목록에 없으면 0번으로 폴백(구 동작).</summary>
    public sealed class DropdownTextWidget : IValueWidget<string>
    {
        readonly TMP_Dropdown _dd;
        public event Action<string> Changed;
        public DropdownTextWidget(TMP_Dropdown dd)
        {
            _dd = dd;
            _dd.onValueChanged.AddListener(i =>
            {
                if (i >= 0 && i < _dd.options.Count) Changed?.Invoke(ValueAt(i));
            });
        }
        public string Value
            => _dd.options.Count > 0 && _dd.value < _dd.options.Count
                ? ValueAt(_dd.value) : "";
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

    public sealed class ToggleWidget : IValueWidget<bool>
    {
        readonly Toggle _toggle;
        public event Action<bool> Changed;
        public ToggleWidget(Toggle toggle)
        {
            _toggle = toggle;
            _toggle.onValueChanged.AddListener(v => Changed?.Invoke(v));
        }
        public bool Value => _toggle.isOn;
        public void SetSilently(bool value) => _toggle.SetIsOnWithoutNotify(value);
    }

    public sealed class ScrollbarWidget : IValueWidget<float>
    {
        readonly Scrollbar _bar;
        public event Action<float> Changed;
        public ScrollbarWidget(Scrollbar bar)
        {
            _bar = bar;
            _bar.onValueChanged.AddListener(v => Changed?.Invoke(v));
        }
        public float Value => _bar.value;
        public void SetSilently(float value) => _bar.SetValueWithoutNotify(value);
    }

    /// <summary>TMP_InputField 어댑터 — 확정은 onEndEdit(타이핑 중 매 글자 반영 방지).</summary>
    public sealed class InputWidget : IValueWidget<string>
    {
        readonly TMP_InputField _input;
        public event Action<string> Changed;
        public InputWidget(TMP_InputField input)
        {
            _input = input;
            _input.onEndEdit.AddListener(v => Changed?.Invoke(v));
        }
        public string Value => _input.text;
        public void SetSilently(string value) => _input.SetTextWithoutNotify(value);
    }
}
