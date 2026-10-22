// ──────────────────────────────────────────────────────────────────────────────
// Settings/CharacterViewSnapshot.cs
// 설정창을 연 동안 편집되는 3D 뷰 값(회전·조명)의 원본 스냅숏 — 취소 시 되돌리기 위해 캐릭터별로 담는다.
// GUI/CharacterUi/CharacterCardController가 첫 조작 때 Capture, 취소 때 RestoreInto, 세션 시작/확인 때 Clear를 부른다.
// 설정창 하단의 "저장하지 않은 변경이 있어요"(C3 — 캐릭터 앱 C5에서 해요체)는 Differs로 원본과 달라졌는지 묻는다.
// EN: Per-character snapshot of the 3D view values (pitch/yaw/light) edited inside the settings window,
//     so Cancel can restore them even though they are written straight to Current. Used by CharacterCardController.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;

namespace OpenMascotAI.Settings
{
    /// <summary>
    /// 설정창을 연 시점의 3D 뷰 값(회전·조명)을 캐릭터별로 담아 두었다가 취소 시 되돌린다.
    ///
    /// 왜 필요한가: 이 값들은 설정창 안에서 편집되지만 Draft가 아니라 Current에 직접 쓰인다 —
    /// `characters` 섹션이 통째로 Draft 계약 밖이기 때문이다(<see cref="SettingsService.CarryOverExternalFields"/>).
    /// 위치·배율은 설정창 <b>밖</b>에서 조작하므로 즉시 반영이 맞지만, 회전·조명은 창 <b>안</b>의
    /// 컨트롤이라 확인/취소를 따라야 한다. 그 차이를 이 스냅숏이 메운다(2026-08-19 제보).
    /// </summary>
    public sealed class CharacterViewSnapshot
    {
        readonly Dictionary<string, (float pitch, float yaw, float light)> _originals =
            new Dictionary<string, (float, float, float)>();

        /// <summary>담긴 캐릭터 수 — 0이면 되돌릴 것이 없다.</summary>
        public int Count => _originals.Count;

        /// <summary>세션 시작·확인(커밋)으로 원본이 더는 필요 없을 때 비운다.</summary>
        public void Clear() => _originals.Clear();

        /// <summary>
        /// 이 캐릭터의 원본 값을 아직 안 담았으면 담는다. <b>첫 조작 1회만</b> 기록해야
        /// 이후 조작이 원본을 덮지 않는다 — 덮으면 취소해도 중간값으로 되돌아간다.
        /// </summary>
        public void Capture(CharacterState state)
        {
            if (state == null || string.IsNullOrEmpty(state.id)) return;
            if (_originals.ContainsKey(state.id)) return;
            _originals[state.id] = (state.cameraPitch, state.cameraYaw, state.lightIntensity);
        }

        /// <summary>
        /// 담아 둔 캐릭터 중 하나라도 지금 값이 원본과 다른가(C3) — 3D 뷰는 Current에 바로 쓰이지만 취소하면 되돌아가므로
        /// 설정창 하단 줄의 "저장하지 않은 변경이 있어요"에 들어간다. 슬라이더를 원래 자리로 돌려놓았으면 false. 그사이 지운 캐릭터·null 설정은 건너뛴다.
        /// </summary>
        public bool Differs(AppSettings settings)
        {
            if (settings == null) return false;
            foreach (var kv in _originals)
            {
                var st = settings.FindCharacterState(kv.Key);
                if (st == null) continue;
                if (st.cameraPitch != kv.Value.pitch || st.cameraYaw != kv.Value.yaw || st.lightIntensity != kv.Value.light)
                    return true;
            }
            return false;
        }

        /// <summary>담아 둔 값을 되돌리고 비운다. 반환값은 실제로 되돌린 캐릭터 수.</summary>
        public int RestoreInto(AppSettings settings)
        {
            if (settings == null) { _originals.Clear(); return 0; }

            int restored = 0;
            foreach (var kv in _originals)
            {
                var st = settings.FindCharacterState(kv.Key);
                if (st == null) continue;   // 되돌리는 사이에 삭제된 캐릭터는 건너뛴다
                st.cameraPitch = kv.Value.pitch;
                st.cameraYaw = kv.Value.yaw;
                st.lightIntensity = kv.Value.light;
                restored++;
            }
            _originals.Clear();
            return restored;
        }
    }
}
