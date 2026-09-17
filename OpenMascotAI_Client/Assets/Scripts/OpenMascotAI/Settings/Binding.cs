// ──────────────────────────────────────────────────────────────────────────────
// Settings/Binding.cs
// 설정 필드 ↔ UI 위젯 양방향 바인딩(IValueWidget 추상화·Binding·BindingSet) — Unity 비의존.
// SettingsBindingInstaller·VoiceTabController·JarvisTabController가 위젯 어댑터와 함께 바인딩을 등록하고 LoadAll로 동기화한다.
// EN: Unity-independent two-way binding between a settings field and a widget (IValueWidget adapter),
//     plus BindingSet for bulk reload. Registered by the settings-tab controllers.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Settings
{
    /// <summary>UI 위젯 추상화 — Unity 위젯 어댑터(Assembly-CSharp)와 테스트 페이크가 구현.</summary>
    public interface IValueWidget<T>
    {
        /// <summary>위젯이 지금 보여 주는 값.</summary>
        T Value { get; }
        void SetSilently(T value);      // notify 없이 값 반영 (SetValueWithoutNotify)
        event Action<T> Changed;        // 사용자 조작 시에만 발화
    }

    /// <summary>
    /// 위젯 1개 = 설정 필드 1개. 로드(소스→위젯, 조용히)와 사용자 변경(위젯→소스)의
    /// 양방향 규칙을 한 곳에 고정한다. onChanged는 미리보기 부수효과(양방향 공통).
    /// </summary>
    public sealed class Binding<T>
    {
        readonly IValueWidget<T> _widget;
        readonly Func<T> _get;
        readonly Action<T> _set;
        readonly Action<T> _onChanged;

        /// <summary>get/set은 설정 필드 접근자, onChanged는 양방향 공통 부수효과(미리보기). 생성 즉시 위젯 Changed를 구독한다.</summary>
        public Binding(IValueWidget<T> widget, Func<T> get, Action<T> set, Action<T> onChanged = null)
        {
            _widget = widget;
            _get = get;
            _set = set;
            _onChanged = onChanged;
            widget.Changed += OnWidgetChanged;
        }

        /// <summary>소스 값을 위젯에 조용히 반영하고 onChanged를 한 번 부른다(부팅·창 열기·취소 시).</summary>
        public void LoadFromSource()
        {
            var v = _get();
            _widget.SetSilently(v);
            _onChanged?.Invoke(v);
        }

        /// <summary>사용자 조작 → 소스에 쓰고 onChanged.</summary>
        void OnWidgetChanged(T v)
        {
            _set(v);
            _onChanged?.Invoke(v);
        }
    }

    /// <summary>바인딩 묶음 — 설정창 열기/부팅/취소 시 LoadAll 한 번으로 전체 동기화.</summary>
    public sealed class BindingSet
    {
        readonly List<Action> _loaders = new List<Action>();

        /// <summary>바인딩을 만들어 등록하고 돌려준다.</summary>
        public Binding<T> Add<T>(IValueWidget<T> widget, Func<T> get, Action<T> set, Action<T> onChanged = null)
        {
            var b = new Binding<T>(widget, get, set, onChanged);
            _loaders.Add(b.LoadFromSource);
            return b;
        }

        /// <summary>등록 순서대로 전부 LoadFromSource.</summary>
        public void LoadAll()
        {
            foreach (var load in _loaders) load();
        }
    }
}
