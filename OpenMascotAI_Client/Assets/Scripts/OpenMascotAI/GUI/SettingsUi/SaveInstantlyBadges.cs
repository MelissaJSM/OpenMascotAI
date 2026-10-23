// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/SaveInstantlyBadges.cs
// '바로 저장' 표시(스펙 2026-10-16 character-app-ui §9-1·§5-1, 공통 설계 §6-1, 캐릭터 앱 C5) — [확인] 없이 그 자리에서 저장되는 예외에 붙는 표시. 씬에 구운 배지
// (카드 머리 오른쪽 끝 ImmediateBadge — 캐릭터·크기·감정 이미지·잠금·비밀번호 바꾸기, 옛 SettingsSaveUiBaker가 굽고 C2가 글자를 '바로 저장'으로)마다 풍선 도움말
// ("누르는 즉시 저장돼요. [취소]로 되돌릴 수 없어요." — GUI/Widgets/HoverHint)을 달고(InstallHints), 자비스 탭 '자비스 모드 켜기' 줄 옆에 같은 배지를 붙인다
// (AddToRow — 씬 배지를 복제해 스위치 바로 왼쪽에, 풍선도 그 자리에서 단다: 전에는 부르는 차례(자비스 탭 Bind가 InstallHints보다 먼저)에 기대어 붙었다 — C5·C6 검토
// 후속 M9, 캐릭터 앱 C9; 그 줄은 [확인] 없이 바로 저장한다), 표정·모션 설정 창 제목 줄 오른쪽 끝에도 같은 배지와 풍선을 붙인다(AddToTitle —
// 캐릭터 앱 C8, 스펙 §7·§9-1 ⑧: 그 창의 모든 변경은 그 자리에서 캐릭터 파일에 저장된다). 씬은 고치지 않는다. 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지).
// 부르는 곳: JarvisTabController(Bind 때 AddToRow)·UiRuntimeBootstrap.Install('고급 설정 보기' 스위치 다음 — InstallHints, 자비스 줄 배지까지 한 번에)·
// GUI/CharacterUi/CharacterMappingController.InstallViewExtras(AddToTitle).
// EN: The "Saves instantly" marker — hover hints on the baked card-header badges ("[Cancel] can't undo it") and the same badge cloned
//     next to the Jarvis mode switch. Runtime only, scene untouched.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>'바로 저장' 표시 — 풍선 도움말 달기와 줄 옆 배지 붙이기(런타임, 씬 무변경).</summary>
    public static class SaveInstantlyBadges
    {
        /// <summary>배지 오브젝트 이름 — Editor/SettingsSaveUiBaker.BadgeName과 같다(씬 계약 — 카드 머리 CardHeader의 자식).</summary>
        public const string BadgeName = "ImmediateBadge";
        /// <summary>풍선 도움말 — 그 자리에서 저장되고 [취소]로 되돌릴 수 없다(관리 패널 '바로 저장' 표시의 풍선과 같은 몫).</summary>
        public const string Tip = "누르는 즉시 저장돼요. [취소]로 되돌릴 수 없어요.";   // loc-key

        // 스위치 줄(자비스 ToggleTemplate — 라벨 + 오른쪽 끝 스위치 56px, 오른쪽 여백 16px) 안 배지 자리 — 스위치 바로 왼쪽 8px
        const float SwitchRight = 16f, SwitchWidth = 56f, Gap = 8f;
        /// <summary>줄 라벨이 배지와 겹치지 않게 오른쪽에 비워 둘 폭(px) — 배지(글 + 좌우 여백 8)가 영어 'Saves instantly'까지 들어가는 폭.</summary>
        const float BadgeReserve = 140f;

        /// <summary>
        /// 설정 창 ContentArea 아래 모든 배지(비활성 페이지 포함 — 씬 배지 다섯과 AddToRow가 붙인 줄 배지)에 풍선 도움말을 단다. 판(layer)은 설정 창
        /// (창 위에 그리고 창을 벗어나지 않는다). 단 수를 돌려주고 로그 한 줄을 남긴다.
        /// </summary>
        public static int InstallHints(RectTransform settingRt)
        {
            var area = settingRt != null ? settingRt.Find("ContentArea") : null;
            if (area == null) { Debug.LogWarning("[SettingsView] '바로 저장' 표시 — ContentArea 없음, 풍선 생략"); return 0; }
            int n = 0;
            foreach (var t in area.GetComponentsInChildren<RectTransform>(true))
            {
                if (t.name != BadgeName) continue;
                if (HoverHint.Attach(t, settingRt, Loc.T(Tip)) != null) n++;
            }
            Debug.Log("[SettingsView] '바로 저장' 표시 풍선 " + n + "곳");
            return n;
        }

        /// <summary>
        /// 스위치 줄(row — 자비스 ToggleTemplate 복제) 오른쪽, 스위치 바로 왼쪽에 '바로 저장' 배지를 붙이고 풍선 도움말을 단다(판 = 그 줄이 든 설정 창 루트 — InstallHints와
        /// 같은 판, 멱등 — 이미 있으면 그것). 모양은 설정 창의 씬 배지를 복제해 같게 하고(둥근 강조색 알약 — 가로 묶음·크기 맞춤으로 글 길이를 따른다), 글은 지금 언어로
        /// 다시 쓴다(SettingsLayoutSpec.SaveInstantlyBadge). 줄 라벨은 배지 자리만큼 오른쪽을 비운다. 씬 배지를 찾지 못하면 경고 한 줄과 null(줄은 그대로).
        /// </summary>
        public static RectTransform AddToRow(RectTransform row)
        {
            if (row == null) return null;
            var existing = row.Find(BadgeName) as RectTransform;
            if (existing != null) return existing;
            var root = SettingsRootOf(row);
            var source = root != null ? FindSceneBadge(root) : null;
            if (source == null)
            {
                Debug.LogWarning("[SettingsView] '바로 저장' 배지 원본(카드 머리 " + BadgeName + ") 없음 — " + row.name + " 줄 배지 생략");
                return null;
            }
            var badge = (RectTransform)Object.Instantiate(source.gameObject, row, false).transform;
            badge.name = BadgeName;
            badge.anchorMin = new Vector2(1f, 0.5f);
            badge.anchorMax = new Vector2(1f, 0.5f);
            badge.pivot = new Vector2(1f, 0.5f);
            badge.anchoredPosition = new Vector2(-(SwitchRight + SwitchWidth + Gap), 0f);
            var label = badge.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = Loc.T(SettingsLayoutSpec.SaveInstantlyBadge);
            var rowLabel = row.Find(RowTemplateSource.Label) as RectTransform;
            if (rowLabel != null) rowLabel.sizeDelta = new Vector2(rowLabel.sizeDelta.x - BadgeReserve - Gap, rowLabel.sizeDelta.y);
            badge.gameObject.SetActive(true);
            HoverHint.Attach(badge, root as RectTransform, Loc.T(Tip));   // 판 = 설정 창(InstallHints와 같다 — 다시 달아도 같은 값)
            return badge;
        }

        /// <summary>
        /// 창 제목 줄(ChromeTitleBar)의 오른쪽 끝, 닫기 버튼(Close) 바로 왼쪽에 '바로 저장' 배지를 붙이고 풍선 도움말을 단다(멱등 — 이미 있으면 그것). 모양은 설정 창의
        /// 씬 배지(settingRt의 ContentArea — 비활성 페이지 포함)를 복제하고, 카드 머리의 배지처럼 오른쪽 끝에 둔다 — 제목 글 폭을 재지 않는다(꺼진 창의 글은 폭이 0으로
        /// 재어진다, C5·C6 교훈). 제목 글 칸은 배지 자리만큼 오른쪽을 비운다. layer = 풍선을 그릴 창. tip = 풍선 글(번역한 글 — 비면 설정 창과 같은 Tip; 표정·모션 창은
        /// 그 창의 글을 넘긴다 — 그 창의 [취소]는 확인 카드의 것이라 '[취소]로 되돌릴 수 없어요'가 헷갈렸다, 캐릭터 앱 C9 — C7·C8 검토 후속 M-12). 원본이 없으면 경고 한 줄과 null.
        /// </summary>
        public static RectTransform AddToTitle(RectTransform titleBar, RectTransform settingRt, RectTransform layer, string tip = null)
        {
            if (titleBar == null) return null;
            var existing = titleBar.Find(BadgeName) as RectTransform;
            if (existing != null) return existing;
            var source = settingRt != null ? FindSceneBadge(settingRt) : null;
            if (source == null)
            {
                Debug.LogWarning("[SettingsView] '바로 저장' 배지 원본(설정 창 카드 머리 " + BadgeName + ") 없음 — " + (titleBar.parent != null ? titleBar.parent.name : "") + " 제목 배지 생략");
                return null;
            }
            var badge = (RectTransform)Object.Instantiate(source.gameObject, titleBar, false).transform;
            badge.name = BadgeName;
            badge.anchorMin = new Vector2(1f, 0.5f);
            badge.anchorMax = new Vector2(1f, 0.5f);
            badge.pivot = new Vector2(1f, 0.5f);
            var close = titleBar.Find("Close") as RectTransform;   // 닫기 버튼(오른쪽 끝 기준 — 위치 −6·폭 36, 씬)
            float right = close != null ? -close.anchoredPosition.x + close.sizeDelta.x + Gap : SwitchRight + SwitchWidth + Gap;
            badge.anchoredPosition = new Vector2(-right, 0f);
            var label = badge.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = Loc.T(SettingsLayoutSpec.SaveInstantlyBadge);
            var title = titleBar.Find("Title") as RectTransform;
            if (title != null) title.offsetMax = new Vector2(title.offsetMax.x - BadgeReserve - Gap, title.offsetMax.y);
            badge.gameObject.SetActive(true);
            HoverHint.Attach(badge, layer, tip ?? Loc.T(Tip));
            return badge;
        }

        /// <summary>row(또는 설정 창 루트)가 든 설정 창의 ContentArea에서 첫 씬 배지(비활성 페이지 포함 — 카드 머리 CardHeader의 자식)를 찾는다. 없으면 null.</summary>
        static RectTransform FindSceneBadge(Transform row)
        {
            var root = SettingsRootOf(row);
            var area = root != null ? root.Find("ContentArea") : null;
            if (area == null) return null;
            foreach (var r in area.GetComponentsInChildren<RectTransform>(true))
                if (r.name == BadgeName && r.parent != null && r.parent.name == "CardHeader") return r;
            return null;
        }

        /// <summary>from(또는 그 조상) 가운데 ContentArea를 직계 자식으로 둔 첫 오브젝트 — 설정 창 루트(SettingPanel). 없으면 null.</summary>
        static Transform SettingsRootOf(Transform from)
        {
            for (var t = from; t != null; t = t.parent)
                if (t.Find("ContentArea") != null) return t;
            return null;
        }
    }
}
