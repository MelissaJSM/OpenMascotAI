using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using OpenMascotAI.Layout;

namespace OpenMascotAI.GUI
{
    /// <summary>
    /// 가이드 탭 본문 — 깃북 문서를 받아 앱 안에서 그린다 (6차 F15).
    ///
    /// 깃북은 문서 URL에 .md를 붙이면 마크다운 원문을 준다. HTML을 파싱하지 않아도 되고,
    /// 깃북에서 문서를 고치면 앱을 다시 빌드하지 않아도 반영된다(사용자 요청의 핵심).
    ///
    /// 실패 대비를 3단으로 둔다:
    ///   1) 네트워크에서 최신 문서 — 성공하면 디스크에 캐시
    ///   2) 실패 시 마지막으로 받아둔 캐시 (오프라인·서버 장애)
    ///   3) 그것도 없으면 앱에 내장된 요약 문서(GuideViewer.Sections)
    /// 어느 경우에도 탭이 비어 보이지 않게 한다.
    ///
    /// 이미지는 별도 블록으로 받아 원본 비율을 지켜 배치한다(가로 강제 확대가
    /// 6차에서 About 이미지를 망가뜨린 전례가 있어 preserveAspect를 반드시 켠다).
    /// </summary>
    public sealed class GuideDocument : MonoBehaviour
    {
        // ── 문서 출처 ────────────────────────────────────────────────────────────
        //
        // 문서를 옮길 때는 **아래 DocUrl 한 줄만** 바꾸면 된다.
        //
        // 지금(깃북): 본문은 나오지만 **이미지는 나오지 않는다**. 깃북은 이미지를 서명이 붙은
        // 임시 주소로만 내주는데, 그 주소는 페이지를 스크립트로 그릴 때 생겨서 서버가 주는
        // HTML에는 없다(실측 — 대개 이미지 주소가 0개인 껍데기가 돌아오고, 브라우저를
        // 흉내 내도 마찬가지였다).
        //
        // 옮긴 뒤(GitHub raw 등): 이미지까지 그대로 나온다. 파일을 있는 그대로 주는 주소라
        // 위와 같은 문제가 없다. 문서와 이미지를 같은 저장소에 두고 본문에서
        // "![설명](images/main.png)"처럼 상대 경로로 쓰면, 문서 주소를 기준으로 알아서
        // 절대 주소가 된다(ResolveUrl). SampleDocUrl이 그 형태의 예시다.
        //
        // 어느 주소든 받지 못하면 마지막 캐시 → 내장 요약문 순으로 대신 보여준다.

        /// <summary>옮길 곳 예시 — 저장소·경로만 실제 것으로 바꾸면 그대로 쓸 수 있다.</summary>
        public const string SampleDocUrl =
            "https://raw.githubusercontent.com/MelissaJSM/OpenMascotAI-Docs/main/docs/guide.md";

        /// <summary>깃북 페이지 주소 — 이미지 주소를 찾아볼 때만 쓴다(깃북일 때 한정).</summary>
        public const string PageUrl =
            "https://melissa-industry.gitbook.io/projectlucia_client/project-lucia-hiyori-edition";

        /// <summary>본문을 받아올 주소. ★ 문서를 옮기면 이 줄을 SampleDocUrl 형태로 교체한다.</summary>
        public const string DocUrl = PageUrl + ".md";

        const string CacheFile = "guide_cache.md";
        const string ImageCacheFile = "guide_images.txt";
        const float ImageMaxHeight = 260f;   // 카드 안에서 이미지가 너무 커지지 않게
        const float TableCellGap = 16f;      // 표 열 사이 간격
        const int TimeoutSeconds = 10;

        RectTransform _content;
        TMP_FontAsset _font;
        bool _started, _complete;

        /// <summary>
        /// 가이드 탭에 문서 로더를 붙인다.
        ///
        /// 실제 로드는 **탭이 처음 켜질 때** 시작한다 — 부트스트랩 시점에는 선택되지 않은
        /// 탭이 전부 비활성이라 코루틴을 시작할 수 없다(실빌드 로그: "Coroutine couldn't be
        /// started because the game object 'Content' is inactive!" — 그래서 가이드가 빈 채로
        /// 떴다). 이미 활성이면 즉시 시작한다.
        /// </summary>
        public static void Load(RectTransform content, TMP_FontAsset font)
        {
            if (content == null) return;
            var host = content.GetComponent<GuideDocument>();
            if (host == null) host = content.gameObject.AddComponent<GuideDocument>();
            host._content = content;
            host._font = font;
            host.Begin();
        }

