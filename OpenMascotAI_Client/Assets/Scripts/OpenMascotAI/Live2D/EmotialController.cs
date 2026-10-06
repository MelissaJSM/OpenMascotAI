// ──────────────────────────────────────────────────────────────────────────────
// Live2D/EmotialController.cs — EmotialController 본체(직렬화 필드·수명·바인드·모션 재생·터치·대기 모션). 조각: .Card / .Expression / .Loading.
// 2D(MotionPlayer)와 3D(VrmDriver+VrmMotionSet)를 한 파사드로 감싼다. GameManager 씬 참조이며 CharacterHost.CharacterChanged로 재바인드;
// ActionManager(대기 모션·안내 표정)·UiRuntimeBootstrap(PlayTouch)·SettingController(StopMotion)·ServerClient(표정)가 부른다.
// EN: Facade over 2D (MotionPlayer) and 3D (VrmDriver + VrmMotionSet) expression/motion playback for the current character.
//     Core partial: serialized fields, lifecycle, rebind on CharacterHost.CharacterChanged, touch/idle motion picking. Other partials: Card, Expression, Loading.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using OpenMascotAI.Characters;
using OpenMascotAI.Characters.Motion;
using OpenMascotAI.Characters.Ui;
using OpenMascotAI.Characters.Vrm.Motion;
using OpenMascotAI.GUI;
using OpenMascotAI.Layout;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;

using OpenMascotAI.GUI.Log;
using OpenMascotAI.GUI.Satellite;
namespace OpenMascotAI.Live2D
{
    /// <summary>
    /// Live2D 표정·모션 파사드(캐릭터 교체 대응). 현재 캐릭터(LoadedCharacter)의 매니페스트 슬롯과
    /// MotionEngine을 소비한다. CharacterHost.CharacterChanged에서 재바인드.
    /// </summary>
    public partial class EmotialController : MonoBehaviour
    {
        /// <summary>씬의 감정 이미지(ThinkCharacterImage). 카드 뷰가 없을 때의 폴백 표시 경로.</summary>
        [Tooltip("캐릭터 이모션 이미지 설정")] [SerializeField]
        private Image thinkBalloonImage;
        /// <summary>thinkBalloonImage 접근자(베이커·설치기 배선용).</summary>
        public Image ThinkBalloonImage { get => thinkBalloonImage; set => thinkBalloonImage = value; }

        /// <summary>SDK 우선순위와 동일 값. 기존 호출부 호환용 — 내부에서 MotionPriority로 변환.</summary>
        public enum EmotePriority { None = 0, Idle = 1, Normal = 2, Force = 3 }

        // 감정 문자열 → 매니페스트 슬롯(null = 표정 없음/Idle). 구 EmotionMap과 동일 대응.
        static readonly Dictionary<string, string> EmotionToSlot = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Angry", EmotionSlots.Angry }, { "Fear", EmotionSlots.Sad }, { "Sad", EmotionSlots.Sad },
            { "Happy", EmotionSlots.Happy }, { "Tender", EmotionSlots.Happy }, { "Loading", EmotionSlots.Loading },
            { "Idle", null }, { "Neutral", null },
        };

        private GameManager _gameManager;
        private PanelManager _panelManager;      // 패널 상태(카드 차단 판정·ThinkPanel)
        private LogController _logController;    // 내장 감정 스프라이트 원천
        private CharacterHost _host;             // 캐릭터 교체 이벤트 원천
        private LoadedCharacter _character;      // 현재 캐릭터(Bind로 교체) — null이면 IsReady false
        private string _pendingEmotion;   // 로드 중 도착한 마지막 감정 — 교체 완료 후 1회 재적용
        private bool _pendingUpdateCard = true;   // _pendingEmotion과 짝 — 안내의 표정 리셋(updateCard:false)이 재적용에서 카드를 켜지 않게
        private string _lastBalloonSlot;  // 지금 카드에 올려 둔 슬롯(표시 중일 때만 유효) — SyncEmotionCard의 Show에서만 대입; 슬롯 이미지 변경/캐릭터 교체 재적용 근거
        private string _balloonSlotWanted;  // 띄워야 할 슬롯(스펙 2026-09-16 표시 소유권 §2.1). null이면 띄우지 않는다
        private ThinkBalloonView _balloonView;   // 지연 해석 — 설치기가 Awake 뒤에 붙인다
        private bool _balloonViewWarned;         // 폴백 경고 1회만

