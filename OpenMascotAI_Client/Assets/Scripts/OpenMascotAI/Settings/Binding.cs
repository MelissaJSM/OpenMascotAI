using System;
using System.Collections.Generic;

namespace OpenMascotAI.Settings
{
    /// <summary>UI 위젯 추상화 — Unity 위젯 어댑터(Assembly-CSharp)와 테스트 페이크가 구현.</summary>
    public interface IValueWidget<T>
    {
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

        public Binding(IValueWidget<T> widget, Func<T> get, Action<T> set, Action<T> onChanged = null)
        {
            _widget = widget;
            _get = get;
            _set = set;
            _onChanged = onChanged;
            widget.Changed += OnWidgetChanged;
        }

        public void LoadFromSource()
        {
            var v = _get();
            _widget.SetSilently(v);
            _onChanged?.Invoke(v);
        }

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

        public Binding<T> Add<T>(IValueWidget<T> widget, Func<T> get, Action<T> set, Action<T> onChanged = null)
        {
            var b = new Binding<T>(widget, get, set, onChanged);
            _loaders.Add(b.LoadFromSource);
            return b;
        }

        public void LoadAll()
        {
            foreach (var load in _loaders) load();
        }
    }
}
