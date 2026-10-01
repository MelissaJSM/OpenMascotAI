// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/MascotCorner.cs
// `mascot move_to`의 위치 값("왼쪽 아래"·"bottom-left"·"가운데" 등)을 화면 기준 앵커(0~1)로 푸는 순수 파서.
// JarvisHost.MascotCommand(move_to)가 이 앵커로 캐릭터를 현재 모니터 작업 영역의 모서리·가운데로 옮긴다.
// EN: Pure parser mapping a mascot move_to value (Korean/English corner/center phrasings) to a screen anchor (0..1).
//     Used by JarvisHost's move_to handler to place the character at a corner/center of the current display.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Jarvis
{
    /// <summary>`move_to` 값 → 화면 앵커(x·y, 0~1; x: 왼쪽 0·오른쪽 1, y: 아래 0·위 1). 한국어·영어 표현을 모두 받는다.</summary>
    public static class MascotCorner
    {
        /// <summary>모서리를 화면 끝에 딱 붙이지 않고 안쪽으로 들이는 여백 비율 — 캐릭터가 화면 밖으로 잘리지 않게.</summary>
        public const float Margin = 0.2f;

        /// <summary>
        /// 값을 화면 앵커로 푼다. 가로(왼/오른/가운데)·세로(위/아래/가운데)를 각각 찾아 조합한다 —
        /// "왼쪽 아래"·"bottom-left"·"좌하단"·"우상단"·"가운데" 등. 아무 방향도 못 찾으면 false(호출부가 미지원으로 답한다).
        /// </summary>
        public static bool TryParse(string value, out float ax, out float ay)
        {
            ax = 0.5f; ay = 0.5f;
            var v = (value ?? "").Trim().ToLowerInvariant();
            if (v.Length == 0) return false;
            // 하이픈·밑줄·공백을 없애 "bottom-left"·"bottom left"·"좌하단"을 같게 본다.
            v = v.Replace("-", "").Replace("_", "").Replace(" ", "");

            bool center = Has(v, "center") || Has(v, "centre") || Has(v, "middle") || Has(v, "가운데") || Has(v, "중앙") || Has(v, "센터") || Has(v, "복판");   // loc-ignore 입력 값 매칭
            bool left = Has(v, "left") || Has(v, "왼") || Has(v, "좌");   // loc-ignore 입력 값 매칭
            bool right = Has(v, "right") || Has(v, "오른") || Has(v, "우");   // loc-ignore 입력 값 매칭
            bool top = Has(v, "top") || Has(v, "up") || Has(v, "위") || Has(v, "상");   // loc-ignore 입력 값 매칭
            bool bottom = Has(v, "bottom") || Has(v, "down") || Has(v, "아래") || Has(v, "밑") || Has(v, "하");   // loc-ignore 입력 값 매칭

            if (!left && !right && !top && !bottom)
                return center;   // 방향이 없고 '가운데'면 가운데, 그 밖(모르는 값)이면 false

            // 왼·오른이 함께 잡히면(모순) 가운데로, 위·아래도 마찬가지 — 사용자가 뜻을 분명히 말할 때만 모서리로 간다.
            float hx = (left && !right) ? 0f : (right && !left) ? 1f : 0.5f;
            float vy = (bottom && !top) ? 0f : (top && !bottom) ? 1f : 0.5f;
            ax = Anchor(hx);
            ay = Anchor(vy);
            return true;
        }

        /// <summary>0·1(모서리)은 여백만큼 안으로, 0.5(가운데)는 그대로.</summary>
        static float Anchor(float side) => side == 0.5f ? 0.5f : (side == 0f ? Margin : 1f - Margin);

        /// <summary>부분 문자열 포함(이미 소문자·공백 제거된 값에 대해).</summary>
        static bool Has(string v, string token) => v.IndexOf(token, System.StringComparison.Ordinal) >= 0;
    }
}
