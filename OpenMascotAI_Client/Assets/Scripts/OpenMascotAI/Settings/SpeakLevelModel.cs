namespace OpenMascotAI.Settings
{
    /// <summary>리얼톡 발화 적극성(스펙 2026-09-08 speak-level §4). 저장값은 드롭다운 인덱스(0 조용히·1 보통·2 적극적),
    /// 서버에는 문자열(quiet|normal|active)로 보낸다. 범위 밖은 보통.</summary>
    public static class SpeakLevelModel
    {
        public const int Quiet = 0;
        public const int Normal = 1;
        public const int Active = 2;
        public const int Default = Normal;

        public static int Clamp(int v) => v < Quiet || v > Active ? Default : v;

        public static string ToWire(int v)
        {
            switch (Clamp(v))
            {
                case Quiet: return "quiet";
                case Active: return "active";
                default: return "normal";
            }
        }
    }
}
