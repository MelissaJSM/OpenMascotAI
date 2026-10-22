// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/JarvisTabController.Lists.cs
// 설정창 자비스 탭의 "예약·메모 목록" 구역(보고서 F15) — 타이머·알람·리마인더, 할 일, 메모, 루틴을 구역마다 런타임 행(자비스 행 템플릿 복제: 라벨 + 삭제 버튼)으로
// 보이고, 길면 구역 안에서 스크롤한다(설정 페이지 스크롤바를 복제한 같은 외관 — 못 찾으면 가이드 뷰어식 슬림 스크롤바, 넘칠 때만 스크롤을 켜 바깥 페이지 휠을
// 막지 않는다). 비면 빈 상태 문구.
// 문구·삭제는 순수 모델 Jarvis/JarvisListModel — 삭제는 자비스 도구와 같은 저장소·같은 저장 경로(정확 일치 삭제)이고, 삭제 버튼은 두 번 눌러야 지운다(3초).
// 화면 갱신은 저장소 변경 알림(Changed — 도구 스레드에서 오므로 표식만 남기고 탭이 보일 때 메인 스레드에서 다시 그린다)이라 자비스가 동시에 바꿔도 깨지지 않는다.
// UiRuntimeBootstrap.Jarvis가 Bind 뒤 BindLists로 저장소를 넘긴다.
// EN: The Jarvis tab's reminders/notes lists (report F15): per-kind runtime rows (label + delete) cloned from the tab's row template,
//     scrolling inside each section when long (scroll enabled only when it overflows), empty-state text, double-press delete through
//     the same stores the Jarvis tools use, repainted on store change notifications (flag set off-thread, repaint on the main thread).
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Jarvis.Tools;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>JarvisTabController의 예약·메모 목록 부분(partial, F15).</summary>
    public sealed partial class JarvisTabController
    {
        /// <summary>목록 행 높이(px).</summary>
        const float ListRowHeight = 44f;
        /// <summary>구역에 한 번에 보이는 행 수 — 넘치면 구역 안에서 스크롤한다.</summary>
        const int ListMaxVisibleRows = 6;
        /// <summary>삭제 버튼을 한 번 누른 뒤 다시 눌러야 지우는 시간(초).</summary>
        const float DeleteConfirmSec = 3f;
        /// <summary>스크롤바 폭(px) — 가이드 뷰어와 같은 슬림 스크롤바.</summary>
        const float ListScrollbarWidth = 6f;

        /// <summary>구역 순서.</summary>
        static readonly JarvisListKind[] ListKinds = { JarvisListKind.Timer, JarvisListKind.Todo, JarvisListKind.Note, JarvisListKind.Routine };

        /// <summary>구역 하나 — 높이를 맞추는 상자, 스크롤, 행이 쌓이는 곳.</summary>
        sealed class ListSection
        {
            public JarvisListKind Kind;
            public RectTransform Box;
            public ScrollRect Scroll;
            public RectTransform Content;
        }

        readonly List<ListSection> _lists = new List<ListSection>();
        TimerStore _timerStore;
        NotesStore _notesStore;
        RoutineStore _routineStore;
        /// <summary>다시 그려야 하는가 — 저장소 변경 알림(도구 스레드)이 켜고 메인 스레드가 끈다.</summary>
        volatile bool _listsDirty = true;
        /// <summary>한 번 누른 삭제 버튼("종류:열쇠")과 그 유효 시각.</summary>
        string _armedKey;
        float _armedUntil;

        /// <summary>구역 머리와 빈 상자들을 만든다(BuildRows 순서 안에서) — 내용은 BindLists·탭 표시 때 PaintLists가 채운다.</summary>
        void BuildListRows()
        {
            Header(Loc.T("예약·메모 목록"));
            NoteText(Loc.T("자비스로 만든 예약·할 일·메모·루틴이에요. 삭제를 한 번 더 누르면 지워져요(메모는 휴지통 파일로 옮겨요)."));
            foreach (var kind in ListKinds)
            {
                SubHeader(JarvisListModel.Title(kind));
                var section = BuildListBox(kind);
                if (section != null) _lists.Add(section);
            }
        }

        /// <summary>
        /// 저장소를 넘겨받아 변경 알림을 구독하고 그린다(UiRuntimeBootstrap.Jarvis, Bind 뒤 1회). 저장소가 null이면(준비 실패) 그 구역은 빈 상태로 보인다.
        /// </summary>
        public void BindLists(TimerStore timers, NotesStore notes, RoutineStore routines)
        {
            UnbindLists();
            _timerStore = timers;
            _notesStore = notes;
            _routineStore = routines;
            if (_timerStore != null) _timerStore.Changed += OnStoreChanged;
            if (_notesStore != null) _notesStore.Changed += OnStoreChanged;
            if (_routineStore != null) _routineStore.Changed += OnStoreChanged;
            _listsDirty = true;
            if (_relay == null || _relay.IsVisible) PaintLists();
        }

        /// <summary>저장소 구독 해제(파괴·다시 묶기).</summary>
        void UnbindLists()
        {
            if (_timerStore != null) _timerStore.Changed -= OnStoreChanged;
            if (_notesStore != null) _notesStore.Changed -= OnStoreChanged;
            if (_routineStore != null) _routineStore.Changed -= OnStoreChanged;
        }

        /// <summary>저장소가 바뀌었다 — 도구 스레드에서 락을 잡은 채 올 수 있어 표식만 남긴다.</summary>
        void OnStoreChanged() => _listsDirty = true;

        /// <summary>탭이 보이는 동안 — 바뀐 목록을 다시 그리고, 한 번 누른 삭제 버튼의 시간이 지나면 되돌린다.</summary>
        void Update()
        {
            bool visible = _relay != null && _relay.IsVisible;
            if (_armedKey != null && Time.unscaledTime > _armedUntil)
            {
                _armedKey = null;
                _listsDirty = true;
            }
            if (_listsDirty && visible) PaintLists();
        }

        /// <summary>모든 구역을 저장소 스냅샷으로 다시 그린다.</summary>
        void PaintLists()
        {
            _listsDirty = false;
            foreach (var section in _lists) PaintList(section, RowsOf(section.Kind));
        }

        /// <summary>종류의 행(저장소 스냅샷 — 자비스가 동시에 바꿔도 안전). 저장소가 없으면 빈 목록.</summary>
        List<JarvisListRow> RowsOf(JarvisListKind kind)
        {
            switch (kind)
            {
                case JarvisListKind.Timer: return JarvisListModel.TimerRows(_timerStore?.Entries);
                case JarvisListKind.Todo: return JarvisListModel.TodoRows(_notesStore?.Todos);
                case JarvisListKind.Note: return JarvisListModel.NoteRows(_notesStore?.Notes);
                default: return JarvisListModel.RoutineRows(_routineStore?.All);
            }
        }

        /// <summary>
        /// 구역 상자 — 카드 아래에 [상자(높이를 맞춘다) ▸ Viewport(가림·휠 받는 투명 판) ▸ Content(세로 레이아웃)] + 스크롤바(설정 페이지 스크롤바 복제, 없으면 슬림)를 만든다.
        /// 행 템플릿이 없으면 null.
        /// </summary>
        ListSection BuildListBox(JarvisListKind kind)
        {
            if (_card == null || _rowTemplate == null) return null;
            var box = NewRect("List_" + kind, _card);
            box.sizeDelta = new Vector2(_rowTemplate.sizeDelta.x, ListRowHeight);
            var scroll = box.gameObject.AddComponent<ScrollRect>();

            var viewport = NewRect("Viewport", box);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = new Vector2(-(ListScrollbarWidth + 4f), 0f);   // 스크롤바 자리
            viewport.gameObject.AddComponent<RectMask2D>();
            var viewportImg = viewport.gameObject.AddComponent<Image>();
            viewportImg.color = Color.clear;   // 투명 휠 판 — 행 라벨은 클릭을 받지 않아 이 판이 없으면 휠이 상자 밖으로 샌다
            viewportImg.raycastTarget = true;

            var content = NewRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;
            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.childControlWidth = true; vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
            vlg.spacing = 0f;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scrollbar = CloneListScrollbar(box) ?? BuildSlimScrollbar(box);
            viewport.offsetMax = new Vector2(-(((RectTransform)scrollbar.transform).sizeDelta.x + 4f), 0f);   // 스크롤바 폭만큼 비운다

            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28f;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            scroll.enabled = false;   // 넘칠 때만 켠다(PaintList) — 꺼져 있으면 휠이 바깥 페이지로 간다

            return new ListSection { Kind = kind, Box = box, Scroll = scroll, Content = content };
        }

        /// <summary>
        /// 구역 하나를 다시 그린다 — 옛 행을 걷고, 행마다 템플릿을 복제해 라벨·삭제 버튼을 채운다(비면 빈 상태 문구 한 줄). 상자 높이는 보이는 행 수
        /// (최대 ListMaxVisibleRows)에 맞추고, 넘칠 때만 스크롤을 켠다.
        /// </summary>
        void PaintList(ListSection section, List<JarvisListRow> rows)
        {
            if (section == null || section.Content == null) return;
            for (int i = section.Content.childCount - 1; i >= 0; i--) Kill(section.Content.GetChild(i));

            if (rows.Count == 0)
            {
                var empty = ListRow(section, JarvisListModel.EmptyText(section.Kind));
                Kill(empty.Find(JarvisTabNames.Button));
                var tmp = LabelOf(empty);
                if (tmp != null) tmp.color = UiTheme.TextSecondary;
            }
            else
            {
                foreach (var r in rows) AddListRow(section, r);
            }

            int shown = Mathf.Clamp(rows.Count, 1, ListMaxVisibleRows);
            section.Box.sizeDelta = new Vector2(section.Box.sizeDelta.x, shown * ListRowHeight);
            bool overflow = rows.Count > ListMaxVisibleRows;
            section.Scroll.enabled = overflow;
            if (section.Scroll.verticalScrollbar != null) section.Scroll.verticalScrollbar.gameObject.SetActive(overflow);
            if (!overflow) section.Content.anchoredPosition = Vector2.zero;   // 줄어든 목록이 위로 밀린 채 남지 않게
            LayoutRebuilder.MarkLayoutForRebuild(section.Content);
            if (_card is RectTransform cardRt) LayoutRebuilder.MarkLayoutForRebuild(cardRt);
        }

        /// <summary>목록 행 하나 — 라벨(한 줄, 넘치면 말줄임) + 삭제 버튼(두 번 눌러야 지운다).</summary>
        void AddListRow(ListSection section, JarvisListRow row)
        {
            var rt = ListRow(section, row.Text);
            var label = LabelOf(rt);
            if (label != null) Widgets.UiTextRole.Mark(label.gameObject, Widgets.UiTextRole.Kind.UserData);   // 예약·메모 내용 = 사용자 데이터(글 쏟기가 건너뛴다)
            var btn = rt.Find(JarvisTabNames.Button)?.GetComponent<Button>();
            if (btn == null) return;
            string key = section.Kind + ":" + row.Id;
            bool armed = _armedKey == key && Time.unscaledTime <= _armedUntil;
            var btnLabel = btn.GetComponentInChildren<TMP_Text>(true);
            if (btnLabel != null)
            {
                btnLabel.text = armed ? Loc.T("정말 삭제") : Loc.T("삭제");
                btnLabel.color = armed ? UiTheme.Warning : UiTheme.TextPrimary;
            }
            var kind = section.Kind;
            var id = row.Id;
            btn.onClick.AddListener(() => OnDeletePressed(kind, id));
        }

        /// <summary>템플릿 행을 상자 안에 복제하고 라벨을 채운다(한 줄·말줄임, 행 높이 고정).</summary>
        RectTransform ListRow(ListSection section, string text)
        {
            var go = Instantiate(_rowTemplate.gameObject, section.Content);
            go.name = "Row";
            go.SetActive(true);
            var rt = (RectTransform)go.transform;
            // 이미 있으면 그것을 — 'GetComponent() ?? AddComponent()'는 Unity의 파괴된 오브젝트 판정을 건너뛴다(C3 검토 후속 M11과 같은 규칙)
            if (!go.TryGetComponent(out LayoutElement le)) le = go.AddComponent<LayoutElement>();
            le.minHeight = ListRowHeight;
            le.preferredHeight = ListRowHeight;
            var tmp = LabelOf(rt);
            if (tmp != null)
            {
                tmp.text = text;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.overflowMode = TextOverflowModes.Ellipsis;
                tmp.richText = false;   // 메모 제목의 <b> 같은 글자가 서식으로 바뀌지 않게
            }
            return rt;
        }

        /// <summary>삭제 버튼 — 처음 누르면 "정말 삭제"로 바꾸고(3초), 그 안에 다시 누르면 저장소에서 지운다. 이미 없는 항목이면(자비스가 먼저 지움) 다시 그리기만.</summary>
        void OnDeletePressed(JarvisListKind kind, string id)
        {
            string key = kind + ":" + id;
            if (_armedKey == key && Time.unscaledTime <= _armedUntil)
            {
                _armedKey = null;
                bool removed = JarvisListModel.Delete(kind, id, _timerStore, _notesStore, _routineStore);
                if (!removed) Debug.Log("[JarvisTab] 지우려던 항목이 이미 없음(" + kind + ") — 목록만 다시 그림");
            }
            else
            {
                _armedKey = key;
                _armedUntil = Time.unscaledTime + DeleteConfirmSec;
            }
            PaintLists();
        }

        /// <summary>
        /// 구역 스크롤바 — 설정창 페이지의 세로 스크롤바(같은 탭 ScrollRect의 verticalScrollbar)를 복제해 같은 외관으로 상자 오른쪽에 붙인다.
        /// 페이지 스크롤바를 찾지 못하면 null(호출자가 가이드 뷰어식 슬림 스크롤바로 대신한다).
        /// </summary>
        Scrollbar CloneListScrollbar(RectTransform box)
        {
            var page = _card != null ? _card.GetComponentInParent<ScrollRect>(true) : null;
            var src = page != null ? page.verticalScrollbar : null;
            if (src == null) return null;
            var go = Instantiate(src.gameObject, box);
            go.name = "Scrollbar";
            go.SetActive(true);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(src.GetComponent<RectTransform>().sizeDelta.x, 0f);
            var bar = go.GetComponent<Scrollbar>();
            bar.onValueChanged.RemoveAllListeners();   // 복제 원본(페이지)의 런타임 리스너는 딸려 오지 않지만 혹시 모를 연결을 끊는다 — 새 ScrollRect가 다시 단다
            bar.direction = Scrollbar.Direction.BottomToTop;
            return bar;
        }

        /// <summary>페이지 스크롤바가 없을 때의 대체 — 가이드 뷰어와 같은 슬림 스크롤바(6px, 오른쪽).</summary>
        static Scrollbar BuildSlimScrollbar(RectTransform box)
        {
            var bar = NewRect("Scrollbar", box);
            bar.anchorMin = new Vector2(1f, 0f);
            bar.anchorMax = Vector2.one;
            bar.pivot = new Vector2(1f, 0.5f);
            bar.offsetMin = new Vector2(-ListScrollbarWidth, 0f);
            bar.offsetMax = Vector2.zero;
            var barBg = bar.gameObject.AddComponent<Image>();
            barBg.sprite = OpenMascotAI.GUI.Widgets.UiSprites.RoundedControl;
            barBg.type = Image.Type.Sliced;
            barBg.color = new Color(1f, 1f, 1f, 0.06f);
            var handle = NewRect("Handle", bar);
            handle.anchorMin = Vector2.zero;
            handle.anchorMax = Vector2.one;
            handle.offsetMin = Vector2.zero;
            handle.offsetMax = Vector2.zero;
            var handleImg = handle.gameObject.AddComponent<Image>();
            handleImg.sprite = OpenMascotAI.GUI.Widgets.UiSprites.RoundedControl;
            handleImg.type = Image.Type.Sliced;
            handleImg.color = new Color(1f, 1f, 1f, 0.25f);
            var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handleImg;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            return scrollbar;
        }

        /// <summary>RectTransform 하나 달린 빈 오브젝트를 parent 아래에 만든다.</summary>
        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }
    }
}
