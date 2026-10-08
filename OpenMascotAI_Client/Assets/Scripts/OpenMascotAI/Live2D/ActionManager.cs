// ──────────────────────────────────────────────────────────────────────────────
// Live2D/ActionManager.cs
// 시스템 안내(오류·성공·안내·로딩)를 캐릭터 대사+표정으로 보여주는 매니저와 대기 모션 타이머(고정/랜덤 간격 코루틴, 단위 분).
// 코드 표 밖의 새 안내는 AnnounceText(안내)·ErrorText(오류, 서버 error op 사유 — C1)로 이미 번역된 문구를 받는다.
// GameManager가 씬 참조로 들고 있으며 ServerClient·StreamingSampleMic·LogController·SettingController가 *CharacterAction/IdleCharacterAction/StopIdleMotion을 부른다.
// 말풍선은 PanelManager.ResponseTextProcess, 표정은 EmotialController.UpdateLive2DExpression에 위임한다.
// EN: Shows system notices (error/success/announce/loading) as character lines + expressions, and runs the idle-motion timer coroutine.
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
        private const string ExpHappy   = "Happy";
        private const string ExpSad     = "Sad";
        private const string ExpLoading = "Loading";

        /// <summary>
        /// 오류 상황별 캐릭터 대사 (Key: Error Code, Value: Message). 아래 네 표의 값은 번역 키 — GetDictMessage가 Loc.T로 번역한다.
        /// </summary>
        private static readonly Dictionary<int, string> Live2DStatus = new Dictionary<int, string>
        {
            // 서버 (연결 및 통신 관련)
            { 0,   "멜리사님! 최근 서버 설정을 건드리셨나요? 제대로 설정된거면 괜찮은데 아니면 다시 확인 해 주세요!" },   // loc-key
            { 1,   "멜리사님, 서버 문을 두드렸는데 대답이 없어요. 네트워크 문제일까요? (시무룩)" },   // loc-key
            { 400, "어라? 멜리사님, 요청하신 형식이 조금 이상한 것 같아요! (400 Bad Request)" },   // loc-key
            { 403, "멜리사님! 저 차단당했나 봐요... 들어갈 수가 없어요! (403 Forbidden)" },   // loc-key
            { 404, "아무리 찾아봐도 그런 URL은 없어요, 멜리사님. 길을 잃었어요... (404 Not Found)" },   // loc-key
            { 500, "으앙! 서버 배가 아프대요! 내부 오류가 났어요! (500 Internal Error)" },   // loc-key
            { 502, "서버가 기절했어요! 과부하인가 봐요... (502 Bad Gateway)" },   // loc-key
            { 503, "서버가 너무 바쁘거나 점검 중이에요. 잠시만 기다려줄까요? (503 Service Unavailable)" },   // loc-key
            
            // AI 및 처리
            { 600, "제 뇌... 아니, LLM 모델이 안 보여요! 어디 갔지?" },   // loc-key
            { 700, "멜리사님? 아무 말씀도 안 하셔서 빈 종이만 받았어요." },   // loc-key
            { 800, "목소리가 안 나와요... TTS 생성에 실패했어요. (울먹)" },   // loc-key
            { 900, "열심히 배웠는데... 피드백 반영에 실패했어요. 죄송해요..." },   // loc-key

            // SQL (데이터베이스)
            { 1000, "멜리사님, 기억 저장소(SQL)에 접속할 수가 없어요!" },   // loc-key
            { 1001, "기억을 불러오려는데 실패했어요. 머릿속이 하얘졌어요..." },   // loc-key
            { 1002, "소중한 데이터를 저장하려 했는데... 실패했어요. 흑흑." },   // loc-key
            { 1003, "지우라고 하신 로그 ID가 없어요! 유령인가 봐요?" },   // loc-key
            { 1004, "로그를 지우려다가 실패했어요. 끈질긴 녀석들이에요!" },   // loc-key
            // 1005~1007(대화 세션 2026-10-08) — 로그 창 왼쪽 목록의 전환·이름·삭제 실패. 새 문구라 사람 이름을 넣지 않는다.
            { 1005, "그 대화로 옮겨 가지 못했어요. 잠시 뒤 다시 해 주세요." },   // loc-key
            { 1006, "대화 제목을 바꾸지 못했어요. 잠시 뒤 다시 해 주세요." },   // loc-key
            { 1007, "그 대화를 지우지 못했어요. 잠시 뒤 다시 해 주세요." },   // loc-key

            // 모델 (음성 인식 및 하드웨어)
            { 2000, "제 귀(음성인식)나 눈치(VAD) 설정이 비어있어요! 확인해 주세요!" },   // loc-key
            { 2001, "멜리사님, 서버 음성인식이 꺼져 있거나 아직 준비되지 않았어요. 서버를 확인해 주세요!" },   // loc-key
            { 2002, "언제 말을 끊어야 할지 모르겠어요... VAD 모델이 없어요." },   // loc-key
            { 2003, "모델을 다운로드하다가 넘어졌어요... 실패!" },   // loc-key
            { 2004, "VAD 모델을 가져오지 못했어요. 다운로드 실패에요." },   // loc-key
            { 2005, "귀(마이크)랑 눈치(VAD)가 작동을 안 해요! 재점검이 필요해요, 멜리사님!" },   // loc-key
            { 2006, "지금은 목소리 등록 녹음 중이라 마이크를 못 켜요. 등록을 마치거나 취소한 뒤 다시 눌러 주세요." },   // loc-key
            // 2007/2008(D30) — 마이크 장치 문제를 VAD 모델 없음(2002)·일반 오류(2005)와 나눠 안내한다. 새 문구라 사람 이름을 넣지 않는다.
            { 2007, "마이크를 열 수 없어요. 장치가 연결돼 있는지, Windows 설정에서 마이크 권한이 켜져 있는지 확인해 주세요." },   // loc-key
            { 2008, "마이크 연결이 끊겼어요. 장치를 다시 연결한 뒤 마이크를 켜 주세요." },   // loc-key
            // 2100/2101(GPU 매칭 안내)은 서버 ASR 전환으로 호출처와 함께 삭제됨.

            // 성능 (메모리)
            { 3001, "멜리사님... 머리가 깨질 것 같아요! 로컬 메모리가 부족해요! (OOM)" },   // loc-key
            { 3002, "서버 언니가 머리 아프대요! 서버 메모리 부족! (Server OOM)" },   // loc-key

            // 카메라 (비전)
            { 4000, "멜리사님 얼굴을 전송하지 못했어요! (이미지 전송 실패)" },   // loc-key
            { 4001, "방금 본 게 뭔지 모르겠어요... 분석 실패!" },   // loc-key
            { 4002, "제 눈(카메라)이 어디 있죠? 장치를 찾을 수 없어요!" },   // loc-key

            // 키워드
            { 5000, "호출 키워드 파일을 못 찾겠거나 망가졌어요. 저 부르셨어요?" }   // loc-key
        };

        /// <summary>
        /// 성공 상황별 캐릭터 대사
        /// </summary>
        private static readonly Dictionary<int, string> SuccessLive2DStatus = new Dictionary<int, string>
        {
            { 10, "헤헤, 멜리사님의 가르침 입력 완료! 저 좀 똑똑해졌죠?" },   // loc-key
            { 20, "짠! 서버랑 연결됐어요! 명령만 내려주세요, 멜리사님!" }   // loc-key
        };

        /// <summary>
        /// 로딩 상황별 캐릭터 대사
        /// </summary>
        private static readonly Dictionary<int, string> LoadingLive2DStatus = new Dictionary<int, string>
        {
            { 0,  "잠시만요 멜리사님, 시스템 다시 시작하는 중... (부팅)" },   // loc-key
            { 10, "멜리사님 말씀 열심히 공부하는 중이에요... (피드백 반영 중)" },   // loc-key
        };

        /// <summary>
        /// 안내 상황별 캐릭터 대사
        /// </summary>
        private static readonly Dictionary<int, string> AnnounceLive2DStatus = new Dictionary<int, string>
        {
            { 0,  "설정 메뉴를 열었어요! 무엇을 바꿔드릴까요?" },   // loc-key
            { 1,  "설정 완료! 루시아가 더 완벽해졌어요!" },   // loc-key
            { 2,  "설정 취소. 그대로 가는 거죠? 알겠어요!" },   // loc-key
            { 3,  "기록을 살펴볼까요? 로그 메뉴 진입!" },   // loc-key
            { 4,  "로그 메뉴를 닫아요. 현재에 집중할게요!" },   // loc-key
            { 13, "VAD 켜짐! 멜리사님 목소리에 귀 기울이고 있어요. (집중)" },   // loc-key
            { 14, "VAD 꺼짐. 잠시 귀를 닫고 있을게요." },   // loc-key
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
        /// 성공 시 캐릭터의 행동 및 대사를 처리합니다.
        /// </summary>
        /// <param name="successCode">성공 코드</param>
        public void SuccessCharacterAction(int successCode)
        {
            if (IsLockedPanelActive()) return;
            if (SuppressAnnouncement("success", successCode)) return;

            ActionCoroutineCheck();
            _emotialController.UpdateLive2DExpression(ExpHappy);

            var msg = GetDictMessage(SuccessLive2DStatus, successCode, Loc.T("완료"));
            _characterActionCoroutine = StartCoroutine(SuccessTalking(msg));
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
        /// 표정만 Idle, 기본 3초 뒤 닫힘)으로 띄운다. 캡처 핫키 안내(D28)처럼 사람 이름이 들어가지 않는 새 안내용.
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
        /// 서버 error op의 사유(C1)처럼 코드 표에 없고 사람 이름이 들어가지 않는 새 안내용. 띄웠으면 true, 생략했으면 false.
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

        /// <summary>성공 대사를 3초 띄운 뒤 닫는다. 채팅 턴이 말풍선을 인수했으면(TextGen 변경) 손대지 않는다.</summary>
        private IEnumerator SuccessTalking(string successText)
        {
            int gen = _panelManager.ResponseTextProcess(successText, false);
            yield return _wait3Sec; // 캐싱된 WaitForSeconds 사용

            if (_panelManager.TextGen != gen) yield break;
            _emotialController.UpdateLive2DExpression(ExpIdle, updateCard: false);
            _panelManager.ResponseTextEnd(false);
        }

        /// <summary>안내 대사를 seconds(기본 3초) 띄운 뒤 닫는다(SuccessTalking과 같은 규약).</summary>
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
