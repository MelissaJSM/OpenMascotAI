// ──────────────────────────────────────────────────────────────────────────────
// GUI/Bootstrap/UiRuntimeBootstrap.Voice.cs
// UiRuntimeBootstrap의 화자 검증 조각 — 음성 탭 SpeakerCard에 VoiceTabController를 붙이고 등록/보정 녹음용
// UtteranceSampler(전용 자식 GO)를 만든다. InstallSettingsBindings가 WireJarvis 직후·LoadAll 직전에 부른다.
// EN: Speaker-verification slice — binds VoiceTabController to the Voice tab's SpeakerCard and creates the
//     one-shot UtteranceSampler recorder. Called from InstallSettingsBindings right after WireJarvis.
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
    }
}