        /// <summary>표정·모션 API를 받을 수 있는 상태인가(캐릭터 로드·드라이버 바인드 완료). false면 감정은 보류(_pendingEmotion), 모션은 무시.</summary>
        public bool IsReady => _character != null && _character.Root != null &&
                               (_character.Kind == CharacterKind.Vrm
                                   ? _character.VrmDriver != null && _character.VrmDriver.IsBound
                                   : _character.Driver != null && _character.Expression != null);   // 로더 불변식 — 표정 경로가 무조건 읽는 참조

        /// <summary>매니저 참조 해석 + 폴백 이미지의 preserveAspect 보정.</summary>
        private void Awake()
        {
            _gameManager = GameManager.Instance;
            _panelManager = _gameManager != null ? _gameManager.PanelManager : null;
            _logController = _gameManager != null ? _gameManager.LogController : null;

            // 씬의 ThinkCharacterImage는 preserveAspect=false(256×256) — 임의 비율의 사용자 이미지가 늘어난다.
            // 내장 루시아(614×543)도 그동안 가로로 늘어져 있었으므로 폭이 살짝 줄어 보인다(스펙 §4.2, 스모크 §8-3).
            // 카드 도입 후엔 ThinkBalloonView.EnsureBuilt가 같은 값을 다시 걸지만(값이 같아 무해),
            // View가 없는 폴백 경로를 위해 여기 남긴다.
            if (thinkBalloonImage != null) thinkBalloonImage.preserveAspect = true;
        }

        /// <summary>CharacterHost 이벤트 구독 후 현재 캐릭터에 즉시 바인드.</summary>
        private void Start()
        {
            _host = _gameManager != null ? _gameManager.CharacterHost : null;
            if (_host == null) { DebugLog.Verbose("[EmotialController] CharacterHost 없음"); return; }
            _host.CharacterChanged += Bind;
            _host.EmotionImageChanged += OnEmotionImageChanged;
            Bind(_host.Current);
        }

        /// <summary>CharacterHost 이벤트 구독 해제.</summary>
        private void OnDestroy()
        {
            if (_host == null) return;
            _host.CharacterChanged -= Bind;
            _host.EmotionImageChanged -= OnEmotionImageChanged;
        }

        /// <summary>캐릭터 교체 시 재바인드(CharacterHost.CharacterChanged): 이전 캐릭터의 클립 참조·에스컬레이션·오버라이드를 전부 버리고,
        /// 로드 중 보류된 감정을 1회 재적용하며, 카드가 떠 있으면 새 캐릭터의 슬롯 이미지로 갈아 끼운다. null도 허용(캐릭터 없음).</summary>
        public void Bind(LoadedCharacter character)
        {
            _character = character;
            // 이전 캐릭터의 VrmMotionSet은 CharacterHost.Adopt에서 이미 Dispose됐다 — 남은 클립 참조는 전부 폐기물이다.
            // 특히 _loadingLoopClip은 Update가 다시 재생하려 들므로 반드시 여기서 끊는다. 감정도 새 캐릭터 기준으로 다시 판정한다.
            _lastIdleClip = null; _lastTouchClip = null; _lastSensitiveFile = null; _loadingLoopClip = null; _loadingReviveAt = 0f; _noLoadingClips = false; _moodBucket = "neutral";
            _escalation.Clear(); _touchExprRestore = null;
            if (_pendingEmotion != null && IsReady) { var e = _pendingEmotion; var card = _pendingUpdateCard; _pendingEmotion = null; _pendingUpdateCard = true; UpdateLive2DExpression(e, card); }
            if (_lastBalloonSlot != null && IsThinkPanelActive()) ApplyBalloonSprite(_lastBalloonSlot);
        }