        /// <summary>탭이 켜지는 순간 — 여기서야 코루틴을 시작할 수 있다.</summary>
        void OnEnable() => Begin();

        void Begin()
        {
            if (_started || _complete || _content == null) return;
            if (!gameObject.activeInHierarchy) return;   // 아직 탭이 꺼져 있음 — OnEnable을 기다린다
            _started = true;
            StartCoroutine(Run());
        }

        /// <summary>로드 도중 탭이 꺼지면 코루틴이 죽는다 — 다음에 켜질 때 다시 시도한다.</summary>
        void OnDisable()
        {
            if (!_complete) _started = false;
        }

        IEnumerator Run()
        {
            Clear();   // 재시도 대비 — 앞선 시도가 남긴 것을 지우고 시작한다
            BuildNotice(OpenMascotAI.Localization.Loc.T("가이드를 불러오는 중…"));

            string markdown = null;
            using (var req = UnityWebRequest.Get(DocUrl))
            {
                req.timeout = TimeoutSeconds;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    markdown = req.downloadHandler.text;
                    SaveCache(markdown);
                    Debug.Log($"[Guide] 깃북 문서 수신 {markdown.Length}자 — 캐시 갱신");
                }
                else
                {
                    Debug.LogWarning($"[Guide] 깃북 문서 요청 실패({req.error}) — 캐시로 대체");
                }
            }

            if (string.IsNullOrWhiteSpace(markdown)) markdown = LoadCache();

            Clear();
            if (string.IsNullOrWhiteSpace(markdown))
            {
                // 3단 폴백 — 내장 요약본. 네트워크가 없어도 탭이 비지 않는다.
                Debug.LogWarning("[Guide] 캐시도 없음 — 내장 문서로 표시");
                GuideViewer.BuildInline(_content, _font);
                _complete = true;
                yield break;
            }

            var blocks = GuideMarkdown.Parse(markdown);
            int imageCount = blocks.FindAll(b => b.Kind == GuideBlockKind.Image).Count;
            Debug.Log($"[Guide] 블록 {blocks.Count}개 (이미지 {imageCount}개) 렌더 시작");

            var holders = new List<RectTransform>();
            var srcUrls = new List<string>();
            foreach (var b in blocks)
            {
                if (b.Kind == GuideBlockKind.Text) { BuildText(b.Text); continue; }
                if (b.Kind == GuideBlockKind.Table) { BuildTable(b.Rows); continue; }
                holders.Add(BuildImagePlaceholder(b));
                srcUrls.Add(GuideMarkdown.ResolveUrl(DocUrl, b.ImageUrl));
            }

            // 본문을 먼저 보여준 뒤 이미지를 받아 채운다. 실패하면 자리 표시만 지운다.
            if (holders.Count > 0) yield return FillImages(holders, srcUrls);
            _complete = true;   // 본문까지 그렸다 — 탭을 다시 열어도 재로드하지 않는다
        }

        // ── 화면 구성 ───────────────────────────────────────────────────────────
        void Clear()
        {
            for (int i = _content.childCount - 1; i >= 0; i--)
                Destroy(_content.GetChild(i).gameObject);
        }

        void BuildNotice(string message)
        {
            var card = NewCard();
            var t = NewText(card, message);
            t.color = UiTheme.TextSecondary;
        }

        void BuildText(string rich)
        {
            var card = NewCard();
            NewText(card, rich);
        }

