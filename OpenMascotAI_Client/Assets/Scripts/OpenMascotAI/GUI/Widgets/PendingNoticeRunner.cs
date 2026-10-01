// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/PendingNoticeRunner.cs
// "한 번만" 띄우는 안내 말풍선(Layout/NoticeQueue)을 메인 씬에서 비우는 러너 — 부팅 중·잠금·발화 중이면 생략돼 조금 뒤 다시 시도한다.
// UiRuntimeBootstrap.Core(InstallPendingNotices)가 호스트에 붙이고, 앱 폴더 쓰기 불가(A8 #17)·서버/클라 버전 불일치(A8 #14) 안내가 Queue에 넣는다.
// EN: Main-scene runner that drains the one-time notice queue into character announcements, retrying while the mascot is
//     booting, locked or speaking. Fed with the read-only app folder notice and the version mismatch notice.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Layout;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>
    /// 한 번만 띄우는 안내의 러너. 대기열은 정적이라 씬 재로드(소프트 재시작)를 넘어 살고, 같은 문구는 실행 동안 한 번만 띄운다.
    /// 띄우기는 ActionManager.AnnounceText(사람 이름 없는 시스템 안내 경로) — 생략되면(false) NoticeQueue가 간격을 두고 다시 시도한다.
    /// </summary>
    public sealed class PendingNoticeRunner : MonoBehaviour
    {
        /// <summary>프로세스 전역 대기열 — 넣는 쪽은 Enqueue만 부른다(메인 스레드).</summary>
        public static readonly NoticeQueue Queue = new NoticeQueue();

        /// <summary>안내를 띄워 둘 시간(초) — 문장이 길어 기본 안내(3초)보다 길게 둔다.</summary>
        const float ShowSeconds = 6f;

        /// <summary>대기 중인 안내가 있고 부팅이 끝났으면 맨 앞 하나를 띄워 본다(간격은 NoticeQueue.RetrySec).</summary>
        void Update()
        {
            if (!Queue.HasPending || RuntimeState.IsStartMode) return;
            var am = GameManager.Instance != null ? GameManager.Instance.ActionManager : null;
            if (am == null) return;
            Queue.TryShowNext(Time.unscaledTime, text => am.AnnounceText(text, ShowSeconds));
        }
    }
}
