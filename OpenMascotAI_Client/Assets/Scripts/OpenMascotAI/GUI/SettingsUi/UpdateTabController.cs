using System;
using System.Collections;
using OpenMascotAI.Intro;
using OpenMascotAI.Localization;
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
        TMP_Text _current, _latest;
        Button _check, _updateNow;
        Action _restart;
        ReleaseInfo _info;
        Coroutine _fetch;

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
            SetUpdateNowEnabled(false);
            _check.onClick.AddListener(OnCheck);
            _updateNow.onClick.AddListener(OnUpdateNow);
        }

        /// <summary>버튼 interactable과 라벨 색을 함께 맞춘다 — 비활성 상태에서도 Accent로 남아 활성처럼 보이던 문제(리뷰).</summary>
        void SetUpdateNowEnabled(bool on)
        {
            _updateNow.interactable = on;
            var label = _updateNow.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.color = on ? OpenMascotAI.Layout.UiTheme.Accent : OpenMascotAI.Layout.UiTheme.TextSecondary;
        }

        void OnCheck()
        {
            if (_fetch != null) return;
            _fetch = StartCoroutine(Fetch());
        }

        IEnumerator Fetch()
        {
            _check.interactable = false;
            _latest.text = UpdateTabModel.CheckingText;
            SetUpdateNowEnabled(false);
            var u = S.Current.update;
            bool overrideActive = !string.IsNullOrWhiteSpace(u.feedUrlOverride);
            ReleaseInfo info = null; string err = null;
            yield return UpdateChecker.FetchLatest(UpdateChecker.ApiUrl(u.feedUrlOverride), overrideActive, (i, e) => { info = i; err = e; });
            _info = info;
            var view = UpdateTabModel.Evaluate(Application.version, info?.Tag, err);
            _latest.text = view.LatestText;
            SetUpdateNowEnabled(view.CanUpdate);
            _check.interactable = true;
            _fetch = null;
        }

        void OnUpdateNow()
        {
            if (_info == null) return;
            var u = S.Current.update;
            u.pendingTag = _info.Tag;     // 인트로가 묻지 않고 바로 내려받도록
            u.skippedVersion = "";        // '나중에'로 건너뛴 기록도 해제
            if (!S.Save()) { _latest.text = Loc.T("설정 저장 실패 — 다시 시도해 주세요"); return; }
            _latest.text = Loc.T("다시 시작하는 중…");   // 재시작이 실패해도(드묾) 상태가 보이게 — pendingTag는 저장돼 다음 수동 재시작 때 자동 진행
            _restart?.Invoke();
        }
    }
}
