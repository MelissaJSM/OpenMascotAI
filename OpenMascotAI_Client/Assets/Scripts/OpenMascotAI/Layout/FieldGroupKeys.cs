// ──────────────────────────────────────────────────────────────────────────────
// Layout/FieldGroupKeys.cs
// 설정 입력칸 묶음(비밀번호 3칸·서버 설정 칸)의 키 판정 — Tab은 묶음 안에서 다음 칸으로(마지막 칸에서는 멈춤),
// Enter는 묶음의 어느 칸에서든 제출(마지막 칸 포함). GUI/InputHandler가 InputEnum 인덱스로 부른다.
// EN: Key rules for grouped settings input fields — Tab moves to the next field but stops at the last one,
//     Enter submits from any field of the group including the last. Called by GUI/InputHandler.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 입력칸 묶음의 Tab·Enter 판정. 인덱스는 InputHandler.Inputs(UISettingEnums.InputEnum) 순번이고,
    /// 묶음은 [first, last] 두 끝 인덱스로 준다(둘 다 묶음에 속한다).
    ///
    /// Tab과 Enter는 범위가 다르다 — Tab은 마지막 칸에서 다음 칸(묶음 밖)으로 넘어가면 안 되지만,
    /// Enter는 마지막 칸("새 비밀번호 확인")에서 가장 자주 누른다. 예전에는 두 판정이 같은 "끝 제외" 범위를 써서
    /// 마지막 칸의 Enter가 아무 일도 하지 않았다(D35).
    /// </summary>
    public static class FieldGroupKeys
    {
        /// <summary>Tab으로 다음 칸에 넘어가는가 — first 이상 last 미만(마지막 칸에서는 넘어가지 않는다).</summary>
        public static bool TabMovesNext(int index, int first, int last) => index >= first && index < last;

        /// <summary>Enter가 묶음을 제출하는가 — first 이상 last 이하(마지막 칸 포함).</summary>
        public static bool EnterSubmits(int index, int first, int last) => index >= first && index <= last;
    }
}
