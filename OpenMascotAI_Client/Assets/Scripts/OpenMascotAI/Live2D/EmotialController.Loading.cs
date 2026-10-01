// ──────────────────────────────────────────────────────────────────────────────
// Live2D/EmotialController.Loading.cs — EmotialController의 3D 로딩 루프 조각.
// 감정이 loading인 동안 VRM 캐릭터가 멈춰 있지 않도록 react/loading 클립을 루프로 걸고, 터치가 밀어내면 한 박자 뒤 되살린다.
// Update가 매 프레임 TickLoadingLoop을, 감정 변경·표정 해제·Bind가 StopLoadingLoop을 부른다. 2D는 해당 없음.
// EN: Loading-loop partial of EmotialController (VRM only): keeps a looping react/loading clip playing while the mood is "loading",
//     reviving it after touch motions displace it. Ticked from Update; stopped on mood change, ClearExpression and rebind.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using OpenMascotAI.Characters;
using OpenMascotAI.Characters.Motion;
using OpenMascotAI.Characters.Ui;
using OpenMascotAI.Characters.Vrm.Motion;
using OpenMascotAI.GUI;
using OpenMascotAI.Layout;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;

using OpenMascotAI.GUI.Log;
using OpenMascotAI.GUI.Satellite;
namespace OpenMascotAI.Live2D
{
    // EmotialController — 로딩 루프 유지·되살리기 (EmotialController.cs 분할)
    public partial class EmotialController
    {
        /// <summary>
        /// 불변식 하나만 지킨다: <b>감정이 loading인 동안 아무것도 안 돌고 있으면 로딩 루프를 건다.</b>
        /// 되살리기(터치가 Force로 루프를 밀어낸 뒤 복귀)와 최초 걸기(감정 전환 순간 터치가 재생 중이라 반응이
        /// 거절돼 루프가 아예 안 걸린 경우)를 한 규칙으로 덮는다 — 규칙 둘이 각자 절반씩 막는 것보다 안전하다.
        /// 터치가 루프를 밀어내는 것 자체는 의도된 동작(기다리는 동안 찔러 볼 수 있어야 한다)이고, 여기서 되돌린다.
        /// 평상시(로딩 아님) 비용은 SyncEmotionCard의 activeSelf 몇 회 + 문자열 비교 1회, 그리고 필드 문자열 비교 1회.
        /// 폐기된 클립을 재생하지 않도록 IsReady와 Bind의 상태 초기화로 이중 방어한다. 붙잡아 둔 루프 클립이 매핑 창의 증분 재빌드(P30)로
        /// 빠져 폐기됐으면 다시 걸기 전에 세트에 있는지 확인해 새로 고른다(K4 후속) — 폐기된 클립을 걸면 감정이 바뀔 때까지 기본 자세로 굳었다.
        /// </summary>
        void TickLoadingLoop()
        {
            if (_moodBucket != "loading") return;                    // 대기 중이 아닐 때의 전체 비용
            if (!IsReady || _character.Kind != CharacterKind.Vrm) { _loadingLoopClip = null; _loadingReviveAt = 0f; return; }
            if (_character.VrmDriver.IsMotionPlaying) { _loadingReviveAt = 0f; return; }
            if (_loadingLoopClip == null && _noLoadingClips) return;  // 풀이 빈 게 확정 — 0.6초마다 헛되이 다시 뒤지지 않는다
            if (_loadingReviveAt <= 0f) { _loadingReviveAt = Time.time + LoadingReviveDelay; return; }   // 터치 직후 딱 붙지 않게 한 박자
            if (Time.time < _loadingReviveAt) return;
            _loadingReviveAt = 0f;
            // 증분 재빌드로 빠진(폐기된) 클립이면 버리고 새로 고른다 — 재생 큐에 있었다면 RebuildMotionSet이 이미 멈췄다(K4 후속).
            if (_loadingLoopClip != null && (_character.VrmMotions == null || !_character.VrmMotions.Contains(_loadingLoopClip)))
                _loadingLoopClip = null;
            var clip = _loadingLoopClip ?? PickLoadingLoop();
            if (clip == null) return;   // PickLoadingLoop이 _noLoadingClips를 세워 다음 프레임부터 위에서 걸러진다
            _loadingLoopClip = clip;
            _character.VrmDriver.PlayMotion(clip, VrmMotionPriority.Normal, true, VariedSpeed());
        }

        /// <summary>로딩 루프 후보 1개. 풀이 비어 있으면 그 사실을 캐시해 이후 프레임에서 다시 고르지 않는다.</summary>
        IVrmMotionClip PickLoadingLoop()
        {
            var set = _character.VrmMotions;
            // 반응과 같은 합집합 규칙(스펙 2026-09-09 모션 체크리스트 §4-2) — 체크한 react_loading 파일 ∪ 켜진 내장 react/loading.
            var loadingFiles = OpenMascotAI.Characters.AutoGen.Live2DAutoSet.FilterReactByMood(_character.Manifest?.reactMotions, "loading");
            var clip = set?.PickUnion(loadingFiles, set.DefaultReactByMood, "loading", null, null,
                                      _character.Manifest?.builtinDisabled, Rand, null, out _);
            if (clip != null) return clip;
            _noLoadingClips = true;
            return null;
        }

        /// <summary>로딩 루프 해제(감정 변경·표정 해제·캐릭터 교체 공통). 걸려 있으면 멈추고 참조를 놓는다.</summary>
        void StopLoadingLoop()
        {
            if (_loadingLoopClip == null) { _loadingReviveAt = 0f; return; }
            _loadingLoopClip = null; _loadingReviveAt = 0f;
            // 루프를 멈추지 않으면 CurrentPriority >= p로 이후 모든 감정 반응이 막힌다.
            if (IsReady && _character.Kind == CharacterKind.Vrm) _character.VrmDriver.StopAllMotions();
        }

    }
}
