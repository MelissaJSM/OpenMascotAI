// ──────────────────────────────────────────────────────────────────────────────
// Settings/SpeakerThresholdModel.cs
// 화자 검증 임계값(0.30~0.80)의 정화·슬라이더 환산·구간 라벨 — 순수. 서버 speaker.py 상수와 짝. 값 글은 기본 보기에서 낱말만(Display(t, false)).
// VoiceTabController(슬라이더·표시)·Settings/SoundMicText(결과 글)·AudioBridge/StreamingSampleMic.Pipeline(/asr 요청)·VoiceSettings(정화)가 쓴다.
// EN: Pure clamp, slider mapping and band label for the speaker-verification cosine threshold; mirrors
//     the server's speaker.py constants. Used by the voice tab and the mic pipeline.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Settings
{
    /// <summary>
    /// 화자 검증 엄격도(코사인 유사도 임계값) — 저장값 0.30~0.80을 슬라이더 0..1로 환산하고 구간 라벨을 준다.
    /// 범위·기본값은 서버 Core/ai/speaker.py의 THRESHOLD_MIN/MAX/DEFAULT와 같아야 한다(스펙 §1 표).
    /// </summary>
    public static class SpeakerThresholdModel
    {
        // 1차 실측(2026-09-02): 주인 짧은 발화 0.51~0.66, 타인 0.06~0.10 — 0.55는 주인 오탈락 위험이 있어 0.45로 하향.
        /// <summary>서버와 같은 범위·기본값.</summary>
        public const float Min = 0.30f, Max = 0.80f, Default = 0.45f;

        /// <summary>범위 밖은 잘라내고 NaN은 기본값으로 — 손상된 settings.json 값이 /asr 요청까지 흘러가면 안 된다.</summary>
        public static float Clamp(float t) => float.IsNaN(t) ? Default : (t < Min ? Min : (t > Max ? Max : t));

        /// <summary>임계값 → 슬라이더 0..1.</summary>
        public static float ToSlider(float threshold) => (Clamp(threshold) - Min) / (Max - Min);

        /// <summary>슬라이더 0..1 → 임계값(소수 2자리 반올림).</summary>
        public static float FromSlider(float v)
        {
            if (v < 0f) v = 0f; else if (v > 1f) v = 1f;
            return (float)Math.Round(Min + v * (Max - Min), 2);
        }

        /// <summary>0.30~0.45 낮음 · 0.45~0.65 보통 · 0.65~0.80 높음.</summary>
        public static string Label(float threshold)
        {
            float t = Clamp(threshold);
            return t < 0.45f ? Loc.T("낮음") : (t < 0.65f ? Loc.T("보통") : Loc.T("높음"));
        }

        /// <summary>"0.45 · 보통" 표시 문구.</summary>
        public static string Display(float threshold) => $"{Clamp(threshold):0.00} · {Label(threshold)}";

        /// <summary>
        /// 엄격도 칸의 값 글 — 고급 보기면 "0.45 · 보통", 기본 보기면 낱말만 "보통"(스펙 2026-10-16 character-app-ui §3-4 — 숫자는 고급에서, 공통 설계 §5-4,
        /// 캐릭터 앱 C4b). 소리·마이크 탭이 '고급 설정 보기'가 바뀔 때 다시 칠한다.
        /// </summary>
        public static string Display(float threshold, bool showNumber) => showNumber ? Display(threshold) : Label(threshold);
    }
}
