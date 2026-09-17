// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/VoiceTabController.Status.cs — VoiceTabController의 상태 문구·버튼·최근 판정 조각(partial)
// /asr/status 응답을 SpeakerStatusCache에 반영하고 상태 문구·세 버튼 활성/문구(SpeakerCardButtons 규칙)·최근 판정 표시를 칠한다.
// EN: VoiceTabController partial that paints the status line, the three buttons (via SpeakerCardButtons) and the
//     latest verdict from /asr/status and RuntimeState.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Linq;
using OpenMascotAI.Audio;
using OpenMascotAI.AudioBridge;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using OpenMascotAI.Server;
using OpenMascotAI.Server.Protocol;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using S = OpenMascotAI.Settings.SettingsService;
using RS = OpenMascotAI.Settings.RuntimeState;

namespace OpenMascotAI.GUI.SettingsUi
{
    // VoiceTabController — 상태 문구·버튼·최근 판정 (VoiceTabController.cs 분할)
    public sealed partial class VoiceTabController
    {
        // ── 상태 ─────────────────────────────────────────────────────────────
        /// <summary>서버 /asr/status를 읽어 캐시 반영 후 상태·버튼을 칠한다(탭 표시·삭제 직후).</summary>
        void RefreshStatus()
        {
            if (_server == null) return;
            _server.RequestAsrStatus(s => { SpeakerStatusCache.Apply(s); PaintStatus(s); });
        }

        /// <summary>응답 → 상태 문구(연결 필요/모델 미설치/재등록 필요/등록됨/미등록)와 버튼 상태. 흐름 진행 중이면 건드리지 않는다.</summary>
        void PaintStatus(AsrStatusResponse s)
        {
            if (_busy) return;   // 진행 중 문구는 흐름이 관리한다
            string text;
            if (s == null) text = Loc.T("서버 연결 필요");
            else if (!s.speaker_ready) text = Loc.T("화자 모델 미설치 — 서버 관리 화면의 라이브러리 탭에서 '화자 인식 모델'을 받아 주세요");
            else if (s.speaker_stale) text = Loc.T("재등록 필요 — 서버 화자 모델이 바뀌었습니다");
            else if (s.speaker_enrolled) text = Loc.T("등록됨 — 등록한 목소리만 인식합니다");
            else text = Loc.T("미등록 — 모든 목소리에 반응합니다");
            SetStatus(text);
            SetButtonsFrom(s);
        }

        /// <summary>
        /// 서버 상태 하나로 세 버튼의 조작 가능 여부와 등록 버튼 문구를 정한다 — 상태 갱신과 흐름 종료가 같은 규칙(SpeakerCardButtons)을 쓴다.
        /// 등록됨이면 등록 버튼은 "등록 완료"로 잠긴다(스펙 §4-2) — 다시 등록하려면 삭제부터.
        /// </summary>
        void SetButtonsFrom(AsrStatusResponse s)
        {
            var b = SpeakerCardButtons.Derive(s == null ? (SpeakerCardButtons.Status?)null
                : new SpeakerCardButtons.Status(s.speaker_ready, s.speaker_enrolled, s.speaker_stale));
            SetButtons(b.Enroll, b.Delete, b.Calibrate);
            SetButtonLabel(_enrollBtn, b.EnrollLabel);
        }

        /// <summary>세 버튼의 interactable을 한 번에 설정(참조 결손 허용).</summary>
        void SetButtons(bool enroll, bool delete, bool calibrate)
        {
            if (_enrollBtn != null) _enrollBtn.interactable = enroll;
            if (_deleteBtn != null) _deleteBtn.interactable = delete;
            if (_calibrateBtn != null) _calibrateBtn.interactable = calibrate;
        }

        /// <summary>상태 문구 갱신(라벨 결손 허용).</summary>
        void SetStatus(string text) { if (_status != null) _status.text = text; }

        /// <summary>버튼 안 TMP 라벨 문구 교체(등록 버튼 "등록/등록 완료/취소" 전환용).</summary>
        static void SetButtonLabel(Button b, string text)
        {
            var l = b != null ? b.GetComponentInChildren<TMP_Text>(true) : null;
            if (l != null) l.text = text;
        }

        /// <summary>RuntimeState의 마지막 화자 판정(유사도·통과 여부)을 표시하고 그린 버전을 기억한다.</summary>
        void PaintVerdict()
        {
            _paintedVerdictVersion = RS.SpeakerVerdictVersion;
            if (_verdict == null) return;
            float sim = RS.LastSpeakerSimilarity;
            _verdict.text = !SpeakerVerdict.IsJudged(sim) ? Loc.T("최근 판정: —")
                : Loc.F("최근 판정: 유사도 {0:0.00} · {1}", sim, RS.LastSpeakerAccepted ? Loc.T("통과") : Loc.T("무시됨"));
        }

        /// <summary>등록·삭제로 서버 기준이 바뀌면 지난 판정은 의미가 없다 — 표시를 "판정 없음"으로 되돌린다.</summary>
        static void ClearVerdict()
        {
            RS.LastSpeakerSimilarity = SpeakerVerdict.NotJudged;
            RS.SpeakerVerdictVersion++;
        }

    }
}
