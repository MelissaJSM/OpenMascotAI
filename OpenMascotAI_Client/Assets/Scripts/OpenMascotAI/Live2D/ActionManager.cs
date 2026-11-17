// ──────────────────────────────────────────────────────────────────────────────
// Live2D/ActionManager.cs
// 시스템 안내(오류·안내·로딩)를 캐릭터 대사+표정으로 보여주는 매니저와 대기 모션 타이머(고정/랜덤 간격 코루틴, 단위 분).
// 코드 표 밖의 새 안내는 AnnounceText(안내)·ErrorText(오류, 서버 error op 사유 — C1)로 이미 번역된 문구를 받는다.
// GameManager가 씬 참조로 들고 있으며 ServerClient·StreamingSampleMic·LogController·SettingController가 *CharacterAction/IdleCharacterAction/StopIdleMotion을 부른다.
// 말풍선은 PanelManager.ResponseTextProcess, 표정은 EmotialController.UpdateLive2DExpression에 위임한다.
// EN: Shows system notices (error/announce/loading) as character lines + expressions, and runs the idle-motion timer coroutine.
//     Referenced from GameManager; called by ServerClient, the mic bridge, LogController and SettingController.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using System.Collections.Generic;
using OpenMascotAI.GUI;
using OpenMascotAI.Server;
using UnityEngine;
using Random = UnityEngine.Random;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Live2D
{
    /// <summary>
    /// 캐릭터의 행동(Action) 및 상태 메시지, 대기 모션(Idle Motion)을 관리하는 매니저 클래스입니다.
    /// </summary>
    public class ActionManager : MonoBehaviour
    {
        #region Fields & Properties (필드 및 속성)

        private Coroutine _characterActionCoroutine;   // 진행 중인 안내 대사(ErrorTalking 등) — 항상 0 또는 1개
        private Coroutine _idleMotionCoroutine;        // 대기 모션 타이머 — 항상 0 또는 1개(IdleCharacterAction이 멱등 보장)

        /// <summary>대기 모션 랜덤 토글 UI 오브젝트(씬 참조). 판정 자체는 SettingsService.Current.character를 읽는다.</summary>
        [Header("Idle Motion Settings (Inspector)")]
        [Tooltip("대기 모션 랜덤 재생 여부를 설정하는 UI 오브젝트")]
        [SerializeField] private GameObject isIdleMotionRandom;
        /// <summary>isIdleMotionRandom 접근자(베이커·설정 UI 배선용).</summary>
        public GameObject IsIdleMotionRandom { get => isIdleMotionRandom; set => isIdleMotionRandom = value; }

        /// <summary>랜덤 최대 간격 UI 오브젝트(씬 참조).</summary>
        [Tooltip("대기 모션 랜덤 재생 최대 시간 간격을 설정하는 UI 오브젝트")]
        [SerializeField] private GameObject idleMotionRandomMax;
        /// <summary>idleMotionRandomMax 접근자.</summary>
        public GameObject IdleMotionRandomMax { get => idleMotionRandomMax; set => idleMotionRandomMax = value; }

        /// <summary>랜덤 최소 간격 UI 오브젝트(씬 참조).</summary>
        [Tooltip("대기 모션 랜덤 재생 최소 시간 간격을 설정하는 UI 오브젝트")]
        [SerializeField] private GameObject idleMotionRandomMin;
        /// <summary>idleMotionRandomMin 접근자.</summary>
        public GameObject IdleMotionRandomMin { get => idleMotionRandomMin; set => idleMotionRandomMin = value; }

        /// <summary>고정 간격 UI 오브젝트(씬 참조).</summary>
        [Tooltip("대기 모션 고정 시간 간격을 설정하는 UI 오브젝트")]
        [SerializeField] private GameObject idleMotionFixed;
        /// <summary>idleMotionFixed 접근자.</summary>
        public GameObject IdleMotionFixed { get => idleMotionFixed; set => idleMotionFixed = value; }

        private EmotialController _emotialController;   // 표정 변경 대상(Awake에서 GameManager로 해석)
        private PanelManager _panelManager;             // 말풍선·패널 상태
        private ServerClient _serverClient;             // 발화·대기 중 판정(SuppressAnnouncement)

        // 최적화: WaitForSeconds 캐싱
        private readonly WaitForSeconds _wait3Sec = new WaitForSeconds(3f);
        private readonly WaitForSeconds _wait5Sec = new WaitForSeconds(5f);

        #endregion

        #region Constants & Messages (상수 및 메시지)

        // Live2D 표현 문자열(EmotialController API가 문자열을 받는 형태이므로 상수화)
        private const string ExpIdle    = "Idle";
        private const string ExpSad     = "Sad";
        private const string ExpLoading = "Loading";

        /// <summary>
        /// 오류 상황별 캐릭터 대사 (Key: Error Code, Value: Message). 아래 세 표의 값은 번역 키 — GetDictMessage가 Loc.T로 번역한다.
        /// 대사는 어느 캐릭터·사용자에게나 맞게 사람 이름 없이 일어난 일과 할 일만 말한다(2026-10-25 배포 준비 — 개발자 호칭과 기본 캐릭터
        /// 말투로 쓴 옛 대사를 바꾸고, 부르는 곳이 없던 대사는 지웠다).
        /// </summary>
        private static readonly Dictionary<int, string> Live2DStatus = new Dictionary<int, string>
        {
            // 서버 연결 — 0은 연결이 끊겼을 때, 1은 연결 없이 보내려 할 때
            { 0,   "서버와 연결이 끊겼어요. 서버가 켜져 있는지, 서버 연결 설정이 맞는지 확인해 주세요." },   // loc-key
            { 1,   "서버에 연결돼 있지 않아 메시지를 보내지 못했어요. 서버가 켜져 있는지 확인해 주세요." },   // loc-key

            // 대화 기록 창 — 1003 한 줄 지우기, 1004 전체 지우기(이유는 창 안에 따로 뜬다), 1005~1007 왼쪽 목록의 전환·이름·삭제(대화 세션 2026-10-08)
            { 1003, "고른 대화 기록을 지우지 못했어요. 잠시 뒤 다시 해 주세요." },   // loc-key
            { 1004, "대화 기록을 지우지 못했어요. 대화 기록 창의 안내를 봐 주세요." },   // loc-key
            { 1005, "그 대화로 옮겨 가지 못했어요. 잠시 뒤 다시 해 주세요." },   // loc-key
            { 1006, "대화 제목을 바꾸지 못했어요. 잠시 뒤 다시 해 주세요." },   // loc-key
            { 1007, "그 대화를 지우지 못했어요. 잠시 뒤 다시 해 주세요." },   // loc-key

            // 마이크·음성 인식 — 2007/2008(D30)은 마이크 장치 문제를 말 감지 파일 없음(2002)·일반 오류(2005)와 나눠 안내한다
            { 2001, "서버의 음성 인식이 꺼져 있거나 아직 준비되지 않았어요. 관리 패널에서 확인해 주세요." },   // loc-key
            // 2002: 받는 곳은 설정 창 소리·마이크 탭 맨 아래 카드 — 받으면 다시 시작하지 않아도 켜진다(옛 글은 '다시 시작'이라고 해 그 탭의 안내와 달랐다, 점검 2026-11-17 CU-11)
            { 2002, "말 시작·끝 감지 파일이 없어 마이크를 켤 수 없어요. 설정의 소리·마이크 탭 맨 아래에서 받아 주세요." },   // loc-key
            { 2005, "마이크를 켜지 못했어요. 캐릭터 앱을 다시 시작한 뒤 다시 켜 주세요." },   // loc-key
            { 2006, "지금은 목소리 등록 녹음 중이라 마이크를 못 켜요. 등록을 마치거나 취소한 뒤 다시 눌러 주세요." },   // loc-key
            { 2007, "마이크를 열 수 없어요. 장치가 연결돼 있는지, Windows 설정에서 마이크 권한이 켜져 있는지 확인해 주세요." },   // loc-key
            { 2008, "마이크 연결이 끊겼어요. 장치를 다시 연결한 뒤 마이크를 켜 주세요." },   // loc-key
        };

        /// <summary>
        /// 로딩 상황별 캐릭터 대사 — 0은 서버 다시 시작 요청.
        /// </summary>
        private static readonly Dictionary<int, string> LoadingLive2DStatus = new Dictionary<int, string>
        {
            { 0,  "서버를 다시 시작하고 있어요. 잠시만 기다려 주세요." },   // loc-key
        };

        /// <summary>
        /// 안내 상황별 캐릭터 대사 — 설정 창(0 열기·1 저장·2 저장 없이 닫기)과 대화 기록 창(3 열기·4 닫기).
        /// </summary>
        private static readonly Dictionary<int, string> AnnounceLive2DStatus = new Dictionary<int, string>
        {
            { 0,  "설정 창을 열었어요." },   // loc-key
            { 1,  "설정을 저장했어요." },   // loc-key
            { 2,  "설정을 저장하지 않고 닫았어요." },   // loc-key
            { 3,  "대화 기록 창을 열었어요." },   // loc-key
            { 4,  "대화 기록 창을 닫았어요." },   // loc-key
        };

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        /// <summary>GameManager 싱글톤에서 협력 컴포넌트를 해석한다.</summary>
        private void Awake()
        {
            _emotialController = GameManager.Instance.EmotialController;
            _panelManager      = GameManager.Instance.PanelManager;
            _serverClient      = GameManager.Instance.ServerClient;
        }

        /// <summary>진행 중인 안내·대기 모션 코루틴을 회수한다.</summary>
        private void OnDestroy()
        {
            ActionCoroutineCheck();
            StopIdleMotion();
            // 미사용 에셋 회수는 GameManager.OnDestroy 1회로 통합(Task 17-3)
        }

        #endregion

        #region Action Methods (행동 처리 메서드)

        /// <summary>
        /// 오류 발생 시 캐릭터의 행동 및 대사를 처리합니다.
        /// </summary>
        /// <param name="errorCode">오류 코드</param>
        /// <param name="isTalk">대화 중 발생 여부</param>
        public void ErrorCharacterAction(int errorCode, bool isTalk)
        {
            if (IsLockedPanelActive()) return;
            if (SuppressAnnouncement("error", errorCode)) return;

            ActionCoroutineCheck();
            _emotialController.UpdateLive2DExpression(ExpSad);

            var msg = GetDictMessage(Live2DStatus, errorCode, Loc.T("알 수 없는 오류"));
            _characterActionCoroutine = StartCoroutine(ErrorTalking(msg, isTalk));
        }

        /// <summary>
        /// 안내 메시지 출력 시 캐릭터의 행동 및 대사를 처리합니다.
        /// </summary>
        /// <param name="announceCode">안내 코드</param>
        public void AnnounceCharacterAction(int announceCode)
        {
            if (IsLockedPanelActive()) return;
            if (SuppressAnnouncement("announce", announceCode)) return;

            ActionCoroutineCheck();
            // 안내는 표정만 Idle로 — 감정 카드는 대화 상태를 따른다(창 닫힘 안내가 "평상" 카드를 띄우지 않게)
            _emotialController.UpdateLive2DExpression(ExpIdle, updateCard: false);

            var msg = GetDictMessage(AnnounceLive2DStatus, announceCode, Loc.T("안내"));
            _characterActionCoroutine = StartCoroutine(AnnounceTalking(msg));
        }

        /// <summary>
        /// 짧은 시스템 안내 — 코드 표 대신 이미 번역된 문구를 받아 AnnounceCharacterAction과 같은 규칙(잠금 중·발화/대기 중 생략,
        /// 표정만 Idle, 기본 3초 뒤 닫힘)으로 띄운다. 캡처 핫키 안내(D28)처럼 코드 표에 없는 새 안내용.
        /// seconds = 띄워 둘 시간 — 긴 안내(설정 파일 폴백·버전 불일치·앱 폴더 쓰기 불가)는 더 길게 준다.
        /// 띄웠으면 true(호출부가 "한 번 안내"를 셀 수 있게), 생략했으면 false.
        /// </summary>
        public bool AnnounceText(string text, float seconds = 3f)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            if (IsLockedPanelActive()) return false;
            if (SuppressAnnouncement("announce", -1)) return false;

            ActionCoroutineCheck();
            _emotialController.UpdateLive2DExpression(ExpIdle, updateCard: false);
            _characterActionCoroutine = StartCoroutine(AnnounceTalking(text, seconds));
            return true;
        }

        /// <summary>
        /// 짧은 오류 안내 — 이미 번역된 문구를 ErrorCharacterAction과 같은 규칙(잠금 중·발화/대기 중 생략, 슬픈 표정)으로 seconds 동안 띄운다.
        /// 서버 error op의 사유(C1)·서버 다시 시작 실패처럼 코드 표에 없는 새 안내용. 띄웠으면 true, 생략했으면 false.
        /// </summary>
        public bool ErrorText(string text, float seconds = 5f)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            if (IsLockedPanelActive()) return false;
            if (SuppressAnnouncement("error", -1)) return false;

            ActionCoroutineCheck();
            _emotialController.UpdateLive2DExpression(ExpSad);
            _characterActionCoroutine = StartCoroutine(AnnounceTalking(text, seconds));
            return true;
        }

        /// <summary>
        /// 로딩 중일 때 캐릭터의 행동 및 대사를 처리합니다.
        /// 다른 안내와 달리 대사를 자동으로 닫지 않는다(로딩이 끝나는 쪽이 말풍선을 인수한다). 3545는 "표정만 로딩, 대사 없음" 코드.
        /// </summary>
        /// <param name="loadingCode">로딩 코드</param>
        public void LoadingCharacterAction(int loadingCode)
        {
            if (IsLockedPanelActive()) return;

            ActionCoroutineCheck();
            _emotialController.UpdateLive2DExpression(ExpLoading);

            if (loadingCode != 3545)
            {
                var msg = GetDictMessage(LoadingLive2DStatus, loadingCode, Loc.T("로딩 중…"));
                _panelManager.ResponseTextProcess(msg, false);
            }
        }

        #endregion

        #region Idle Motion Logic (대기 모션 로직)

        /// <summary>
        /// 대기 모션(Idle Motion)을 시작합니다. 설정에 따라 랜덤 또는 고정 간격으로 재생됩니다.
        ///
        /// 어떤 경로로 들어오든 **먼저 기존 코루틴을 회수한다**. 예전에는 핸들만 덮어써서
        /// 앞의 코루틴이 고아로 계속 돌았고(대기 모션이 중복으로 나온다), StopIdleMotion은
        /// 최신 핸들 하나만 멈출 수 있어 설정창을 열어도 잔재가 계속 모션을 재생했다.
        /// 이제 이 메서드는 몇 번을 불러도 결과가 같다(코루틴은 항상 0개 또는 1개).
        /// </summary>
        public void IdleCharacterAction()
        {
            StopIdleMotion();

            // 설정창 열려 있으면 대기 모션 시작 안 함
            if (_panelManager.Panels[(int)UISettingEnums.PanelsEnum.SettingPanel].activeSelf)
                return;

            //////////////////////////////////////////////////////////////////

            if (S.Current.character.idleMotionRandom && S.Current.character.idleMotion)
            {
                // 저장값(0~1)을 분 단위로 환산해 사용
                var minMin = Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(1, 60, S.Current.character.idleRandomMin)));
                var maxMin = Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(1, 60, S.Current.character.idleRandomMax)));

                // min/max 보정
                if (maxMin < minMin) { (minMin, maxMin) = (maxMin, minMin);
                }
                // 상한 포함을 원할 경우 +1 (현재 +1 포함)
                _idleMotionCoroutine = StartCoroutine(IdleMotionRandomStart(maxMin, minMin));
            }
            else if(S.Current.character.idleMotion && !S.Current.character.idleMotionRandom)
            {
                var fixedMin = Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(1, 60, S.Current.character.idleFixed)));
                _idleMotionCoroutine = StartCoroutine(IdleMotionFixedStart(fixedMin));
            }
            // 대기 모션 꺼짐 — 위에서 이미 회수했으므로 여기서는 아무것도 하지 않는다.
        }

        /// <summary>
        /// 현재 실행 중인 대기 모션 코루틴을 중지합니다.
        /// </summary>
        public void StopIdleMotion()
        {
            if (_idleMotionCoroutine != null)
            {
                StopCoroutine(_idleMotionCoroutine);
                _idleMotionCoroutine = null;
                DebugLog.Verbose("대기모션 코루틴 정지/해제 완료");
            }
        }

        #endregion

        #region Coroutines (코루틴)

        /// <summary>오류 대사를 5초 띄운 뒤 표정을 Idle로 되돌리고 말풍선을 닫는다(isTalk는 ResponseTextEnd에 그대로 전달).</summary>
        private IEnumerator ErrorTalking(string errorText, bool isTalk)
        {
            int gen = _panelManager.ResponseTextProcess(errorText, false);
            yield return _wait5Sec; // 캐싱된 WaitForSeconds 사용

            // 그 사이 채팅 턴이 말풍선을 인수했으면(토큰 변경) 닫지도, 표정을 되돌리지도 않는다 (스펙 2026-09-02 §5-3)
            if (_panelManager.TextGen != gen) yield break;
            _emotialController.UpdateLive2DExpression(ExpIdle, updateCard: false);
            _panelManager.ResponseTextEnd(isTalk);
        }

        /// <summary>안내 대사를 seconds(기본 3초) 띄운 뒤 닫는다. 채팅 턴이 말풍선을 인수했으면(TextGen 변경) 손대지 않는다.</summary>
        private IEnumerator AnnounceTalking(string announceText, float seconds = 3f)
        {
            int gen = _panelManager.ResponseTextProcess(announceText, false);
            if (Mathf.Approximately(seconds, 3f)) yield return _wait3Sec; // 캐싱된 WaitForSeconds 사용
            else yield return new WaitForSeconds(Mathf.Max(0.5f, seconds));

            if (_panelManager.TextGen != gen) yield break;
            _emotialController.UpdateLive2DExpression(ExpIdle, updateCard: false);
            _panelManager.ResponseTextEnd(false);
        }

        /// <summary>고정 간격(분)마다 대기 모션 1회. 잠금 패널이 떠 있으면 그 회차는 건너뛴다. StopIdleMotion이 멈출 때까지 무한.</summary>
        private IEnumerator IdleMotionFixedStart(int minutes)
        {
            // 최소 1분
            var wait = new WaitForSeconds(minutes * 60f);
            while (true)
            {
                yield return wait;
                if (!IsLockedPanelActive())
                    _emotialController.RandomIdleMotion();
            }
            // ReSharper disable once IteratorNeverReturns
        }

        /// <summary>[min, max]분(상한 포함)에서 매번 새로 뽑은 간격마다 대기 모션 1회. 규약은 고정판과 같다.</summary>
        private IEnumerator IdleMotionRandomStart(int maxMinutes, int minMinutes)
        {
            while (true)
            {
                // 상한 포함(의도에 따라 maxMinutes+1 제거 가능)
                int chosenMinutes = Random.Range(minMinutes, maxMinutes + 1);
                chosenMinutes = Mathf.Max(1, chosenMinutes);

                yield return new WaitForSeconds(chosenMinutes * 60f);

                if (!IsLockedPanelActive())
                    _emotialController.RandomIdleMotion();
            }
            // ReSharper disable once IteratorNeverReturns
        }

        #endregion

        #region Helper Methods (보조 메서드)

        /// <summary>
        /// 발화·응답 대기 중이면 시스템 안내가 말풍선·표정을 건드리지 않는다(스펙 2026-09-02 §5-3 — 재생 중 자막 소실·마이크 조기 해제).
        /// 안내 문구는 로그로만 남긴다. 미연결 오류처럼 대기 상태가 아닌 안내는 그대로 뜬다.
        /// </summary>
        private bool SuppressAnnouncement(string kind, int code)
        {
            if (_serverClient == null || !_serverClient.IsSpeakingOrWaiting) return false;
            if (!_serverClient.IsConnected) return false;      // 미연결 안내는 항상 보여준다(끊김 직후 대기 회계가 아직 남아 있어도)
            DebugLog.Verbose($"[Action] 발화·대기 중 — 시스템 안내 생략 ({kind} {code})");
            return true;
        }

        /// <summary>
        /// 딕셔너리에서 메시지를 안전하게 가져옵니다.
        /// </summary>
        private static string GetDictMessage(Dictionary<int, string> dict, int code, string fallback)
        {
            return dict != null && dict.TryGetValue(code, out var msg) ? Loc.T(msg) : fallback;   // 표 값은 원문(키) — 정적 초기화라 여기서 번역
        }

        /// <summary>
        /// 잠금 패널이 활성화되어 있는지 확인합니다.
        /// </summary>
        public bool IsLockedPanelActive()
        {
            return _panelManager.Panels[(int)UISettingEnums.PanelsEnum.LockPanel].activeSelf;
        }

        /// <summary>
        /// 실행 중인 캐릭터 액션 코루틴이 있다면 중지합니다.
        /// </summary>
        public void ActionCoroutineCheck()
        {
            if (_characterActionCoroutine != null)
            {
                StopCoroutine(_characterActionCoroutine);
                _characterActionCoroutine = null;
            }
        }

        #endregion
    }
}
