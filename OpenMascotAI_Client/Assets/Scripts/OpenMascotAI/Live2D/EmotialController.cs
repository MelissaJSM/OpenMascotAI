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
    public class EmotialController : MonoBehaviour
    {
        [Tooltip("캐릭터 이모션 이미지 설정")] [SerializeField]
        private Image thinkBalloonImage;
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
        private PanelManager _panelManager;
        private LogController _logController;
        private CharacterHost _host;
        private LoadedCharacter _character;
        private string _pendingEmotion;   // 로드 중 도착한 마지막 감정 — 교체 완료 후 1회 재적용
        private bool _pendingUpdateCard = true;   // _pendingEmotion과 짝 — 안내의 표정 리셋(updateCard:false)이 재적용에서 카드를 켜지 않게
        private string _lastBalloonSlot;  // 지금 카드에 올려 둔 슬롯(표시 중일 때만 유효) — SyncEmotionCard의 Show에서만 대입; 슬롯 이미지 변경/캐릭터 교체 재적용 근거
        private string _balloonSlotWanted;  // 띄워야 할 슬롯(스펙 2026-09-16 표시 소유권 §2.1). null이면 띄우지 않는다
        private ThinkBalloonView _balloonView;   // 지연 해석 — 설치기가 Awake 뒤에 붙인다
        private bool _balloonViewWarned;         // 폴백 경고 1회만

        public bool IsReady => _character != null && _character.Root != null &&
                               (_character.Kind == CharacterKind.Vrm
                                   ? _character.VrmDriver != null && _character.VrmDriver.IsBound
                                   : _character.Driver != null && _character.Expression != null);   // 로더 불변식 — 표정 경로가 무조건 읽는 참조

        /// <summary>감정 카드. 설치기(UiRuntimeBootstrap)가 EmotialController.Awake보다 늦게 붙일 수 있어 지연 해석한다.</summary>
        private ThinkBalloonView BalloonView
        {
            get
            {
                if (_balloonView != null) return _balloonView;
                if (_panelManager == null) return null;
                var go = _panelManager.Panels[(int)UISettingEnums.PanelsEnum.ThinkPanel];
                _balloonView = go != null ? go.GetComponent<ThinkBalloonView>() : null;
                if (_balloonView == null && go != null && !_balloonViewWarned)
                {
                    // 설치기는 FindRect로, 여기는 PanelManager.Panels로 같은 오브젝트를 찾는다 —
                    // 둘이 어긋나면 카드 없이 조용히 옛 경로로 도는 것을 막는다.
                    _balloonViewWarned = true;
                    Debug.LogWarning("[EmotialController] ThinkBalloonView 없음 — 배경 카드 없이 옛 경로로 표시한다");   // loc-ignore
                }
                return _balloonView;
            }
        }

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

        private void Start()
        {
            _host = _gameManager != null ? _gameManager.CharacterHost : null;
            if (_host == null) { DebugLog.Verbose("[EmotialController] CharacterHost 없음"); return; }
            _host.CharacterChanged += Bind;
            _host.EmotionImageChanged += OnEmotionImageChanged;
            Bind(_host.Current);
        }

        private void OnDestroy()
        {
            if (_host == null) return;
            _host.CharacterChanged -= Bind;
            _host.EmotionImageChanged -= OnEmotionImageChanged;
        }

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

        // ── VRM 기본 세트 선택 상태(스펙 §7) ─────────────────────────────
        /// <summary>현재 감정 버킷(neutral/happy/sad/angry/loading). 대기 풀 선택과 전환 반응에 쓴다.</summary>
        string _moodBucket = "neutral";
        IVrmMotionClip _lastIdleClip;
        IVrmMotionClip _lastTouchClip;
        string _lastSensitiveFile;   // 2D 민감 단계 클립 연타 중 같은 파일 반복 회피(스펙 2026-09-09 §4-4)
        readonly OpenMascotAI.Characters.TouchEscalation _escalation = new OpenMascotAI.Characters.TouchEscalation();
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

        /// <summary>
        /// 불변식 하나만 지킨다: <b>감정이 loading인 동안 아무것도 안 돌고 있으면 로딩 루프를 건다.</b>
        /// 되살리기(터치가 Force로 루프를 밀어낸 뒤 복귀)와 최초 걸기(감정 전환 순간 터치가 재생 중이라 반응이
        /// 거절돼 루프가 아예 안 걸린 경우)를 한 규칙으로 덮는다 — 규칙 둘이 각자 절반씩 막는 것보다 안전하다.
        /// 터치가 루프를 밀어내는 것 자체는 의도된 동작(기다리는 동안 찔러 볼 수 있어야 한다)이고, 여기서 되돌린다.
        /// 평상시(로딩 아님) 비용은 SyncEmotionCard의 activeSelf 몇 회 + 문자열 비교 1회, 그리고 필드 문자열 비교 1회.
        /// 폐기된 클립을 재생하지 않도록 IsReady와 Bind의 상태 초기화로 이중 방어한다.
        /// </summary>
        private void Update()
        {
            SyncEmotionCard();   // 카드 표시는 매 프레임 원하는 상태와 실제를 맞춘다 — 값이 같으면 패널 activeSelf 확인과 문자열 비교뿐
            if (_moodBucket != "loading") return;                    // 대기 중이 아닐 때의 전체 비용
            if (!IsReady || _character.Kind != CharacterKind.Vrm) { _loadingLoopClip = null; _loadingReviveAt = 0f; return; }
            if (_character.VrmDriver.IsMotionPlaying) { _loadingReviveAt = 0f; return; }
            if (_loadingLoopClip == null && _noLoadingClips) return;  // 풀이 빈 게 확정 — 0.6초마다 헛되이 다시 뒤지지 않는다
            if (_loadingReviveAt <= 0f) { _loadingReviveAt = Time.time + LoadingReviveDelay; return; }   // 터치 직후 딱 붙지 않게 한 박자
            if (Time.time < _loadingReviveAt) return;
            _loadingReviveAt = 0f;
            var clip = _loadingLoopClip ?? PickLoadingLoop();
            if (clip == null) return;   // PickLoadingLoop이 _noLoadingClips를 세워 다음 프레임부터 위에서 걸러진다
            _loadingLoopClip = clip;
            _character.VrmDriver.PlayMotion(clip, VrmMotionPriority.Normal, true, VariedSpeed());
        }

        /// <summary>로딩 루프 후보 1개. 풀이 비어 있으면 그 사실을 캐시해 이후 프레임에서 다시 고르지 않는다.</summary>
        IVrmMotionClip PickLoadingLoop()
        {
            var set = _character.VrmMotions;
            // 반응과 같은 합집합 규칙(스펙 2026-09-09 모션 체크리스트 §4-2) — 체크한 react_loading 파일 ∪ 켜진 내장 react/loading.
            var loadingFiles = OpenMascotAI.Characters.AutoGen.Live2DAutoSet.FilterReactByMood(_character.Manifest?.reactMotions, "loading");
            var clip = set?.PickUnion(loadingFiles, set.DefaultReactByMood, "loading", null, null,
                                      _character.Manifest?.builtinDisabled, Rand, null, out _);
            if (clip != null) return clip;
            _noLoadingClips = true;
            return null;
        }

        /// <summary>로딩 루프 해제(감정 변경·표정 해제·캐릭터 교체 공통). 걸려 있으면 멈추고 참조를 놓는다.</summary>
        void StopLoadingLoop()
        {
            if (_loadingLoopClip == null) { _loadingReviveAt = 0f; return; }
            _loadingLoopClip = null; _loadingReviveAt = 0f;
            // 루프를 멈추지 않으면 CurrentPriority >= p로 이후 모든 감정 반응이 막힌다.
            if (IsReady && _character.Kind == CharacterKind.Vrm) _character.VrmDriver.StopAllMotions();
        }

        /// <summary>파츠별 터치: 파츠 ID(2D 드로어블 이름/3D 본 그룹) → 매니페스트 파츠 그룹 → 그룹 모션 랜덤 → 없으면 터치 전체 랜덤.</summary>
        public void PlayTouch(string partId)
        {
            if (SuppressTouch) return;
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

        /// <summary>민감 반응 표정(스펙 §5): 0·1단계 창피(oma:shy), 2단계 angry 슬롯(없으면 shy).
        /// 모션 종료(MotionEnded) 시 원래 키로 복귀 — 구독은 오버라이드 중에만 유지한다.</summary>
        void ApplySensitiveExpression(int stage)
        {
            var d = _character.VrmDriver;
            var angry = _character.Manifest != null ? _character.Manifest.ExpressionFor(EmotionSlots.Angry) : "";
            var key = stage >= 2 && !string.IsNullOrEmpty(angry) ? angry : OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.ShyKey;
            if (_touchExprRestore == null)   // 연타 중엔 최초의 원래 키만 기억
            {
                _touchExprRestore = d.CurrentEmotionKey ?? "";
                d.MotionEnded += RestoreTouchExpression;
            }
            d.SetEmotionKey(key);
        }

        void RestoreTouchExpression(IVrmMotionClip _)
        {
            if (_touchExprRestore == null) return;
            if (IsReady && _character.Kind == CharacterKind.Vrm)
            {
                _character.VrmDriver.SetEmotionKey(_touchExprRestore);
                _character.VrmDriver.MotionEnded -= RestoreTouchExpression;
            }
            _touchExprRestore = null;
        }

        /// <summary>감정이 새로 확정되면 터치 표정 오버라이드는 끝난 것 — 대기 중인 복귀를 취소한다.
        /// 취소하지 않으면 반응 모션이 끝날 때 터치 '이전'의 낡은 키가 새 감정을 덮어쓴다(2026-08-28 최종 리뷰 #1).</summary>
        void CancelTouchExpressionOverride()
        {
            if (_touchExprRestore == null) return;
            if (IsReady && _character.Kind == CharacterKind.Vrm)
                _character.VrmDriver.MotionEnded -= RestoreTouchExpression;
            _touchExprRestore = null;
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

        public void RandomIdleMotion()
        {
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

        MotionClipData PickRandom(string[] files)
        {
            if (!IsReady || files == null || files.Length == 0) return null;
            // 로드된 것만 후보(파일 누락분 제외)
            var loaded = new List<MotionClipData>(files.Length);
            foreach (var f in files) if (_character.Motions.TryGetValue(f, out var c)) loaded.Add(c);
            return loaded.Count == 0 ? null : loaded[Random.Range(0, loaded.Count)];
        }

        // ── 표정 ─────────────────────────────────────────────────────────
        public void UpdateLive2DExpression(string emotion) => UpdateLive2DExpression(emotion, updateCard: true);

        /// <summary>표정 갱신. <paramref name="updateCard"/>가 false면 표정만 바꾸고 감정 카드 슬롯(_balloonSlotWanted)은
        /// 건드리지 않는다 — 시스템 안내가 표정을 Idle로 되돌릴 때 카드가 "평상"으로 바뀌지 않게(스펙 2026-09-16 표시 소유권 §2.1).</summary>
        public void UpdateLive2DExpression(string emotion, bool updateCard)
        {
            DebugLog.Verbose($"감정 결과 : {emotion}");
            if (!IsReady) { _pendingEmotion = emotion; _pendingUpdateCard = updateCard; return; }

            var slot = !string.IsNullOrEmpty(emotion) && EmotionToSlot.TryGetValue(emotion, out var s0) ? s0 : null;
            if (_character.Kind == CharacterKind.Vrm)
            {
                var key = slot != null ? _character.Manifest.ExpressionFor(slot) : "";
                // 로딩 슬롯이 비어 있으면 합성 로딩 표정 — 기존 캐릭터(재매핑 전)도 로딩 중 무표정이 되지 않게(2026-08-22).
                if (slot == EmotionSlots.Loading && string.IsNullOrEmpty(key)) key = OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.LoadingKey;
                _character.VrmDriver.SetEmotionKey(key);
                CancelTouchExpressionOverride();   // 새 감정이 터치 표정 오버라이드를 대체 — 낡은 복귀 예약을 지운다
                var mood = DefaultVrmaScan.MoodBucketOf(slot);
                if (mood != _moodBucket)
                {
                    _moodBucket = mood;
                    StopLoadingLoop();   // 로딩 루프가 걸려 있었다면 먼저 멈춘다 — 안 그러면 이후 모든 감정 반응이 막힌다
                    // "로딩 클립 없음" 캐시는 로딩 구간마다 한 번씩만 유효하다 — 로딩에 들어설 때 풀어 준다.
                    // 안 풀면 매핑 창에서 react_loading 파일·내장을 켜도 캐릭터를 갈아 끼우기 전까지 반영되지 않는다.
                    if (mood == "loading") _noLoadingClips = false;

                    // 전환 순간 반응(스펙 §7 + 2026-09-09 모션 체크리스트 §4-2): 매니페스트 반응 목록의 체크 파일 ∪
                    // 켜진 내장 react/<mood>. 비면 표정만 바뀐다.
                    var set = _character.VrmMotions;
                    var reactFiles = OpenMascotAI.Characters.AutoGen.Live2DAutoSet.FilterReactByMood(_character.Manifest?.reactMotions, mood);
                    var rclip = set?.PickUnion(reactFiles, set.DefaultReactByMood, mood, null, null,
                                               _character.Manifest?.builtinDisabled, Rand, null, out _);
                    if (rclip != null)
                    {
                        bool loop = mood == "loading";   // 로딩만 루프 — 대기가 몇 초든 계속 움직인다
                        _character.VrmDriver.PlayMotion(rclip, VrmMotionPriority.Normal, loop, VariedSpeed(), VariedAmplitude());
                        if (loop) { _loadingLoopClip = rclip; _loadingReviveAt = 0f; }
                    }
                }
            }
            else
            {
                int index = -1;
                if (slot != null && _character.SlotToIndex.TryGetValue(slot, out var i)) index = i;
                _character.Expression.CurrentExpressionIndex = index;   // -1 = 표정 없음(구 Live2DList.Idle)

                // 2026-08-29: 2D도 VRM과 대칭으로 mood 전환 순간 반응 모션을 1회 재생한다. Update()의 로딩 루프는
                // "_character.Kind != Vrm이면 즉시 리턴"하는 가드가 있어 _moodBucket="loading"이 되어도 2D에는 영향이 없다.
                // 2026-08-29 2차: oma_react_loading이 생겨 loading 전환 제외를 없앴다 — 클립이 없는 기존 캐릭터는
                // PickReactFile이 null을 돌려주므로 그대로 안전하다.
                var mood = DefaultVrmaScan.MoodBucketOf(slot);
                if (mood != _moodBucket)
                {
                    _moodBucket = mood;
                    var reactFiles = _character.Manifest?.reactMotions;
                    var pick = OpenMascotAI.Characters.AutoGen.Live2DAutoSet.PickReactFile(reactFiles, mood);
                    if (pick != null && _character.Motions.TryGetValue(pick, out var reactClip))
                        PlayMotion(reactClip);   // 기본값 Force·비루프
                }
            }

            // 카드는 여기서 띄우지 않는다 — 원하는 슬롯만 적고, 표시·숨김은 SyncEmotionCard가 매 프레임 맞춘다
            // (창 열림·설정 토글을 여기서 보면 창을 닫을 때 되돌릴 경로가 없다 — 스펙 2026-09-16 표시 소유권 §1).
            if (updateCard && !string.IsNullOrEmpty(emotion)) _balloonSlotWanted = EmotionImageSlots.SlotFor(emotion);
        }

        /// <summary>대화 종료 — 카드를 내린다(실제 숨김은 같은 프레임의 SyncEmotionCard).</summary>
        public void ClearEmotionCard() => _balloonSlotWanted = null;

        /// <summary>
        /// 원하는 슬롯(_balloonSlotWanted) vs 지금 떠 있는 슬롯을 EmotionCardGate로 비교해 필요한 것만 한다.
        /// 창(설정·로그)이 열려 있거나 설정 토글이 꺼져 있으면 목표는 "없음"이다.
        /// </summary>
        void SyncEmotionCard()
        {
            if (_panelManager == null || S.Current == null) return;
            var panels = _panelManager.Panels;
            bool blocked = panels[(int)UISettingEnums.PanelsEnum.SettingPanel].activeSelf
                        || panels[(int)UISettingEnums.PanelsEnum.LOGPanel].activeSelf;
            var think = panels[(int)UISettingEnums.PanelsEnum.ThinkPanel];
            string shown = think.activeSelf && IsThinkPanelActive() ? _lastBalloonSlot : null;   // 패널이 꺼져 있으면 View를 묻지 않는다(폴백 GetComponent 매 프레임 방지)
            switch (EmotionCardGate.Decide(_balloonSlotWanted, shown, blocked, S.Current.character.thinkBalloon))
            {
                case EmotionCardAction.Show:
                    _lastBalloonSlot = _balloonSlotWanted;
                    var view = BalloonView;
                    if (view != null) view.Show(_balloonSlotWanted, ResolveBalloonSprite(_balloonSlotWanted));
                    else { think.SetActive(true); ApplyBalloonSprite(_balloonSlotWanted); }
                    break;
                case EmotionCardAction.Hide:
                    ThinkBalloonView.HideOrDeactivate(think);
                    break;
            }
        }

        // ── 말풍선 이미지 ────────────────────────────────────────────────
        /// <summary>현재 캐릭터의 슬롯 이미지 → 없으면 내장(LogController.EmotionSprite) — EmotionImageResolver 단일 경로.</summary>
        Sprite ResolveBalloonSprite(string slot)
            => _logController == null ? null : EmotionImageResolver.Resolve(_character, _logController.EmotionSprite, slot);

        /// <summary>카드 안 이미지·테두리 색 교체(등장 재생 없음). View가 없으면 씬 Image에 직접 넣는 옛 경로.</summary>
        void ApplyBalloonSprite(string slot)
        {
            var sprite = ResolveBalloonSprite(slot);
            var view = BalloonView;
            if (view != null) { view.ApplyEmotion(slot, sprite); return; }
            if (thinkBalloonImage != null && sprite != null) thinkBalloonImage.sprite = sprite;
        }

        /// <summary>카드가 떠 있는가. View가 있으면 퇴장 페이드 중을 제외한 실제 표시 여부를 묻는다
        /// (activeSelf는 페이드 0.12초 동안 아직 true다).</summary>
        bool IsThinkPanelActive()
        {
            var view = BalloonView;
            if (view != null) return view.IsShown;
            return _panelManager != null && _panelManager.Panels[(int)UISettingEnums.PanelsEnum.ThinkPanel].activeSelf;
        }

        /// <summary>설정 카드에서 슬롯 이미지가 바뀜 — 그 슬롯을 표시 중이면 즉시 갈아 끼운다.</summary>
        void OnEmotionImageChanged(string slot)
        {
            if (string.IsNullOrEmpty(slot) || slot != _lastBalloonSlot) return;
            if (IsThinkPanelActive()) ApplyBalloonSprite(slot);
        }

        /// <summary>표정 해제(구 ServerClient.SetLive2DIdle의 직접 접근 대체).</summary>
        public void ClearExpression()
        {
            _pendingEmotion = null;
            _pendingUpdateCard = true;
            // 감정 카드(_balloonSlotWanted)는 여기서 건드리지 않는다 — 카드 해제는 PanelManager.ResponseTextEnd → ClearEmotionCard의 계약
            CancelTouchExpressionOverride();   // 표정 해제도 새 감정(없음) 확정과 같은 의미 — 낡은 복귀 예약을 지운다
            // 표정 해제 = 감정 없음(neutral). 로딩 중에 들어오면(서버 대기 취소 등) 루프도 같이 내린다 —
            // 안 그러면 대기가 끝났는데도 루프가 계속 돌며 이후 감정 반응을 전부 막는다.
            _moodBucket = "neutral";
            StopLoadingLoop();
            if (IsReady) { if (_character.Kind == CharacterKind.Vrm) _character.VrmDriver.ClearEmotion(); else _character.Expression.CurrentExpressionIndex = -1; }
        }
    }
}