        // ── 모션 ─────────────────────────────────────────────────────────
        /// <summary>2D 클립 재생(MotionPlayer 큐·우선순위 규약). 3D 캐릭터·미준비·null 클립이면 무시. 3D는 VrmDriver.PlayMotion을 직접 쓴다.</summary>
        public void PlayMotion(MotionClipData clip, EmotePriority priority = EmotePriority.Force, bool loop = false, float speed = 1f)
        {
            if (_character != null && _character.Kind == CharacterKind.Vrm) return;   // 2B
            if (!IsReady) { DebugLog.Verbose("[EmotialController] 캐릭터 미준비 — 모션 무시"); return; }
            if (clip == null) { DebugLog.Verbose("[EmotialController] 재생할 클립이 null"); return; }
            _character.Driver.Player.Play(clip, (MotionPriority)(int)priority, loop, Mathf.Max(0.01f, speed), Time.time);
        }

        /// <summary>터치 전체 랜덤(전신). 파츠 미매핑 폴백 경로.</summary>
        public void PlayMotion()
        {
            if (_character != null && _character.Kind == CharacterKind.Vrm) return;   // 2B
            PlayMotion(PickRandom(_character?.Manifest?.touchMotions));
        }

        /// <summary>
        /// 터치 모션 억제(스펙 §8-2). 매핑 창의 "캐릭터에서 고르기"처럼 클릭을 다른 용도로 가로채는
        /// 동안 켠다 — 부위를 고르려고 누른 클릭에 모션이 딸려 나오면 고른 부위가 화면에서 사라진다.
        /// </summary>
        public bool SuppressTouch { get; set; }

        /// <summary>
        /// 캐릭터가 대화 중(응답 대기·발화)인가 — 그동안은 대기 모션·터치 반응을 쉰다(2026-10-07 제보: 대화 중 대기·터치 모션이
        /// 립싱크·감정 반응 모션 위에 겹쳐 어색하다). 판정은 ServerClient.IsInConversation 하나를 쓴다(시스템 안내 억제와 같은 상태).
        /// ServerClient가 없으면(에디터 단독) 대화 중이 아니다.
        /// </summary>
        bool InConversation => _gameManager != null && _gameManager.ServerClient != null && _gameManager.ServerClient.IsInConversation;

        // ── VRM 기본 세트 선택 상태(스펙 §7) ─────────────────────────────
        /// <summary>현재 감정 버킷(neutral/happy/sad/angry/loading). 대기 풀 선택과 전환 반응에 쓴다.</summary>
        string _moodBucket = "neutral";
        IVrmMotionClip _lastIdleClip;    // 직전 대기 클립 — 연속 반복 회피(Pick의 exclude)
        IVrmMotionClip _lastTouchClip;   // 직전 터치 클립 — 연속 반복 회피
        string _lastSensitiveFile;   // 2D 민감 단계 클립 연타 중 같은 파일 반복 회피(스펙 2026-09-09 §4-4)
        readonly OpenMascotAI.Characters.TouchEscalation _escalation = new OpenMascotAI.Characters.TouchEscalation();   // 민감 부위 연타 단계(0..2) 판정
        /// <summary>민감 반응 표정 오버라이드 전의 키(VRM). null = 오버라이드 없음.</summary>
        string _touchExprRestore;
        /// <summary>로딩 중 걸어 둔 루프 클립. 감정이 바뀔 때 이걸 먼저 멈춰야 이후 감정 반응이 막히지 않는다.</summary>
        IVrmMotionClip _loadingLoopClip;
        /// <summary>루프가 밀려난 뒤 되살릴 시각(Time.time). 0 = 예약 없음.</summary>
        float _loadingReviveAt;
        /// <summary>터치가 끝나자마자 루프를 붙이면 딱 이어져 어색하다 — 한 박자 쉬고 되살린다.</summary>
        const float LoadingReviveDelay = 0.6f;
        /// <summary>이 모션 세트엔 로딩 클립이 없다고 확인됨. 없는 풀을 0.6초마다 다시 뒤지지 않으려는 캐시 — 캐릭터가 바뀌면 Bind가 되돌린다.</summary>
        bool _noLoadingClips;

