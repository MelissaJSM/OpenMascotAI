// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/UiTextRole.cs
// 기본 화면 글 검사에서 뺄 글의 표지(스펙 2026-10-16 character-app-ui §10-1) — 사용자 데이터(캐릭터·장치·모니터 이름, 대화 내용·제목, 예약·메모)·
// '▸ 자세히' 안(원문·코드·경로)·풍선 도움말(사람이 검토). 표지가 달린 오브젝트와 그 아래 글은 글 쏟기(-uitextdump, GUI/Localize/UiTextDump)가 모으지 않는다.
// 화면 동작은 바꾸지 않는다 — 표지일 뿐이다. 다는 곳: 표지가 필요한 글을 만들거나 찾는 코드(Mark).
// EN: Marker for text the simple-view text check skips (user data, Details fold, hover tips); it changes nothing on screen.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>글 검사에서 뺄 글의 표지 — 사용자 데이터·자세히·풍선 도움말.</summary>
    public sealed class UiTextRole : MonoBehaviour
    {
        /// <summary>뺄 까닭.</summary>
        public enum Kind
        {
            /// <summary>사용자 데이터 — 캐릭터·장치·모니터 이름, 대화 내용·제목, 예약·메모 내용.</summary>
            UserData,
            /// <summary>'▸ 자세히' 안 — 원문·코드·경로.</summary>
            Detail,
            /// <summary>풍선 도움말 — 사람이 검토한다.</summary>
            Tip,
        }

        /// <summary>표지의 까닭.</summary>
        public Kind Role { get; private set; }

        /// <summary>go에 표지를 단다(이미 있으면 까닭만 바꾼다). go가 없으면 null.</summary>
        public static UiTextRole Mark(GameObject go, Kind role)
        {
            if (go == null) return null;
            var mark = go.GetComponent<UiTextRole>();
            if (mark == null) mark = go.AddComponent<UiTextRole>();
            mark.Role = role;
            return mark;
        }

        /// <summary>t부터 stopAt(포함)까지 올라가며 표지가 있는지 — 글 쏟기가 글마다 묻는다. stopAt 밖으로는 올라가지 않는다(null이면 맨 위까지).</summary>
        public static bool IsMarked(Transform t, Transform stopAt)
        {
            for (var cur = t; cur != null; cur = cur.parent)
            {
                if (cur.GetComponent<UiTextRole>() != null) return true;
                if (cur == stopAt) break;
            }
            return false;
        }
    }
}
