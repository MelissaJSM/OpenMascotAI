// ──────────────────────────────────────────────────────────────────────────────
// Live2D/EmotialController.Card.cs — EmotialController의 감정 카드 조각.
// 원하는 슬롯(_balloonSlotWanted)과 실제 표시를 매 프레임 SyncEmotionCard로 맞추고(판정은 Layout.EmotionCardGate), 카드 뷰(ThinkBalloonView)를 지연 해석한다.
// PanelManager.ResponseTextEnd가 ClearEmotionCard를, CharacterHost.EmotionImageChanged가 OnEmotionImageChanged를 부른다.
// EN: Emotion-card partial of EmotialController: reconciles the wanted slot with what is shown each frame (EmotionCardGate decides),
//     lazily resolves ThinkBalloonView, and swaps the slot sprite when the user changes it in settings.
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
    // EmotialController — 감정 카드 표시·동기화·말풍선 이미지 (EmotialController.cs 분할)
    public partial class EmotialController
    {
        /// <summary>감정 카드. 설치기(UiRuntimeBootstrap)가 EmotialController.Awake보다 늦게 붙일 수 있어 지연 해석한다.</summary>
        private ThinkBalloonView BalloonView
        {
            get
            {
                if (_balloonView != null) return _balloonView;
                if (_panelManager == null) return null;
                var go = _panelManager.Panels[(int)UISettingEnums.PanelsEnum.ThinkPanel];
                _balloonView = go != null ? go.GetComponent<ThinkBalloonView>() : null;
                if (_balloonView == null && go != null && !_balloonViewWarned)
                {
                    // 설치기는 FindRect로, 여기는 PanelManager.Panels로 같은 오브젝트를 찾는다 —
                    // 둘이 어긋나면 카드 없이 조용히 옛 경로로 도는 것을 막는다.
                    _balloonViewWarned = true;
                    Debug.LogWarning("[EmotialController] ThinkBalloonView 없음 — 배경 카드 없이 옛 경로로 표시한다");   // loc-ignore
                }
                return _balloonView;
            }
        }

        /// <summary>대화 종료 — 카드를 내린다(실제 숨김은 같은 프레임의 SyncEmotionCard).</summary>
        public void ClearEmotionCard() => _balloonSlotWanted = null;

        /// <summary>
        /// 원하는 슬롯(_balloonSlotWanted) vs 지금 떠 있는 슬롯을 EmotionCardGate로 비교해 필요한 것만 한다.
        /// 창(설정·로그)이 열려 있거나 설정 토글이 꺼져 있으면 목표는 "없음"이다.
        /// </summary>
        void SyncEmotionCard()
        {
            if (_panelManager == null || S.Current == null) return;
            var panels = _panelManager.Panels;
            bool blocked = panels[(int)UISettingEnums.PanelsEnum.SettingPanel].activeSelf
                        || panels[(int)UISettingEnums.PanelsEnum.LOGPanel].activeSelf;
            var think = panels[(int)UISettingEnums.PanelsEnum.ThinkPanel];
            string shown = think.activeSelf && IsThinkPanelActive() ? _lastBalloonSlot : null;   // 패널이 꺼져 있으면 View를 묻지 않는다(폴백 GetComponent 매 프레임 방지)
            switch (EmotionCardGate.Decide(_balloonSlotWanted, shown, blocked, S.Current.character.thinkBalloon))
            {
                case EmotionCardAction.Show:
                    _lastBalloonSlot = _balloonSlotWanted;
                    var view = BalloonView;
                    if (view != null) view.Show(_balloonSlotWanted, ResolveBalloonSprite(_balloonSlotWanted));
                    else { think.SetActive(true); ApplyBalloonSprite(_balloonSlotWanted); }
                    break;
                case EmotionCardAction.Hide:
                    ThinkBalloonView.HideOrDeactivate(think);
                    break;
            }
        }

        // ── 말풍선 이미지 ────────────────────────────────────────────────
        /// <summary>현재 캐릭터의 슬롯 이미지 → 없으면 내장(LogController.EmotionSprite) — EmotionImageResolver 단일 경로.</summary>
        Sprite ResolveBalloonSprite(string slot)
            => _logController == null ? null : EmotionImageResolver.Resolve(_character, _logController.EmotionSprite, slot);

        /// <summary>카드 안 이미지·테두리 색 교체(등장 재생 없음). View가 없으면 씬 Image에 직접 넣는 옛 경로.</summary>
        void ApplyBalloonSprite(string slot)
        {
            var sprite = ResolveBalloonSprite(slot);
            var view = BalloonView;
            if (view != null) { view.ApplyEmotion(slot, sprite); return; }
            if (thinkBalloonImage != null && sprite != null) thinkBalloonImage.sprite = sprite;
        }

        /// <summary>카드가 떠 있는가. View가 있으면 퇴장 페이드 중을 제외한 실제 표시 여부를 묻는다
        /// (activeSelf는 페이드 0.12초 동안 아직 true다).</summary>
        bool IsThinkPanelActive()
        {
            var view = BalloonView;
            if (view != null) return view.IsShown;
            return _panelManager != null && _panelManager.Panels[(int)UISettingEnums.PanelsEnum.ThinkPanel].activeSelf;
        }

        /// <summary>설정 카드에서 슬롯 이미지가 바뀜 — 그 슬롯을 표시 중이면 즉시 갈아 끼운다.</summary>
        void OnEmotionImageChanged(string slot)
        {
            if (string.IsNullOrEmpty(slot) || slot != _lastBalloonSlot) return;
            if (IsThinkPanelActive()) ApplyBalloonSprite(slot);
        }

    }
}
