// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/VoiceTabController.Status.cs — VoiceTabController의 상태 문구·버튼·마지막 판정 조각(partial)
// /asr/status 응답을 SpeakerStatusCache에 반영하고 상태 문구(Settings/SoundMicText — 관리 패널 화면 이름은 Intro/Model/PanelScreens)·세 버튼 활성/문구
// (SpeakerCardButtons 규칙)·마지막 판정 표시(고급)를 칠한다.
// EN: VoiceTabController partial that paints the status line (SoundMicText), the three buttons (via SpeakerCardButtons) and the
//     latest verdict from /asr/status and RuntimeState.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Linq;
using OpenMascotAI.Audio;
using OpenMascotAI.AudioBridge;
using OpenMascotAI.Intro;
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

        /// <summary>서버 /asr/status를 읽어 캐시 반영 후 버튼만 칠한다 — 상태 줄의 글(지우기 실패 글)은 그대로 둔다(C4b 검토 후속 M2). 흐름 진행 중이면 건드리지 않는다.</summary>
        void RefreshButtons()
        {
            if (_server == null) return;
            _server.RequestAsrStatus(s => { if (_busy) return; SpeakerStatusCache.Apply(s); SetButtonsFrom(s); });
        }

        /// <summary>응답 → 상태 문구(연결 필요/모델 없음 — 받을 곳/다시 등록/등록됨/등록 안 됨, SoundMicText.Status)와 버튼 상태. 흐름 진행 중이면 건드리지 않는다.</summary>
        void PaintStatus(AsrStatusResponse s)
        {
            if (_busy) return;   // 진행 중 문구는 흐름이 관리한다
            SetStatus(SoundMicText.Status(StatusOf(s), PanelScreens.SpeakerModel, PanelScreens.Downloads));
            SetButtonsFrom(s);
        }

        /// <summary>/asr/status 응답 중 이 카드가 보는 세 필드(응답 없음이면 null) — 상태 문구와 버튼 규칙이 같은 값을 본다.</summary>
        static SpeakerCardButtons.Status? StatusOf(AsrStatusResponse s)
            => s == null ? (SpeakerCardButtons.Status?)null : new SpeakerCardButtons.Status(s.speaker_ready, s.speaker_enrolled, s.speaker_stale);

        /// <summary>
        /// 서버 상태 하나로 세 버튼의 조작 가능 여부와 등록 버튼 문구를 정한다 — 상태 갱신과 흐름 종료가 같은 규칙(SpeakerCardButtons)을 쓴다.
        /// 등록됨이면 등록 버튼은 "등록 완료"로 잠긴다(스펙 §4-2) — 다시 등록하려면 등록 지우기부터.
        /// </summary>
        void SetButtonsFrom(AsrStatusResponse s)
        {
            var b = SpeakerCardButtons.Derive(StatusOf(s));
            SetButtons(b.Enroll, b.Delete, b.Calibrate);
            SetButtonLabel(_enrollBtn, b.EnrollLabel);
            _enrollLabel = b.EnrollLabel;   // 흐름을 시작하면 이 이름을 기억한다(BeginBusy — 멈춘 뒤 상태 줄이 부른다, 캐릭터 앱 C10)
        }

        /// <summary>
        /// 세 버튼의 interactable을 한 번에 설정(참조 결손 허용). [지우기]는 확인 카드가 있을 때만 켜고(없으면 확인 없이 지우는 길이 없다), 글자는 누를 수 있을 때만
        /// 위험색 — 꺼진 빨간 [지우기]가 눌릴 것처럼 보였다(UiTheme.DangerLabel, C4b 검토 후속 M5). 지울 수 없게 되면 펼쳐 둔 확인 카드를 접는다(C5·C6 검토 후속 I2).
        /// </summary>
        void SetButtons(bool enroll, bool delete, bool calibrate)
        {
            if (_enrollBtn != null) _enrollBtn.interactable = enroll;
            if (_deleteBtn != null)
            {
                bool canDelete = delete && _deleteConfirm != null;
                _deleteBtn.interactable = canDelete;
                var label = _deleteBtn.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.color = UiTheme.DangerLabel(canDelete);
            }
            // 지울 수 없게 되면(등록 중·지우는 중·등록 없음) 펼쳐 둔 확인 카드도 접는다 — 지금 상태와 맞지 않는 [등록 지우기]가 남지 않게(C5·C6 검토 후속 I2)
            if (!delete && _deleteConfirm != null) SettingLevelTag.SetContext(_deleteConfirm, false);
            if (_calibrateBtn != null) _calibrateBtn.interactable = calibrate;
        }

        /// <summary>상태 문구와 그 아래 '▸ 자세히'(실패 코드 — 없으면 "", 줄째 숨는다)를 함께 바꾼다(결손 허용).</summary>
        void SetStatus(string text, string detail = "")
        {
            if (_status != null) _status.text = text;
            if (_statusDetail != null) _statusDetail.SetDetail(detail ?? "");
        }

        /// <summary>버튼 안 TMP 라벨 문구 교체(등록 버튼 "등록/등록 완료/취소" 전환용).</summary>
        static void SetButtonLabel(Button b, string text)
        {
            var l = b != null ? b.GetComponentInChildren<TMP_Text>(true) : null;
            if (l != null) l.text = text;
        }

        /// <summary>RuntimeState의 마지막 화자 판정(유사도·통과 여부)을 고급 보기 줄에 표시하고 그린 버전을 기억한다.</summary>
        void PaintVerdict()
        {
            _paintedVerdictVersion = RS.SpeakerVerdictVersion;
            if (_verdict == null) return;
            float sim = RS.LastSpeakerSimilarity;
            _verdict.text = !SpeakerVerdict.IsJudged(sim) ? SoundMicText.VerdictNone : SoundMicText.Verdict(sim, RS.LastSpeakerAccepted);
        }

        /// <summary>등록·삭제로 서버 기준이 바뀌면 지난 판정은 의미가 없다 — 표시를 "판정 없음"으로 되돌린다.</summary>
        static void ClearVerdict()
        {
            RS.LastSpeakerSimilarity = SpeakerVerdict.NotJudged;
            RS.SpeakerVerdictVersion++;
        }

    }
}
