// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/AccessTokenRow.cs
// 서버 연결 탭 "접속 코드" 행(보안 S2 2단계 — 옛 이름 '접속 토큰', 용어 사전 '접속 코드' — 캐릭터 앱 C4c)의 런타임 동작 — 입력칸은 비밀번호처럼 가려 보이고
// (ContentType.Password) [보기]로 잠깐 드러냈다가
// 탭을 떠나면 다시 가린다. 아래 안내 줄은 값이 비었거나 형식이 맞으면 기본 안내, 형식이 틀리면 서버 규칙(16~128자, 영문·숫자와 . _ ~ -)을
// 경고 색으로 보인다(Server.Protocol.AccessTokenRules). 행·입력칸·버튼·안내 줄은 Editor/ServerFeatureUiBaker가 굽고, 값 바인딩(Draft)은
// UiRuntimeBootstrap.Tabs(WireServerAccessToken)가 설정 바인딩에 등록한다. 토큰 값은 로그에 쓰지 않는다.
// EN: Runtime behaviour of the server tab's access-token row: masked input with a show/hide button (re-masked when the tab is left)
//     and a hint line that warns when the token breaks the server's format rule. Baked by ServerFeatureUiBaker; the Draft binding is
//     registered by UiRuntimeBootstrap.Tabs. Never logs the token.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using OpenMascotAI.Server.Protocol;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>접속 토큰 행 — 가림/보기 전환과 형식 안내(행 오브젝트에 런타임으로 붙는다).</summary>
    public sealed class AccessTokenRow : MonoBehaviour
    {
        /// <summary>행 오브젝트 이름(서버 연결 설정 카드 안, 서버 포트 행 바로 아래).</summary>
        public const string RowName = "AccessToken";
        /// <summary>행 라벨 TMP 이름.</summary>
        public const string LabelName = "AccessTokenText";
        /// <summary>입력칸(TMP_InputField) 이름.</summary>
        public const string InputName = "AccessTokenInput";
        /// <summary>[보기] 버튼 이름.</summary>
        public const string RevealName = "AccessTokenReveal";
        /// <summary>안내 줄(TMP) 이름 — 행 바로 아래 형제.</summary>
        public const string HintName = "AccessTokenHint";

        /// <summary>행 라벨 — 씬 글자 표(Settings/SettingsLayoutSpec.AccessCodeLabel '접속 코드' — 베이커가 굽는 글)와 같은 값(옛 Editor/ServerFeatureUiBaker가 이 이름으로 구웠다).</summary>
        public const string LabelText = OpenMascotAI.Settings.SettingsLayoutSpec.AccessCodeLabel;
        /// <summary>[보기] 버튼 라벨(번역 키).</summary>
        public const string ShowLabel = "보기";   // loc-key
        /// <summary>입력칸이 비었을 때의 자리표시(번역 키).</summary>
        public const string PlaceholderText = "없음 (이 컴퓨터의 서버)";   // loc-key

        TMP_InputField _input;
        TMP_Text _revealLabel;
        TMP_Text _hint;
        bool _revealed;

        /// <summary>행을 배선한다(이미 붙어 있으면 그 컴포넌트를 돌려준다) — 입력칸을 가림으로 두고, [보기]·값 변경 리스너를 건다.
        /// 입력칸이 없으면 null(베이커 미실행).</summary>
        public static AccessTokenRow Attach(Transform row, TMP_InputField input, Button reveal, TMP_Text hint)
        {
            if (row == null || input == null) return null;
            var existing = row.GetComponent<AccessTokenRow>();
            if (existing != null) return existing;
            var c = row.gameObject.AddComponent<AccessTokenRow>();
            c._input = input;
            c._hint = hint;
            c._revealLabel = reveal != null ? reveal.GetComponentInChildren<TMP_Text>(true) : null;
            c.SetRevealed(false);
            if (reveal != null) reveal.onClick.AddListener(() => c.SetRevealed(!c._revealed));
            input.onValueChanged.AddListener(c.RefreshHint);
            c.RefreshHint(input.text);
            return c;
        }

        /// <summary>탭이 보일 때 — 저장값을 다시 채운 뒤일 수 있어(LoadAll은 알림 없이 쓴다) 안내 줄을 다시 맞춘다.</summary>
        void OnEnable()
        {
            if (_input != null) RefreshHint(_input.text);
        }

        /// <summary>탭을 떠나면(설정창 닫기·다른 탭) 다시 가린다 — 드러낸 채 두지 않는다.</summary>
        void OnDisable() => SetRevealed(false);

        /// <summary>가림/보기 전환 — 입력칸 표시 방식과 버튼 라벨을 바꾼다(값은 그대로).</summary>
        void SetRevealed(bool revealed)
        {
            _revealed = revealed;
            if (_input != null)
            {
                _input.contentType = revealed ? TMP_InputField.ContentType.Standard : TMP_InputField.ContentType.Password;
                if (_input.isActiveAndEnabled) _input.ForceLabelUpdate();   // 꺼진 입력칸은 다음에 켜질 때 다시 그린다
            }
            if (_revealLabel != null) _revealLabel.text = revealed ? Loc.T("숨기기") : Loc.T(ShowLabel);
        }

        /// <summary>값에 맞춰 안내 줄 문구·색을 바꾼다(형식이 틀리면 경고 색).</summary>
        void RefreshHint(string value)
        {
            if (_hint == null) return;
            _hint.text = AccessTokenRules.Hint(value);
            _hint.color = AccessTokenRules.HintIsWarning(value) ? UiTheme.Warning : UiTheme.TextSecondary;
        }
    }
}
