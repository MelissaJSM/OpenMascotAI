// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/SettingsLayoutCheck.cs
// 기동 자가 점검 — 설정 창의 실제 카드 순서·합친 카드의 행 순서가 SettingsLayoutSpec(스펙 2026-10-07)과 같은지 한 번 대조해 다르면
// 경고 로그 1줄을 남긴다(씬 드리프트·베이커 미실행을 실빌드 로그에서 잡는다). 고치지는 않는다 — 순서는 Editor/SettingsLayoutBaker가 굽는다.
// 단계 표(Settings/SettingLevels)의 씬 대상이 모두 있는지도 본다(없으면 경고 1줄 — 스펙 2026-10-16 character-app-ui §4-3). 런타임이 카드 안에 끼우는
// 줄(예약 앞붙이 SettingLevels.RuntimeRowPrefix — "고급" 소제목·숨긴 값 알림)은 행 순서 비교에서 건너뛴다.
// 탭 이름 별칭(Settings/SettingsTabNames — 자비스 open_tab·-settingstab)이 가리키는 탭이 TabsEnum에 있고 페이지 통째 단계의 페이지가 ContentArea에 있는지도
// 본다(C1 검토 후속 M7 — TabsEnum·페이지 이름을 바꾸고 표를 그대로 두면 조용히 아무것도 열지 않는다). 하단 [확인]·[취소]를 숨기는 탭 이름 표
// (Layout/SettingsFooterModel.NoSaveTabNames — 캐릭터 앱 C5)도 같은 줄에서 본다.
// 호출처: UiRuntimeBootstrap.Install(설정 바인딩 설치 뒤).
// EN: Startup self-check that compares the live settings-card order with SettingsLayoutSpec and logs one warning on drift;
//     never mutates the scene (the Editor baker owns the order).
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.Linq;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>설정 창 카드 순서가 스펙과 같은지 기동 때 한 번 대조한다.</summary>
    public static class SettingsLayoutCheck
    {
        const string HeaderName = "CardHeader";

        /// <summary>settingRt(설정 창 루트) 아래 씬이 굽는 페이지(SettingsLayoutSpec.PageIds)를 대조하고 어긋난 항목을 돌려준다(빈 목록 = 일치). 로그는 Run이 남긴다.</summary>
        public static List<string> Compare(Transform settingRt)
        {
            var problems = new List<string>();
            if (settingRt == null) { problems.Add("설정 창 루트 없음"); return problems; }   // loc-ignore — 로그용
            foreach (var page in SettingsLayoutSpec.PageIds)
            {
                var content = settingRt.Find("ContentArea/" + page + "/Viewport/Content");
                if (content == null) { problems.Add(page + ": Content 없음"); continue; }   // loc-ignore
                // 확인 카드("*ConfirmCard")는 양쪽에서 세지 않는다 — 런타임이 끼워 넣는 것(서버 재부팅 RebootConfirmCard)은 스펙 밖이고, 베이크된 것(잠금
                // ConfirmCard·설정 초기화 ResetConfirmCard)의 자리는 베이커 SelfCheck가 본다
                var cards = content.Cast<Transform>()
                    .Where(t => t.Find(HeaderName) != null && !IsConfirmCard(t.name)).ToList();
                var expected = SettingsLayoutSpec.CardsOf(page).Where(c => !IsConfirmCard(c.Id)).ToList();
                var actualIds = cards.Select(c => c.name).ToArray();
                if (!actualIds.SequenceEqual(expected.Select(c => c.Id)))
                    problems.Add($"{page} 카드 순서 [{string.Join(",", actualIds)}]");   // loc-ignore
                foreach (var spec in expected)
                {
                    var card = cards.FirstOrDefault(c => c.name == spec.Id);
                    if (card == null || spec.Rows == null) continue;
                    var rows = card.Cast<Transform>()
                        .Where(t => t.name != HeaderName && !t.name.StartsWith(SettingLevels.RuntimeRowPrefix, System.StringComparison.Ordinal))
                        .Select(t => t.name).ToArray();
                    if (!rows.SequenceEqual(spec.Rows))
                        problems.Add($"{spec.Id} 행 순서 [{string.Join(",", rows)}]");   // loc-ignore
                }
            }
            return problems;
        }

        /// <summary>인라인 확인 카드 이름인가("…ConfirmCard").</summary>
        static bool IsConfirmCard(string name) => name.EndsWith("ConfirmCard", System.StringComparison.Ordinal);

        /// <summary>대조 결과를 로그로 — 카드 순서와 단계 표 대상 각각, 일치면 1줄, 어긋나면 경고 1줄.</summary>
        public static void Run(Transform settingRt)
        {
            var problems = Compare(settingRt);
            if (problems.Count == 0) Debug.Log("[SettingsLayout] 설정 카드 순서 — 스펙과 일치");
            else Debug.LogWarning("[SettingsLayout] 설정 카드 순서가 스펙(SettingsLayoutSpec)과 다름 — SettingsLayoutBaker 재실행 필요: "
                                  + string.Join(" / ", problems));
            var missing = SettingsViewFilter.MissingTargets(settingRt);
            if (missing.Count == 0) Debug.Log("[SettingsLayout] 단계 표 대상 — 씬과 일치");
            else Debug.LogWarning("[SettingsLayout] 단계 표(SettingLevels)에 있는데 씬에 없는 줄 " + missing.Count + "개: " + string.Join(", ", missing));
            var drift = TabTableDrift(settingRt);
            if (drift.Count == 0) Debug.Log("[SettingsLayout] 탭 별칭·페이지 단계·하단 줄 숨김 탭 — 탭과 일치");
            else Debug.LogWarning("[SettingsLayout] 탭 표가 지금 탭과 다름(SettingsTabNames.Aliases·SettingLevels 페이지 단계·SettingsFooterModel.NoSaveTabNames): " + string.Join(" / ", drift));
        }

        /// <summary>별칭 대상·하단 줄을 숨기는 탭이 TabsEnum에 없거나 페이지 통째 단계의 페이지가 ContentArea에 없는 것(빈 목록 = 일치).</summary>
        static List<string> TabTableDrift(Transform settingRt)
        {
            var drift = new List<string>();
            var tabNames = System.Enum.GetNames(typeof(UISettingEnums.TabsEnum));
            foreach (var target in SettingsTabNames.MissingAliasTargets(tabNames))
                drift.Add("별칭 대상 탭 없음 " + target);   // loc-ignore — 로그용
            foreach (var tab in OpenMascotAI.Layout.SettingsFooterModel.MissingNoSaveTabs(tabNames))
                drift.Add("하단 줄 숨김 탭 없음 " + tab);   // loc-ignore — 로그용
            var area = settingRt != null ? settingRt.Find("ContentArea") : null;
            foreach (var page in SettingLevels.PageLevelPages)
                if (area == null || area.Find(page) == null) drift.Add("페이지 없음 " + page);   // loc-ignore — 로그용
            return drift;
        }
    }
}
