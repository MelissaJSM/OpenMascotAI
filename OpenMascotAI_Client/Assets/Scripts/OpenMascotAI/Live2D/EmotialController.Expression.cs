// ──────────────────────────────────────────────────────────────────────────────
// Live2D/EmotialController.Expression.cs — EmotialController의 표정 조각.
// 감정 문자열 → 매니페스트 슬롯 → 2D 표정 인덱스 / 3D 표정 키 적용, mood 전환 순간의 반응 모션, 민감 터치 표정 오버라이드와 복귀, 표정 해제.
// ServerClient(감정 결과·ClearExpression)와 ActionManager(시스템 안내)가 UpdateLive2DExpression을 부른다.
// EN: Expression partial of EmotialController: maps emotion strings to manifest slots and applies them (2D index / 3D key),
//     fires the mood-change reaction motion, handles the sensitive-touch expression override/restore and ClearExpression.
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
    // EmotialController — 표정 갱신·터치 표정 오버라이드·표정 해제 (EmotialController.cs 분할)
    public partial class EmotialController
    {
        // ── 표정 ─────────────────────────────────────────────────────────
        /// <summary>표정 갱신(카드도 함께). 기존 호출부 호환 오버로드.</summary>
        public void UpdateLive2DExpression(string emotion) => UpdateLive2DExpression(emotion, updateCard: true);

        /// <summary>표정 갱신. <paramref name="updateCard"/>가 false면 표정만 바꾸고 감정 카드 슬롯(_balloonSlotWanted)은
        /// 건드리지 않는다 — 시스템 안내가 표정을 Idle로 되돌릴 때 카드가 "평상"으로 바뀌지 않게(스펙 2026-09-16 표시 소유권 §2.1).</summary>
        public void UpdateLive2DExpression(string emotion, bool updateCard)
        {
            DebugLog.Verbose($"감정 결과 : {emotion}");
            if (!IsReady) { _pendingEmotion = emotion; _pendingUpdateCard = updateCard; return; }

            var slot = !string.IsNullOrEmpty(emotion) && EmotionToSlot.TryGetValue(emotion, out var s0) ? s0 : null;
            if (_character.Kind == CharacterKind.Vrm)
            {
                var key = slot != null ? _character.Manifest.ExpressionFor(slot) : "";
                // 로딩 슬롯이 비어 있으면 합성 로딩 표정 — 기존 캐릭터(재매핑 전)도 로딩 중 무표정이 되지 않게(2026-08-22).
                if (slot == EmotionSlots.Loading && string.IsNullOrEmpty(key)) key = OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.LoadingKey;
                _character.VrmDriver.SetEmotionKey(key);
                CancelTouchExpressionOverride();   // 새 감정이 터치 표정 오버라이드를 대체 — 낡은 복귀 예약을 지운다
                var mood = DefaultVrmaScan.MoodBucketOf(slot);
                if (mood != _moodBucket)
                {
                    _moodBucket = mood;
                    StopLoadingLoop();   // 로딩 루프가 걸려 있었다면 먼저 멈춘다 — 안 그러면 이후 모든 감정 반응이 막힌다
                    // "로딩 클립 없음" 캐시는 로딩 구간마다 한 번씩만 유효하다 — 로딩에 들어설 때 풀어 준다.
                    // 안 풀면 매핑 창에서 react_loading 파일·내장을 켜도 캐릭터를 갈아 끼우기 전까지 반영되지 않는다.
                    if (mood == "loading") _noLoadingClips = false;

                    // 전환 순간 반응(스펙 §7 + 2026-09-09 모션 체크리스트 §4-2): 매니페스트 반응 목록의 체크 파일 ∪
                    // 켜진 내장 react/<mood>. 비면 표정만 바뀐다.
                    var set = _character.VrmMotions;
                    var reactFiles = OpenMascotAI.Characters.AutoGen.Live2DAutoSet.FilterReactByMood(_character.Manifest?.reactMotions, mood);
                    var rclip = set?.PickUnion(reactFiles, set.DefaultReactByMood, mood, null, null,
                                               _character.Manifest?.builtinDisabled, Rand, null, out _);
                    if (rclip != null)
                    {
                        bool loop = mood == "loading";   // 로딩만 루프 — 대기가 몇 초든 계속 움직인다
                        _character.VrmDriver.PlayMotion(rclip, VrmMotionPriority.Normal, loop, VariedSpeed(), VariedAmplitude());
                        if (loop) { _loadingLoopClip = rclip; _loadingReviveAt = 0f; }
                    }
                }
            }
            else
            {
                int index = -1;
                if (slot != null && _character.SlotToIndex.TryGetValue(slot, out var i)) index = i;
                _character.Expression.CurrentExpressionIndex = index;   // -1 = 표정 없음(구 Live2DList.Idle)

                // 2026-08-29: 2D도 VRM과 대칭으로 mood 전환 순간 반응 모션을 1회 재생한다. Update()의 로딩 루프는
                // "_character.Kind != Vrm이면 즉시 리턴"하는 가드가 있어 _moodBucket="loading"이 되어도 2D에는 영향이 없다.
                // 2026-08-29 2차: oma_react_loading이 생겨 loading 전환 제외를 없앴다 — 클립이 없는 기존 캐릭터는
                // PickReactFile이 null을 돌려주므로 그대로 안전하다.
                var mood = DefaultVrmaScan.MoodBucketOf(slot);
                if (mood != _moodBucket)
                {
                    _moodBucket = mood;
                    var reactFiles = _character.Manifest?.reactMotions;
                    var pick = OpenMascotAI.Characters.AutoGen.Live2DAutoSet.PickReactFile(reactFiles, mood);
                    if (pick != null && _character.Motions.TryGetValue(pick, out var reactClip))
                        PlayMotion(reactClip);   // 기본값 Force·비루프
                }
            }

            // 카드는 여기서 띄우지 않는다 — 원하는 슬롯만 적고, 표시·숨김은 SyncEmotionCard가 매 프레임 맞춘다
            // (창 열림·설정 토글을 여기서 보면 창을 닫을 때 되돌릴 경로가 없다 — 스펙 2026-09-16 표시 소유권 §1).
            if (updateCard && !string.IsNullOrEmpty(emotion)) _balloonSlotWanted = EmotionImageSlots.SlotFor(emotion);
        }

        // ── 터치 표정 오버라이드 ──────────────────────────────────────────
        /// <summary>민감 반응 표정(스펙 §5): 0·1단계 창피(oma:shy), 2단계 angry 슬롯(없으면 shy).
        /// 모션 종료(MotionEnded) 시 원래 키로 복귀 — 구독은 오버라이드 중에만 유지한다.</summary>
        void ApplySensitiveExpression(int stage)
        {
            var d = _character.VrmDriver;
            var angry = _character.Manifest != null ? _character.Manifest.ExpressionFor(EmotionSlots.Angry) : "";
            var key = stage >= 2 && !string.IsNullOrEmpty(angry) ? angry : OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.ShyKey;
            if (_touchExprRestore == null)   // 연타 중엔 최초의 원래 키만 기억
            {
                _touchExprRestore = d.CurrentEmotionKey ?? "";
                d.MotionEnded += RestoreTouchExpression;
            }
            d.SetEmotionKey(key);
        }

        /// <summary>MotionEnded 핸들러 — 터치 반응 모션이 끝나면 오버라이드 전 키로 되돌리고 구독을 푼다.</summary>
        void RestoreTouchExpression(IVrmMotionClip _)
        {
            if (_touchExprRestore == null) return;
            if (IsReady && _character.Kind == CharacterKind.Vrm)
            {
                _character.VrmDriver.SetEmotionKey(_touchExprRestore);
                _character.VrmDriver.MotionEnded -= RestoreTouchExpression;
            }
            _touchExprRestore = null;
        }

        /// <summary>감정이 새로 확정되면 터치 표정 오버라이드는 끝난 것 — 대기 중인 복귀를 취소한다.
        /// 취소하지 않으면 반응 모션이 끝날 때 터치 '이전'의 낡은 키가 새 감정을 덮어쓴다(2026-08-28 최종 리뷰 #1).</summary>
        void CancelTouchExpressionOverride()
        {
            if (_touchExprRestore == null) return;
            if (IsReady && _character.Kind == CharacterKind.Vrm)
                _character.VrmDriver.MotionEnded -= RestoreTouchExpression;
            _touchExprRestore = null;
        }

        /// <summary>표정 해제(구 ServerClient.SetLive2DIdle의 직접 접근 대체).</summary>
        public void ClearExpression()
        {
            _pendingEmotion = null;
            _pendingUpdateCard = true;
            // 감정 카드(_balloonSlotWanted)는 여기서 건드리지 않는다 — 카드 해제는 PanelManager.ResponseTextEnd → ClearEmotionCard의 계약
            CancelTouchExpressionOverride();   // 표정 해제도 새 감정(없음) 확정과 같은 의미 — 낡은 복귀 예약을 지운다
            // 표정 해제 = 감정 없음(neutral). 로딩 중에 들어오면(서버 대기 취소 등) 루프도 같이 내린다 —
            // 안 그러면 대기가 끝났는데도 루프가 계속 돌며 이후 감정 반응을 전부 막는다.
            _moodBucket = "neutral";
            StopLoadingLoop();
            if (IsReady) { if (_character.Kind == CharacterKind.Vrm) _character.VrmDriver.ClearEmotion(); else _character.Expression.CurrentExpressionIndex = -1; }
        }

    }
}
