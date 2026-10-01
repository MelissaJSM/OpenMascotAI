// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/CallNameHintLine.cs
// 음성 탭 "호출 활성화" 토글 아래 안내 줄(C11) — "켜면 '{이름}'가 들어간 말에만 반응해요"(조사는 받침 따라 이/가). 문구는 Layout/CallNameHint(순수).
// 토글 행은 씬의 Toggle 프리팹 인스턴스라 베이커가 없다 — UiRuntimeBootstrap.Voice가 행 바로 아래에 이 줄을 런타임으로 만든다.
// 호출명(voice.callName)은 서버에 붙을 때마다 서버 캐릭터 이름으로 바뀌므로 탭이 보일 때와 이름이 바뀔 때 다시 쓴다.
// EN: The hint line under the Voice tab's "call activation" toggle (C11). Built at runtime below the scene toggle row
//     (no baker owns that row); re-renders when the tab becomes visible or the call name changes.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Layout;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using S = OpenMascotAI.Settings.SettingsService;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>호출 활성화 안내 줄 — 보이는 동안 호출명을 따라 문구를 맞춘다(탭이 꺼져 있으면 Update가 돌지 않는다).</summary>
    public sealed class CallNameHintLine : MonoBehaviour
    {
        /// <summary>안내 줄 오브젝트 이름(런타임 생성, 멱등 판정에 쓴다).</summary>
        public const string ObjectName = "CallNameHint";
        /// <summary>줄 높이(px) — 카드의 세로 레이아웃(자식 높이 제어 안 함)이 이 높이로 쌓는다.</summary>
        const float LineHeight = 26f;
        /// <summary>왼쪽 여백 — 토글 행 라벨과 같은 시작점(행 라벨 x=16).</summary>
        const float LeftInset = 16f;

        TMP_Text _text;
        string _shownName;   // 마지막으로 문구에 쓴 호출명 — 같으면 다시 쓰지 않는다

        /// <summary>
        /// 토글 행(callNowRow) 바로 아래에 안내 줄을 만든다(이미 있으면 그것을 돌려준다). 행의 부모는 세로 레이아웃 카드라 형제로 넣으면
        /// 카드 높이가 따라 늘어난다. 글꼴은 행 라벨에서 빌리고(런타임 TMP 기본 폰트에는 한글이 없다) 클릭은 막지 않는다(raycastTarget 끔).
        /// 행·부모가 없으면 null.
        /// </summary>
        public static CallNameHintLine Attach(Transform callNowRow)
        {
            if (callNowRow == null || callNowRow.parent == null) return null;
            var card = callNowRow.parent;
            var existing = card.Find(ObjectName);
            if (existing != null) return existing.GetComponent<CallNameHintLine>();

            var label = callNowRow.GetComponentInChildren<TMP_Text>(true);
            var go = new GameObject(ObjectName, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(card, false);
            rt.SetSiblingIndex(callNowRow.GetSiblingIndex() + 1);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(((RectTransform)callNowRow).sizeDelta.x, LineHeight);
            var le = go.AddComponent<LayoutElement>();
            le.minHeight = LineHeight;
            le.preferredHeight = LineHeight;

            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (label != null) { tmp.font = label.font; tmp.fontSharedMaterial = label.fontSharedMaterial; }
            tmp.fontSize = UiTheme.FontSmall;
            tmp.color = UiTheme.TextSecondary;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.margin = new Vector4(LeftInset, 0f, LeftInset, 0f);
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;

            var line = go.AddComponent<CallNameHintLine>();
            line._text = tmp;
            line.Refresh(true);
            return line;
        }

        /// <summary>탭이 보일 때 — 그 사이 서버에 붙어 호출명이 바뀌었을 수 있다.</summary>
        void OnEnable() => Refresh(true);

        /// <summary>보이는 동안 호출명이 바뀌면(서버 재접속) 문구를 다시 쓴다 — 문자열 비교 한 번.</summary>
        void Update() => Refresh(false);

        /// <summary>현재 호출명으로 문구를 쓴다. force가 아니면 이름이 그대로일 때 건너뛴다.</summary>
        void Refresh(bool force)
        {
            if (_text == null) return;
            var name = S.Current != null ? S.Current.voice.callName ?? "" : "";
            if (!force && name == _shownName) return;
            _shownName = name;
            _text.text = CallNameHint.Text(name);
        }
    }
}