        /// <summary>
        /// 표 — 행마다 가로 레이아웃, 셀마다 TMP. 열 폭은 내용 길이 가중치(GuideMarkdown.ColumnWeights)로
        /// 나누고 셀은 스스로 접힌다. 머리행은 굵게 + 아래 구분선. 2026-09-04 실측: 고정폭 텍스트 표가
        /// 본문 18pt에서 내용 폭을 넘겨 줄바꿈되며 열이 겹쳤다 — 그 대체.
        /// </summary>
        void BuildTable(List<string[]> rows)
        {
            if (rows == null || rows.Count == 0) return;
            var card = NewCard();
            var weights = GuideMarkdown.ColumnWeights(rows);
            for (int r = 0; r < rows.Count; r++)
            {
                var rowGo = new GameObject(r == 0 ? "Header" : "Row", typeof(RectTransform));
                var rowRt = (RectTransform)rowGo.transform;
                rowRt.SetParent(card, false);
                var hlg = rowGo.AddComponent<HorizontalLayoutGroup>();
                hlg.spacing = TableCellGap;
                hlg.childAlignment = TextAnchor.UpperLeft;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = true;
                hlg.childForceExpandHeight = false;

                var cells = rows[r];
                for (int c = 0; c < cells.Length; c++)
                {
                    var t = NewText(rowRt, r == 0 ? "<b>" + cells[c] + "</b>" : cells[c]);
                    t.fontSize = UiTheme.FontMedium;   // 표는 본문(18)보다 한 단계 촘촘하게 — 셀 줄바꿈을 줄인다
                    t.lineSpacing = 0f;
                    t.paragraphSpacing = 0f;
                    if (r == 0) t.color = UiTheme.TextSecondary;
                    // 폭은 가중치(flexible)만으로 나눈다 — LayoutElement(우선순위 1)가 TMP의 preferredWidth(0)를 덮어
                    // 긴 셀이 폭을 독점하지 못하게 하고, 높이는 -1로 두어 TMP의 접힌 높이를 그대로 쓴다.
                    var le = t.gameObject.AddComponent<LayoutElement>();
                    le.minWidth = 0f;
                    le.preferredWidth = 0f;
                    le.flexibleWidth = c < weights.Length ? weights[c] : 1f;
                }

                if (r == 0)
                {
                    var line = new GameObject("HeaderRule", typeof(RectTransform), typeof(Image));
                    line.transform.SetParent(card, false);
                    var li = line.GetComponent<Image>();
                    li.color = UiTheme.SurfaceBorder;
                    li.raycastTarget = false;
                    var lle = line.AddComponent<LayoutElement>();
                    lle.minHeight = 1f;
                    lle.preferredHeight = 1f;
                }
            }
        }

