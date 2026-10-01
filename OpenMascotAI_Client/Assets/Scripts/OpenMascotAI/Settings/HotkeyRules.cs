// ──────────────────────────────────────────────────────────────────────────────
// Settings/HotkeyRules.cs
// 전역 핫키(보고서 F8/C9)의 순수 규칙 — 동작 목록(화면 캡처·영역 캡처·마이크·말 멈추기·입력창 열기), 조합 값(HotkeyCombo: 수식키 + 가상 키),
// 설정창 키 입력받기의 눌림 해석(Esc 취소·Backspace/Delete 비움·수식키만이면 기다림·타이핑 키는 수식키 둘 이상이나 Win 필요·예약 조합 거절)과
// 키 상태 훑기(GetAsyncKeyState 최상위 비트 = 눌려 있음, 최하위 비트 = 그 사이 눌림 — Pause는 눌림·뗌이 한꺼번에 와 최하위 비트로만 잡힌다),
// 표시 문구(키보드 표기 그대로 "Ctrl+Shift+S"), 동작 사이 충돌, 등록 실패 코드의 사람 말, 핫키 스레드→메인 스레드 눌림 버퍼.
// 스키마(HotkeySettings)는 AppSettings.cs, 등록은 Capture/GlobalHotkey, 키 입력받는 행은 GUI/SettingsUi/HotkeyRowsController. EditMode 테스트 대상.
// EN: Pure rules for the global hotkeys — the action list, the combo value (modifiers + virtual key), how a key press is read while a
//     settings row is capturing (Esc cancels, Backspace/Delete clears, modifier-only waits, typing keys need two modifiers or Win,
//     reserved chords are refused; key states are scanned with both GetAsyncKeyState bits so the instant Pause press is caught),
//     display text, cross-action conflicts, plain-language registration errors and the thread-safe press buffer between the
//     hotkey thread and the main thread.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Text;
using System.Threading;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Settings
{
    /// <summary>전역 핫키로 부르는 동작 — 값은 설정 화면의 행 순서이자 RegisterHotKey id - 1이다(바꾸지 않는다).</summary>
    public enum HotkeyAction
    {
        /// <summary>화면 전체 캡처(예전 Shift+Pause).</summary>
        ScreenCapture = 0,
        /// <summary>드래그로 고르는 영역 캡처(예전 Pause).</summary>
        RegionCapture = 1,
        /// <summary>마이크 켜기·끄기(트레이 '마이크'와 같은 경로).</summary>
        MicToggle = 2,
        /// <summary>말하는 중인 답 멈추기(말풍선 ✕와 같은 경로).</summary>
        StopSpeaking = 3,
        /// <summary>입력창 열기 — 창을 앞으로 가져와 채팅 입력창에 포커스.</summary>
        OpenInput = 4,
    }

    /// <summary>핫키 조합 하나 — 수식키 비트(HotkeyRules.ModAlt·ModCtrl·ModShift·ModWin, RegisterHotKey의 MOD_* 값)와 Windows 가상 키 코드.
    /// key가 0이면 비어 있다(그 동작의 핫키 끔). JsonUtility 직렬화 대상이라 public 필드만 둔다.</summary>
    [Serializable]
    public struct HotkeyCombo : IEquatable<HotkeyCombo>
    {
        /// <summary>수식키 비트 묶음(Alt 1 · Ctrl 2 · Shift 4 · Win 8).</summary>
        public int modifiers;
        /// <summary>Windows 가상 키 코드(VK_*). 0 = 비어 있음.</summary>
        public int key;

        /// <summary>필드를 그대로 채운다(검사는 HotkeyRules.Sanitize가 한다).</summary>
        public HotkeyCombo(int modifiers, int key)
        {
            this.modifiers = modifiers;
            this.key = key;
        }

        /// <summary>비어 있는가(핫키 끔).</summary>
        public bool IsEmpty => key == 0;

        /// <summary>수식키와 키가 모두 같은가.</summary>
        public bool Equals(HotkeyCombo other) => modifiers == other.modifiers && key == other.key;
        /// <summary>HotkeyCombo끼리만 같을 수 있다.</summary>
        public override bool Equals(object obj) => obj is HotkeyCombo other && Equals(other);
        /// <summary>수식키·키로 만든 해시.</summary>
        public override int GetHashCode() => (modifiers << 16) ^ key;
        /// <summary>값 비교.</summary>
        public static bool operator ==(HotkeyCombo a, HotkeyCombo b) => a.Equals(b);
        /// <summary>값 비교.</summary>
        public static bool operator !=(HotkeyCombo a, HotkeyCombo b) => !a.Equals(b);
        /// <summary>진단용 표시("Ctrl+Shift+S", 비면 "(none)").</summary>
        public override string ToString() => IsEmpty ? "(none)" : HotkeyRules.Format(this);
    }

    /// <summary>키 입력받기에서 눌린 키를 어떻게 다룰지.</summary>
    public enum HotkeyPressKind
    {
        /// <summary>아직 정할 수 없다(수식키만·IME 키·마우스) — 계속 기다린다.</summary>
        Ignore,
        /// <summary>Esc — 바꾸지 않고 끝낸다.</summary>
        Cancel,
        /// <summary>Backspace·Delete — 그 동작의 핫키를 비운다.</summary>
        Clear,
        /// <summary>쓸 수 있는 조합 — Combo로 정한다.</summary>
        Accept,
        /// <summary>쓸 수 없는 조합 — Reason을 알리고 계속 기다린다.</summary>
        Reject,
    }

    /// <summary>조합을 거절한 까닭.</summary>
    public enum HotkeyRejectReason
    {
        /// <summary>거절하지 않았다.</summary>
        None,
        /// <summary>평소 타이핑·앱 단축키와 겹친다 — 수식키가 더 필요하다.</summary>
        NeedsModifiers,
        /// <summary>윈도우가 쓰는 조합(F12·Win+L).</summary>
        Reserved,
    }

    /// <summary>키 입력 해석 결과 — 종류, 정해진 조합(Accept·Reject), 거절 까닭(Reject).</summary>
    public readonly struct HotkeyPress
    {
        /// <summary>어떻게 다룰지.</summary>
        public readonly HotkeyPressKind Kind;
        /// <summary>눌린 조합(Accept·Reject에서 뜻이 있다).</summary>
        public readonly HotkeyCombo Combo;
        /// <summary>거절 까닭(Reject일 때만).</summary>
        public readonly HotkeyRejectReason Reason;

        /// <summary>필드를 그대로 채운다.</summary>
        public HotkeyPress(HotkeyPressKind kind, HotkeyCombo combo, HotkeyRejectReason reason)
        {
            Kind = kind;
            Combo = combo;
            Reason = reason;
        }
    }

    /// <summary>등록 결과 한 줄(동작별) — 핫키 스레드가 RegisterHotKey 결과로 채우고, 설정 행 문구·상태등·안내 말풍선이 읽는다.</summary>
    public readonly struct HotkeyRegistration
    {
        /// <summary>동작.</summary>
        public readonly HotkeyAction Action;
        /// <summary>등록하려던 조합(비어 있으면 등록하지 않았다).</summary>
        public readonly HotkeyCombo Combo;
        /// <summary>등록됐는가.</summary>
        public readonly bool Ok;
        /// <summary>실패 코드(GetLastWin32Error, 실패일 때만).</summary>
        public readonly int Error;

        /// <summary>필드를 그대로 채운다.</summary>
        public HotkeyRegistration(HotkeyAction action, HotkeyCombo combo, bool ok, int error)
        {
            Action = action;
            Combo = combo;
            Ok = ok;
            Error = error;
        }

        /// <summary>조합이 있는데 등록하지 못했다.</summary>
        public bool Failed => !Combo.IsEmpty && !Ok;
    }

    /// <summary>전역 핫키 규칙(순수). 상수는 Windows 값 그대로다(RegisterHotKey·GetAsyncKeyState에 그대로 넘긴다).</summary>
    public static class HotkeyRules
    {
        /// <summary>RegisterHotKey 수식키(MOD_ALT·MOD_CONTROL·MOD_SHIFT·MOD_WIN)와 저장 비트 마스크.</summary>
        public const int ModAlt = 0x1, ModCtrl = 0x2, ModShift = 0x4, ModWin = 0x8, ModMask = 0xF;
        /// <summary>MOD_NOREPEAT — 누르고 있어도 한 번만 알린다(등록할 때만 덧붙인다, 저장하지 않는다).</summary>
        public const int ModNoRepeat = 0x4000;

        /// <summary>자주 쓰는 가상 키 코드(VK_*).</summary>
        public const int VkBack = 0x08, VkTab = 0x09, VkEnter = 0x0D, VkShift = 0x10, VkControl = 0x11, VkMenu = 0x12, VkPause = 0x13,
                         VkCapital = 0x14, VkEscape = 0x1B, VkSpace = 0x20, VkDelete = 0x2E, VkLWin = 0x5B, VkRWin = 0x5C,
                         VkF1 = 0x70, VkF12 = 0x7B, VkF13 = 0x7C, VkF24 = 0x87, VkNumLock = 0x90, VkScroll = 0x91;
        /// <summary>ERROR_HOTKEY_ALREADY_REGISTERED — 다른 프로그램(또는 윈도우)이 같은 조합을 먼저 등록했다.</summary>
        public const int ErrorAlreadyRegistered = 1409;

        /// <summary>모든 동작(설정 화면 순서).</summary>
        public static readonly HotkeyAction[] Actions =
        {
            HotkeyAction.ScreenCapture, HotkeyAction.RegionCapture, HotkeyAction.MicToggle, HotkeyAction.StopSpeaking, HotkeyAction.OpenInput,
        };

        // ── 키 분류 ───────────────────────────────────────────────────────────

        /// <summary>수식키 자체(Shift·Ctrl·Alt 좌우, Win 좌우) — 이것만 눌렸으면 다음 키를 기다린다.</summary>
        public static bool IsModifierKey(int vk)
            => vk == VkShift || vk == VkControl || vk == VkMenu || (vk >= 0xA0 && vk <= 0xA5) || vk == VkLWin || vk == VkRWin;

        /// <summary>
        /// 핫키로 쓰지 않는 키 — 마우스 버튼, 한/영·한자 같은 IME 키, CapsLock·NumLock(켜짐 상태가 바뀌는 키), 잠자기, VK_PROCESSKEY·VK_PACKET,
        /// 정의되지 않은 코드. 키 입력받기에서는 무시하고 기다린다.
        /// </summary>
        public static bool IsIgnoredKey(int vk)
            => vk <= 0x07 || vk == 0x0A || vk == 0x0B || vk == 0x0C || vk == VkCapital || (vk >= 0x15 && vk <= 0x1A) || (vk >= 0x1C && vk <= 0x1F)
               || vk == 0x5E || vk == 0x5F || vk == VkNumLock || vk == 0xE5 || vk == 0xE7 || vk >= 0xF6;

        /// <summary>혼자 써도 되는 키 — 평소 타이핑·앱 단축키에 쓰이지 않는다(Pause·ScrollLock·F13~F24).</summary>
        public static bool IsFreeKey(int vk) => vk == VkPause || vk == VkScroll || (vk >= VkF13 && vk <= VkF24);

        /// <summary>
        /// 전역으로 가로채도 되는 조합인가 — 혼자 써도 되는 키이거나, Win이 들어 있거나, Ctrl·Alt·Shift 중 두 개 이상.
        /// Ctrl+S·Alt+F·F5 같은 앱 단축키나 글자 하나를 등록하면 모든 프로그램에서 그 키가 먹통이 된다.
        /// </summary>
        public static bool IsSafe(HotkeyCombo c)
        {
            if (IsFreeKey(c.key)) return true;
            int m = c.modifiers & ModMask;
            if ((m & ModWin) != 0) return true;
            int n = ((m & ModCtrl) != 0 ? 1 : 0) + ((m & ModAlt) != 0 ? 1 : 0) + ((m & ModShift) != 0 ? 1 : 0);
            return n >= 2;
        }

        /// <summary>윈도우가 쓰는 조합 — F12(디버거 예약, 어떤 수식키와도), Win+L(잠금).</summary>
        public static bool IsReserved(HotkeyCombo c) => c.key == VkF12 || ((c.modifiers & ModMask) == ModWin && c.key == 'L');

        /// <summary>
        /// 저장값 정화 — 모르는 수식키 비트를 걷어 내고, 키가 없거나 범위 밖·수식키·무시 키·Esc/Backspace/Delete(키 입력받기 전용)·예약 조합·
        /// 가로채면 안 되는 조합이면 비운다(손으로 고친 settings.json이 타이핑을 막지 않게). 설정 화면이 만드는 값은 그대로 지나간다.
        /// </summary>
        public static HotkeyCombo Sanitize(HotkeyCombo c)
        {
            int key = c.key;
            if (key <= 0 || key > 0xFE) return default;
            if (IsModifierKey(key) || IsIgnoredKey(key) || key == VkEscape || key == VkBack || key == VkDelete) return default;
            var r = new HotkeyCombo(c.modifiers & ModMask, key);
            if (IsReserved(r) || !IsSafe(r)) return default;
            return r;
        }

        /// <summary>
        /// 키 입력받기 — 새로 눌린 키 vk와 그 순간의 수식키 상태를 해석한다. Esc = 취소, Backspace/Delete = 비우기(수식키와 무관),
        /// 수식키·무시 키 = 계속 기다림, 예약 조합 = 거절(Reserved), 가로채면 안 되는 조합 = 거절(NeedsModifiers), 나머지 = 받아들임.
        /// </summary>
        public static HotkeyPress Interpret(int vk, bool ctrl, bool alt, bool shift, bool win)
        {
            if (vk == VkEscape) return new HotkeyPress(HotkeyPressKind.Cancel, default, HotkeyRejectReason.None);
            if (vk == VkBack || vk == VkDelete) return new HotkeyPress(HotkeyPressKind.Clear, default, HotkeyRejectReason.None);
            if (vk <= 0 || vk > 0xFE || IsModifierKey(vk) || IsIgnoredKey(vk)) return new HotkeyPress(HotkeyPressKind.Ignore, default, HotkeyRejectReason.None);
            int mods = (ctrl ? ModCtrl : 0) | (alt ? ModAlt : 0) | (shift ? ModShift : 0) | (win ? ModWin : 0);
            var combo = new HotkeyCombo(mods, vk);
            if (IsReserved(combo)) return new HotkeyPress(HotkeyPressKind.Reject, combo, HotkeyRejectReason.Reserved);
            if (!IsSafe(combo)) return new HotkeyPress(HotkeyPressKind.Reject, combo, HotkeyRejectReason.NeedsModifiers);
            return new HotkeyPress(HotkeyPressKind.Accept, combo, HotkeyRejectReason.None);
        }

        /// <summary>RegisterHotKey에 넘길 수식키 — 저장 비트 + MOD_NOREPEAT(마이크 토글을 누르고 있어도 켜졌다 꺼졌다 하지 않게).</summary>
        public static int NativeModifiers(HotkeyCombo c) => (c.modifiers & ModMask) | ModNoRepeat;

        // ── 키 입력받기 훑기(설정 행이 GetAsyncKeyState로 읽는다) ─────────────────

        /// <summary>설정 행이 훑는 가상 키 범위 — 마우스 단추(0x01~0x07)는 뺀다.</summary>
        public const int ScanFirstVk = 0x08, ScanLastVk = 0xFE;
        /// <summary>GetAsyncKeyState 최상위 비트 — 지금 눌려 있다.</summary>
        public const int KeyStateHeld = 0x8000;
        /// <summary>
        /// GetAsyncKeyState 최하위 비트 — 직전 호출 뒤 눌린 적이 있다(읽으면 지워진다). Pause는 눌림·뗌이 한꺼번에 처리돼 최상위 비트로는
        /// 거의 보이지 않으므로 이 비트로 잡는다(K9 검토). 프레임 사이에 빨리 누르고 뗀 다른 키도 마찬가지다.
        /// </summary>
        public const int KeyStateTapped = 0x0001;

        /// <summary>지금 눌려 있는가(최상위 비트).</summary>
        public static bool IsHeld(short keyState) => (keyState & KeyStateHeld) != 0;

        /// <summary>새 눌림인가 — 직전 훑기 때 눌려 있지 않았고, 지금 눌려 있거나 그 사이 눌렸다(최하위 비트). 누르고 있던 키의 자동 반복·뗀 직후는 아니다.</summary>
        public static bool IsNewPress(short keyState, bool wasHeld) => !wasHeld && (keyState & (KeyStateHeld | KeyStateTapped)) != 0;

        /// <summary>
        /// 훑기 시작 — 범위의 모든 키를 한 번 읽어 지금 눌린 것을 held에 적고 최하위 비트를 비운다(입력받기 전에 누른 키가 새 눌림으로 잡히지 않게).
        /// readKeyState = GetAsyncKeyState(테스트는 가짜 키보드), held = 길이 256 이상.
        /// </summary>
        public static void PrimeScan(Func<int, short> readKeyState, bool[] held)
        {
            for (int vk = ScanFirstVk; vk <= ScanLastVk; vk++) held[vk] = IsHeld(readKeyState(vk));
        }

        /// <summary>
        /// 한 번 훑기(입력받는 동안 매 프레임) — 범위의 키를 찾은 뒤에도 끝까지 모두 읽어(최하위 비트가 다음 훑기에 남지 않게) held를 갱신하고,
        /// 새로 눌린 첫 일반 키(수식키·무시 키 제외)를 Interpret로 해석한다. 수식키는 지금 눌려 있거나 이번 훑기 사이에 눌렸으면 함께 눌린 것으로 본다
        /// (프레임이 느려 Shift를 누르고 Pause를 친 뒤 Shift를 뗀 것이 한 번에 와도 Shift+Pause). 새 눌림이 없으면 Ignore.
        /// </summary>
        public static HotkeyPress ScanPress(Func<int, short> readKeyState, bool[] held)
        {
            int pressed = 0;
            bool ctrl = false, alt = false, shift = false, win = false;
            for (int vk = ScanFirstVk; vk <= ScanLastVk; vk++)
            {
                short s = readKeyState(vk);
                if (IsModifierKey(vk))
                {
                    if ((s & (KeyStateHeld | KeyStateTapped)) != 0)
                    {
                        switch (vk)
                        {
                            case VkControl: case 0xA2: case 0xA3: ctrl = true; break;   // VK_LCONTROL·VK_RCONTROL
                            case VkMenu: case 0xA4: case 0xA5: alt = true; break;       // VK_LMENU·VK_RMENU
                            case VkShift: case 0xA0: case 0xA1: shift = true; break;    // VK_LSHIFT·VK_RSHIFT
                            default: win = true; break;                                 // VK_LWIN·VK_RWIN
                        }
                    }
                }
                else if (pressed == 0 && !IsIgnoredKey(vk) && IsNewPress(s, held[vk]))
                {
                    pressed = vk;
                }
                held[vk] = IsHeld(s);
            }
            return pressed == 0 ? new HotkeyPress(HotkeyPressKind.Ignore, default, HotkeyRejectReason.None) : Interpret(pressed, ctrl, alt, shift, win);
        }

        // ── 표시 ─────────────────────────────────────────────────────────────

        /// <summary>조합 표기 — 수식키는 Ctrl·Alt·Shift·Win 순, 그 뒤에 키 이름("Ctrl+Shift+S"). 비어 있으면 "". 키보드 표기라 번역하지 않는다.</summary>
        public static string Format(HotkeyCombo c)
        {
            if (c.IsEmpty) return "";
            var sb = new StringBuilder();
            int m = c.modifiers & ModMask;
            if ((m & ModCtrl) != 0) sb.Append("Ctrl+");
            if ((m & ModAlt) != 0) sb.Append("Alt+");
            if ((m & ModShift) != 0) sb.Append("Shift+");
            if ((m & ModWin) != 0) sb.Append("Win+");
            sb.Append(KeyName(c.key));
            return sb.ToString();
        }

        /// <summary>가상 키 이름(키보드에 적힌 표기, 영문 고정). 이름이 없는 코드는 "0xNN".</summary>
        public static string KeyName(int vk)
        {
            if (vk >= '0' && vk <= '9') return ((char)vk).ToString();
            if (vk >= 'A' && vk <= 'Z') return ((char)vk).ToString();
            if (vk >= 0x60 && vk <= 0x69) return "Num " + (vk - 0x60);
            if (vk >= VkF1 && vk <= VkF24) return "F" + (vk - VkF1 + 1);
            switch (vk)
            {
                case VkBack: return "Backspace";
                case VkTab: return "Tab";
                case VkEnter: return "Enter";
                case VkShift: case 0xA0: case 0xA1: return "Shift";
                case VkControl: case 0xA2: case 0xA3: return "Ctrl";
                case VkMenu: case 0xA4: case 0xA5: return "Alt";
                case VkLWin: case VkRWin: return "Win";
                case VkPause: return "Pause";
                case VkCapital: return "CapsLock";
                case VkEscape: return "Esc";
                case VkSpace: return "Space";
                case 0x21: return "PageUp";
                case 0x22: return "PageDown";
                case 0x23: return "End";
                case 0x24: return "Home";
                case 0x25: return "Left";
                case 0x26: return "Up";
                case 0x27: return "Right";
                case 0x28: return "Down";
                case 0x2C: return "PrintScreen";
                case 0x2D: return "Insert";
                case VkDelete: return "Delete";
                case 0x5D: return "Menu";
                case 0x6A: return "Num *";
                case 0x6B: return "Num +";
                case 0x6C: return "Num Enter";
                case 0x6D: return "Num -";
                case 0x6E: return "Num .";
                case 0x6F: return "Num /";
                case VkNumLock: return "NumLock";
                case VkScroll: return "ScrollLock";
                case 0xA6: return "BrowserBack";
                case 0xA7: return "BrowserForward";
                case 0xA8: return "BrowserRefresh";
                case 0xA9: return "BrowserStop";
                case 0xAA: return "BrowserSearch";
                case 0xAB: return "BrowserFavorites";
                case 0xAC: return "BrowserHome";
                case 0xAD: return "Mute";
                case 0xAE: return "VolumeDown";
                case 0xAF: return "VolumeUp";
                case 0xB0: return "NextTrack";
                case 0xB1: return "PrevTrack";
                case 0xB2: return "MediaStop";
                case 0xB3: return "PlayPause";
                case 0xB4: return "Mail";
                case 0xB5: return "MediaSelect";
                case 0xB6: return "App1";
                case 0xB7: return "App2";
                case 0xBA: return ";";
                case 0xBB: return "=";
                case 0xBC: return ",";
                case 0xBD: return "-";
                case 0xBE: return ".";
                case 0xBF: return "/";
                case 0xC0: return "`";
                case 0xDB: return "[";
                case 0xDC: return "\\";
                case 0xDD: return "]";
                case 0xDE: return "'";
                case 0xE2: return "OEM102";
                default: return "0x" + vk.ToString("X2");
            }
        }

        /// <summary>설정 화면의 조합 칸 문구 — 비어 있으면 "없음"(번역), 아니면 키보드 표기.</summary>
        public static string ComboLabel(HotkeyCombo c) => c.IsEmpty ? Loc.T("없음") : Format(c);

        /// <summary>동작 이름(번역) — 설정 행 라벨·충돌 안내·등록 실패 안내에 쓴다. 화면 캡처는 트레이 항목과 같은 이름이다.</summary>
        public static string ActionName(HotkeyAction a)
        {
            switch (a)
            {
                case HotkeyAction.ScreenCapture: return Loc.T("화면 캡처");
                case HotkeyAction.RegionCapture: return Loc.T("영역 캡처");
                case HotkeyAction.MicToggle: return Loc.T("마이크 켜기·끄기");
                case HotkeyAction.StopSpeaking: return Loc.T("말 멈추기");
                case HotkeyAction.OpenInput: return Loc.T("입력창 열기");
                default: return a.ToString();
            }
        }

        /// <summary>거절 까닭(번역) — 키 입력받는 행 아래 안내 줄에 띄운다.</summary>
        public static string RejectText(HotkeyRejectReason r)
        {
            switch (r)
            {
                case HotkeyRejectReason.NeedsModifiers:
                    return Loc.T("이 키는 Ctrl·Alt·Shift 중 두 개 이상이나 Win과 함께 눌러 주세요 (Pause·ScrollLock·F13~F24는 혼자 써도 돼요)");
                case HotkeyRejectReason.Reserved: return Loc.T("윈도우가 쓰는 키라서 쓸 수 없어요");
                default: return "";
            }
        }

        /// <summary>같은 조합을 다른 동작이 쓰고 있을 때의 안내(번역).</summary>
        public static string ConflictText(HotkeyAction other) => Loc.F("이미 '{0}'에 쓰고 있는 조합이에요", ActionName(other));

        /// <summary>
        /// RegisterHotKey 실패 코드 → 사람 말(번역). 1409(이미 등록됨)는 윈도우나 다른 프로그램(캡처 도구 등)이 먼저 등록한 경우다 —
        /// 윈도우 자체 단축키(Win+E 같은)도 같은 코드로 실패한다. 그 밖의 코드는 숫자를 남긴다.
        /// </summary>
        public static string FailureText(int win32Error)
            => win32Error == ErrorAlreadyRegistered ? Loc.T("윈도우나 다른 프로그램이 쓰는 조합이에요") : Loc.F("등록하지 못했어요 (오류 {0})", win32Error);

        /// <summary>
        /// 설정 행의 상태 줄(번역) — shown = 행에 보이는 조합(설정창 편집 중 값), known = 등록 결과를 아는가, reg = 그 동작의 마지막 등록 결과.
        /// 비어 있거나 결과를 모르면 "", 확정·등록한 조합과 다르면 "확인을 누르면 적용돼요", 같은데 등록하지 못했으면 실패 까닭(warning = true), 등록됐으면 "".
        /// </summary>
        public static string RowStatus(HotkeyCombo shown, bool known, HotkeyRegistration reg, out bool warning)
        {
            warning = false;
            if (shown.IsEmpty || !known) return "";
            if (shown != reg.Combo) return Loc.T("확인을 누르면 적용돼요");
            if (!reg.Failed) return "";
            warning = true;
            return FailureText(reg.Error);
        }

        /// <summary>
        /// 같은 조합을 self가 아닌 다른 동작이 쓰고 있는가(설정창 편집 중 값 기준) — 비어 있는 조합은 충돌하지 않는다. 있으면 그 동작을 other에.
        /// </summary>
        public static bool TryFindConflict(HotkeySettings settings, HotkeyAction self, HotkeyCombo combo, out HotkeyAction other)
        {
            other = self;
            if (settings == null || combo.IsEmpty) return false;
            foreach (var a in Actions)
            {
                if (a == self) continue;
                if (settings.Get(a) == combo) { other = a; return true; }
            }
            return false;
        }
    }

    /// <summary>
    /// 눌린 핫키 버퍼 — 핫키 스레드(WM_HOTKEY)가 Request로 동작 비트를 켜고, 메인 스레드가 Take로 하나씩 소비한다. 같은 동작을 여러 번 눌러도
    /// 한 번으로 합친다(프레임 사이 연타가 쌓이지 않게). 트레이 '화면 캡처'도 같은 버퍼에 넣어 핫키와 같은 경로를 탄다. 잠금 없는 원자 연산만 쓴다.
    /// </summary>
    public sealed class HotkeyPressBuffer
    {
        int _bits;

        /// <summary>소비하지 않은 눌림이 하나라도 있는가.</summary>
        public bool Any => Volatile.Read(ref _bits) != 0;

        /// <summary>동작 a의 눌림을 남긴다(어느 스레드든).</summary>
        public void Request(HotkeyAction a)
        {
            int bit = Bit(a);
            if (bit == 0) return;
            int cur;
            do { cur = Volatile.Read(ref _bits); }
            while (Interlocked.CompareExchange(ref _bits, cur | bit, cur) != cur);
        }

        /// <summary>동작 a의 눌림이 있었으면 지우고 true(메인 스레드가 소비).</summary>
        public bool Take(HotkeyAction a)
        {
            int bit = Bit(a);
            if (bit == 0) return false;
            int cur;
            do
            {
                cur = Volatile.Read(ref _bits);
                if ((cur & bit) == 0) return false;
            }
            while (Interlocked.CompareExchange(ref _bits, cur & ~bit, cur) != cur);
            return true;
        }

        /// <summary>남은 눌림을 전부 버린다(메인 씬 준비 전·키 입력받는 중).</summary>
        public void Clear() => Interlocked.Exchange(ref _bits, 0);

        /// <summary>동작의 비트(정의 밖 값은 0).</summary>
        static int Bit(HotkeyAction a)
        {
            int i = (int)a;
            return i >= 0 && i < 30 ? 1 << i : 0;
        }
    }
}
