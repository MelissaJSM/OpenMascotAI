// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/HotkeyActionRouter.cs
// 전역 핫키 동작(보고서 F8/C9)을 기존 진입점으로 보내는 메인 씬 컴포넌트 — 화면 캡처·영역 캡처 = SnippingOverlay.HandleCaptureRequest(트레이 '화면 캡처'와 같다),
// 마이크 켜기·끄기 = 트레이 '마이크' 액션(잠금 가드·마지막 상태 기록 포함), 말 멈추기 = 말풍선 ✕와 같은 ServerClient.ForceStopResponse(말하는 중이거나
// 답을 기다릴 때·말풍선이 떠 있을 때만), 입력창 열기 = 창을 앞으로 가져와 채팅 입력창에 포커스(근접 표시로 숨어 있어도 잠깐 띄운다; 잠금 중·입력창을 숨긴
// 경우는 하지 않는다). Capture/GlobalHotkey가 Current로 찾아 부른다 — 씬 수명 컴포넌트라 소프트 재시작 뒤 파괴된 참조를 붙들지 않는다(OnDisable에서 비운다).
// UiRuntimeBootstrap.QuietHotkeys(InstallHotkeyRouter)가 호스트에 붙이고 Bind한다.
// EN: Main-scene component that routes global hotkey actions to the existing entry points (capture, tray mic toggle, the balloon's
//     stop path, focusing the chat input). GlobalHotkey looks it up via Current; being scene-scoped it never holds destroyed references.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using S = OpenMascotAI.Settings.SettingsService;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>전역 핫키 동작 라우터(메인 씬). 배선은 Bind.</summary>
    public sealed class HotkeyActionRouter : MonoBehaviour
    {
        /// <summary>입력창을 근접 표시와 무관하게 띄워 두는 시간(초) — 포커스가 들어가면 그다음은 입력 중 판정(ChatInputActivity)이 이어 받는다.</summary>
        const float InputHoldSec = 1.5f;

        /// <summary>지금 메인 씬의 라우터(없으면 null — 인트로·소프트 재시작 중). GlobalHotkey가 눌림을 보낼 곳.</summary>
        public static HotkeyActionRouter Current { get; private set; }

        GameManager _gm;
        Action _toggleMic;
        IconVisibilityController _inputVisibility;
        GameObject _lockPanel;
        Coroutine _focus;

        /// <summary>배선 — toggleMic은 트레이 '마이크' 액션(같은 경로), inputVisibility는 입력창 근접 표시 컨트롤러(없으면 띄우기만 생략), lockPanel은 잠금 판정.</summary>
        public void Bind(GameManager gm, Action toggleMic, IconVisibilityController inputVisibility, GameObject lockPanel)
        {
            _gm = gm;
            _toggleMic = toggleMic;
            _inputVisibility = inputVisibility;
            _lockPanel = lockPanel;
        }

        /// <summary>메인 씬에 들어오면 GlobalHotkey가 찾을 수 있게 등록한다.</summary>
        void OnEnable() => Current = this;

        /// <summary>씬을 떠나면(소프트 재시작) 비운다 — 그동안 눌린 핫키는 GlobalHotkey가 버린다.</summary>
        void OnDisable()
        {
            if (Current == this) Current = null;
        }

        /// <summary>동작 하나를 처리한다(메인 스레드, GlobalHotkey.Update가 부른다).</summary>
        public void Route(HotkeyAction action)
        {
            switch (action)
            {
                case HotkeyAction.ScreenCapture: Capture(true); break;
                case HotkeyAction.RegionCapture: Capture(false); break;
                case HotkeyAction.MicToggle: _toggleMic?.Invoke(); break;   // 잠금 가드·마지막 상태 기록은 트레이 액션 안에 있다
                case HotkeyAction.StopSpeaking: StopSpeaking(); break;
                case HotkeyAction.OpenInput: OpenInput(); break;
            }
        }

        /// <summary>캡처 요청 — 판정(잠금·미연결·모델)과 안내는 SnippingOverlay가 한다(트레이 '화면 캡처'와 같은 곳).</summary>
        void Capture(bool fullScreen)
        {
            var snipping = _gm != null ? _gm.SnippingOverlay : null;
            if (snipping != null) snipping.HandleCaptureRequest(fullScreen);
        }

        /// <summary>말 멈추기 — 말풍선 ✕·Esc와 같은 ForceStopResponse. 멈출 것이 없으면(조용하고 말풍선도 없다) 서버에 취소를 보내지 않는다.</summary>
        void StopSpeaking()
        {
            var server = _gm != null ? _gm.ServerClient : null;
            if (server == null) return;
            var talking = _gm.PanelManager != null ? _gm.PanelManager.Panels[(int)UISettingEnums.PanelsEnum.TalikngPanel] : null;
            if (server.IsSpeakingOrWaiting || (talking != null && talking.activeSelf)) server.ForceStopResponse();
        }

        /// <summary>
        /// 입력창 열기 — 잠금 중이면 하지 않는다(보낼 수도 없다). 입력창을 숨겨 두었으면 이유를 안내한다. 아니면 근접 표시로 숨어 있던 입력창을 잠깐 띄우고,
        /// 창을 앞으로 가져와(투명 창이 키보드를 받게) 다음 프레임에 입력창을 선택·활성화한다(띄운 프레임에는 상호작용이 아직 꺼져 있을 수 있다).
        /// </summary>
        void OpenInput()
        {
            if (_lockPanel != null && _lockPanel.activeSelf) return;
            if (S.Current != null && OpenMascotAI.Settings.ChatInputModeModel.IsHidden(S.Current.chat.iconFade))
            {
                _gm?.ActionManager?.AnnounceText(Loc.T("입력창을 숨겨 두어서 열 수 없어요 (설정 → 캐릭터 → 말풍선·입력 → 입력창)"));
                return;
            }
            var input = ChatInput();
            if (input == null) return;
            if (_inputVisibility != null) _inputVisibility.ShowForInput(InputHoldSec);
            if (_gm != null && _gm.TransparentApp != null) _gm.TransparentApp.FocusForKeyboard();
            if (_focus != null) StopCoroutine(_focus);
            _focus = StartCoroutine(FocusNextFrame(input));
        }

        /// <summary>다음 프레임에 입력창 선택·활성화 — 그사이 잠겼거나 입력창이 꺼졌으면 하지 않는다.</summary>
        IEnumerator FocusNextFrame(TMP_InputField input)
        {
            yield return null;
            _focus = null;
            if (input == null || !input.gameObject.activeInHierarchy || !input.interactable) yield break;
            if (_lockPanel != null && _lockPanel.activeSelf) yield break;
            input.Select();
            input.ActivateInputField();
            input.MoveTextEnd(false);
        }

        /// <summary>채팅 입력창(InputHandler.Inputs[InputField]) — 없으면 null.</summary>
        TMP_InputField ChatInput()
        {
            var handler = _gm != null ? _gm.InputHandler : null;
            var list = handler != null ? handler.Inputs : null;
            int idx = (int)UISettingEnums.InputEnum.InputField;
            return list != null && idx < list.Count ? list[idx] : null;
        }
    }
}
