using System;

namespace OpenMascotAI.Windows
{
    /// <summary>
    /// 캡처 시점의 활성 창 정보 — observe 패킷의 process·title 필드(스펙 2026-09-02 §4-2).
    /// 둘 다 빈 문자열이면 서버는 '메타 없음'으로 보고 예산·dHash만 적용한다.
    /// </summary>
    [Serializable]
    public struct ScreenMeta
    {
        public string process;
        public string title;

        public ScreenMeta(string process, string title)
        {
            this.process = process ?? "";
            this.title = title ?? "";
        }

        public static ScreenMeta Empty => new ScreenMeta("", "");
        public bool IsEmpty => string.IsNullOrEmpty(process) && string.IsNullOrEmpty(title);
    }
}
