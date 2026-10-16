// ──────────────────────────────────────────────────────────────────────────────
// Settings/LevelVisibility.cs
// 설정 줄 하나의 보임 판정(순수 — 스펙 2026-10-16 character-app-ui §4-5, 캐릭터 앱 C3 · C1 검토 후속 I2). 보임 = 단계로 보임 && 상황으로 보임.
// 단계로 숨길 때는 그 순간의 활성 여부를 '상황'으로 기억했다가 단계가 풀리면 그대로 돌려주고, 단계가 숨기지 않은 동안에는 활성을 건드리지 않는다
// (원래 코드의 켜고 끄기를 덮지 않게). 단계가 숨긴 동안 코드가 켜고 끄면(SetContext) 기억만 바꾸고 단계가 풀릴 때 반영한다.
// 메서드는 줄에 적용할 SetActive 값을 돌려준다 — null이면 건드리지 않는다. 판정을 부르는 쪽: GUI/SettingsUi/SettingLevelTag(줄에 붙은 표지).
// EditMode LevelVisibilityTests가 숨기고 보이는 순서를 고정한다.
// EN: Pure visibility state for one settings row (level-visible && context-visible). Hiding by level remembers the row's own
//     active state and restores it later; context changes while hidden are remembered. Methods return the SetActive to apply.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Settings
{
    /// <summary>설정 줄 하나의 단계 × 상황 보임 상태. 0값 = 단계가 숨기지 않았고 상황은 보임.</summary>
    public struct LevelVisibility
    {
        bool _hiddenByLevel;   // 지금 비활성이 단계 때문인가
        bool _contextHidden;   // 상황이 원하는 보임의 반대 — 0값이 '보임'이 되게 반대로 든다

        /// <summary>지금 비활성이 단계 때문인가.</summary>
        public bool HiddenByLevel => _hiddenByLevel;

        /// <summary>상황(원래 코드)이 원하는 보임 — 단계가 풀리면 이 값으로 돌린다.</summary>
        public bool ContextVisible => !_contextHidden;

        /// <summary>
        /// 지금 상황으로 보이는가 — 단계가 숨긴 동안이면 기억한 상황, 아니면 줄의 지금 활성(activeNow — 단계가 숨기지 않은 줄의 활성은 원래 코드 몫이라 그것이 상황이다).
        /// "고급" 소제목이 뒤 줄을 볼 때 쓴다(C2 검토 후속 M2).
        /// </summary>
        public bool ContextVisibleNow(bool activeNow) => _hiddenByLevel ? !_contextHidden : activeNow;

        /// <summary>
        /// 보기를 적용한다 — activeNow = 줄의 지금 활성. levelVisible이 false면 처음 숨길 때 지금 활성을 상황으로 기억하고, 켜져 있으면 false를 돌려준다.
        /// true면 이 판정이 숨겼던 경우에만 기억한 상황으로 돌린다(지금과 다를 때만 그 값). 그 밖은 null(건드리지 않는다).
        /// </summary>
        public bool? ApplyView(bool levelVisible, bool activeNow)
        {
            if (!levelVisible)
            {
                if (!_hiddenByLevel) { _contextHidden = !activeNow; _hiddenByLevel = true; }
                return activeNow ? false : (bool?)null;
            }
            if (!_hiddenByLevel) return null;
            _hiddenByLevel = false;
            bool want = !_contextHidden;
            return activeNow != want ? want : (bool?)null;
        }

        /// <summary>
        /// 상황(원래 코드의 켜고 끄기)을 바꾼다 — 단계가 숨긴 동안이면 기억만 하고 null(단계가 풀릴 때 반영), 아니면 지금과 다를 때만 그 값.
        /// </summary>
        public bool? SetContext(bool visible, bool activeNow)
        {
            _contextHidden = !visible;
            if (_hiddenByLevel) return null;
            return activeNow != visible ? visible : (bool?)null;
        }
    }
}
