// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/VadCardView.cs
// 소리·마이크 탭 '말 시작·끝 감지 파일' 카드의 보임(스펙 2026-10-16 character-app-ui §3-4·§4-5, 캐릭터 앱 C4b) — 파일이 없으면 어느 보기에서나 받기 줄(받기 프리팹
// DownLoad — AudioModelDownloader가 받는다), 있으면 기본 보기에서 카드째 숨기고(머리만 남은 빈 카드를 보이지 않는다) 고급 보기에서 '있음' 줄 하나.
// 판정은 순수 Settings/SettingsViewRules.VoiceDetectionCardVisible, 여기는 '있음' 줄을 만들고 SetContext만 한다(보이고 숨기는 것은 SetActive만 — 투명 창 알파 0 금지).
// 다시 맞추는 때: 페이지가 보일 때(OnEnable — 이 컴포넌트는 소리·마이크 페이지에 붙는다, 옛 SettingController.OnTabVoice의 두 줄을 옮겼다), '고급 설정 보기'가
// 바뀔 때(SettingsViewFilter.ViewChanged), 받기가 성공해 끝날 때(AudioModelDownloader.DownloadBusyChanged). 받는 중이면 진행 칸은 건드리지 않고, 지난 받기의 실패·취소 글이
// 남아 있으면 페이지를 다시 열어도 진행 칸을 보인다(SettingsViewRules.VoiceDetectionStatusVisible — 캐릭터 앱 C9, C4b 검토 후속 M1: 전에는 탭을 다시 열면 그 이유가 사라졌다).
// 받기 줄(받기 프리팹 — 높이 290px 고정)은 설치 때 줄인다 — 글이 꺼진 제목 자리를 끄고 줄 높이가 보이는 자식을 따르게 한다(캐릭터 앱 C9: 그 자리와 숨은 진행 칸 몫이
// 빈 칸으로 남아 카드 위가 크게 비었다).
// 검사 인자 -vadmissing이면 파일이 있어도 없는 화면으로 보인다(받기 줄의 글 쏟기·캡처용 — 파일·마이크·저장값은 그대로, Settings/UiDebugArgs).
// '있음' 줄은 스피커 카드의 행 템플릿을 복제한 안내 줄(TemplateRowFactory.Note) — 코드 줄 Id SettingLevels.Ids.VoiceVadPresent(고급)로 표지를 단다.
// 받기 줄의 동의 글은 씬에 보이는 글만 있다(번역됨) — 사용 조건 링크와 강조색 밑줄은 설치 때 여기서 감싼다(Settings/SoundMicText.AgreeLink — 캐릭터 앱 C9: 옛 씬 글은
// 주소·#0000EE가 든 링크 통째였다).
// UiRuntimeBootstrap.Install이 설정 창 보기 거르기(SettingsViewFilter.Install) 뒤에 Install을 부른다. 메인스레드 전용.
// EN: Visibility of the 'voice detection file' card on the Sound & mic tab — download row whenever the file is missing, otherwise the
//     card hides in the simple view and shows one 'present' line in the advanced view. Re-applied on page enable, view change and a
//     successful download; -vadmissing forces the missing view for unattended checks.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using OpenMascotAI.Server.Downloads;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>'말 시작·끝 감지 파일' 카드 보임 — 받기 줄·'있음' 줄·카드(스펙 §3-4, 캐릭터 앱 C4b).</summary>
    public sealed class VadCardView : MonoBehaviour
    {
        /// <summary>'있음' 줄 이름(카드 직계 자식).</summary>
        public const string PresentRowName = "VadPresent";
        /// <summary>받기 줄(받기 프리팹 DownLoad) 안 동의 글 경로 — 씬 글은 보이는 글만(SettingsLayoutSpec.VadAgreeLabel), 링크는 Build가 감싼다.</summary>
        const string AgreeTextPath = "DownLoadAgree/DownLoadAgreeText";
        /// <summary>받기 줄의 꺼진 제목 자리(글이 꺼진 빈 칸 — 머리 '말 시작·끝 감지 파일'과 같은 말이라 쓰지 않는다).</summary>
        const string SubjectName = "DownLoadSubject";

        Transform _card;
        GameObject _download, _status, _present;
        AudioModelDownloader _downloader;
        bool _forceMissing;   // -vadmissing — 그 실행에서만 파일이 없는 화면으로

        /// <summary>
        /// 소리·마이크 페이지에 붙여 '있음' 줄을 만들고(멱등 — 이미 있으면 그 줄) 지금 상태로 맞춘다. 카드·스피커 카드 행 템플릿·받기 구성 가운데 하나라도 없으면
        /// 경고 한 줄과 null(그때는 받기 줄이 씬의 처음 상태로 남는다).
        /// </summary>
        public static VadCardView Install(RectTransform settingRt, AudioModelDownloader downloader)
        {
            var page = settingRt != null ? settingRt.Find("ContentArea/Voice") : null;
            var card = page != null ? page.Find("Viewport/Content/VadCard") : null;
            var template = page != null ? page.Find("Viewport/Content/OutputCard/" + SoundCardNames.RowTemplate) as RectTransform : null;
            if (card == null || template == null || downloader == null || downloader.VadDownloadScreen == null)
            {
                Debug.LogWarning("[SettingsView] 말 시작·끝 감지 파일 카드 보임 생략 — 카드 " + (card != null) + ", 스피커 카드 RowTemplate " + (template != null)
                                 + ", 받기 " + (downloader != null && downloader.VadDownloadScreen != null));
                return null;
            }
            // 이미 있으면 그것을 — 'GetComponent() ?? AddComponent()'는 Unity의 파괴된 오브젝트 판정을 건너뛴다(C3 검토 후속 M11과 같은 규칙)
            if (!page.TryGetComponent(out VadCardView view)) view = page.gameObject.AddComponent<VadCardView>();
            view.Build(card, template, downloader);
            return view;
        }

        /// <summary>'있음' 줄을 만들고 표지를 달고, 보기·받기 알림을 구독한 뒤 한 번 맞춘다.</summary>
        void Build(Transform card, RectTransform template, AudioModelDownloader downloader)
        {
            _card = card;
            _downloader = downloader;
            _download = downloader.VadDownloadScreen;
            _status = downloader.VadDownloadStatus;
            _forceMissing = UiDebugArgs.VadMissing(Environment.GetCommandLineArgs());
            var row = card.Find(PresentRowName);
            if (row == null)
            {
                var text = TemplateRowFactory.Note(template, card, SoundMicText.VoiceDetectionFilePresent);
                if (text != null) { row = text.transform.parent; row.name = PresentRowName; }   // Note 줄의 이름("Note")을 찾기·표지용 이름으로
            }
            _present = row != null ? row.gameObject : null;
            if (_present != null) SettingsViewFilter.TagCodeRow(_present, SettingLevels.Ids.VoiceVadPresent);
            // 동의 글 — 보이는 글(번역됨)을 사용 조건 링크·강조색 밑줄로 감싼다(TMPLinkManager가 그 주소를 연다, 캐릭터 앱 C9). 멱등 — 늘 번역 표의 글에서 새로 짠다
            var agree = _download.transform.Find(AgreeTextPath)?.GetComponent<TMP_Text>();
            if (agree != null) agree.text = SoundMicText.AgreeLink(Loc.T(SettingsLayoutSpec.VadAgreeLabel), ColorUtility.ToHtmlStringRGB(UiTheme.Accent));
            else Debug.LogWarning("[SettingsView] 말 시작·끝 감지 파일 카드 — 동의 글(" + AgreeTextPath + ") 없음, 사용 조건 링크 생략");
            CompactDownloadRow(_download.transform as RectTransform);
            SettingsViewFilter.ViewChanged -= OnViewChanged;
            SettingsViewFilter.ViewChanged += OnViewChanged;
            _downloader.DownloadBusyChanged -= OnDownloadBusyChanged;
            _downloader.DownloadBusyChanged += OnDownloadBusyChanged;
            Refresh(true);
            Debug.Log("[SettingsView] 말 시작·끝 감지 파일 카드 설치 — 파일 " + (FileExists ? "있음" : "없음") + (_forceMissing ? "(-vadmissing — 없는 화면)" : ""));   // loc-ignore 로그 전용
        }

        /// <summary>구독 해제(ViewChanged는 새 씬을 읽을 때도 비워진다 — SettingsViewFilter.ResetForScene).</summary>
        void OnDestroy()
        {
            SettingsViewFilter.ViewChanged -= OnViewChanged;
            if (_downloader != null) _downloader.DownloadBusyChanged -= OnDownloadBusyChanged;
        }

        /// <summary>페이지가 보일 때(탭을 열 때) — 그 사이 파일이 생겼거나(받기·시작 화면) 지워졌을 수 있다. Install 전(AddComponent 순간)이면 아무것도 안 한다.</summary>
        void OnEnable()
        {
            if (_card != null) Refresh(true);
        }

        /// <summary>'고급 설정 보기'가 바뀌었다 — 카드 보임만 다시(진행 칸의 실패 글은 그대로).</summary>
        void OnViewChanged(bool advanced) => Refresh(false);

        /// <summary>받기가 끝났다 — 성공해 파일이 생겼을 때만 다시 맞춘다(실패·취소면 받기 줄과 그 글을 그대로 둔다).</summary>
        void OnDownloadBusyChanged(bool busy)
        {
            if (!busy && RuntimeState.IsExistedVad) Refresh(false);
        }

        /// <summary>파일이 있다고 보는가 — -vadmissing 실행이면 늘 없다.</summary>
        bool FileExists => RuntimeState.IsExistedVad && !_forceMissing;

        /// <summary>
        /// 받기 줄(없을 때)·'있음' 줄(있을 때 — 고급 표지가 기본 보기에서 숨긴다)·카드(SettingsViewRules)를 맞춘다. withStatus면 진행 칸도(SettingsViewRules.
        /// VoiceDetectionStatusVisible — 파일이 없으면 받기를 누르기 전까지 숨기되 지난 받기의 실패·취소 글은 남긴다, 받는 중이면 건드리지 않는다).
        /// </summary>
        void Refresh(bool withStatus)
        {
            if (_card == null) return;
            bool exists = FileExists;
            SettingLevelTag.SetContext(_download, !exists);
            if (withStatus && _status != null)
            {
                bool? show = SettingsViewRules.VoiceDetectionStatusVisible(exists, _downloader.IsDownloadBusy, _downloader.HasResultLine);
                if (show.HasValue) SettingLevelTag.SetContext(_status, show.Value);
            }
            if (_present != null) SettingLevelTag.SetContext(_present, exists);
            SettingLevelTag.SetContext(_card.gameObject, SettingsViewRules.VoiceDetectionCardVisible(exists, SettingsViewFilter.Advanced));
        }

        /// <summary>
        /// 받기 줄(받기 프리팹 — 자식을 세로 묶음이 쌓지만 줄 높이는 290px로 고정: 꺼진 제목 자리 50px·안내 80px·진행 칸 70px·동의 줄 50px·[받기] 40px)을 줄인다
        /// (캐릭터 앱 C9 — C4b 검토 후속: 글이 꺼진 제목 자리와 숨은 진행 칸 몫이 빈 칸으로 남아 카드 위가 크게 비었다). 제목 자리는 끈다(머리와 같은 말이라 쓰지 않는다 —
        /// 세로 묶음은 꺼진 자식을 건너뛴다), 줄 높이는 보이는 자식을 따르게 세로 맞춤을 단다(카드의 세로 묶음이 이 줄의 높이를 읽는다 — 진행 칸이 보이면 그만큼 커진다).
        /// 세로 묶음이 없는 구조면 줄이지 않는다(세로 맞춤만 달면 높이가 0이 된다 — 경고 한 줄). 멱등.
        /// </summary>
        static void CompactDownloadRow(RectTransform row)
        {
            if (row == null) return;
            if (!row.TryGetComponent(out VerticalLayoutGroup _))
            {
                Debug.LogWarning("[SettingsView] 말 시작·끝 감지 파일 카드 — 받기 줄에 세로 묶음이 없어 줄이지 않는다");
                return;
            }
            var subject = row.Find(SubjectName);
            if (subject != null && subject.gameObject.activeSelf) subject.gameObject.SetActive(false);
            if (!row.TryGetComponent(out ContentSizeFitter fit)) fit = row.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }
    }
}
