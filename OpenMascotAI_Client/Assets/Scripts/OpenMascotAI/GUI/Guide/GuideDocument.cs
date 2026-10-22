// ──────────────────────────────────────────────────────────────────────────────
// GUI/Guide/GuideDocument.cs
// 설정창 '도움말' 탭(옛 가이드) 본문 로더 — 원격 마크다운(GuideSource 주소)을 받아 GuideMarkdown으로 블록화하고 카드/표/이미지로 그린다.
// 검사·촬영 인자 -guidebuiltin(Settings/UiDebugArgs — 캐릭터 앱 C4d)이면 원격·캐시를 건너뛰고 내장 요약본을 바로 그린다(같은 글을 쏟고 찍게).
// 실패하면 언어별 디스크 캐시 → 내장 요약(GuideViewer.BuildInline) 순으로 폴백. UiRuntimeBootstrap.Tabs가 탭 Content에
// Load로 붙이고, 실제 코루틴은 탭이 처음 활성화되는 OnEnable에서 시작한다(비활성 오브젝트는 코루틴 불가).
// 이미지는 표시 높이 기준으로 GPU에서 줄인 사본만 남기고 원본은 바로 파괴하며, 다시 그리거나 파괴될 때 만든 텍스처·스프라이트를 정리한다(P29).
// EN: Loader/renderer for the in-app guide tab — fetches remote markdown, caches it per language, and falls back to
//     the cache and then to the built-in summary. Attached by the bootstrap; runs once the tab becomes active.
//     Images are kept only as display-sized GPU copies, released on redraw/destroy.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using OpenMascotAI.Layout;
using OpenMascotAI.Capture;