        /// <summary>모션마다 재생 속도를 조금씩 흔들어 반복감을 줄인다(스펙 §6).</summary>
        static float VariedSpeed() => Random.Range(0.92f, 1.08f);

        /// <summary>모션마다 크기도 조금씩 흔든다(스펙 §6). 가중치를 낮추면 VrmDriver가 안식 자세 쪽으로 섞어 같은 모션이 작게 나온다.
        /// 하한 0.85 — 더 낮추면 반복감보다 "동작이 죽은" 느낌이 먼저 온다.</summary>
        static float VariedAmplitude() => Random.Range(0.85f, 1f);

        /// <summary>
        /// 좌우 반전 재생 여부. 판단은 <see cref="OpenMascotAI.Characters.Vrm.VrmBoneGroups.ShouldMirrorTouch"/>가 한다 —
        /// "오른쪽을 만졌나"만 보면 안 되고 "클립을 실제로 어느 폴더에서 골랐나"를 함께 봐야 한다.
        /// 왼쪽 기준으로 저작된 건 touch/arm·touch/leg뿐이고, general에는 오른팔 기준 클립(wave)이 섞여 있어
        /// arm 폴더가 비어 general로 흘러간 순간 뒤집으면 반대쪽 팔이 움직인다.
        /// 이 컨트롤러는 Assembly-CSharp이라 테스트가 참조할 수 없으므로 판단은 Characters 어셈블리에 둔다
        /// (TouchFolderOf·MoodBucketOf와 같은 선례).
        /// </summary>
        static bool ShouldMirror(string sourceBucket, string partId)
            => OpenMascotAI.Characters.Vrm.VrmBoneGroups.ShouldMirrorTouch(sourceBucket, partId);

        /// <summary>partId → 기본 세트 터치 폴더. 그룹 토큰이면 바로 접고, 아니면 본 이름으로 보고 그룹을 찾는다.</summary>
        static string TouchFolderFor(string partId)
        {
            foreach (var g in OpenMascotAI.Characters.Vrm.VrmBoneGroups.All)
                if (string.Equals(g, partId, System.StringComparison.Ordinal))
                    return OpenMascotAI.Characters.Vrm.VrmBoneGroups.TouchFolderOf(g);
            return OpenMascotAI.Characters.Vrm.VrmBoneGroups.TouchFolderOf(
                OpenMascotAI.Characters.Vrm.VrmBoneGroups.GroupOf(BoneOf(partId)));
        }

        /// <summary>본 이름 → HumanBodyBones. 실패하면 LastBone(→ GroupOf가 null → general 폴백).</summary>
        static HumanBodyBones BoneOf(string partId)
        {
            if (string.IsNullOrEmpty(partId)) return HumanBodyBones.LastBone;
            return System.Enum.TryParse(partId, out HumanBodyBones b) ? b : HumanBodyBones.LastBone;
        }

        /// <summary>매 프레임: 감정 카드 동기화 + 로딩 루프 유지. 로딩 루프의 불변식·되살리기
        /// 로직은 EmotialController.Loading.cs의 TickLoadingLoop로 옮겼다.</summary>
        private void Update()
        {
            SyncEmotionCard();   // 카드 표시는 매 프레임 원하는 상태와 실제를 맞춘다 — 값이 같으면 패널 activeSelf 확인과 문자열 비교뿐
            TickLoadingLoop();
        }

