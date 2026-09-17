// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/CycleButtonWidget.cs
// 버튼 하나로 정수 후보를 순환하는 IValueWidget<int> 어댑터 — JarvisTabController.Cycle이 만들어 BindingSet에 등록한다.
// EN: Cycle-button widget adapter (IValueWidget<int>) that steps through a fixed set of integers on each click;
//     created by JarvisTabController.Cycle and registered in the settings BindingSet.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using TMPro;
using UnityEngine.UI;
using OpenMascotAI.Settings;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>
    /// 버튼 하나로 정해진 정수 후보를 순환하는 위젯 어댑터(자비스 탭의 대기 시간·호출 수·타임아웃).
    /// 슬라이더/드롭다운 원본이 씬에 없어도 되고(행 템플릿의 버튼 하나면 된다), 값이 4~5개뿐이라
    /// "누를 때마다 다음 값"이 가장 짧은 조작이다. 표시 문구 = 값 + suffix (예 "30초").
    /// 저장값이 후보에 없으면(구 저장·수동 편집) 가장 가까운 후보로 스냅해 보여 준다 — 실제 저장값은
    /// 사용자가 누르는 순간 후보 값으로 정정된다.
    /// </summary>
    public sealed class CycleButtonWidget : IValueWidget<int>
    {
        readonly Button _button;
        readonly TMP_Text _label;
        readonly int[] _options;
        readonly string _suffix;
        int _value;

        /// <summary>사용자가 버튼을 눌러 값이 바뀔 때만 발화한다(SetSilently는 발화하지 않는다).</summary>
        public event Action<int> Changed;

        /// <summary>버튼 클릭을 Next에 잇고 첫 후보로 표시를 초기화한다. options가 비면 ArgumentException.</summary>
        public CycleButtonWidget(Button button, TMP_Text label, int[] options, string suffix = "")
        {
            if (options == null || options.Length == 0) throw new ArgumentException("options 비어 있음", nameof(options));
            _button = button; _label = label; _options = options; _suffix = suffix ?? "";
            _value = options[0];
            Paint();
            if (_button != null) _button.onClick.AddListener(Next);
        }

        /// <summary>현재 값(항상 후보 중 하나).</summary>
        public int Value => _value;

        /// <summary>저장값을 이벤트 없이 반영 — 후보에 없으면 가장 가까운 후보로 스냅해 보여 준다(Binding.LoadFromSource 경로).</summary>
        public void SetSilently(int value)
        {
            _value = Snap(value);
            Paint();
        }

        /// <summary>버튼 클릭: 다음 후보로 순환(끝이면 처음으로)하고 Changed를 발화한다.</summary>
        void Next()
        {
            int i = IndexOf(_value);
            _value = _options[(i + 1) % _options.Length];
            Paint();
            Changed?.Invoke(_value);
        }

        /// <summary>후보 중 정확히 일치하는 인덱스, 없으면 가장 가까운 값의 인덱스.</summary>
        int IndexOf(int value)
        {
            int best = 0, bestDiff = int.MaxValue;
            for (int i = 0; i < _options.Length; i++)
            {
                if (_options[i] == value) return i;
                int d = Math.Abs(_options[i] - value);
                if (d < bestDiff) { bestDiff = d; best = i; }
            }
            return best;
        }

        /// <summary>값을 가장 가까운 후보 값으로 정정한다.</summary>
        int Snap(int value) => _options[IndexOf(value)];

        /// <summary>라벨을 "값 + suffix"로 다시 칠한다.</summary>
        void Paint()
        {
            if (_label != null) _label.text = _value + _suffix;
        }
    }
}
