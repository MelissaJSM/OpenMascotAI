// ──────────────────────────────────────────────────────────────────────────────
// Characters/EmotionImageSlots.cs
// 감정 이미지 슬롯 5종(Idle/Happy/Sad/Angry/Loading)의 이름·순서·라벨과 감정 문자열→슬롯 대응표.
// 매니페스트(emotionImages)·저장소·로더·말풍선(EmotialController)·채팅 로그(LogController)가 같은 표를 쓴다.
// EN: The five emotion-image slots (names, canonical order, labels) and the emotion-string → slot mapping shared by
//     the manifest, the image store/loader, the speech balloon and the chat log.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Characters
{
    /// <summary>
    /// 캐릭터별 감정 이미지(말풍선·채팅 프로필) 슬롯 — 스펙 2026-08-16 §3.1.
    /// 표정 슬롯(EmotionSlots)과는 별개 타입: 표정에는 Idle이 없고("표정 없음"=-1) 감정 이미지에는 Idle이 있다.
    /// </summary>
    public static class EmotionImageSlots
    {
        /// <summary>슬롯 이름 5종 — 매니페스트 emotionImages[].slot과 파일명(emotion/&lt;slot&gt;.png)에 그대로 쓰인다.</summary>
        public const string Idle = "Idle", Happy = "Happy", Sad = "Sad", Angry = "Angry", Loading = "Loading";
        /// <summary>순서 = 내장 폴백 리스트(LogController.emotionSprite, 씬 직렬화 5장) 인덱스.</summary>
        public static readonly string[] All = { Idle, Happy, Sad, Angry, Loading };
        static readonly string[] Labels = { "평상", "기쁨", "슬픔", "화남", "생각 중" };   // loc-key — Label()이 Loc.T('생각 중' — 표정·모션 창과 같은 이름, 캐릭터 앱 C4a)

        /// <summary>내장 스프라이트 리스트 인덱스(All 순서). 정규형만 인정(대소문자 구분), 미지정 -1.</summary>
        public static int BuiltInIndex(string slot) => string.IsNullOrEmpty(slot) ? -1 : Array.IndexOf(All, slot);
        /// <summary>정규 슬롯 이름인가(All에 있는가).</summary>
        public static bool IsValid(string slot) => BuiltInIndex(slot) >= 0;
        /// <summary>UI 표시용 번역 라벨. 정규 슬롯이 아니면 이름 그대로.</summary>
        public static string Label(string slot) { int i = BuiltInIndex(slot); return i < 0 ? (slot ?? "") : Loc.T(Labels[i]); }
        /// <summary>번역 전 한국어 라벨 — 베이커 전용(영어 Play 뒤 도메인 리로드 없이 베이크해도 원문을 굽는다).</summary>
        public static string RawLabel(string slot) { int i = BuiltInIndex(slot); return i < 0 ? (slot ?? "") : Labels[i]; }

        /// <summary>
        /// 감정 문자열 → 슬롯(대소문자·앞뒤 공백 무시). 구 EmotialController.EmotionMapBalloon과
        /// LogController.EmotionProfile(내용이 같았던 두 표)을 이것 하나로 통합.
        /// </summary>
        public static string SlotFor(string emotion)
        {
            if (string.IsNullOrWhiteSpace(emotion)) return Idle;
            switch (emotion.Trim().ToLowerInvariant())
            {
                case "angry": return Angry;
                case "fear":
                case "sad": return Sad;
                case "happy":
                case "tender": return Happy;
                case "loading": return Loading;
                default: return Idle;   // idle / neutral / surprise / 미지정
            }
        }

        /// <summary>채팅 프로필용 — 생각중(Loading)은 평상으로 접힌다(과거 로그에 "생각중" 얼굴은 어색하다).</summary>
        public static string ChatSlotFor(string emotion) { var s = SlotFor(emotion); return s == Loading ? Idle : s; }
    }
}
