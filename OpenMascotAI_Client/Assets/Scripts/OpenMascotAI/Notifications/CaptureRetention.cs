// ──────────────────────────────────────────────────────────────────────────────
// Notifications/CaptureRetention.cs
// 카톡 팝업 캡처 파일(persistentDataPath/Captures/Kakao_*.png)의 순수 규칙 — 보낼 수 없으면 인코딩 전에 버린다는 판정,
// 파일 이름 형식, 기동 때 1시간 넘은 캡처를 치우는 선택. Windows/Watchers/NotificationManager가 쓴다. EditMode 테스트 대상.
// EN: Pure rules for KakaoTalk popup capture files — drop before encoding when the notification cannot be sent, the
//     file-name format, and picking captures older than an hour for startup cleanup. Used by NotificationManager.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Globalization;

namespace OpenMascotAI.Notifications
{
    /// <summary>
    /// 카톡 캡처 잔류 방지(스펙 2026-09-29 D24/F1). 전에는 PNG를 먼저 저장하고 전송을 요청했는데, 서버가 바쁘거나 끊겨 있으면
    /// 전송이 그대로 버려져 파일만 쌓였다. 이제 보낼 수 없으면 찍은 픽셀을 인코딩하기 전에 버리고, 기동 때 남은 옛 캡처를 치운다.
    /// </summary>
    public static class CaptureRetention
    {
        /// <summary>기동 정리에서 지우는 나이 — 이보다 오래된 캡처는 보낼 기회가 지난 잔재다.</summary>
        public static readonly TimeSpan MaxAge = TimeSpan.FromHours(1);
        /// <summary>캡처 파일 이름 접두어 — 이 이름으로 시작하는 PNG만 정리 대상이다.</summary>
        public const string FilePrefix = "Kakao_";
        /// <summary>캡처 파일 확장자.</summary>
        public const string FileExtension = ".png";

        /// <summary>
        /// 캡처를 PNG로 만들지 — 서버 클라이언트가 있고 알림 경로(NotificationRouting.Decide)가 버림이 아닐 때만. 바로 보내거나, 바쁠 때(잠금·방해 금지 포함)
        /// 놓친 알림으로 모을 때(마지막 한 장만 남긴다 — MissedNotificationQueue) 인코딩한다. 버려질 캡처는 인코딩·저장하지 않는다(D24: 파일만 쌓였다).
        /// </summary>
        public static bool ShouldEncode(bool hasServer, NotificationRoute route) => hasServer && route != NotificationRoute.Drop;

        /// <summary>캡처 파일 이름 — "Kakao_yyyyMMdd_HHmmss_fff.png"(같은 초에 여러 장이어도 겹치지 않게 밀리초까지).</summary>
        public static string FileNameFor(DateTime now)
            => FilePrefix + now.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture) + FileExtension;

        /// <summary>우리가 만든 캡처 파일 이름인가(접두어·확장자, 대소문자 무시). 폴더 안의 다른 파일은 건드리지 않는다.</summary>
        public static bool IsCaptureFile(string fileName)
            => !string.IsNullOrEmpty(fileName)
               && fileName.StartsWith(FilePrefix, StringComparison.OrdinalIgnoreCase)
               && fileName.EndsWith(FileExtension, StringComparison.OrdinalIgnoreCase);

        /// <summary>마지막 기록 시각(UTC)이 지금보다 MaxAge 넘게 지났는가. 미래 시각(시계 되감김)은 오래된 것으로 치지 않는다.</summary>
        public static bool IsStale(DateTime lastWriteUtc, DateTime nowUtc) => nowUtc - lastWriteUtc > MaxAge;

        /// <summary>(경로, 마지막 기록 시각 UTC) 목록에서 지울 캡처 경로만 고른다 — 우리 캡처 이름이고 오래된 것.</summary>
        public static List<string> SelectStale(IEnumerable<(string path, DateTime lastWriteUtc)> files, DateTime nowUtc)
        {
            var result = new List<string>();
            if (files == null) return result;
            foreach (var (path, lastWriteUtc) in files)
            {
                if (!IsCaptureFile(FileNameOf(path))) continue;
                if (IsStale(lastWriteUtc, nowUtc)) result.Add(path);
            }
            return result;
        }

        /// <summary>경로의 파일 이름 부분('\'·'/' 둘 다 구분자로 본다 — System.IO 없이).</summary>
        static string FileNameOf(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            int cut = Math.Max(path.LastIndexOf('\\'), path.LastIndexOf('/'));
            return cut < 0 ? path : path.Substring(cut + 1);
        }
    }
}