using OpenMascotAI.GUI.Widgets;
namespace OpenMascotAI.GUI.Guide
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
        // 주소와 캐시 파일 이름은 Layout/GuideSource가 정한다(EditMode 테스트 대상).
        // 여기서는 탭을 열 때 현재 언어를 한 번 잡아 두고 그 결과를 쓰기만 한다.
        //
        // 저장소 raw 경로를 쓰므로 본문의 "![설명](../images/x.png)" 같은 상대 경로가
        // 문서 주소를 기준으로 그대로 절대화된다(GuideMarkdown.ResolveUrl).
        // 받지 못하면 마지막 캐시 → 내장 요약문(GuideViewer.Sections) 순으로 대신 보여준다.

        /// <summary>탭을 열 때 잡은 UI 언어 — 로드 도중 바뀌어도 한 번의 로드는 일관되게 간다.</summary>
        string _language;

        /// <summary>현재 언어의 문서 주소 — 이미지 상대 경로 절대화의 기준이기도 하다.</summary>
        string DocUrl => GuideSource.DocUrlFor(_language);

        const float ImageMaxHeight = 260f;   // 카드 안에서 이미지가 너무 커지지 않게
        const float TableCellGap = 16f;      // 표 열 사이 간격
        const int TimeoutSeconds = 10;       // 문서·이미지 요청 각각의 타임아웃(초)

        RectTransform _content;   // 탭의 스크롤 Content — 카드들을 여기에 쌓는다
        TMP_FontAsset _font;      // 한글 폰트(런타임 TMP 기본 폰트에는 한글이 없다)
        bool _started, _complete; // 로드 상태기계: started=코루틴 진행 중, complete=본문까지 그려 재로드 불필요
        /// <summary>문서를 그리며 만든 이미지 텍스처·스프라이트 — Clear(다시 그리기)·OnDestroy에서 함께 파괴한다(P29: 예전에는 GameObject만 지워 세션 끝까지 남았다).</summary>
        readonly List<Object> _ownedImages = new List<Object>();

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

        /// <summary>로드 시작 게이트(멱등) — 진행 중·완료·비활성이면 아무것도 안 한다. 언어는 여기서 한 번 잡는다.</summary>
        void Begin()
        {
            if (_started || _complete || _content == null) return;
            if (!gameObject.activeInHierarchy) return;   // 아직 탭이 꺼져 있음 — OnEnable을 기다린다
            _language = OpenMascotAI.Localization.Loc.Language;
            _started = true;
            StartCoroutine(Run());
        }

        /// <summary>로드 도중 탭이 꺼지면 코루틴이 죽는다 — 다음에 켜질 때 다시 시도한다.</summary>
        void OnDisable()
        {
            if (!_complete) _started = false;
        }

        /// <summary>탭(씬)이 사라질 때 만든 이미지 텍스처·스프라이트를 정리한다.</summary>
        void OnDestroy() => ReleaseImages();

        /// <summary>로드 본체 — "불러오는 중" 안내 → 네트워크 요청(성공 시 캐시 저장) → 캐시 폴백 → 내장 폴백 → 블록 렌더 → 이미지 채우기.
        /// 탭이 꺼지면 코루틴이 죽고 OnDisable이 _started를 내려 다음 켜짐에 처음부터 다시 돈다.</summary>
        IEnumerator Run()
        {
            Clear();   // 재시도 대비 — 앞선 시도가 남긴 것을 지우고 시작한다
            BuildNotice(OpenMascotAI.Localization.Loc.T("도움말을 불러오는 중…"));

            string markdown = null;
            if (OpenMascotAI.Settings.UiDebugArgs.GuideBuiltIn(System.Environment.GetCommandLineArgs()))
            {
                // -guidebuiltin(검사·촬영용, 저장 안 함) — 네트워크·캐시와 상관없이 앱에 든 요약본(아래 3단 폴백 그대로, 캐시도 쓰지 않는다)
                Debug.Log("[Guide] -guidebuiltin — 원격 문서·캐시를 건너뛰고 내장 요약본으로");
                Clear();
                GuideViewer.BuildInline(_content, _font);
                _complete = true;
                yield break;
            }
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
        /// <summary>Content의 자식(카드) 전부 제거 + 그 카드들이 쓰던 이미지 텍스처·스프라이트 파괴.</summary>
        void Clear()
        {
            for (int i = _content.childCount - 1; i >= 0; i--)
                Destroy(_content.GetChild(i).gameObject);
            ReleaseImages();
        }

        /// <summary>만든 이미지 텍스처·스프라이트를 전부 파괴한다(멱등). GameObject를 지워도 이것들은 남는다 — 22장이면 원본 기준 약 140MB였다(P29).</summary>
        void ReleaseImages()
        {
            foreach (var o in _ownedImages) if (o != null) Destroy(o);
            _ownedImages.Clear();
        }

        /// <summary>보조색 한 줄 안내 카드("불러오는 중…").</summary>
        void BuildNotice(string message)
        {
            var card = NewCard();
            var t = NewText(card, message);
            t.color = UiTheme.TextSecondary;
        }

        /// <summary>텍스트 블록 카드 — GuideMarkdown이 만든 TMP 리치 텍스트를 그대로 넣는다.</summary>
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

        /// <summary>이미지 자리 표시 카드(반투명 판 + 선택적 캡션). 반환 holder를 FillImage가 실제 스프라이트로 채우거나 실패 시 지운다.</summary>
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

        /// <summary>자리 표시들을 순서대로 채운다 — 문서에 적힌 주소(GitHub raw 등)로 이미지를 차례대로 받는다. 깃북 내부 참조 우회는 현재 코드에 없다.</summary>
        IEnumerator FillImages(List<RectTransform> holders, List<string> srcUrls)
        {
            for (int i = 0; i < holders.Count; i++) yield return FillImage(holders[i], srcUrls[i]);
        }

        /// <summary>실패한 이미지의 자리 표시 제거(캡션이 있는 카드는 캡션만 남는다).</summary>
        static void Drop(RectTransform holder)
        {
            if (holder != null) Destroy(holder.gameObject);
        }

        /// <summary>
        /// 이미지 1장 다운로드 → 표시 크기로 줄인 텍스처(원본은 즉시 파괴)로 Sprite를 만들어 holder의 Image에 대입(preserveAspect 유지).
        /// 읽기 불가(GPU 전용)로 받아 CPU 사본을 남기지 않고, 사각형 하나짜리(FullRect) 스프라이트로 만든다 — Tight 메시는 윤곽을 따라 정점을 만드느라
        /// 큰 이미지에서 비싸고 UI Image에는 이득이 없다(P29). 만든 텍스처·스프라이트는 _ownedImages에 넣어 Clear·OnDestroy가 파괴한다. 실패·타임아웃이면 Drop.
        /// </summary>
        IEnumerator FillImage(RectTransform holder, string url)
        {
            if (holder == null || string.IsNullOrWhiteSpace(url)) yield break;
            using (var req = UnityWebRequestTexture.GetTexture(url, true))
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
                if (tex == null) yield break;
                var img = holder != null ? holder.GetComponent<Image>() : null;
                if (img == null) { Destroy(tex); yield break; }   // 받는 동안 문서를 다시 그렸다 — 쓸 곳이 없다
                tex = FitForDisplay(tex, holder);
                _ownedImages.Add(tex);
                var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f),
                                           100f, 0, SpriteMeshType.FullRect);
                _ownedImages.Add(sprite);
                img.sprite = sprite;
                img.color = Color.white;
                img.preserveAspect = true;   // 가로 강제 확대 방지 (6차 About 사고 재발 차단)
            }
        }

        /// <summary>
        /// 받은 원본을 표시 높이(ImageMaxHeight × 캔버스 배율 × 창 배율, 화면 픽셀) 안으로 GPU에서 줄인 새 텍스처로 바꾸고 원본은 파괴한다(P29).
        /// 이미 안에 들어가거나 축소에 실패하면 원본 그대로 돌려준다. 너비는 카드 폭에 맞춰 preserveAspect가 더 줄이므로 높이만 본다.
        /// 창 배율(C15)은 받는 순간의 설정창 배율이다 — 문서를 다 그린 뒤 배율을 올리면 다음 실행까지 그 해상도로 남는다(다시 받지 않는다).
        /// </summary>
        Texture2D FitForDisplay(Texture2D tex, RectTransform holder)
        {
            var canvas = holder != null ? holder.GetComponentInParent<Canvas>() : null;
            var window = holder != null ? holder.GetComponentInParent<OpenMascotAI.GUI.Window.DraggableWindow>() : null;
            float scale = WindowScaleRule.ContentScale(canvas != null ? canvas.rootCanvas.scaleFactor : 1f, window != null ? window.UiScale : 1f);
            int maxHeight = ImageFit.DisplayPixels(ImageMaxHeight, scale);
            if (!ImageFit.Within(tex.width, tex.height, 0, maxHeight, out int w, out int h)) return tex;
            var small = TextureScaler.Downscale(tex, w, h, TextureFormat.RGBA32, keepReadable: false);
            if (small == null) return tex;
            Destroy(tex);
            return small;
        }

        /// <summary>Surface 톤 라운드 카드(VLG + 세로 ContentSizeFitter) — 블록 하나당 한 장.</summary>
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

        /// <summary>본문 서식(FontBody·TextPrimary·리치 텍스트·줄/문단 간격)의 TMP 텍스트를 parent에 만든다.</summary>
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
        // 언어별로 파일을 나눈다 — 언어를 바꿨는데 옛 언어의 캐시가 보이면 안 된다.
        /// <summary>현재 언어의 캐시 파일 경로(persistentDataPath 아래).</summary>
        string CachePath => Path.Combine(Application.persistentDataPath, GuideSource.CacheFileFor(_language));

        /// <summary>받은 마크다운을 캐시 파일에 쓴다 — 실패는 경고만(다음 로드에서 옛 캐시나 내장본으로 간다).</summary>
        void SaveCache(string md)
        {
            try { File.WriteAllText(CachePath, md); }
            catch (System.Exception e) { Debug.LogWarning("[Guide] 캐시 저장 실패: " + e.Message); }
        }

        /// <summary>캐시 파일을 읽는다 — 없거나 읽기 실패면 null.</summary>
        string LoadCache()
        {
            try { return File.Exists(CachePath) ? File.ReadAllText(CachePath) : null; }
            catch (System.Exception e) { Debug.LogWarning("[Guide] 캐시 읽기 실패: " + e.Message); return null; }
        }
    }
}