        RectTransform BuildImagePlaceholder(GuideBlock block)
        {
            var card = NewCard();
            var holder = new GameObject("Image", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)holder.transform;
            rt.SetParent(card, false);
            rt.sizeDelta = new Vector2(0f, ImageMaxHeight);
            var img = holder.GetComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0.04f);   // 자리 표시 — 받으면 그림으로 교체
            img.preserveAspect = true;
            img.raycastTarget = false;
            var le = holder.AddComponent<LayoutElement>();
            le.minHeight = ImageMaxHeight;
            le.preferredHeight = ImageMaxHeight;
            if (!string.IsNullOrWhiteSpace(block.Text))
            {
                var cap = NewText(card, block.Text);
                cap.fontSize = UiTheme.FontSmall;
                cap.color = UiTheme.TextSecondary;
                cap.alignment = TextAlignmentOptions.Center;
            }
            return rt;
        }

        /// <summary>
        /// 자리 표시들을 순서대로 채운다.
        ///
        /// 문서에 적힌 주소를 그대로 받을 수 있으면(GitHub raw 등 보통의 경우) 그것을 쓴다.
        /// 깃북만 예외라서, 문서에 "/files/&lt;id&gt;" 같은 내부 참조가 적혀 있을 때만
        /// 페이지 HTML을 뒤져 실제 주소를 찾는 우회로로 넘어간다.
        /// </summary>
        IEnumerator FillImages(List<RectTransform> holders, List<string> srcUrls)
        {
            if (!NeedsHtmlLookup(srcUrls))
            {
                Debug.Log($"[Guide] 문서에 적힌 주소로 이미지 {srcUrls.Count}개를 받는다");
                for (int i = 0; i < holders.Count; i++) yield return FillImage(holders[i], srcUrls[i]);
                yield break;
            }

            var urls = LoadImageCache();
            if (urls.Count < holders.Count)
            {
                // 페이지 HTML에서 이미지 주소를 뽑아 본다. 다만 깃북이 서버 렌더 결과를
                // 항상 주지는 않는다 — 실측상 대개 이미지 주소가 없는 껍데기(137KB)가 오고,
                // 한 번은 전체 렌더(1.1MB)가 왔다. UA를 바꿔도(브라우저·크롤러) 결과는 같다.
                // 그래서 실패를 정상 경로로 취급하고, 못 얻으면 이미지 없이 본문만 보여준다.
                using (var req = UnityWebRequest.Get(PageUrl))
                {
                    req.timeout = TimeoutSeconds;
                    yield return req.SendWebRequest();
                    if (req.result == UnityWebRequest.Result.Success)
                    {
                        var found = GuideMarkdown.ExtractImageUrls(req.downloadHandler.text);
                        if (found.Count > 0) { urls = found; SaveImageCache(urls); }
                        Debug.Log($"[Guide] 이미지 주소 {found.Count}개 " +
                                  (found.Count > 0 ? "수신 — 캐시 갱신" : "— 깃북이 서버 렌더를 주지 않음(본문만 표시)"));
                    }
                    else Debug.LogWarning($"[Guide] 이미지 주소 요청 실패({req.error})");
                }
            }
            if (urls.Count > 0 && urls.Count != holders.Count)
                Debug.LogWarning($"[Guide] 이미지 개수 불일치 — 자리 {holders.Count} / 주소 {urls.Count}");

            for (int i = 0; i < holders.Count; i++)
            {
                if (i >= urls.Count) { Drop(holders[i]); continue; }
                yield return FillImage(holders[i], urls[i]);
            }
        }

        /// <summary>
        /// 깃북식 내부 참조("…/files/&lt;id&gt;")가 하나라도 있으면 HTML 우회로가 필요하다.
        /// 그 주소로 요청하면 이미지가 아니라 HTML 페이지가 돌아온다(실측).
        /// </summary>
        static bool NeedsHtmlLookup(List<string> srcUrls)
        {
            foreach (var u in srcUrls)
            {
                if (string.IsNullOrWhiteSpace(u)) return true;
                if (u.IndexOf("/files/", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        static void Drop(RectTransform holder)
        {
            if (holder != null) Destroy(holder.gameObject);
        }

        IEnumerator FillImage(RectTransform holder, string url)
        {
            if (holder == null || string.IsNullOrWhiteSpace(url)) yield break;
            using (var req = UnityWebRequestTexture.GetTexture(url))
            {
                req.timeout = TimeoutSeconds;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"[Guide] 이미지 실패({req.error})");
                    Drop(holder);
                    yield break;
                }
                var tex = DownloadHandlerTexture.GetContent(req);
                var img = holder != null ? holder.GetComponent<Image>() : null;
                if (img == null || tex == null) yield break;
                img.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                                           new Vector2(0.5f, 0.5f));
                img.color = Color.white;
                img.preserveAspect = true;   // 가로 강제 확대 방지 (6차 About 사고 재발 차단)
            }
        }

        RectTransform NewCard()
        {
            var go = new GameObject("Card", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_content, false);
            var img = go.GetComponent<Image>();
            img.sprite = UiSprites.RoundedControl;
            img.type = Image.Type.Sliced;
            img.color = UiTheme.Surface;
            img.raycastTarget = false;
            var vlg = go.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(16, 16, 12, 12);
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childForceExpandWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandHeight = false;
            var fitter = go.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return rt;
        }

        TMP_Text NewText(RectTransform parent, string text)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            if (_font != null) t.font = _font;
            t.richText = true;
            t.text = text;
            t.fontSize = UiTheme.FontBody; // 문서 본문 — 2026-09-04 실측 후 15→18
            t.color = UiTheme.TextPrimary;
            t.alignment = TextAlignmentOptions.TopLeft;
            t.lineSpacing = 6f;
            t.paragraphSpacing = 10f;
            t.raycastTarget = false;
            return t;
        }

        // ── 캐시 ────────────────────────────────────────────────────────────────
        static string CachePath => Path.Combine(Application.persistentDataPath, CacheFile);

        static void SaveCache(string md)
        {
            try { File.WriteAllText(CachePath, md); }
            catch (System.Exception e) { Debug.LogWarning("[Guide] 캐시 저장 실패: " + e.Message); }
        }

        static string LoadCache()
        {
            try { return File.Exists(CachePath) ? File.ReadAllText(CachePath) : null; }
            catch (System.Exception e) { Debug.LogWarning("[Guide] 캐시 읽기 실패: " + e.Message); return null; }
        }

        static string ImageCachePath => Path.Combine(Application.persistentDataPath, ImageCacheFile);

        static void SaveImageCache(List<string> urls)
        {
            try { File.WriteAllLines(ImageCachePath, urls); }
            catch (System.Exception e) { Debug.LogWarning("[Guide] 이미지 캐시 저장 실패: " + e.Message); }
        }

        static List<string> LoadImageCache()
        {
            try
            {
                return File.Exists(ImageCachePath)
                    ? new List<string>(File.ReadAllLines(ImageCachePath))
                    : new List<string>();
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Guide] 이미지 캐시 읽기 실패: " + e.Message);
                return new List<string>();
            }
        }
    }
}
