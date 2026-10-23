// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/AboutTabView.cs
// 설정 창 '정보' 탭(스펙 2026-10-16 character-app-ui §3-8·§14-16, 캐릭터 앱 C4d) — 관리 패널 정보 탭과 같은 차례로 씬의 정보 카드를 런타임에 다시 늘어놓는다
// (씬 구조는 그대로 — 바뀌는 씬 글자 둘(개발자 표기·라이선스)만 Settings/SettingsLayoutSpec 글자 표가 굽는다):
// 배너(Profile) → 이름과 버전(꺼져 있던 Title을 켠다) → 소개 한 줄(License를 복제한 줄) → 링크 넷(github 줄을 다시 쓴다 — 그 줄의 TMPLinkManager가 누른 링크를 연다)
// → 빈 줄(런타임 칸 — 캐릭터 앱 C9: 개발자 표기가 링크 줄에 바로 붙었다)
// → 개발자 표기(name) → 라이선스 두 줄(License) → '▸ 사용한 라이브러리'(Use License 줄을 접힘 머리로 — 누르면 라이브러리 넷이 펼쳐진다. 펼친 줄은 엔진·부품 이름이라
// 화면 글 검사 밖 UiTextRole.Detail, 관리 패널의 접힌 '사용한 라이브러리와 모델'과 같다; 링크 색은 씬 글의 순수 파랑 대신 강조색 — AboutText.AccentLinkColor,
// 캐릭터 앱 C9). 옛 '문의' 머리와 주소 줄(email)은 숨긴다 — 개인 연락처는 '문의' 링크로만.
// 그 둘은 카드를 찾자마자 다른 줄 검사보다 먼저 숨긴다 — 쓰는 줄 하나의 이름이 바뀌어 배치를 건너뛰어도 주소 줄이 되살아나지 않게(C4cd 검토 후속 M1,
// 캐릭터 앱 C5·C6 Task 0). 줄 이름은 EditMode AboutCardSceneTests가 씬과 맞춘다.
// 글은 Layout/AboutText, 펼침 표시는 Layout/DetailToggleModel.FoldHeader(글꼴에 ▸·▾가 없으면 ▶·▼ — DetailToggle.DrawsSmallGlyphs). 보이고 숨기는 것은 SetActive만(투명 창).
// 부르는 곳: UiRuntimeBootstrap.Install(일반 탭 안내 줄 뒤 — 멱등).
// EN: About tab — rearranges the baked About card at runtime into the control panel's order (banner, name and version, intro, four
//     links, developer credit, license, a folded "Libraries used"); the old contact header and address line are hidden.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Intro;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>정보 탭 배치와 '▸ 사용한 라이브러리' 접힘 — 정보 페이지 오브젝트에 붙는다.</summary>
    public sealed class AboutTabView : MonoBehaviour
    {
        /// <summary>소개 한 줄 이름(카드 직계 자식 — 런타임 예약 앞붙이).</summary>
        public const string IntroName = SettingLevels.RuntimeRowPrefix + "AboutIntro";
        /// <summary>링크 줄과 개발자 표기 사이 빈 줄 이름(카드 직계 자식 — 런타임 예약 앞붙이, 캐릭터 앱 C9).</summary>
        public const string GapName = SettingLevels.RuntimeRowPrefix + "AboutGap";
        /// <summary>그 빈 줄 높이(px) — 카드 세로 레이아웃의 줄 사이(2px)에 더해진다.</summary>
        const float GapHeight = 10f;
        /// <summary>접히는 라이브러리 줄(씬의 링크 줄 넷 — 이름 그대로).</summary>
        static readonly string[] LibraryRows = { "Live2d", "SileroVAD", "UniVRM", "OnnxRuntime" };
        /// <summary>숨기는 옛 연락처 줄 — '문의' 머리와 주소 줄(씬 이름 그대로). 개인 연락처는 '문의' 링크로만(스펙 §14-16).</summary>
        static readonly string[] ContactRows = { "Contact", "email" };

        TMP_Text _foldHeader;
        GameObject[] _libraries;
        bool _expanded;
        bool _smallGlyphs = true;

        /// <summary>
        /// 정보 카드를 다시 늘어놓는다(멱등). 카드를 찾으면 먼저 옛 연락처 줄을 숨기고(HideContactRows — 아래 검사와 상관없이), 쓰는 줄(배너·이름·라이선스·
        /// 링크·개발자·접힘 머리) 가운데 하나라도 없으면 경고 한 줄과 null.
        /// </summary>
        public static AboutTabView Install(RectTransform settingRt)
        {
            var page = settingRt != null ? settingRt.Find("ContentArea/About") : null;
            var card = page != null ? page.Find("Viewport/Content/Card") : null;
            if (card != null) HideContactRows(card);   // 배치를 건너뛰어도 개인 연락처 줄이 보이지 않게 — 검사보다 먼저(C4cd 검토 후속 M1)
            var profile = card != null ? card.Find("Profile") : null;
            var title = card != null ? card.Find("Title")?.GetComponent<TMP_Text>() : null;
            var license = card != null ? card.Find("License")?.GetComponent<TMP_Text>() : null;
            var links = card != null ? card.Find("github")?.GetComponent<TMP_Text>() : null;
            var developer = card != null ? card.Find("name")?.GetComponent<TMP_Text>() : null;
            var fold = card != null ? card.Find("Use License")?.GetComponent<TMP_Text>() : null;
            if (profile == null || title == null || license == null || links == null || developer == null || fold == null)
            {
                Debug.LogWarning("[SettingsView] 정보 탭 배치 생략 — 카드 " + (card != null) + ", 배너 " + (profile != null) + ", 이름 " + (title != null)
                                 + ", 라이선스 " + (license != null) + ", 링크 " + (links != null) + ", 개발자 " + (developer != null) + ", 접힘 머리 " + (fold != null));
                return null;
            }
            if (!page.TryGetComponent(out AboutTabView view)) view = page.gameObject.AddComponent<AboutTabView>();   // '?? AddComponent'는 쓰지 않는다(C3 검토 후속 M11)
            view.Build(card, profile, title, license, links, developer, fold);
            return view;
        }

        /// <summary>줄 글·차례·접힘을 맞춘다 — 배너 바로 아래부터 이름·소개·링크·개발자·라이선스·접힘 머리·라이브러리 넷 차례(카드 세로 레이아웃이 그 차례로 쌓는다).</summary>
        void Build(Transform card, Transform profile, TMP_Text title, TMP_Text license, TMP_Text links, TMP_Text developer, TMP_Text fold)
        {
            title.text = AboutText.Title(UpdateFlowModel.Display(Application.version));
            if (!title.gameObject.activeSelf) title.gameObject.SetActive(true);
            var intro = card.Find(IntroName)?.GetComponent<TMP_Text>();
            if (intro == null)
            {
                var go = Instantiate(license.gameObject, card, false);   // 라이선스 줄과 같은 글꼴·크기
                go.name = IntroName;
                intro = go.GetComponent<TMP_Text>();
                if (go.TryGetComponent(out TMPLinkManager stray)) Destroy(stray);
            }
            intro.text = Loc.T(AboutText.Intro);
            intro.color = UiTheme.TextSecondary;
            links.text = AboutText.LinksLine(Loc.Language);
            developer.color = UiTheme.TextSecondary;
            FitHeight(intro);
            FitHeight(license);   // 라이선스 두 줄(영어는 더 길다) — 줄 높이를 글에 맞춘다(카드 세로 레이아웃은 줄 높이를 정하지 않는다)
            FitHeight(links);     // 링크 넷 — 좁은 창·영어에서 두 줄이 되어도 잘리지 않게

            var gap = EnsureGap(card);   // 개발자 표기가 링크 줄에 바로 붙었다(C4cd 계획 확인 — 캐릭터 앱 C9)
            int at = profile.GetSiblingIndex() + 1;
            foreach (var t in new Transform[] { title.transform, intro.transform, links.transform, gap, developer.transform, license.transform, fold.transform })
                t.SetSiblingIndex(at++);
            var libs = new System.Collections.Generic.List<GameObject>();
            string accent = ColorUtility.ToHtmlStringRGB(UiTheme.Accent);
            int accented = 0;
            foreach (var name in LibraryRows)
            {
                var row = card.Find(name);
                if (row == null) continue;
                row.SetSiblingIndex(at++);
                UiTextRole.Mark(row.gameObject, UiTextRole.Kind.Detail);   // 엔진·부품 이름 — 펼쳐도 기본 화면 글 검사 밖(관리 패널 data-detail과 같다)
                if (row.TryGetComponent(out TMP_Text rowText))
                {
                    rowText.text = AboutText.AccentLinkColor(rowText.text, accent);   // 씬 글의 순수 파랑 → 위 링크 줄과 같은 강조색(C9 계획 확인)
                    if (rowText.text.Contains("<color=#" + accent + ">")) accented++;
                }
                libs.Add(row.gameObject);
            }
            _libraries = libs.ToArray();

            _foldHeader = fold;
            _smallGlyphs = DetailToggle.DrawsSmallGlyphs(fold.font);
            fold.color = UiTheme.Accent;
            fold.raycastTarget = true;
            if (!fold.TryGetComponent(out Button button))
            {
                button = fold.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.targetGraphic = fold;
            }
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() => SetExpanded(!_expanded));
            SetExpanded(false);
            Debug.Log("[SettingsView] 정보 탭 배치 — 이름과 버전·소개·링크 넷·개발자 표기·라이선스·'사용한 라이브러리' 접힘(" + _libraries.Length
                      + "줄 — 강조색 링크 " + accented + "줄)");
        }

        /// <summary>
        /// 링크 줄과 개발자 표기 사이 빈 줄 — 글 없는 칸 하나(높이 GapHeight). 카드 세로 레이아웃은 줄 높이를 정하지 않아(자식 높이 그대로) 칸의 높이가 그대로 틈이 된다.
        /// 이미 있으면 그것을 쓴다(멱등).
        /// </summary>
        static Transform EnsureGap(Transform card)
        {
            var gap = card.Find(GapName);
            if (gap != null) return gap;
            var go = new GameObject(GapName, typeof(RectTransform), typeof(LayoutElement));
            go.layer = card.gameObject.layer;
            go.transform.SetParent(card, false);
            ((RectTransform)go.transform).sizeDelta = new Vector2(0f, GapHeight);
            var element = go.GetComponent<LayoutElement>();
            element.minHeight = GapHeight;
            element.preferredHeight = GapHeight;
            return go.transform;
        }

        /// <summary>옛 '문의' 머리와 주소 줄을 숨긴다(SetActive만 — 있는 것만, 멱등). Install이 카드를 찾자마자 부른다.</summary>
        static void HideContactRows(Transform card)
        {
            foreach (var name in ContactRows)
            {
                var t = card.Find(name);
                if (t != null && t.gameObject.activeSelf) t.gameObject.SetActive(false);
            }
        }

        /// <summary>'▸ 사용한 라이브러리'를 펼치거나 접는다 — 라이브러리 줄의 SetActive와 머리 글(▸/▾)만.</summary>
        void SetExpanded(bool on)
        {
            _expanded = on;
            if (_libraries != null)
                foreach (var go in _libraries)
                    if (go != null && go.activeSelf != on) go.SetActive(on);
            if (_foldHeader != null) _foldHeader.text = DetailToggleModel.FoldHeader(on, _smallGlyphs, Loc.T(AboutText.LibrariesLabel));
        }

        /// <summary>줄 높이를 글에 맞춘다(세로 ContentSizeFitter — 카드 세로 레이아웃이 자식 높이를 정하지 않아 줄마다 둔다).</summary>
        static void FitHeight(TMP_Text text)
        {
            if (!text.TryGetComponent(out ContentSizeFitter fitter)) fitter = text.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }
    }
}
