// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/UpdateTabController.cs
// 설정창 '업데이트' 탭 컨트롤러 — 버전 표시·GitHub 최신 확인·[바뀐 점 보기 ↗](릴리스 페이지, A8 #14)·[지금 업데이트](pendingTag 저장 후 재시작).
// UiRuntimeBootstrap.Tabs가 페이지에 AddComponent 후 Bind를 부른다. 문구·판정은 UpdateTabModel(순수), 조회는 UpdateChecker.
// 확인 실패는 '최신 버전' 줄에 쉬운 말 둘 중 하나, 원문(응답 코드·오류 글)은 그 줄 바로 아래 '▸ 자세히'(DetailToggle)에만 둔다. 카드 맨 아래에 서버도 같은 버전으로
// 맞추라는 안내 한 줄(스펙 2026-10-16 character-app-ui §3-8, 캐릭터 앱 C4d — 두 줄 모두 런타임 줄, 이름 앞붙이 SettingLevels.RuntimeRowPrefix).
// EN: Settings 'Update' tab: shows current/latest version, checks GitHub releases, and stages an update by saving
//     pendingTag then restarting. Attached and bound by UiRuntimeBootstrap.Tabs; logic lives in UpdateTabModel/UpdateChecker.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Intro;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using S = OpenMascotAI.Settings.SettingsService;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>설정창 '업데이트' 탭 — 현재/최신 버전 표시, [최신 버전 확인](GitHub 조회), [지금 업데이트](pendingTag 저장 후 재시작).
    /// 문구·활성 판정은 UpdateTabModel(순수). 토글은 SettingsBindingInstaller가 따로 묶는다.</summary>
    public sealed class UpdateTabController : MonoBehaviour
    {
        /// <summary>'최신 버전' 줄 아래 '▸ 자세히' 이름(런타임 예약 앞붙이 — 표지 없는 줄 찾기·기동 자가 점검 밖).</summary>
        public const string DetailName = SettingLevels.RuntimeRowPrefix + "UpdateDetail";
        /// <summary>카드 맨 아래 서버 버전 안내 줄 이름.</summary>
        public const string ServerNoteName = SettingLevels.RuntimeRowPrefix + "UpdateServerNote";

        TMP_Text _current, _latest;
        DetailToggle _detail;   // 확인 실패의 원문(응답 코드·오류 글) — 글이 없으면 줄째 숨는다
        Button _check, _updateNow;
        Button _notes;        // [변경 내용 보기] — 확인한 릴리스에 페이지 주소가 있을 때만 켠다(행이 없는 옛 씬이면 null, 나머지는 그대로 동작)
        string _notesUrl;     // 마지막 확인 결과의 릴리스 페이지(html_url)
        Action _restart;
        // 마지막 확인 결과 — 없으면 [지금 업데이트]가 무시된다
        ReleaseInfo _info;
        // 진행 중인 조회 코루틴(중복 클릭 가드)
        Coroutine _fetch;

        /// <summary>탭 위젯을 찾아 버튼을 배선한다(1회). 위젯이 하나라도 없으면 로그 후 배선을 생략한다.</summary>
        /// <param name="page">SettingPanel/ContentArea/Update</param>
        /// <param name="restart">기존 재시작 액션(TrayMenuActions.Restart — 이중 실행 가드·에디터 분기 포함)</param>
        public void Bind(Transform page, Action restart)
        {
            _restart = restart;
            // 행 하나만 빠져도 NRE로 UiRuntimeBootstrap.Install의 뒷 배선(설정 위젯·캐릭터 카드)까지 죽는다 — 결손은 로그 후 생략(리뷰).
            var card = page != null ? page.Find("Viewport/Content/Card") : null;
            _current = card != null ? card.Find("CurrentVersionRow/Value")?.GetComponent<TMP_Text>() : null;
            _latest = card != null ? card.Find("LatestVersionRow/Value")?.GetComponent<TMP_Text>() : null;
            _check = card != null ? card.Find("CheckRow/CheckButton")?.GetComponent<Button>() : null;
            _updateNow = card != null ? card.Find("UpdateNowRow/UpdateNowButton")?.GetComponent<Button>() : null;
            if (_current == null || _latest == null || _check == null || _updateNow == null)
            {
                Debug.LogError("[UpdateTab] 업데이트 탭 위젯 결손(UpdateTabBaker 재실행 필요) — 배선 생략");
                return;
            }

            _current.text = UpdateFlowModel.Display(Application.version);
            _latest.text = UpdateTabModel.IdleText;
            AddRuntimeRows(page, card);
            SetUpdateNowEnabled(false);
            _check.onClick.AddListener(OnCheck);
            _updateNow.onClick.AddListener(OnUpdateNow);

            // [변경 내용 보기](A8 #14) — 행은 UpdateTabBaker가 굽는다. 없으면(베이크 전 씬) 경고만 하고 나머지 배선은 그대로 둔다.
            _notes = card.Find("ReleaseNotesRow/ReleaseNotesButton")?.GetComponent<Button>();
            if (_notes == null) Debug.LogWarning("[UpdateTab] 변경 내용 보기 행(ReleaseNotesRow) 없음 — UpdateTabBaker.BakeReleaseNotesRow 필요");
            else
            {
                _notes.onClick.AddListener(OnNotes);
                SetNotesEnabled(false);
            }
        }

        /// <summary>
        /// 런타임 줄 둘(멱등) — '최신 버전' 줄 바로 아래 '▸ 자세히'(처음엔 글이 없어 숨는다), 카드 맨 아래 서버 버전 안내(자비스 탭 카드의 RowTemplate을 복제한
        /// 안내 줄 — TemplateRowFactory.Note). 견본이나 글꼴이 없으면 그 줄만 건너뛴다(탭의 다른 배선은 그대로).
        /// </summary>
        void AddRuntimeRows(Transform page, Transform card)
        {
            var latestRow = card.Find("LatestVersionRow");
            var existing = card.Find(DetailName);
            _detail = existing != null ? existing.GetComponent<DetailToggle>() : DetailToggle.Create(card, _latest, DetailName);
            if (_detail != null && latestRow != null) _detail.transform.SetSiblingIndex(latestRow.GetSiblingIndex() + 1);
            if (card.Find(ServerNoteName) != null) return;
            var settingRt = page.parent != null ? page.parent.parent : null;   // ContentArea/Update → SettingPanel
            var template = RuntimeRows.RowTemplate(settingRt);
            var note = template != null ? TemplateRowFactory.Note(template, card, UpdateTabModel.ServerNote) : null;
            if (note != null) note.transform.parent.name = ServerNoteName;   // Note 줄("Note")은 카드 맨 끝에 생긴다
            else Debug.LogWarning("[UpdateTab] 서버 버전 안내 줄 생략 — 자비스 RowTemplate " + (template != null));
        }

        /// <summary>버튼 interactable과 라벨 색을 함께 맞춘다 — 비활성 상태에서도 Accent로 남아 활성처럼 보이던 문제(리뷰).</summary>
        void SetUpdateNowEnabled(bool on)
        {
            _updateNow.interactable = on;
            var label = _updateNow.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.color = on ? OpenMascotAI.Layout.UiTheme.Accent : OpenMascotAI.Layout.UiTheme.TextSecondary;
        }

        /// <summary>[바뀐 점 보기 ↗]를 켜고 끈다 — [지금 업데이트]와 같은 규칙으로 라벨 색도 맞춘다(보조 버튼이라 켜져도 Accent가 아니라 본문 색).</summary>
        void SetNotesEnabled(bool on)
        {
            if (_notes == null) return;
            _notes.interactable = on;
            var label = _notes.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.color = on ? OpenMascotAI.Layout.UiTheme.TextPrimary : OpenMascotAI.Layout.UiTheme.TextSecondary;
        }

        /// <summary>[바뀐 점 보기 ↗] — 마지막으로 확인한 릴리스 페이지를 기본 브라우저로 연다(https만). 메인 창 최상위를 먼저 내려 브라우저가
        /// 그 아래 깔리지 않게 한다(ExternalLinks, K3 후속 — 설정창을 닫거나 포커스가 돌아오면 되돌린다).</summary>
        void OnNotes()
        {
            if (!UpdateFlowModel.IsOpenableNotesUrl(_notesUrl)) return;
            OpenMascotAI.GUI.Widgets.ExternalLinks.OpenUrl(_notesUrl);
        }

        /// <summary>[최신 버전 확인] 클릭 — 조회 중이면 무시.</summary>
        void OnCheck()
        {
            if (_fetch != null) return;
            _fetch = StartCoroutine(Fetch());
        }

        /// <summary>GitHub 릴리즈 조회 코루틴 — 버튼 잠금 → UpdateChecker.FetchLatest → UpdateTabModel.Evaluate로 문구·활성 결정.</summary>
        IEnumerator Fetch()
        {
            _check.interactable = false;
            _latest.text = UpdateTabModel.CheckingText;
            if (_detail != null) _detail.SetDetail("");   // 지난 실패의 원문은 다시 확인하는 동안 접는다
            SetUpdateNowEnabled(false);
            SetNotesEnabled(false);
            var u = S.Current.update;
            bool overrideActive = !string.IsNullOrWhiteSpace(u.feedUrlOverride);
            ReleaseInfo info = null; string err = null; bool noRelease = false;
            yield return UpdateChecker.FetchLatest(UpdateChecker.ApiUrl(u.feedUrlOverride), overrideActive, (i, e, none) => { info = i; err = e; noRelease = none; });
            _info = info;
            var view = UpdateTabModel.Evaluate(Application.version, info?.Tag, err, noRelease);
            _latest.text = view.LatestText;
            if (_detail != null) _detail.SetDetail(view.Detail);   // 원문은 '▸ 자세히'에만(글이 없으면 줄째 숨는다)
            SetUpdateNowEnabled(view.CanUpdate);
            // 확인에 성공했고 릴리스 페이지 주소가 있으면 — 새 버전이 아니어도 지금 버전의 변경 내용을 볼 수 있게 켠다
            _notesUrl = info != null && UpdateFlowModel.IsOpenableNotesUrl(info.HtmlUrl) ? info.HtmlUrl : null;
            SetNotesEnabled(_notesUrl != null);
            _check.interactable = true;
            _fetch = null;
        }

        /// <summary>[지금 업데이트] — pendingTag를 저장해 인트로가 묻지 않고 내려받게 한 뒤 재시작한다. 저장하는 값은 재시작을 넘기는 표식뿐이라
        /// 자동 저장(SettingsService.MarkUpdateNow → SaveAuto) — 못 읽은 세션이면 실파일을 덮지 않고 메모리 값도 되돌린 채 실패 안내만 띄운다(D22 재검토).</summary>
        void OnUpdateNow()
        {
            if (_info == null) return;
            // 인트로가 묻지 않고 바로 내려받도록 pendingTag를 세우고 [나중에]로 건너뛴 기록도 해제한다 — 저장하지 못하면 둘 다 되돌린다
            if (!S.MarkUpdateNow(_info.Tag)) { _latest.text = Loc.T("설정 저장 실패 — 다시 시도해 주세요"); return; }
            _latest.text = Loc.T("다시 시작하는 중…");   // 재시작이 실패해도(드묾) 상태가 보이게 — pendingTag는 저장돼 다음 수동 재시작 때 자동 진행
            _restart?.Invoke();
        }
    }
}