        /// <summary>파츠별 터치: 파츠 ID(2D 드로어블 이름/3D 본 그룹) → 매니페스트 파츠 그룹 → 그룹 모션 랜덤 → 없으면 터치 전체 랜덤.
        /// 대화 중(<see cref="InConversation"/>)에는 반응하지 않는다 — 민감 연타 단계도 올리지 않는다.</summary>
        public void PlayTouch(string partId)
        {
            if (SuppressTouch) return;
            if (InConversation) { DebugLog.Verbose("[EmotialController] 대화 중 — 터치 반응 생략"); return; }
            if (!IsReady) return;
            var group = FindPartGroup(partId);
            // 민감 부위 판정: 3D는 그룹 토큰, 2D는 매핑된 그룹 이름이 토큰이다(매니페스트 Normalize가 보장)
            string folder = _character.Kind == CharacterKind.Vrm
                ? TouchFolderFor(partId)
                : OpenMascotAI.Characters.Vrm.VrmBoneGroups.TouchFolderOf(group != null ? group.name : null);
            bool sensitive = OpenMascotAI.Characters.Vrm.VrmBoneGroups.IsSensitiveFolder(folder);
            int stage = sensitive ? _escalation.OnTouch(folder, Time.time) : 0;

            if (_character.Kind == CharacterKind.Vrm)
            {
                var set = _character.VrmMotions; var m = _character.Manifest;
                IVrmMotionClip vclip = null; string vsource = null;
                if (set != null)
                {
                    if (sensitive) { vclip = set.PickSensitiveUnion(group?.motions, folder, stage, m?.builtinDisabled, Rand, _lastTouchClip); vsource = folder; }
                    else vclip = set.PickUnion(group != null ? group.motions : m?.touchMotions, set.DefaultTouchByPart, folder,
                                               OpenMascotAI.Characters.Vrm.VrmBoneGroups.TouchGeneral, set.DefaultTouch, m?.builtinDisabled, Rand, _lastTouchClip, out vsource);
                }
                if (vclip != null) { _lastTouchClip = vclip; _character.VrmDriver.PlayMotion(vclip, VrmMotionPriority.Force, false, VariedSpeed(), VariedAmplitude(), ShouldMirror(vsource, partId)); }
                else _character.VrmDriver.PlayTouchReaction();   // 모션 전무 → 끄덕
                if (sensitive) ApplySensitiveExpression(stage);
                return;
            }

            var files = group != null ? group.motions : null;
            MotionClipData clip = null;
            if (sensitive)
            {
                // 민감(스펙 2026-09-09 §4-4): 로드된 파일 중 단계(s0_/s1_/s2_ 토큰) 픽 → 없으면 절차 폴백. 얼굴(홍조·눈썹)은 클립 안에 있다.
                var file = OpenMascotAI.Characters.AutoGen.Live2DAutoSet.PickStagedFile(LoadedFiles(files), stage, Rand, _lastSensitiveFile);
                if (file != null && _character.Motions.TryGetValue(file, out var staged)) { clip = staged; _lastSensitiveFile = file; }
            }
            else clip = PickRandom(files);
            if (clip != null)
            {
                if (sensitive) _character.Driver.StopTouchReaction();   // 직전 클릭의 절차 폴백이 아직 돌고 있으면 클립 위에 겹치지 않게 끝낸다
                PlayMotion(clip);
            }
            else if (!sensitive) PlayMotion();   // 미매핑 파츠/그룹 모션 없음 → 전신 랜덤(기존 폴백)
            // 민감인데 클립이 없음(생성 실패·체크 해제·미보충) → 절차 반응(비틀림+도리도리+얼굴+홍조). 전신 랜덤 폴백은 반응 취지에 안 맞아 쓰지 않는다
            else _character.Driver.StartTouchReaction(stage);
        }

        /// <summary>접두사 중복 시 먼저 정의된 그룹 우선(구 CharacterProfile.FindGroup 규약 계승).</summary>
        PartGroup FindPartGroup(string id)
        {
            var m = _character?.Manifest;
            if (m?.partGroups == null || string.IsNullOrEmpty(id)) return null;
            foreach (var g in m.partGroups)
            {
                if (g.bones != null && System.Array.IndexOf(g.bones, id) >= 0) return g;
                if (g.drawableIdPrefixes == null) continue;
                foreach (var prefix in g.drawableIdPrefixes)
                    if (!string.IsNullOrEmpty(prefix) && id.StartsWith(prefix, StringComparison.Ordinal)) return g;
            }
            return null;
        }

