using OpenMascotAI.Localization;

namespace OpenMascotAI.Jarvis
{
    /// <summary>
    /// 확인 패널 본문 정리 — UI(JarvisConfirmPanel)가 아니라 여기 있어야 EditMode 테스트가 붙는다.
    /// 스크롤 박스가 전문을 보여주므로 자르지 않는 게 원칙이고, 상한(2만 자)은 TMP가 한 텍스트에
    /// 수십만 자를 받으면 메시가 터지는 것을 막는 최후의 안전판이다.
    /// </summary>
    public static class JarvisConfirmText
    {
        /// <summary>TMP 한 덩어리에 넣을 수 있는 현실적인 상한 — 이보다 긴 스크립트는 뒤를 자르고 알린다.</summary>
        public const int MaxDetailChars = 20000;
        public static string EllipsisMark => Loc.T("…(이하 생략)");

        public static string ClampDetail(string detail)
        {
            if (string.IsNullOrEmpty(detail) || detail.Length <= MaxDetailChars) return detail;
            return detail.Substring(0, MaxDetailChars) + EllipsisMark;
        }
    }
}
