// ──────────────────────────────────────────────────────────────────────────────
// GUI/Bootstrap/UiRuntimeBootstrap.Voice.cs
// UiRuntimeBootstrap의 음성 탭 조각 — SpeakerCard에 VoiceTabController를 붙이고 등록/보정 녹음용
// UtteranceSampler(전용 자식 GO)를 만든다(InstallSettingsBindings가 WireJarvis 직후·LoadAll 직전에 부른다).
// '이름을 부를 때만 대답하기' 토글 아래 안내 줄(CallNameHintLine, C11)과 마이크 카드 안내 줄(AddMicHint — 캐릭터 앱 C4b)도 여기서 붙인다(Install이 부른다).
// EN: Voice-tab slice — binds VoiceTabController to the SpeakerCard and creates the one-shot UtteranceSampler recorder
//     (called from InstallSettingsBindings right after WireJarvis), and adds the call-name hint line (C11) and the mic hint line (C4b).
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using OpenMascotAI.GUI.SettingsUi;

namespace OpenMascotAI.GUI.Bootstrap
{
    /// <summary>UiRuntimeBootstrap의 화자 검증(내 목소리만 듣기) 배선 — 음성 탭 SpeakerCard 조립 + 일회성 녹음기(partial).</summary>
    public static partial class UiRuntimeBootstrap
    {
        /// <summary>
        /// 카드가 없으면(VoiceTabBaker 미실행) 경고 후 계속 — 마이크·/asr 판정 자체는 카드 없이도 동작한다.
        /// 녹음기는 전용 자식 GO에 둔다: UtteranceSampler가 MicrophoneRecord를 하나 더 붙이므로 GameManager GO의
        /// 컴포넌트 탐색과 섞이지 않게 한다. WireJarvis 직후·LoadAll 직전에 부른다(슬라이더 바인딩이 그 LoadAll을 탄다).
        ///
        /// 설정창 닫기(SettingsClosing)는 카드의 CancelFlow에 잇는다 — 창이 닫히며 메인 마이크가 재개되기 전에
        /// 등록·보정 녹음이 장치를 놓아야 한다(JarvisHost.ApplyFileIndexSettings를 SettingsCommitted에 잇는 것과 같은 방식).
        /// </summary>
        static void WireVoiceSpeaker(GameManager gm, GameObject host, RectTransform settingRt,
            SettingsUi.SettingsBindingInstaller bindings)
        {
            var page = settingRt != null ? settingRt.Find("ContentArea/Voice") : null;
            var card = page != null ? page.Find("Viewport/Content/SpeakerCard") : null;
            if (card == null)
            {
                Debug.LogWarning("[UiBootstrap] 화자 카드 미발견(VoiceTabBaker 미실행?) — 카드 조립 생략");
                return;
            }
            var samplerGo = new GameObject("UtteranceSampler");
            samplerGo.transform.SetParent(host.transform, false);
            var sampler = samplerGo.AddComponent<AudioBridge.UtteranceSampler>();
            // 등록 샘플이 실사용과 같은 기준으로 잘리도록 메인 마이크의 VAD 파라미터를 물려받는다.
            sampler.Configure(gm.StreamingSampleMic != null ? gm.StreamingSampleMic.microphoneRecord : null);
            var ctrl = host.AddComponent<SettingsUi.VoiceTabController>();
            if (!ctrl.Bind(page, bindings.Bindings, gm.ServerClient, sampler, gm.SettingController))
            {
                // 배선 실패(베이크 결손·참조 누락) — 빈 컴포넌트와 마이크를 쥔 녹음기를 남기지 않는다.
                Object.Destroy(ctrl);
                Object.Destroy(samplerGo);
                return;
            }
            if (gm.SettingController != null) gm.SettingController.SettingsClosing += ctrl.CancelFlow;
            Debug.Log("[UiBootstrap] 화자 카드 배선 완료");
        }

        /// <summary>
        /// 음성 탭 "호출 활성화" 토글 행 아래에 안내 줄을 붙인다(C11) — 켜면 어떤 이름에 반응하는지 화면에 없어, 서버 캐릭터 이름 전체를
        /// 불러야 하는 줄 모르고 마이크 고장으로 오해했다. 행은 씬의 Toggle 프리팹 인스턴스(베이커 없음)라 런타임 줄이다(멱등).
        /// </summary>
        static void AddCallNameHint(GUI.Widgets.ToggleManager toggleManager)
        {
            var toggles = toggleManager != null ? toggleManager.Toggles : null;
            int index = (int)UISettingEnums.TogglesEnum.IsCallNow;
            var toggle = toggles != null && index < toggles.Count ? toggles[index] : null;
            if (toggle == null)
            {
                Debug.LogWarning("[UiBootstrap] 호출 활성화 토글(IsCallNow) 미발견 — 안내 줄 생략");
                return;
            }
            if (CallNameHintLine.Attach(toggle.transform) == null)
                Debug.LogWarning("[UiBootstrap] 호출 활성화 안내 줄을 만들지 못함(행 부모 없음)");
        }

        /// <summary>마이크 카드 안내 줄 이름 — Settings/SettingLevels의 "Voice/MicCard/MicHint"(기본)와 같은 이름.</summary>
        const string MicHintName = "MicHint";

        /// <summary>
        /// 소리·마이크 탭 마이크 카드의 '마이크 장치' 줄 아래 안내 줄(스펙 2026-10-16 character-app-ui §3-4, 캐릭터 앱 C4b) — "말로 대화하려면 서버에서 음성 인식을 켜고
        /// (관리 패널 '목소리·듣기') 트레이 메뉴 '마이크'를 켜세요." 마이크 카드에는 행 템플릿이 없어 스피커 카드의 템플릿을 안내 줄로 복제한다(TemplateRowFactory.Note —
        /// 글 길이만큼 늘어난다). 단계 표·기동 자가 점검보다 먼저(Install 11-6) 만들어 표의 줄 이름으로 찾게 한다(멱등 — 이미 있으면 그대로).
        /// </summary>
        static void AddMicHint(RectTransform settingRt)
        {
            var content = settingRt != null ? settingRt.Find("ContentArea/Voice/Viewport/Content") : null;
            var card = content != null ? content.Find("MicCard") : null;
            var template = content != null ? content.Find("OutputCard/" + SoundCardNames.RowTemplate) as RectTransform : null;
            if (card == null || template == null)
            {
                Debug.LogWarning("[UiBootstrap] 마이크 카드 안내 줄 생략 — 마이크 카드 " + (card != null) + ", 스피커 카드 RowTemplate " + (template != null));
                return;
            }
            if (card.Find(MicHintName) != null) return;
            var text = TemplateRowFactory.Note(template, card, OpenMascotAI.Settings.SoundMicText.MicHint(OpenMascotAI.Intro.PanelScreens.VoiceListening));
            if (text == null) { Debug.LogWarning("[UiBootstrap] 마이크 카드 안내 줄을 만들지 못함(템플릿 라벨 없음)"); return; }
            text.transform.parent.name = MicHintName;   // Note 줄의 이름("Note")을 단계 표의 이름으로
        }
    }
}