        /// <summary>대기 모션 1회(ActionManager 타이머가 부른다). 3D는 현재 mood 버킷의 합집합 픽(Idle 우선순위), 2D는 mood로 거른 매니페스트 idle 목록에서 랜덤.
        /// 대화 중(<see cref="InConversation"/>)이면 그 회차는 건너뛴다 — 타이머는 그대로 돌아 다음 간격에 다시 온다.</summary>
        public void RandomIdleMotion()
        {
            if (InConversation) { DebugLog.Verbose("[EmotialController] 대화 중 — 대기 모션 건너뜀"); return; }
            if (_character != null && _character.Kind == CharacterKind.Vrm)
            {
                if (!IsReady) return;
                var set = _character.VrmMotions;
                var vclip = set?.PickUnion(_character.Manifest?.idleMotions, set.DefaultIdleByMood, _moodBucket, "neutral",
                                           set.DefaultIdle, _character.Manifest?.builtinDisabled, Rand, _lastIdleClip, out _);
                if (vclip != null) { _lastIdleClip = vclip; _character.VrmDriver.PlayMotion(vclip, VrmMotionPriority.Idle, false, VariedSpeed(), VariedAmplitude()); }
                else DebugLog.Verbose("[EmotialController] VRM 대기 모션 없음");
                return;
            }
            // 2026-08-29 2차: 대기 목록을 현재 mood로 좁힌다(감정별 대기 선택). 체크리스트가 목록을 정하므로 출처 필터는 없다(스펙 2026-09-09 §4-1).
            var idleFiles = OpenMascotAI.Characters.AutoGen.Live2DAutoSet.FilterIdleByMood(_character?.Manifest?.idleMotions, _moodBucket);
            var clip = PickRandom(idleFiles);
            if (clip == null) { DebugLog.Verbose("[EmotialController] 대기 모션 없음"); return; }
            PlayMotion(clip);
        }

        /// <summary>
        /// 화면에 남는 캐릭터의 모션 정지(설정창 열기 등). 2D는 <see cref="MotionPlayer.FadeOutAll"/> — 즉시 정지(StopAll)는 그 순간의
        /// 파라미터(입 벌림·눈 감김)가 ParameterStore 기준선에 남아 다음 모션까지 굳는다(2026-09-10 실측: 대기 모션 중 우클릭 → 설정).
        /// </summary>
        public void StopMotion()
        {
            if (_character != null && _character.Kind == CharacterKind.Vrm) { if (IsReady) _character.VrmDriver.StopAllMotions(); return; }
            if (IsReady) _character.Driver.Player.FadeOutAll(Time.time);
        }

        /// <summary>VrmMotionSet.Pick용 난수 — Pick이 후보 수로 나머지 연산해 고르므로 큰 난수를 넘긴다.</summary>
        static int Rand() => Random.Range(0, 1 << 20);

        /// <summary>목록 중 모션 사전에 실제로 로드된 파일만(누락 파일이 단계 픽에 뽑혀 무반응이 되지 않게).</summary>
        string[] LoadedFiles(string[] files)
        {
            if (!IsReady || files == null || files.Length == 0) return null;
            var loaded = new List<string>(files.Length);
            foreach (var f in files) if (!string.IsNullOrEmpty(f) && _character.Motions.ContainsKey(f)) loaded.Add(f);
            return loaded.ToArray();
        }

        /// <summary>2D: 목록 중 로드된 클립에서 균등 랜덤. 없으면 null.</summary>
        MotionClipData PickRandom(string[] files)
        {
            if (!IsReady || files == null || files.Length == 0) return null;
            // 로드된 것만 후보(파일 누락분 제외)
            var loaded = new List<MotionClipData>(files.Length);
            foreach (var f in files) if (_character.Motions.TryGetValue(f, out var c)) loaded.Add(c);
            return loaded.Count == 0 ? null : loaded[Random.Range(0, loaded.Count)];
        }

    }
}
