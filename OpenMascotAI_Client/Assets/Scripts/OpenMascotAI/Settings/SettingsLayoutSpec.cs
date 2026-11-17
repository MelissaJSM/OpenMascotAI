// ──────────────────────────────────────────────────────────────────────────────
// Settings/SettingsLayoutSpec.cs
// 설정 창 카드 순서의 단일 진실(스펙 2026-10-07 settings-tab-reorder §2, 2026-10 탭 재구성 — 스펙 2026-10-16 character-app-ui §2-5).
// 위→아래 = 처음에 꼭 만지는 것 → 자주 켜고 끄는 것 → 한 번 맞추면 안 보는 것. 씬이 굽는 여섯 탭(캐릭터 Menu·그래픽 Graphic·소리·마이크 Voice·
// 서버 연결 Monitoring·일반 Etc·잠금 Lock)의 카드 순서와, 탭을 합치며 옮기는 카드(CardMoves)·지우는 옛 페이지(RetiredPages)·탭 이름(Tab*)·
// 씬·프리팹 글자 바꾸기(SceneTexts·WindowTitles·PrefabTexts)·'설정 초기화' 빨간 카드 앞 간격, 캐릭터 탭의 3D 보기 카드(CharacterViewCardId — 캐릭터 카드에서
// 떼어 낸다)·행 안 버튼 옮기기(ButtonMoves)·캐릭터·그래픽 탭 글자(캐릭터 앱 C4a)·소리·마이크 탭 글자와 받기 프리팹 글자(캐릭터 앱 C4b)·서버 연결·일반·잠금 탭
// 글자(캐릭터 앱 C4c)·업데이트·정보·개발자 도구 탭 글자(캐릭터 앱 C4d — 그 세 페이지는 카드 순서를 이 표가 갖지 않고 글자만)를 갖는다. 자비스는 코드가 행을
// 만들어 그 코드 순서가 진실이다(JarvisTabController.BuildRows — 이 표는 그 탭 템플릿의 자리 글만 비운다). 기본 카드 안의 고급 줄(Settings/SettingLevels)은 행 순서(Rows)에서 카드 맨 아래에 모은다 — 런타임이 그 앞에
// "고급" 소제목 줄을 끼운다(스펙 §4-3). 단계만 바꿀 때는 이 표가 아니라 SettingLevels를 고친다(베이크 없음). 높이가 고정된 칸에 갇힌 안내 글의 글 높이
// 맞춤(FitTexts — 캐릭터 앱 C7·C8, 런타임 GUI/Widgets/TextHeightFit — 베이크 없음)과 트레이 새 이름·대화 기록 창·표정·모션 창 글자(캐릭터 앱 C7·C8 — 일반 탭
// 방해 금지 안내·대화 기록 지우기 확인·쓰지 않는 옛 새 대화 카드 본문·표정·모션 창 카드 머리·버튼·안내·부위 줄 프리팹 빈칸 안내)도 여기 둔다. 캐릭터 앱 C9는 쓰지 않는
// 옛 안내 팝업 머리 둘('가이드'·'About me')·설정 창 닫기 확인 카드 머리('알림')·말 시작·끝 감지 파일 카드의 동의 줄(보이는 글만 — 링크는 런타임)과 시작 화면 씬
// (IntroScene)의 자리 글 셋(IntroTexts — 이 베이커가 굽는 두 번째 씬)을 더했다.
// 보는 곳: Editor/SettingsLayoutBaker(씬을 이 순서로 다시 쌓음)·Editor/SettingTabOrderBaker(탭 이름)·GUI/SettingsUi/SettingsLayoutCheck(기동 자가
// 점검)·GUI/SettingsUi/SettingsViewFilter("고급" 소제목)·GUI/Bootstrap(옮긴 카드의 경로)·GUI/Widgets/TextHeightFit(글 높이 맞춤)·EditMode 테스트.
// EN: Single source of truth for the settings-card order per scene-baked tab plus the 2026-10 tab merge (card moves, retired pages,
//     tab labels, scene text replacements, the separated red reset card); the bakers, the startup self-check and the tests read it.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;

namespace OpenMascotAI.Settings
{
    /// <summary>설정 탭별 카드 아이디(GameObject 이름) 순서와, 합친 카드의 행 순서·머리글.</summary>
    public static class SettingsLayoutSpec
    {
        /// <summary>카드 한 장 — 아이디(GameObject 이름), 바뀐 머리글(null = 그대로), 행 이름 순서(null = 행 순서를 건드리지 않음).</summary>
        public sealed class Card
        {
            /// <summary>GameObject 이름.</summary>
            public readonly string Id;
            /// <summary>CardHeader 문구(바뀐 카드만, 번역 키 원문). null이면 머리글을 바꾸지 않는다.</summary>
            public readonly string Header;
            /// <summary>CardHeader 다음에 올 행 GameObject 이름 순서. null이면 행 순서는 그대로 둔다.</summary>
            public readonly string[] Rows;

            /// <summary>카드 정의.</summary>
            public Card(string id, string header = null, string[] rows = null) { Id = id; Header = header; Rows = rows; }
        }

        // 바뀐 머리글 — 씬 TMP 본문이 되므로 번역표(en.json)에도 같은 원문이 있어야 한다.
        /// <summary>캐릭터 탭 통합 카드 — 말풍선 표시·입력창 표시·폰트 크기.</summary>
        public const string BubbleInputHeader = "말풍선·입력";   // loc-key
        /// <summary>기타 탭 통합 카드 — 시작 시 자동 실행·마지막 상태 복원·하루 첫 인사.</summary>
        public const string StartupHeader = "시작할 때";   // loc-key
        /// <summary>기타 탭 통합 카드 — 리얼톡 화질·간격·캡처 디스플레이·말 거는 정도·검색·캡처 포함.</summary>
        public const string RealTalkHeader = "리얼톡";   // loc-key
        /// <summary>일반 탭 통합 카드 — 알림 읽어 주기·거르기(옛 '알림 설정' — 캐릭터 앱 C4c, 스펙 §3-6).</summary>
        public const string NotificationHeader = "알림 읽어 주기";   // loc-key — "알림"은 경고창 머리(Notice)와 번역 키를 공유해 피한다
        /// <summary>서버 연결 탭 — 상태 카드에서 떼어 낸 다시 시작 카드(옛 '서버 재부팅' — 용어 사전 '다시 시작', 캐릭터 앱 C4c). 그 카드의 버튼 글도 같은 말이다.</summary>
        public const string RebootHeader = "서버 다시 시작";   // loc-key
        /// <summary>리얼톡 카드로 옮긴 캡처 포함 토글의 행 라벨 — "화면 캡처 설정" 머리글이 없어져 "캐릭터·UI 포함"만으로는 뜻이 모호하다. 'UI' 대신 '창'(캐릭터 앱 C4c).</summary>
        public const string CaptureVisibleLabel = "캡처에 캐릭터·창 포함";   // loc-key
        /// <summary>그 행의 C2가 구운 글(비교용 원문 — RowLabels의 옛 글).</summary>
        const string OldCaptureVisibleLabel = "캡처에 캐릭터·UI 포함";   // loc-ignore — 옛 글자는 비교용 원문

        // 캐릭터·그래픽 탭 카드(캐릭터 앱 C4a — 스펙 2026-10-16 character-app-ui §2-5 카드 나누기·§3-1·§3-2·§5).
        /// <summary>캐릭터 탭 '3D 캐릭터 보기' 카드 — 캐릭터 카드에서 3D 행(조명·각도)을 떼어 낸 카드. 3D 캐릭터일 때만 보이고 [확인]·[취소]를 따른다('바로 저장' 배지 없음).</summary>
        public const string CharacterViewCardId = "CharacterViewCard";
        /// <summary>그 카드의 머리글.</summary>
        public const string CharacterViewHeader = "3D 캐릭터 보기";   // loc-key
        /// <summary>캐릭터 탭 크기 카드 머리글(옛 '캐릭터 사이즈 설정').</summary>
        public const string SizeHeader = "크기";   // loc-key
        /// <summary>캐릭터 탭 반응 카드 머리글(옛 '캐릭터 반응 설정').</summary>
        public const string ReactionHeader = "반응";   // loc-key
        /// <summary>그래픽 탭 화면 품질 카드 머리글(옛 '미리 설정' — 용어 사전 '화면 품질').</summary>
        public const string QualityHeader = "화면 품질";   // loc-key
        /// <summary>그래픽 탭 프레임 카드 머리글(옛 '재생 빈도 설정').</summary>
        public const string FrameHeader = "프레임";   // loc-key
        /// <summary>그래픽 탭 계단 현상 카드 머리글(옛 '안티앨리어싱 설정' — 고급 화면은 "쉬운 말(기술 이름)", 스펙 §5-1).</summary>
        public const string AntiAliasingHeader = "계단 현상 줄이기(안티앨리어싱)";   // loc-key
        /// <summary>그래픽 탭 세부 카드 머리글(옛 '기타 설정').</summary>
        public const string GraphicsDetailHeader = "세부";   // loc-key

        // 캐릭터·그래픽 탭 씬 글자의 새 글(SceneTexts — 씬 TMP 본문이 되므로 번역 키다, 캐릭터 앱 C4a). 옛 글은 표 줄에 비교용 원문으로만 둔다.
        /// <summary>[가져오기] → [캐릭터 가져오기].</summary>
        public const string ImportButtonLabel = "캐릭터 가져오기";   // loc-key
        /// <summary>[폴더 열기] → [캐릭터 폴더 열기](고급).</summary>
        public const string OpenFolderButtonLabel = "캐릭터 폴더 열기";   // loc-key
        /// <summary>텍스처 품질 → 캐릭터 그림 품질(고급, 캐릭터 파일 값).</summary>
        public const string TextureQualityLabel = "캐릭터 그림 품질";   // loc-key
        /// <summary>3D 보기 — 조명 밝기(옛 '조명 밝기 (3D)' — 카드 머리가 3D를 말한다).</summary>
        public const string LightLabel = "조명 밝기";   // loc-key
        /// <summary>3D 보기 — 위아래 각도(옛 '상하 회전 (3D)').</summary>
        public const string PitchLabel = "위아래 각도";   // loc-key
        /// <summary>3D 보기 — 좌우 각도(옛 '좌우 회전 (3D)').</summary>
        public const string YawLabel = "좌우 각도";   // loc-key
        /// <summary>3D 보기 행의 [초기화] → [처음으로].</summary>
        public const string ViewResetLabel = "처음으로";   // loc-key
        /// <summary>크기 카드 행 라벨(옛 '사이즈').</summary>
        public const string SizeRowLabel = "캐릭터 크기";   // loc-key
        /// <summary>말풍선 행 라벨(옛 '말풍선 표시').</summary>
        public const string BubbleRowLabel = "말풍선";   // loc-key
        /// <summary>입력창 행 라벨(옛 '입력창 표시').</summary>
        public const string InputRowLabel = "입력창";   // loc-key
        /// <summary>글자 크기 행 라벨(옛 '폰트 크기').</summary>
        public const string FontSizeLabel = "글자 크기";   // loc-key
        /// <summary>반응 — 마우스 따라보기(옛 '마우스 추적').</summary>
        public const string MouseFollowLabel = "마우스 따라보기";   // loc-key
        /// <summary>대기 모션 간격 — 간격 무작위(옛 '랜덤 속도' — 실제로는 간격을 무작위로 고른다).</summary>
        public const string IdleRandomLabel = "간격 무작위";   // loc-key
        /// <summary>대기 모션 간격 — 가장 길게(옛 '최대 시간').</summary>
        public const string IdleLongestLabel = "가장 길게";   // loc-key
        /// <summary>대기 모션 간격 — 가장 짧게(옛 '최소 시간').</summary>
        public const string IdleShortestLabel = "가장 짧게";   // loc-key
        /// <summary>대기 모션 간격 — 간격(옛 '재생 간격').</summary>
        public const string IdleIntervalLabel = "간격";   // loc-key
        /// <summary>감정 이미지 카드 안내(스펙 §5-2).</summary>
        public const string EmotionImageHintText = "감정 카드와 대화 기록 창 프로필에 쓰여요. PNG·JPG(배경이 투명하면 좋아요). 비워 두면 기본 그림을 써요.";   // loc-key
        /// <summary>감정 이미지 '생각중' → '생각 중'(Characters/EmotionImageSlots와 같은 글).</summary>
        public const string ThinkingSlotLabel = "생각 중";   // loc-key
        /// <summary>그래픽 탭 표시 모니터 행 라벨(옛 '모니터 선택').</summary>
        public const string MonitorRowLabel = "캐릭터를 띄울 모니터";   // loc-key
        /// <summary>그래픽 탭 화면 품질 행 라벨(옛 '프리셋').</summary>
        public const string QualityRowLabel = "전체 품질";   // loc-key
        /// <summary>그래픽 탭 수직 동기화 행 라벨(옛 'VSync' — 고급).</summary>
        public const string VsyncLabel = "수직 동기화(VSync)";   // loc-key
        /// <summary>그래픽 탭 최대 프레임 행 라벨(옛 '프레임 제한' — 숨긴 값 알림 이름 SettingLevels.NoticeMaxFrame과 같은 말).</summary>
        public const string FrameLimitLabel = "최대 프레임";   // loc-key
        /// <summary>그래픽 탭 계단 현상 방식 행 라벨(옛 '안티앨리어싱' — 머리글이 기술 이름을 단다).</summary>
        public const string AntiModeLabel = "방식";   // loc-key
        /// <summary>
        /// 그래픽 탭 세부 — 이방성 필터링(옛 '이방성텍스쳐'). 괄호 앞을 띄운다 — 한글 줄바꿈 현대 규칙(띄어쓰기에서만 끊는다, 캐릭터 앱 C7·C8 Task 1)에서
        /// '선명하게(이방성'이 한 낱말이 되어 200px 칸에서 세 줄로 넘쳤다(옛 규칙은 글자 사이에서 끊어 두 줄).
        /// </summary>
        public const string AnisotropicLabel = "비스듬한 면 선명하게 (이방성 필터링)";   // loc-key
        /// <summary>그래픽 탭 세부 — 그림 해상도(옛 '텍스처 품질' — 밉맵 단계).</summary>
        public const string MipMapLabel = "그림 해상도";   // loc-key
        /// <summary>그래픽 탭 세부 — 렌더링 방식(옛 '렌더링 품질' — 품질이 아니라 방식이고 개발용).</summary>
        public const string RenderingPathLabel = "렌더링 방식(개발용)";   // loc-key

        // 소리·마이크 탭 글자(캐릭터 앱 C4b — 스펙 2026-10-16 character-app-ui §3-4·§5). 씬 TMP 본문·프리팹 글이 되므로 번역 키다.
        /// <summary>'이름 부르면 대답' 카드 머리글(옛 '호출 명령어 설정').</summary>
        public const string CallHeader = "이름 부르면 대답";   // loc-key
        /// <summary>'말 시작·끝 감지 파일' 카드 머리글(옛 'VAD 안내' — 용어 사전 '말 시작·끝 감지'). 받기 줄의 꺼진 제목 자리에도 같은 말.</summary>
        public const string VadHeader = "말 시작·끝 감지 파일";   // loc-key
        /// <summary>스피커 카드의 출력 장치 줄 이름(옛 '출력 장치' — 드롭다운 템플릿의 글, SoundTabController가 그 템플릿을 복제한다).</summary>
        public const string OutputDeviceLabel = "소리 나올 장치";   // loc-key
        /// <summary>'이름 부르면 대답' 카드의 켜기 줄(옛 '호출 활성화' — 어떤 이름인지는 바로 아래 안내 줄이 보인다, 스펙 §14-13).</summary>
        public const string CallNowLabel = "이름을 부를 때만 대답하기";   // loc-key
        /// <summary>말 시작·끝 감지 파일이 없을 때 카드 안내(옛 'VAD 모델이 존재하지 않습니다…'). 씬에 굽는 글이라 받는 동안·뒤에도 그대로다 — 받기 진행·실패는
        /// AudioModelDownloader가 버튼·진행 칸에 쓰고 이 글은 건드리지 않는다(C4b 검토 후속 — 옛 주석이 '되돌린다'고 잘못 적었다).</summary>
        public const string VadMissingText = "말 시작·끝 감지 파일이 없어요 — 음성 인식에 필요해요.";   // loc-key
        /// <summary>
        /// 사용 조건 동의 줄의 보이는 글 — 받기 프리팹(DownLoad)의 기본 글이자 씬 인스턴스의 글(번역 키). 링크(TMP link 태그·주소·강조색 밑줄)는 런타임이 감싼다
        /// (GUI/SettingsUi/VadCardView — Settings/SoundMicText.AgreeLink, 캐릭터 앱 C9: 주소가 번역 키 안에 있어 'onnx'가 문구 게이트 예외로 남았고, 링크 색 #0000EE가
        /// 어두운 카드에서 흐렸다 — C4b 검토 후속).
        /// </summary>
        public const string VadAgreeLabel = "사용 조건에 동의해요";   // loc-key
        /// <summary>받기 버튼(옛 '다운로드' — 관리 패널 다운로드 탭과 같은 말 [받기]·[받기 취소]·[다시 받기]). 받기 프리팹의 기본 글이고 AudioModelDownloader가 되돌려 쓴다.</summary>
        public const string VadDownloadButton = "받기";   // loc-key

        // 서버 연결·일반·잠금 탭 글자(캐릭터 앱 C4c — 스펙 2026-10-16 character-app-ui §3-5·§3-6·§3-7·§5). 씬 TMP 본문이 되므로 번역 키다.
        /// <summary>서버 연결 — 서버 주소 칸 이름(옛 '서버 IP' — 관리 패널 client_screens.js serverIp와 같은 말, 영어 Server address).</summary>
        public const string ServerAddressLabel = "서버 주소";   // loc-key
        /// <summary>서버 연결 — 서버 주소 빈칸 안내(옛 '고유 IP 입력' — 비워 두면 이 컴퓨터의 서버).</summary>
        public const string ServerAddressPlaceholder = "비워 두면 이 컴퓨터";   // loc-key
        /// <summary>서버 연결 — 접속 코드 칸 이름(옛 '접속 토큰' — 용어 사전). GUI/SettingsUi/AccessTokenRow.LabelText가 이 값을 쓴다.</summary>
        public const string AccessCodeLabel = "접속 코드";   // loc-key
        /// <summary>서버 연결 — 접속 코드 줄 아래 안내. 런타임 AccessTokenRow가 Server/Protocol/AccessTokenRules.DefaultHint로 늘 다시 쓴다 — 같은 글(UiText/SceneTextSourcesTests).</summary>
        public const string AccessCodeHint = "다른 컴퓨터의 서버에 붙을 때만 넣어요. 서버 PC 관리 패널 '기기 연결'에서 만든 코드를 붙여 넣으세요.";   // loc-key
        /// <summary>서버 연결 — 포트 칸 이름(옛 '서버 포트 번호' — 고급, 숨긴 값 알림 이름 SettingLevels.NoticePort와 같은 말).</summary>
        public const string PortLabel = "포트 번호";   // loc-key
        /// <summary>서버 연결 — 포트 빈칸 안내(옛 '포트 번호 입력').</summary>
        public const string PortPlaceholder = "비워 두면 3545";   // loc-key
        /// <summary>서버 연결 — 상태 줄 첫 글(옛 '확인중..'). 런타임이 기동 때 같은 글(Intro/Model/ServerCauseModel.CheckingLine)로 쓴다.</summary>
        public const string StatusCheckingText = "확인 중…";   // loc-key
        /// <summary>서버 연결 — 그래픽카드 카드(고급)의 기다림 글(옛 '서버 연결 후 표시됩니다'). 런타임은 Layout/GpuCardFormat.WaitingForServer — 같은 글.</summary>
        public const string GpuWaitingText = "서버에 연결되면 보여요";   // loc-key
        /// <summary>일반 — 창 크기 카드 머리(옛 '창 배율').</summary>
        public const string WindowScaleHeader = "창 크기";   // loc-key
        /// <summary>일반 — 창 크기 줄 이름(옛 '설정·로그·매핑 창과 우클릭 메뉴' — 창 이름은 C2가 바꾼 대화 기록·표정·모션 설정).</summary>
        public const string WindowScaleRowLabel = "설정·대화 기록·표정·모션 창과 우클릭 메뉴";   // loc-key
        /// <summary>일반 — 시작할 때: Windows를 켜면 함께 켜기(옛 '시작 시 자동 실행' — 관리 패널 client_screens.js autostart와 같은 말, 영어 Start with Windows).</summary>
        public const string LaunchOnStartupLabel = "Windows를 켜면 함께 켜기";   // loc-key
        /// <summary>일반 — 시작할 때: 마이크·리얼톡을 지난번 상태로 켜기(옛 '시작할 때 마지막 상태로 켜기' — 무엇이 되살아나는지 이름에).</summary>
        public const string RestoreLastStateLabel = "마이크·리얼톡을 지난번 상태로 켜기";   // loc-key
        /// <summary>일반 — 리얼톡 세부(고급): 화면 읽는 해상도(옛 '분석 해상도'). 선택지는 DropdownOptions — 저장값은 Settings/GeneralTabModel.PixelValues.</summary>
        public const string RealTalkPixelLabel = "화면 읽는 해상도";   // loc-key
        /// <summary>일반 — 리얼톡 세부(고급): 화면 보는 간격(옛 '전송 간격' — 값 글은 GeneralTabModel.IntervalLabel "10초").</summary>
        public const string RealTalkIntervalLabel = "화면 보는 간격";   // loc-key
        /// <summary>일반 — 리얼톡 세부(고급): 볼 화면(옛 '캡처 디스플레이').</summary>
        public const string CaptureMonitorLabel = "볼 화면";   // loc-key
        /// <summary>일반 — 알림 읽어 주기 카드의 고르기 줄(옛 '알림 감지'). 선택지는 DropdownOptions(끔·Windows 알림·카카오톡 + Windows 알림).</summary>
        public const string NotificationRowLabel = "읽어 줄 알림";   // loc-key
        /// <summary>일반 — '내 감정' 카드 머리(옛 '사용자 감정인식 설정' — 고급 카드).</summary>
        public const string EmotionHeader = "내 감정";   // loc-key
        /// <summary>일반 — 감정 상태 함께 보내기(옛 '사용자 감정 분석' — 숨긴 값 알림 이름 SettingLevels.NoticeEmotion과 같은 말). 안내 줄은 런타임(GeneralTabLines).</summary>
        public const string EmotionRowLabel = "감정 상태 함께 보내기";   // loc-key
        /// <summary>일반 — 맨 아래 '설정 초기화' 카드의 줄(옛 '설정을 처음 상태로 되돌립니다' — 해요체).</summary>
        public const string ResetRowLabel = "설정을 처음 상태로 되돌려요";   // loc-key
        /// <summary>일반 — '설정 초기화' 확인 카드 글(스펙 §5-2 — 하려는 일·다시 시작·지워지는 것·남는 것, 세 줄).</summary>
        public const string ResetConfirmText = "설정을 처음 상태로 되돌릴까요? 되돌린 뒤 앱이 다시 시작돼요.\n지워지는 것: 이 PC의 캐릭터 앱 설정(서버 주소·그래픽·소리·마이크·잠금과 비밀번호·캐릭터 배치·자비스 허용과 '다시 묻지 않기' 목록)\n남는 것: 서버의 대화 기록·기억·서버 설정, 캐릭터 파일, 자비스 메모·타이머, 표시 언어";   // loc-key
        /// <summary>잠금 — 앱 잠그기 줄 이름(옛 '화면 잠금'·'화면 잠그기' — Windows 잠금으로 읽혔다: 잠그는 것은 캐릭터 앱이다, 점검 2026-11-17 CU-04).</summary>
        public const string LockRowLabel = "앱 잠그기";   // loc-key
        /// <summary>잠금 — [잠그기](옛 [잠금 활성화]·확인 카드의 [잠금] — 버튼은 동사).</summary>
        public const string LockButtonLabel = "잠그기";   // loc-key
        /// <summary>잠금 — 앱을 켤 때 잠그기(옛 '부팅 시 잠금').</summary>
        public const string BootLockLabel = "앱을 켤 때 잠그기";   // loc-key
        /// <summary>잠금 — 확인 카드 글(옛 '잠금을 활성화합니다. 해제하려면 비밀번호가 필요합니다.'·'화면을 잠글까요? …' — 잠그는 것은 캐릭터 앱이다, CU-04).</summary>
        public const string LockConfirmText = "캐릭터 앱을 잠글까요? 풀려면 비밀번호가 필요해요.";   // loc-key
        /// <summary>잠금 — 비밀번호 바꾸기 카드 머리(옛 '비밀번호 변경').</summary>
        public const string PasswordHeader = "비밀번호 바꾸기";   // loc-key
        /// <summary>잠금 — 지금 비밀번호(옛 '현재 비밀번호').</summary>
        public const string NowPasswordLabel = "지금 비밀번호";   // loc-key
        /// <summary>잠금 — 지금 비밀번호 빈칸 안내(옛 '초기 비밀번호는 3545 입니다.' — 기본 비밀번호가 보이는 것은 2단계 잠금 보안, 문구만).</summary>
        public const string NowPasswordPlaceholder = "처음 비밀번호는 3545예요.";   // loc-key
        /// <summary>잠금 — 새 비밀번호 빈칸 안내(옛 '신규 비밀번호를 입력하세요.').</summary>
        public const string NewPasswordPlaceholder = "새 비밀번호를 넣어 주세요.";   // loc-key
        /// <summary>잠금 — 새 비밀번호 한 번 더(옛 '새 비밀번호 확인').</summary>
        public const string RePasswordLabel = "새 비밀번호 한 번 더";   // loc-key
        /// <summary>잠금 — 한 번 더 빈칸 안내(옛 '다시한번 입력해주세요.').</summary>
        public const string RePasswordPlaceholder = "한 번 더 넣어 주세요.";   // loc-key
        /// <summary>잠금 — [바꾸기](옛 [변경]).</summary>
        public const string PasswordApplyLabel = "바꾸기";   // loc-key

        // 업데이트·정보·개발자 도구 탭 글자(캐릭터 앱 C4d — 스펙 2026-10-16 character-app-ui §3-8·§5). 세 페이지는 옛 탭 베이커(UpdateTabBaker·DebugTabBaker —
        // 재실행 금지)와 손으로 만든 정보 카드가 구웠고 카드 순서를 이 표가 갖지 않는다 — 글자만 이 표(SceneTexts)로 바꾼다.
        /// <summary>업데이트 — 지금 버전 줄 이름(옛 '현재 버전' — 관리 패널 업데이트 탭과 같은 말).</summary>
        public const string CurrentVersionLabel = "지금 버전";   // loc-key
        /// <summary>업데이트 — 새 버전 확인 줄(옛 'GitHub에서 최신 릴리스를 조회합니다'·'새 버전이 있는지 확인해요' — 버튼 [새 버전 확인]과 같은 말이 두 번이었다:
        /// 줄 이름은 버튼이 말하지 않는 것만 짧게, 점검 2026-11-17 CU-20).</summary>
        public const string CheckRowLabel = "인터넷에서 찾아봐요";   // loc-key
        /// <summary>업데이트 — [새 버전 확인](옛 [최신 버전 확인] — 관리 패널과 같은 이름).</summary>
        public const string CheckButtonLabel = "새 버전 확인";   // loc-key
        /// <summary>업데이트 — 바뀐 점 줄(옛 '이번 릴리스에서 바뀐 점을 봅니다'·'이번 버전에서 바뀐 점을 봐요' — 버튼 [바뀐 점 보기 ↗]와 같은 말, CU-20).</summary>
        public const string NotesRowLabel = "브라우저에서 열려요";   // loc-key
        /// <summary>업데이트 — [바뀐 점 보기 ↗](옛 [변경 내용 보기] — 업데이트 창의 Intro/Model/UpdateFlowModel.NotesLabel과 같은 글).</summary>
        public const string NotesButtonLabel = "바뀐 점 보기 ↗";   // loc-key
        /// <summary>업데이트 — 앱을 켤 때 새 버전 확인(옛 '시작할 때 업데이트 확인').</summary>
        public const string UpdateCheckOnStartupLabel = "앱을 켤 때 새 버전 확인";   // loc-key
        /// <summary>업데이트 — 지금 업데이트 줄(옛 '내려받아 적용하고 다시 시작합니다'·'받아서 적용하고 앱을 다시 시작해요' — 짧게, CU-20).</summary>
        public const string UpdateNowRowLabel = "받은 뒤 앱이 다시 시작돼요";   // loc-key
        /// <summary>정보 — 라이선스 두 줄(옛 '해당 프로젝트는 MIT 라이선스의 영향을 받으며…' — 관리 패널 정보 탭의 라이선스 카드와 같은 뜻, 해요체).</summary>
        public const string AboutLicenseText = "OpenMascotAI는 MIT 라이선스로 공개해요 — 상업적으로 써도 되지만, 출처(개발자 표기)는 바꾸지 말고 그대로 밝혀야 해요.\n함께 쓰는 외부 라이브러리는 각자의 라이선스를 따라요.";   // loc-key
        /// <summary>정보 — 개발자 표기(옛 '- 닉네임 : 멜리사J' — 관리 패널 정보 탭과 같은 글).</summary>
        public const string AboutDeveloper = "개발: 멜리사J (MelissaJSM)";   // loc-key
        /// <summary>개발자 도구 — 기록 카드 머리(옛 '로그' — 대화 기록 창이 아니라 앱 기록이다, 스펙 §6).</summary>
        public const string AppLogHeader = "앱 기록";   // loc-key
        /// <summary>개발자 도구 — 거르기 버튼(옛 Verbose·Log·Warn·Error).</summary>
        public const string FilterVerboseLabel = "자세히", FilterLogLabel = "일반", FilterWarningLabel = "경고", FilterErrorLabel = "오류";   // loc-key
        /// <summary>개발자 도구 — 화면 영역(옛 '화면 바운즈').</summary>
        public const string ScreenBoundsLabel = "화면 영역";   // loc-key
        /// <summary>개발자 도구 — 마우스 아래 부위(옛 '히트 파츠').</summary>
        public const string HitPartLabel = "마우스 아래 부위";   // loc-key

        // 트레이 새 이름·대화 기록·표정·모션 창 글자(캐릭터 앱 C7·C8 — 스펙 2026-10-16 character-app-ui §6·§7·§9-4·§5). 옛 베이커가 구운 글 셋(방해 금지 안내 —
        // QuietHotkeyUiBaker, 대화 기록 지우기 확인 — LogDeleteConfirmBaker, 쓰지 않는 옛 새 대화 카드 — ServerFeatureUiBaker·NewConversationCardBaker, 모두 재실행 금지)은
        // 그 베이커가 대조하는 상수와 같은 글로 바꾼다 — GUI/SettingsUi/QuietCardsBinder.DndHintText는 이 상수를 부르고, Layout/LogDeletePrompt.AllMessage·
        // Server.Protocol/NewConversationRequest.ConfirmBody는 이 어셈블리가 부를 수 없어 같은 글을 두 곳에 두고 EditMode UiText/SceneTextSourcesTests가 맞춘다.
        // 표정·모션 창은 CharacterUiBaker(재실행 금지)가 구웠다 — 버튼 위 안내(ActionsHint)는 런타임이 늘 덮어쓰는 자리 글이라 비운다.
        /// <summary>일반 탭 방해 금지 안내(옛 '…트레이의 '30분 조용히'·'1시간 조용히'로…' — 트레이 새 이름, 캐릭터 앱 C7).</summary>
        public const string DndHintText = "리얼톡 화면 보기와 알림 말하기를 쉬어요(직접 보낸 대화와 하루 첫 인사는 그대로). 프로그램은 쉼표로 적어요. 트레이의 '먼저 말 걸기 30분·1시간 쉬기'로 잠깐 쉴 수도 있어요.";   // loc-key
        /// <summary>대화 기록 창 [전체 삭제] 확인 본문(옛 '채팅 기록을 전부 삭제할까요?…없습니다.' — 해요체, Layout/LogDeletePrompt.AllMessage와 같은 글).</summary>
        public const string ChatHistoryDeleteAllText = "대화 기록을 모두 지울까요?\n이 대화들에서 뽑아낸 기억도 함께 지워지고 되돌릴 수 없어요.\n(직접 적은 기억은 남아요)";   // loc-key
        /// <summary>쓰지 않는 옛 '새 대화 시작' 확인 카드 본문(옛 '…로그 창에서…' — 창 새 이름, Server.Protocol/NewConversationRequest.ConfirmBody와 같은 글).</summary>
        public const string NewConversationCardBody = "지금 대화는 목록에 남고 새 대화를 시작해요. 대화 기록 창에서 언제든 돌아올 수 있어요.";   // loc-key
        /// <summary>표정·모션 창 — 감정 칸 카드 머리(옛 '표정 슬롯').</summary>
        public const string MappingExpressionHeader = "감정별 표정";   // loc-key
        /// <summary>표정·모션 창 — 부위 카드 머리(옛 '파츠 그룹' — 고급 카드, 스펙 §4-7).</summary>
        public const string MappingPartsHeader = "부위별 터치 반응";   // loc-key
        /// <summary>표정·모션 창 — [부위 추가](옛 [그룹 추가]).</summary>
        public const string MappingAddPartLabel = "부위 추가";   // loc-key
        /// <summary>표정·모션 창 — 부위 줄 이름 칸의 빈칸 안내(옛 '그룹 이름' — PartGroupRow 프리팹).</summary>
        public const string MappingPartNamePlaceholder = "부위 이름";   // loc-key
        /// <summary>표정·모션 창 — 한 번에 고르기 카드 머리(옛 '모션 일괄 선택').</summary>
        public const string MappingPresetHeader = "모션 한 번에 고르기";   // loc-key
        /// <summary>표정·모션 창 — [캐릭터 모션 먼저](옛 [캐릭터 모션 우선]).</summary>
        public const string MappingPresetAuthorLabel = "캐릭터 모션 먼저";   // loc-key
        /// <summary>표정·모션 창 — 한 번에 고르기 안내(옛 '체크된 모션만 재생됩니다. [캐릭터]는…' — 줄의 출처 표시 셋, Characters/Ui/MappingNames와 같은 말, 해요체).</summary>
        public const string MappingPresetHint = "켜진 모션만 나와요. 아래 버튼은 모든 목록을 한 번에 켜고 꺼요. '캐릭터'·'자동 생성'·'기본 제공'은 그 모션이 어디서 왔는지예요.";   // loc-key
        /// <summary>표정·모션 창 — [폴더 파일로 다시 배정](옛 [폴더 파일로 자동 배정] — 스펙 §7, 확인 카드와 실패 알림의 제목도 같은 말: Characters/Ui/MappingWindowModel.AutoMapTitle).</summary>
        public const string MappingAutoMapLabel = "폴더 파일로 다시 배정";   // loc-key
        /// <summary>표정·모션 창 — 다시 배정 확인 카드 본문(옛 '…지금 지정한 연결은 모두 초기화됩니다.' — 해요체).</summary>
        public const string MappingRemapConfirm = "폴더의 표정·모션 파일을 이름에 맞춰 다시 배정할까요? 지금 직접 고른 연결은 모두 처음으로 돌아가고 되돌릴 수 없어요.";   // loc-key

        // 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2-2)으로 옛 탭이 합친 탭의 카드가 된 이름 — 베이커가 옮기며 붙이고, 트레이·자비스가 그 카드로 스크롤한다.
        /// <summary>'비밀번호 바꾸기' 카드 — 옛 비밀번호 탭의 카드를 잠금 탭으로 옮긴 이름.</summary>
        public const string PasswordCardId = "PasswordCard";
        /// <summary>'설정 초기화' 빨간 카드 — 옛 초기화 탭의 카드를 일반 탭 맨 아래로 옮긴 이름.</summary>
        public const string ResetCardId = "ResetCard";
        /// <summary>'설정 초기화' 확인 카드 — 런타임 인라인 확인 카드(서버 다시 시작 등)의 복제 원본이기도 하다(ConfirmCardSourcePath).</summary>
        public const string ResetConfirmCardId = "ResetConfirmCard";
        /// <summary>'설정 초기화' 카드가 있는 페이지(일반 — 옛 기타).</summary>
        public const string ResetPage = "Etc";
        /// <summary>
        /// 인라인 확인 카드 복제 원본의 경로(SettingPanel 기준) — 서버 다시 시작 확인(UiRuntimeBootstrap.WireServerRebootButton)과 뒤 단계의 새 확인
        /// 카드(스펙 §9-2)가 함께 쓴다. 2026-10 탭 재구성 전에는 옛 초기화 탭(Reset 페이지)의 ConfirmCard였다.
        /// </summary>
        public const string ConfirmCardSourcePath = "ContentArea/" + ResetPage + "/Viewport/Content/" + ResetConfirmCardId;
        /// <summary>'설정 초기화' 카드 바로 위 간격 오브젝트(빈 줄 — 카드가 아니다) — 위 카드와 떨어진 빨간 카드(스펙 §2-5).</summary>
        public const string ResetGapName = "ResetGap";
        /// <summary>그 간격의 높이(px) — 카드 사이 간격에 더해진다.</summary>
        public const float ResetGapHeight = 16f;

        // 탭 이름(스펙 §2-1·§2-2) — Editor/SettingTabOrderBaker가 나브 라벨(Nav_…/Label)에 굽는다. 씬 TMP 본문이 되므로 번역 키다(영어는 스펙 §5-3).
        // 나브 오브젝트 이름(Nav_…)·페이지 이름·TabsEnum 이름은 내부 이름이라 그대로 둔다.
        /// <summary>캐릭터 탭(Menu).</summary>
        public const string TabCharacter = "캐릭터";   // loc-key
        /// <summary>그래픽 탭(Graphic).</summary>
        public const string TabGraphic = "그래픽";   // loc-key
        /// <summary>자비스 탭(Jarvis).</summary>
        public const string TabJarvis = "자비스";   // loc-key
        /// <summary>소리·마이크 탭(Voice — 옛 음성 + 사운드).</summary>
        public const string TabSoundMic = "소리·마이크";   // loc-key
        /// <summary>서버 연결 탭(Monitoring — 옛 서버. 서버 '설정'은 관리 패널, 이 탭에는 연결만 있다).</summary>
        public const string TabServer = "서버 연결";   // loc-key
        /// <summary>일반 탭(Etc — 옛 기타 + 맨 아래 '설정 초기화').</summary>
        public const string TabGeneral = "일반";   // loc-key
        /// <summary>잠금 탭(Lock — 옛 잠금 + 비밀번호).</summary>
        public const string TabLock = "잠금";   // loc-key
        /// <summary>업데이트 탭(Update).</summary>
        public const string TabUpdate = "업데이트";   // loc-key
        /// <summary>도움말 탭(Guide — 옛 가이드).</summary>
        public const string TabHelp = "도움말";   // loc-key
        /// <summary>정보 탭(About — 옛 About me).</summary>
        public const string TabAbout = "정보";   // loc-key
        /// <summary>개발자 도구 탭(Debug — 옛 디버그, 고급 전용).</summary>
        public const string TabDeveloper = "개발자 도구";   // loc-key

        // 씬 글자 바꾸기의 새 글자(스펙 §2-5·§9-1·§6) — 씬 TMP 본문이 되므로 번역 키다.
        /// <summary>'즉시 적용' 배지의 새 이름(관리 패널과 같은 '바로 저장').</summary>
        public const string SaveInstantlyBadge = "바로 저장";   // loc-key
        /// <summary>로그 창의 새 이름(용어 사전 — 대화 기록).</summary>
        public const string ChatHistoryTitle = "대화 기록";   // loc-key
        /// <summary>캐릭터 매핑 창의 새 이름(용어 사전 — 표정·모션 설정).</summary>
        public const string MappingWindowTitle = "표정·모션 설정";   // loc-key
        /// <summary>옛 배지 글(비교용 원문).</summary>
        const string OldBadge = "즉시 적용";   // loc-ignore — 옛 글자는 비교용 원문

        /// <summary>
        /// 탭을 합치며 옮기는 카드(스펙 §2-5) — (출발 페이지, 카드 이름, 도착 페이지, 새 이름). 베이커가 카드를 통째로 옮기고 이름을 바꾼다(이미 옮겼으면
        /// 건너뜀). 마이크 카드는 원래 음성 탭에서 SoundTabBaker가 옮겨 간 것을 되옮긴다(DropdownManager.dropdowns[9] 참조는 그대로). 카드 순서는 아래 Pages.
        /// </summary>
        public static readonly IReadOnlyList<(string FromPage, string Card, string ToPage, string NewId)> CardMoves = new[]
        {
            ("Sound", "OutputCard", "Voice", "OutputCard"),
            ("Sound", "MicCard", "Voice", "MicCard"),
            ("Password", "Card", "Lock", PasswordCardId),
            ("Reset", "Card", ResetPage, ResetCardId),
            ("Reset", "ConfirmCard", ResetPage, ResetConfirmCardId),
        };

        /// <summary>카드를 옮긴 뒤 비어서 지우는 옛 페이지(ContentArea 아래 이름). 나브 버튼은 Editor/SettingTabOrderBaker.RetiredNavs가 지운다.</summary>
        public static readonly IReadOnlyList<string> RetiredPages = new[] { "Sound", "Password", "Reset" };

        /// <summary>
        /// 행 안의 버튼 옮기기(캐릭터 앱 C4a — 스펙 §2-5 버튼 옮기기): (페이지, 출발 행 "카드/행", 버튼 이름, 도착 행 "카드/행"). 베이커가 도착 행 맨 끝으로 옮긴다(이미 옮겼으면
        /// 건너뜀). [표정·모션 설정](기본)을 [캐릭터 가져오기]·[삭제] 줄로 — 남는 [캐릭터 폴더 열기] 줄은 통째로 고급 줄이 된다(Settings/SettingLevels).
        /// 두 줄 모두 버튼이 줄 폭을 고르게 나누는 가로 레이아웃(CharacterUiBaker의 버튼 줄)이라 폭은 저절로 다시 나뉜다.
        /// </summary>
        public static readonly IReadOnlyList<(string Page, string FromRow, string Button, string ToRow)> ButtonMoves = new[]
        {
            ("Menu", "CharacterCard/CharacterButtons2", "MappingButton", "CharacterCard/CharacterButtons"),
        };

        /// <summary>
        /// 씬 글자 바꾸기(스펙 §2-5 — RowLabels를 넓힌 것): (GUI/TotalCanvas 기준 경로, 옛 글자, 새 글자). 베이커는 지금 글이 옛 글자나 새 글자일 때만
        /// 바꾼다(그 밖이면 씬 드리프트로 멈춘다). C2는 '즉시 적용' 배지 5개, C4a는 캐릭터·그래픽 탭의 행 라벨·버튼·안내 글(경로는 옮긴 뒤 자리 — 베이커가 3D 보기
        /// 카드 만들기·행·버튼 옮기기를 먼저 한다), C4b는 소리·마이크 탭의 칸 이름·말 시작·끝 감지 파일 카드 글과 소리·마이크·자비스 탭 템플릿의 자리 글.
        /// 카드 머리는 아래 Pages의 Card 머리글, 드롭다운 선택지는 DropdownOptions가 바꾼다.
        /// 캐릭터 카드 확인 줄의 본문(CharacterConfirm/ConfirmText)과 행 템플릿 라벨(RowTemplate/Label — 옛 초기화 탭 줄을 복제한 흔적)은 런타임이 늘 덮어쓰는
        /// 자리 글이라 비운다(옛 합니다체 글이 번역 표·문구 게이트에 남지 않게).
        /// C4c는 서버 연결·일반·잠금 탭의 칸 이름·빈칸 안내·안내 글·확인 카드 글, 그리고 쓰지 않는 옛 팝업 둘(AlartDimmerReset·AlartDimmerLock — 지금은 탭 안의
        /// 확인 카드를 쓰고 팝업은 옛 베이커의 복제 원본으로만 남았다)의 본문을 비운다. C4d는 업데이트·정보·개발자 도구 탭의 글(개발자 도구 기록 칸의 자리 글은
        /// 탭이 보일 때마다 런타임이 다시 쓰므로 비운다). C7은 트레이 새 이름이 든 방해 금지 안내·대화 기록 [전체 삭제] 확인(해요체)·쓰지 않는 옛 새 대화 카드 본문
        /// (창 새 이름), C8은 표정·모션 창의 카드 머리·버튼·안내·확인 카드 글(스펙 §7). C9는 말 시작·끝 감지 파일 카드의 동의 줄을 보이는 글만으로(링크는 런타임 —
        /// VadAgreeLabel), 쓰지 않는 옛 안내 팝업 머리 둘('가이드'·'About me' → 탭 이름 '도움말'·'정보')과 설정 창 닫기 확인 카드 머리('알림' → '설정 창 닫기').
        /// 표정·모션 창 [폴더 파일로 다시 배정] 확인 글에 '되돌릴 수 없어요'(스펙 §5-4 — C7·C8 검토 후속 M-12). 시작 화면 씬의 글은 아래 IntroTexts.
        /// </summary>
        public static readonly IReadOnlyList<(string Path, string From, string To)> SceneTexts = new[]
        {
            (BadgePath("Menu", "CharacterCard"), OldBadge, SaveInstantlyBadge),
            (BadgePath("Menu", "SizeCard"), OldBadge, SaveInstantlyBadge),
            (BadgePath("Menu", "EmotionImageCard"), OldBadge, SaveInstantlyBadge),
            (BadgePath("Lock", "Card"), OldBadge, SaveInstantlyBadge),
            (BadgePath("Lock", PasswordCardId), OldBadge, SaveInstantlyBadge),
            // ── 캐릭터 탭(캐릭터 앱 C4a — 스펙 §3-1) ──
            (PagePath("Menu", "CharacterCard/CharacterButtons/ImportButton/Label"), "가져오기", ImportButtonLabel),   // loc-ignore — 옛 글자는 비교용 원문
            (PagePath("Menu", "CharacterCard/CharacterButtons/MappingButton/Label"), "매핑 편집", MappingWindowTitle),   // loc-ignore — 창 이름과 같은 말
            (PagePath("Menu", "CharacterCard/CharacterButtons2/OpenFolderButton/Label"), "폴더 열기", OpenFolderButtonLabel),   // loc-ignore
            (PagePath("Menu", "CharacterCard/CharacterConfirm/ConfirmText"), "정말 삭제할까요? 폴더가 통째로 지워집니다.", ""),   // loc-ignore — 런타임이 덮어쓰는 자리 글
            (PagePath("Menu", "CharacterCard/TextureQuality/Text (TMP)"), "텍스처 품질", TextureQualityLabel),   // loc-ignore
            (PagePath("Menu", CharacterViewCardId + "/LightIntensity/Text (TMP)"), "조명 밝기 (3D)", LightLabel),   // loc-ignore
            (PagePath("Menu", CharacterViewCardId + "/LightIntensity/ResetButton/Label"), "초기화", ViewResetLabel),   // loc-ignore
            (PagePath("Menu", CharacterViewCardId + "/CameraPitch/Text (TMP)"), "상하 회전 (3D)", PitchLabel),   // loc-ignore
            (PagePath("Menu", CharacterViewCardId + "/CameraPitch/ResetButton/Label"), "초기화", ViewResetLabel),   // loc-ignore
            (PagePath("Menu", CharacterViewCardId + "/CameraYaw/Text (TMP)"), "좌우 회전 (3D)", YawLabel),   // loc-ignore
            (PagePath("Menu", CharacterViewCardId + "/CameraYaw/ResetButton/Label"), "초기화", ViewResetLabel),   // loc-ignore
            (PagePath("Menu", "SizeCard/L2dSize/Text (TMP)"), "사이즈", SizeRowLabel),   // loc-ignore
            (PagePath("Menu", "BubbleInputCard/BubbleText/Text (TMP)"), "말풍선 표시", BubbleRowLabel),   // loc-ignore
            (PagePath("Menu", "BubbleInputCard/IconFade/Text (TMP)"), "입력창 표시", InputRowLabel),   // loc-ignore
            (PagePath("Menu", "BubbleInputCard/FontSize/FontSizeText"), "폰트 크기", FontSizeLabel),   // loc-ignore
            (PagePath("Menu", "ReactionCard/IsMouseChaser/Text (TMP)"), "마우스 추적", MouseFollowLabel),   // loc-ignore
            (PagePath("Menu", "ReactionCard/IdleMotionRandom/Text (TMP)"), "랜덤 속도", IdleRandomLabel),   // loc-ignore
            (PagePath("Menu", "ReactionCard/IdleMotionRandomMax/IdleMotionRandomMaxSideBarText"), "최대 시간", IdleLongestLabel),   // loc-ignore
            (PagePath("Menu", "ReactionCard/IdleMotionRandomMin/IdleMotionRandomMinSideBarText"), "최소 시간", IdleShortestLabel),   // loc-ignore
            (PagePath("Menu", "ReactionCard/IdleMotionFixed/IdleMotionFixedSideBarText"), "재생 간격", IdleIntervalLabel),   // loc-ignore
            (PagePath("Menu", "EmotionImageCard/EmotionImageHint/Text"), OldEmotionImageHint, EmotionImageHintText),
            (PagePath("Menu", "EmotionImageCard/Slot_Loading/Label"), "생각중", ThinkingSlotLabel),   // loc-ignore
            // ── 그래픽 탭(캐릭터 앱 C4a — 스펙 §3-2) ──
            (PagePath("Graphic", "TargetMonitorCard/TargetMonitor/TargetMonitorText"), "모니터 선택", MonitorRowLabel),   // loc-ignore
            (PagePath("Graphic", "PresetCard/Preset/Text (TMP)"), "프리셋", QualityRowLabel),   // loc-ignore
            (PagePath("Graphic", "FrameRateCard/Vsync/Text (TMP)"), "VSync", VsyncLabel),
            (PagePath("Graphic", "FrameRateCard/FrameLimit/FrameLimitSideBarText"), "프레임 제한", FrameLimitLabel),   // loc-ignore
            (PagePath("Graphic", "AntiAliasingCard/Anti/Text (TMP)"), "안티앨리어싱", AntiModeLabel),   // loc-ignore
            (PagePath("Graphic", "GraphicsEtcCard/AnisotropicFiltering/Text (TMP)"), OldAnisotropicLabel, AnisotropicLabel),
            (PagePath("Graphic", "GraphicsEtcCard/MipMap/Text (TMP)"), "텍스처 품질", MipMapLabel),   // loc-ignore
            (PagePath("Graphic", "GraphicsEtcCard/RenderingPath/Text (TMP)"), "렌더링 품질", RenderingPathLabel),   // loc-ignore
            // ── 소리·마이크 탭(캐릭터 앱 C4b — 스펙 §3-4) ──
            (PagePath("Voice", "OutputCard/DropdownTemplate/Label"), "출력 장치", OutputDeviceLabel),   // loc-ignore — 옛 글자는 비교용 원문
            (PagePath("Voice", "CallCard/CallNow/CallNowText"), "호출 활성화", CallNowLabel),   // loc-ignore
            (PagePath("Voice", "VadCard/VadDownLoad/DownLoadSubject/DownLoadSubjectText"), "VAD 안내", VadHeader),   // loc-ignore — 꺼진 제목 자리(머리와 같은 말)
            (PagePath("Voice", "VadCard/VadDownLoad/DownLoadAnnounce"), OldVadAnnounce, VadMissingText),
            (PagePath("Voice", "VadCard/VadDownLoad/DownLoadAgree/DownLoadAgreeText"), OldVadAgreeLinkText, VadAgreeLabel),   // 보이는 글만 — 링크는 런타임(캐릭터 앱 C9)
            (PagePath("Voice", "OutputCard/RowTemplate/Label"), OldRowTemplateLabel, ""),
            (PagePath("Voice", "SpeakerCard/RowTemplate/Label"), OldRowTemplateLabel, ""),
            (PagePath("Jarvis", "Card/RowTemplate/Label"), OldRowTemplateLabel, ""),
            // ── 서버 연결 탭(캐릭터 앱 C4c — 스펙 §3-5) ──
            (PagePath("Monitoring", "ConnectionCard/IP/IpText"), "서버 IP", ServerAddressLabel),   // loc-ignore — 옛 글자는 비교용 원문
            (PagePath("Monitoring", "ConnectionCard/IP/IpInput/Text Area/Placeholder"), "고유 IP 입력", ServerAddressPlaceholder),   // loc-ignore
            (PagePath("Monitoring", "ConnectionCard/AccessToken/AccessTokenText"), "접속 토큰", AccessCodeLabel),   // loc-ignore
            (PagePath("Monitoring", "ConnectionCard/AccessTokenHint"), OldAccessTokenHint, AccessCodeHint),
            (PagePath("Monitoring", "ConnectionCard/ServerPort/ServerPortText"), "서버 포트 번호", PortLabel),   // loc-ignore
            (PagePath("Monitoring", "ConnectionCard/ServerPort/ServerPortInput/Text Area/Placeholder"), "포트 번호 입력", PortPlaceholder),   // loc-ignore
            (PagePath("Monitoring", "StatusCard/Status/ServerStatusValue"), "확인중..", StatusCheckingText),   // loc-ignore
            (PagePath("Monitoring", "GpuCard/AutoNote"), "서버 연결 후 표시됩니다", GpuWaitingText),   // loc-ignore
            (PagePath("Monitoring", "RebootCard/ForceReset/ForceResetButton/Text (TMP)"), "서버 재부팅", RebootHeader),   // loc-ignore
            // ── 일반 탭(캐릭터 앱 C4c — 스펙 §3-6) ──
            (PagePath("Etc", "WindowScaleCard/WindowScale/WindowScaleText"), "설정·로그·매핑 창과 우클릭 메뉴", WindowScaleRowLabel),   // loc-ignore
            (PagePath("Etc", "StartupCard/IsLaunchOnStartup/Text (TMP)"), "시작 시 자동 실행", LaunchOnStartupLabel),   // loc-ignore
            (PagePath("Etc", "StartupCard/IsRestoreLastState/Text (TMP)"), "시작할 때 마지막 상태로 켜기", RestoreLastStateLabel),   // loc-ignore
            (PagePath("Etc", "RealTalkCard/RealtimePixel/RealtimePixelText"), "분석 해상도", RealTalkPixelLabel),   // loc-ignore
            (PagePath("Etc", "RealTalkCard/minSendInterval/minSendIntervalText"), "전송 간격", RealTalkIntervalLabel),   // loc-ignore
            (PagePath("Etc", "RealTalkCard/CaptureMonitor/CaptureMonitorText"), "캡처 디스플레이", CaptureMonitorLabel),   // loc-ignore
            (PagePath("Etc", "NotificationFilterCard/AlertNotification/Text (TMP)"), "알림 감지", NotificationRowLabel),   // loc-ignore
            (PagePath("Etc", "EmotionAnalysisCard/Emotion/Text (TMP)"), "사용자 감정 분석", EmotionRowLabel),   // loc-ignore
            (PagePath("Etc", ResetCardId + "/ResetRow/Label"), OldRowTemplateLabel, ResetRowLabel),
            (PagePath("Etc", ResetConfirmCardId + "/Notice"), OldResetConfirmText, ResetConfirmText),
            // ── 잠금 탭(캐릭터 앱 C4c — 스펙 §3-7) ──
            (PagePath("Lock", "Card/LockOnRow/Label"), OldLockRowLabel, LockRowLabel),
            (PagePath("Lock", "Card/LockOnRow/LockOn/Text (TMP)"), "잠금 활성화", LockButtonLabel),   // loc-ignore
            (PagePath("Lock", "Card/BootingLockSwitch/Label"), "부팅 시 잠금", BootLockLabel),   // loc-ignore
            (PagePath("Lock", "ConfirmCard/Notice"), OldLockConfirmText, LockConfirmText),
            (PagePath("Lock", "ConfirmCard/ConfirmRow/ConfirmOk/Text (TMP)"), "잠금", LockButtonLabel),   // loc-ignore
            (PagePath("Lock", PasswordCardId + "/NowPasswordPanel/Text (TMP)"), "현재 비밀번호", NowPasswordLabel),   // loc-ignore
            (PagePath("Lock", PasswordCardId + "/NowPasswordPanel/NowPasswordInput/Text Area/Placeholder"), "초기 비밀번호는 3545 입니다.", NowPasswordPlaceholder),   // loc-ignore
            (PagePath("Lock", PasswordCardId + "/NewPasswordPanel/NewPasswordInput/Text Area/Placeholder"), "신규 비밀번호를 입력하세요.", NewPasswordPlaceholder),   // loc-ignore
            (PagePath("Lock", PasswordCardId + "/RePasswordPanel/Text (TMP)"), "새 비밀번호 확인", RePasswordLabel),   // loc-ignore
            (PagePath("Lock", PasswordCardId + "/RePasswordPanel/RePasswordInput/Text Area/Placeholder"), "다시한번 입력해주세요.", RePasswordPlaceholder),   // loc-ignore
            (PagePath("Lock", PasswordCardId + "/PasswordApplyRow/PasswordApplyButton/Text (TMP)"), "변경", PasswordApplyLabel),   // loc-ignore
            // ── 쓰지 않는 옛 팝업 둘의 본문(캐릭터 앱 C4c — 탭 안 확인 카드로 바뀐 뒤 옛 베이커의 복제 원본으로만 남았다, 화면에 나오지 않는다) ──
            ("Dimmers/AlartDimmerReset/Alert/Main/Text (TMP)", OldResetPopupText, ""),
            ("Dimmers/AlartDimmerLock/Alert/Main/Text (TMP)", "잠금을 활성화 합니다.", ""),   // loc-ignore
            // ── 업데이트 탭(캐릭터 앱 C4d — 스펙 §3-8, 옛 UpdateTabBaker가 구운 글) ──
            (PagePath("Update", "Card/CurrentVersionRow/Label"), "현재 버전", CurrentVersionLabel),   // loc-ignore
            (PagePath("Update", "Card/CheckRow/Label"), OldCheckRowLabel, CheckRowLabel),
            (PagePath("Update", "Card/CheckRow/CheckButton/Text (TMP)"), "최신 버전 확인", CheckButtonLabel),   // loc-ignore
            (PagePath("Update", "Card/ReleaseNotesRow/Label"), OldNotesRowLabel, NotesRowLabel),
            (PagePath("Update", "Card/ReleaseNotesRow/ReleaseNotesButton/Text (TMP)"), "변경 내용 보기", NotesButtonLabel),   // loc-ignore
            (PagePath("Update", "Card/IsUpdateCheckOnStartup/Text (TMP)"), "시작할 때 업데이트 확인", UpdateCheckOnStartupLabel),   // loc-ignore
            (PagePath("Update", "Card/UpdateNowRow/Label"), OldUpdateNowRowLabel, UpdateNowRowLabel),
            // ── 정보 탭(캐릭터 앱 C4d — 스펙 §3-8·§14-16; 이름과 버전·소개·링크 줄·접기는 런타임 GUI/SettingsUi/AboutTabView) ──
            (PagePath("About", "Card/License"), OldAboutLicense, AboutLicenseText),
            (PagePath("About", "Card/name"), "- 닉네임 : 멜리사J", AboutDeveloper),   // loc-ignore
            // ── 개발자 도구 탭(캐릭터 앱 C4d — 스펙 §3-8, 옛 DebugTabBaker가 구운 글) ──
            (PagePath("Debug", "LogCard/CardHeader"), "로그", AppLogHeader),   // loc-ignore
            (PagePath("Debug", "LogCard/FilterRow/FilterVerbose/Text (TMP)"), "Verbose", FilterVerboseLabel),
            (PagePath("Debug", "LogCard/FilterRow/FilterLog/Text (TMP)"), "Log", FilterLogLabel),
            (PagePath("Debug", "LogCard/FilterRow/FilterWarning/Text (TMP)"), "Warn", FilterWarningLabel),
            (PagePath("Debug", "LogCard/FilterRow/FilterError/Text (TMP)"), "Error", FilterErrorLabel),
            (PagePath("Debug", "CharCard/BoundsRow/Label"), "화면 바운즈", ScreenBoundsLabel),   // loc-ignore
            (PagePath("Debug", "WindowCard/HitRow/Label"), "히트 파츠", HitPartLabel),   // loc-ignore
            (PagePath("Debug", "LogCard/LogRow/LogText"), "(로그 없음)", ""),   // loc-ignore — 탭이 보일 때마다 런타임이 다시 쓰는 자리 글
            // ── 트레이 새 이름·대화 기록(캐릭터 앱 C7 — 스펙 §6·§9-4·§5-2; 옛 베이커가 대조하는 상수와 같은 글) ──
            (PagePath("Etc", "DoNotDisturbCard/DndHint"), OldDndHint, DndHintText),
            ("LogPanel/AllDeleteAlert/Alert/Main/Text (TMP)", OldChatHistoryDeleteAll, ChatHistoryDeleteAllText),
            ("Dimmers/NewConversationAlert/Alert/Main/Text (TMP)", OldNewConversationCardBody, NewConversationCardBody),
            // ── 표정·모션 설정 창(캐릭터 앱 C8 — 스펙 §7) ──
            ("CharacterMappingPanel/Actions/AutoMapButton/Label", "폴더 파일로 자동 배정", MappingAutoMapLabel),   // loc-ignore — 옛 글자는 비교용 원문
            ("CharacterMappingPanel/ActionsHint", OldMappingActionsHint, ""),
            (MappingPath("ConfirmCard/MapConfirm/ConfirmText"), OldMappingRemapConfirm, MappingRemapConfirm),
            (MappingPath("ExpressionCard/CardHeader"), "표정 슬롯", MappingExpressionHeader),   // loc-ignore — 옛 글자는 비교용 원문
            (MappingPath("ExpressionCard/Expr_Loading/Text (TMP)"), "로딩", ThinkingSlotLabel),   // loc-ignore — 감정 이미지 칸과 같은 이름 '생각 중'
            (MappingPath("MotionPresetCard/CardHeader"), "모션 일괄 선택", MappingPresetHeader),   // loc-ignore
            (MappingPath("MotionPresetCard/PresetActions/PresetAuthor/Label"), "캐릭터 모션 우선", MappingPresetAuthorLabel),   // loc-ignore
            (MappingPath("MotionPresetCard/PresetHint/Text"), OldMappingPresetHint, MappingPresetHint),
            (MappingPath("GroupCard/CardHeader"), "파츠 그룹", MappingPartsHeader),   // loc-ignore
            (MappingPath("GroupCard/GroupActions/AddGroup/Label"), "그룹 추가", MappingAddPartLabel),   // loc-ignore
            // ── 쓰지 않는 옛 안내 팝업 머리 둘(캐릭터 앱 C9 — 트레이·설정 창의 '도움말'·'정보'는 설정 창 탭을 연다: 두 팝업을 여는 곳이 없다. 머리만 탭 이름으로) ──
            ("Dimmers/InstructionDimmer/Alert/Head/Text (TMP)", "가이드", TabHelp),   // loc-ignore — 옛 글자는 비교용 원문
            ("Dimmers/InstructionAboutMe/Alert/Head/Text (TMP)", "About me", TabAbout),
            // ── 설정 창 '저장하지 않고 닫을까요?' 카드 머리(캐릭터 앱 C9 — 옛 '알림' 대신 하려던 일: 그 카드를 복제한 '언어 바꾸기' 카드와 같은 꼴) ──
            ("SettingPanel/UnsavedCloseAlert/Alert/Head/Text (TMP)", "알림", CloseCardTitle),   // loc-ignore — 옛 글자는 비교용 원문
        };

        /// <summary>
        /// 설정 창 '저장하지 않고 닫을까요?' 카드 머리 — 하려던 일(설정 창을 닫기). 옛 SettingsSaveUiBaker(재실행 금지)의 AlertHead도 같은 글이다(캐릭터 앱 C9).
        /// </summary>
        public const string CloseCardTitle = "설정 창 닫기";   // loc-key

        /// <summary>옛 감정 이미지 안내 글(비교용 원문 — 합니다체).</summary>
        const string OldEmotionImageHint = "말풍선과 채팅 로그 프로필에 함께 쓰입니다. PNG/JPG, 투명 배경 권장. 비어 있으면 기본 이미지.";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 말 시작·끝 감지 파일 안내(비교용 원문 — 합니다체·금지어).</summary>
        const string OldVadAnnounce = "VAD 모델이 존재하지 않습니다.\n다운로드를 진행 할 수 있습니다.";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 사용 조건 동의 줄(비교용 원문 — 캐릭터 앱 C4b가 구운 링크 글: 주소·#0000EE가 번역 키 안에 있었다).</summary>
        const string OldVadAgreeLinkText = "<link=\"https://huggingface.co/deepghs/silero-vad-onnx\"><color=#0000EE><u>사용 조건에 동의해요</u></color></link>";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>행 템플릿 라벨의 옛 자리 글(옛 초기화 탭 줄을 복제한 흔적 — 비교용 원문). 일반 탭 '설정 초기화' 줄의 옛 글도 같다(C4c).</summary>
        const string OldRowTemplateLabel = "설정을 처음 상태로 되돌립니다";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 접속 토큰 안내(비교용 원문 — 금지어 '토큰').</summary>
        const string OldAccessTokenHint = "다른 컴퓨터의 서버에 접속할 때만 넣어요. 관리 패널에서 만든 토큰을 붙여 넣으세요.";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 '설정 초기화' 확인 카드 글(비교용 원문 — 합니다체·'클라이언트').</summary>
        const string OldResetConfirmText = "설정을 처음 상태로 되돌립니다. 되돌린 뒤 자동으로 재시작됩니다.\n지워지는 것: 이 PC의 클라이언트 설정(서버 주소·그래픽·음성·잠금과 비밀번호·캐릭터 배치·자비스 허용, '다시 묻지 않기' 목록)\n남는 것: 서버의 대화 기록·기억·서버 설정, 캐릭터 파일, 자비스 메모·타이머, 표시 언어";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 잠금 확인 카드 글(비교용 원문 — 캐릭터 앱 C4c가 구운 글: Windows 잠금으로 읽혔다, 점검 2026-11-17 CU-04. 그 전 원문은 '잠금을 활성화합니다. …').</summary>
        const string OldLockConfirmText = "화면을 잠글까요? 풀려면 비밀번호가 필요해요.";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 잠금 줄 이름(비교용 원문 — 캐릭터 앱 C4c가 구운 글, CU-04. 그 전 원문은 '화면 잠금').</summary>
        const string OldLockRowLabel = "화면 잠그기";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 업데이트 탭 줄 이름 셋(비교용 원문 — 캐릭터 앱 C4d가 구운 글: 문장이라 버튼과 같은 말이 두 번이었다, 점검 2026-11-17 CU-20).</summary>
        const string OldCheckRowLabel = "새 버전이 있는지 확인해요", OldNotesRowLabel = "이번 버전에서 바뀐 점을 봐요", OldUpdateNowRowLabel = "받아서 적용하고 앱을 다시 시작해요";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>쓰지 않는 옛 초기화 팝업의 본문(비교용 원문 — 합니다체).</summary>
        const string OldResetPopupText = "리셋 하시겠습니까?\n리셋 완료 후 자동 재시작\n됩니다.";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 정보 탭 라이선스 글(비교용 원문 — 합니다체).</summary>
        const string OldAboutLicense = "해당 프로젝트는 MIT 라이선스의 영향을 받으며 일부 라이브러리는 다른 라이선스의 영향을 받습니다.";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 그래픽 탭 이방성 필터링 줄 이름(비교용 원문 — 캐릭터 앱 C4a가 구운 글, 괄호 앞이 붙어 있다).</summary>
        const string OldAnisotropicLabel = "비스듬한 면 선명하게(이방성 필터링)";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 방해 금지 안내(비교용 원문 — 트레이 옛 이름 '30분 조용히'·'1시간 조용히').</summary>
        const string OldDndHint = "리얼톡 화면 보기와 알림 말하기를 쉬어요(직접 보낸 대화와 하루 첫 인사는 그대로). 프로그램은 쉼표로 적어요. 트레이의 '30분 조용히'·'1시간 조용히'로 잠깐 쉴 수도 있어요.";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 대화 기록 [전체 삭제] 확인 본문(비교용 원문 — 합니다체).</summary>
        const string OldChatHistoryDeleteAll = "채팅 기록을 전부 삭제할까요?\n이 대화들에서 추출한 기억도 함께 지워지며 되돌릴 수 없습니다.\n(직접 적은 기억은 남습니다)";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>쓰지 않는 옛 새 대화 카드 본문(비교용 원문 — 옛 창 이름 '로그 창').</summary>
        const string OldNewConversationCardBody = "지금 대화는 목록에 남고 새 대화를 시작해요. 로그 창에서 언제든 돌아올 수 있어요.";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 표정·모션 창 버튼 위 안내(비교용 원문 — 합니다체, CharacterUiBaker가 구운 기본 글).</summary>
        const string OldMappingActionsHint = "표정·모션 만들기: 이 모델의 파라미터로 표정·모션을 새로 만들어 빈 칸에 연결합니다(원작자 파일은 건드리지 않음).\n폴더 파일로 자동 배정: 폴더에 있는 표정·모션 파일을 이름 기준으로 다시 배정합니다(현재 연결 초기화).";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 다시 배정 확인 카드 본문(비교용 원문 — 캐릭터 앱 C8이 구운 글: 되돌릴 수 없다는 말이 없었다, 스펙 §5-4 — C9 C7·C8 검토 후속 M-12).</summary>
        const string OldMappingRemapConfirm = "폴더의 표정·모션 파일을 이름에 맞춰 다시 배정할까요? 지금 직접 고른 연결은 모두 처음으로 돌아가요.";   // loc-ignore — 옛 글자는 비교용 원문
        /// <summary>옛 한 번에 고르기 안내(비교용 원문 — 캐릭터 앱 C8이 구운 글: 세 줄이라 첫 화면의 설명이 조작 요소보다 많았다, 점검 2026-11-17 CU-07. 그 전 원문은 '체크된 모션만 재생됩니다. …').</summary>
        const string OldMappingPresetHint = "켜진 모션만 나와요. '캐릭터'는 캐릭터 폴더에 있던 모션, '자동 생성'은 [표정·모션 만들기]로 만든 모션, '기본 제공'은 앱에 들어 있는 3D 기본 세트예요. 아래 버튼은 모든 목록의 켜고 끄기를 한 번에 바꿔요.";   // loc-ignore — 옛 글자는 비교용 원문

        /// <summary>창 제목 바꾸기: (GUI/TotalCanvas 아래 창 이름, 옛 제목, 새 제목) — 제목 글자(ChromeTitleBar/Title)와 크롬의 Title 값을 함께 바꾼다.</summary>
        public static readonly IReadOnlyList<(string Window, string From, string To)> WindowTitles = new[]
        {
            ("LogPanel", "로그", ChatHistoryTitle),                              // loc-ignore — 옛 제목은 비교용 원문
            ("CharacterMappingPanel", "캐릭터 매핑", MappingWindowTitle),        // loc-ignore — 옛 제목은 비교용 원문
        };

        /// <summary>
        /// 프리팹 글자 바꾸기(캐릭터 앱 C3 — C1 검토 후속 I1): (프리팹 경로, 프리팹 안 경로, 옛 글자, 새 글자). 씬 글자(SceneTexts)와 같은 규칙 — 베이커는 지금 글이
        /// 옛 글자나 새 글자일 때만 바꾸고(그 밖이면 멈춘다) 프리팹을 다시 저장한다. 알림 팝업 프리팹의 본문 기본 글은 씬의 인스턴스가 모두 덮어쓰거나 지워 화면에
        /// 나오지 않지만 번역 표 키라 문구 게이트(scripts/ui/check_client_copy.py ③ 해요체)를 받는다. 받기 프리팹(DownLoad — 소리·마이크 탭 말 시작·끝 감지 파일 카드,
        /// 캐릭터 앱 C4b)의 동의 줄은 씬이 링크 글로 덮어쓰고, 버튼 글은 씬이 덮어쓰지 않아 그대로 화면에 나온다([받기]).
        /// </summary>
        public static readonly IReadOnlyList<(string Prefab, string Path, string From, string To)> PrefabTexts = new[]
        {
            ("Assets/Prefabs/AlartDimmer Variant.prefab", "Alert/Main/Text (TMP)", "종료 하시겠습니까?", AlertDefaultBody),   // loc-ignore — 옛 글자는 비교용 원문
            ("Assets/Prefabs/DownLoad.prefab", "DownLoadAgree/DownLoadAgreeText", "모델의 사용 조항에 동의합니다.", VadAgreeLabel),   // loc-ignore — 옛 글자는 비교용 원문
            ("Assets/Prefabs/DownLoad.prefab", "DownLoadButton/DownLoadButtonText", "다운로드", VadDownloadButton),   // loc-ignore — 옛 글자는 비교용 원문
            // 표정·모션 창 부위 줄(캐릭터 앱 C8) — 런타임이 줄마다 만드는 프리팹이라 씬이 아니라 프리팹 글을 바꾼다(SceneLocalizer.Apply가 만든 줄을 번역한다)
            ("Assets/Prefabs/UiObject/PartGroupRow.prefab", "Line/Name/Text Area/Placeholder", "그룹 이름", MappingPartNamePlaceholder),   // loc-ignore — 옛 글자는 비교용 원문
        };

        /// <summary>알림 팝업 프리팹(AlartDimmer Variant)의 본문 기본 글 — 씬의 인스턴스가 덮어써 화면에는 나오지 않는다.</summary>
        public const string AlertDefaultBody = "종료할까요?";   // loc-key

        /// <summary>
        /// 시작 화면 씬(Assets/Scenes/IntroScene.unity) 글자 바꾸기(캐릭터 앱 C9): (Canvas 기준 경로, 옛 글자, 새 글자). 셋 다 런타임(Intro/IntroView)이 보일 때마다 다시 쓰는
        /// 자리 글이지만 씬의 옛 글이 번역 표와 문구 게이트에 남았다('VAD 모델 내려받는 중' — 금지어 약어, '재시도'·'그래도 시작' — 스펙 §5-2의 옛 이름). 비우지 않고
        /// 런타임이 쓰는 글과 같은 글로 둔다(IntroDownloadLabel·IntroRetryLabel·IntroContinueLabel — 같은 번역 키, UiText/SceneTextSourcesTests가 맞춘다).
        /// SettingsLayoutBaker.Bake가 메인 씬을 저장한 뒤 이 씬을 더해 열어 글만 바꾼다 — 씬을 통째로 다시 만드는 옛 IntroSceneBaker는 돌리지 않는다.
        /// </summary>
        public static readonly IReadOnlyList<(string Path, string From, string To)> IntroTexts = new[]
        {
            ("IntroRoot/DownloadLabel", "VAD 모델 내려받는 중", IntroDownloadLabel),   // loc-ignore — 옛 글자는 비교용 원문
            ("IntroRoot/ButtonRow/RetryButton/Label", "재시도", IntroRetryLabel),   // loc-ignore
            ("IntroRoot/ButtonRow/ContinueButton/Label", "그래도 시작", IntroContinueLabel),   // loc-ignore
        };

        /// <summary>시작 화면 받기 줄 왼쪽 글 — Intro/Model/IntroFlowModel.VadDownloadLabel과 같은 글(스펙 §5-2 '말 감지 파일 받는 중').</summary>
        public const string IntroDownloadLabel = "말 감지 파일 받는 중";   // loc-key
        /// <summary>시작 화면 [다시 시도] — Intro/Model/IntroFlowModel.RetryLabel과 같은 글.</summary>
        public const string IntroRetryLabel = "다시 시도";   // loc-key
        /// <summary>시작 화면 [서버 없이 시작] — Intro/Model/IntroFlowModel.ContinueLabel(서버 실패)과 같은 글.</summary>
        public const string IntroContinueLabel = "서버 없이 시작";   // loc-key

        /// <summary>카드 머리의 '즉시 적용' 배지 글자 경로(GUI/TotalCanvas 기준).</summary>
        static string BadgePath(string page, string card)
            => PagePath(page, card + "/CardHeader/ImmediateBadge/Label");

        /// <summary>설정 페이지 Content 아래 경로(GUI/TotalCanvas 기준) — rest = "카드/행/…".</summary>
        static string PagePath(string page, string rest)
            => "SettingPanel/ContentArea/" + page + "/Viewport/Content/" + rest;

        /// <summary>표정·모션 설정 창 스크롤 본문 아래 경로(GUI/TotalCanvas 기준) — rest = "카드/…"(창은 CharacterUiBaker가 구웠다 — 옛 이름 '캐릭터 매핑' 창).</summary>
        static string MappingPath(string rest)
            => "CharacterMappingPanel/Body/Viewport/Content/" + rest;

        /// <summary>옮기면서 라벨을 바꾸는 행(행 이름 → (옛 라벨 원문, 새 라벨 원문)). 옛 문구는 템플릿 행에도 남아 있어 번역표에서 지우지 않는다.</summary>
        public static readonly IReadOnlyDictionary<string, (string From, string To)> RowLabels = new Dictionary<string, (string, string)>
        {
            // 옛 글은 C2가 구운 '캡처에 캐릭터·UI 포함'(그 전 원문 '캐릭터·UI 포함'은 C2 베이크로 씬에서 사라졌다) — 캐릭터 앱 C4c가 'UI' → '창'
            ["IsCaptureVisible"] = (OldCaptureVisibleLabel, CaptureVisibleLabel),
        };

        /// <summary>
        /// 글 칸 너비(GUI/TotalCanvas 기준 경로, 가로 px) — 새 이름이 옛 글 칸에 한 줄로 들어가지 않는 자리만 넓힌다(캐릭터 앱 C4c 실빌드 확인).
        /// '마이크·리얼톡을 지난번 상태로 켜기'는 옛 칸(290 — 옛 이름 '시작할 때 마지막 상태로 켜기'에 맞춘 칸)에서 한글 글자 사이로 갈라져 '…켜' / '기'가
        /// 되었다 — 같은 '시작할 때' 카드 인사 행의 칸(520)과 같게 한다. 베이커가 그 TMP의 RectTransform 가로만 바꾼다(멱등).
        /// </summary>
        public static readonly IReadOnlyList<(string Path, float Width)> LabelWidths = new[]
        {
            (PagePath("Etc", "StartupCard/IsRestoreLastState/Text (TMP)"), 520f),
        };

        /// <summary>
        /// 글 높이 맞춤(캐릭터 앱 C7·C8 Task 1 — GUI/Widgets/TextHeightFit, GUI/TotalCanvas 기준 경로): 높이가 고정된 칸에 갇힌 안내 글을, 칸이 글을 따라 커지게
        /// 바꾼다(처음 높이가 바닥 — 줄어들지 않는다). 한글 줄바꿈을 현대 규칙(띄어쓰기에서만 끊는다)으로 바꾸면 줄이 하나 늘 수 있고, 영어 안내 셋(일반 탭
        /// 알림 거르기·방해 금지·단축키)은 이미 말줄임으로 잘렸다. 씬은 고치지 않는다 — 기동 때 런타임이 한 번(UiRuntimeBootstrap.Install). 글을 늘여 담은 칸(감정
        /// 이미지 안내·표정·모션 창 안내 넷)은 그 안 글(Text)의 경로를 적는다 — 높이를 정하는 쪽(칸)은 TextHeightFit이 찾는다.
        /// </summary>
        public static readonly IReadOnlyList<string> FitTexts = new[]
        {
            PagePath("Etc", "NotificationFilterCard/NotiHint"),
            PagePath("Etc", "DoNotDisturbCard/DndHint"),
            PagePath("Etc", "HotkeyCard/HotkeyHint"),
            PagePath("Menu", "EmotionImageCard/EmotionImageHint/Text"),
            MappingPath("MotionPresetCard/PresetHint/Text"),
            MappingPath("IdleCard/EmptyHint/Text"),
            MappingPath("TouchCard/EmptyHint/Text"),
            MappingPath("ReactCard/EmptyHint/Text"),
        };

        /// <summary>
        /// 없앤 행(행 GameObject 이름) — 베이커가 씬에서 지우고 위젯 배열의 그 자리를 비운다(결번). 남아 있으면 베이커가 안 돈 것.
        /// IsKeyboard = "키보드 입력" 토글 — 입력창 표시 드롭다운의 "숨김"으로 합쳤다(2026-10-08, 스키마 v6).
        /// </summary>
        public static readonly IReadOnlyList<string> RetiredRows = new[] { "IsKeyboard" };

        /// <summary>
        /// 베이커가 씬 드롭다운에 굽는 옵션 문구(행 이름 → 인덱스 순 문구). 인덱스가 곧 저장값이다 — 글자만 바뀌고 순서·개수는 그대로. 씬 TMP 본문이 되므로 번역표에도
        /// 같은 원문이 있어야 한다. 캐릭터 앱 C4a가 캐릭터·그래픽 탭의 선택지를 쉬운 말로(스펙 §3-1·§3-2 — 영어 일반 낱말 값은 한국어로, 기술 이름 값 FXAA 등은 그대로).
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string[]> DropdownOptions = new Dictionary<string, string[]>
        {
            // 입력창(ChatInputModeModel 순서: 항상·근접·숨김)
            ["IconFade"] = new[]
            {
                "항상",                  // loc-key
                "캐릭터 가까이 가면",    // loc-key
                "숨김 (목소리로만)",     // loc-key
            },
            // 말풍선(저장값 순서: 끔·알림만·모두 — 옛 제거·알림만·전부)
            ["BubbleText"] = new[]
            {
                "끔",       // loc-key
                "알림만",   // loc-key
                "모두",     // loc-key
            },
            // 캐릭터 그림 품질(Characters/Ui/CharacterUiModel.TextureQualityLabels와 같은 순서 — 원본·BC3·4096·2048)
            ["TextureQuality"] = new[]
            {
                "원본",               // loc-key
                "메모리 절약(BC3)",   // loc-key
                "줄이기(4096)",       // loc-key
                "더 줄이기(2048)",    // loc-key
            },
            // 화면 품질(presetId 0~5 = 프리셋 에셋 VeryLow..Ultra, 6 = 직접 설정 — 용어 사전)
            ["Preset"] = new[]
            {
                "최저",        // loc-key
                "낮음",        // loc-key
                "보통",        // loc-key
                "높음",        // loc-key
                "매우 높음",   // loc-key
                "최고",        // loc-key
                "직접 설정",   // loc-key
            },
            // 수직 동기화(GraphicsConfig.vsync 0 끔·1 켬·2 절반)
            ["Vsync"] = new[]
            {
                "끔",     // loc-key
                "켬",     // loc-key
                "절반",   // loc-key
            },
            // 계단 현상 방식(GraphicsConfig.antiMode — 0 끔, 1~4 FXAA·SMAA·TAA·MSAA는 기술 이름 그대로)
            ["Anti"] = new[] { "끔", "FXAA", "SMAA", "TAA", "MSAA" },   // loc-key
            // SMAA 품질(옛 낮음·중간·높음 — 다른 화면과 같은 '보통')
            ["SMAA"] = new[]
            {
                "낮음",   // loc-key
                "보통",   // loc-key
                "높음",   // loc-key
            },
            // 이방성 필터링(GraphicsConfig.anisotropic 0 끔·1 일부만·2 켬)
            ["AnisotropicFiltering"] = new[]
            {
                "끔",       // loc-key
                "일부만",   // loc-key
                "켬",       // loc-key
            },
            // 화면 읽는 해상도(캐릭터 앱 C4c — 옛 Low·Medium·High·Ultra). 저장값은 글이 아니라 자리 → Settings/GeneralTabModel.PixelValues(옛 이름 그대로)
            ["RealtimePixel"] = new[]
            {
                "낮음",        // loc-key
                "보통",        // loc-key
                "높음",        // loc-key
                "최고",        // loc-key
            },
            // 읽어 줄 알림(misc.alertNotification 0 끔·1 Windows·2 카카오톡+Windows — 옛 없음·윈도우·카톡+윈도우, 캐릭터 앱 C4c)
            ["AlertNotification"] = new[]
            {
                "끔",                        // loc-key
                "Windows 알림",              // loc-key
                "카카오톡 + Windows 알림",    // loc-key
            },
        };

        /// <summary>씬이 굽는 페이지(ContentArea 아래 이름) 순서 — 캐릭터·그래픽·소리·마이크·서버 연결·일반·잠금.</summary>
        public static readonly IReadOnlyList<string> PageIds = new[] { "Menu", "Graphic", "Voice", "Monitoring", "Etc", "Lock" };

        /// <summary>합치거나 옮긴 뒤 사라지는 카드 머리글 — 씬에 남아 있으면 베이커가 안 돌았거나 옛 행 베이커가 되살린 것.</summary>
        public static readonly IReadOnlyList<string> RetiredHeaders = new[]
        {
            "아이콘 설정", "입력 설정", "폰트 사이즈 설정",                                    // loc-ignore — 없어진 카드 머리글(비교용 원문)
            "윈도우 시작", "마이크·리얼톡 복원", "하루 첫 인사",                             // loc-ignore
            "알림 감지 설정", "알림 필터", "발화 적극성", "리얼톡 검색", "화면 캡처 설정",   // loc-ignore
        };

        static readonly Dictionary<string, Card[]> Pages = new Dictionary<string, Card[]>
        {
            // 캐릭터: 캐릭터 파일(필수) → 3D 캐릭터 보기(3D일 때만) → 크기(자주) → 말풍선·입력(자주) → 반응(가끔) → 감정 이미지(꾸미기, 드묾).
            // 캐릭터 카드: 고르기 → [캐릭터 가져오기]·[삭제]·[표정·모션 설정] → 확인 줄 → 상태 줄 → 고급 줄([캐릭터 폴더 열기]·그림 품질 — 런타임이 그 앞에
            // "고급" 소제목을 끼운다, 스펙 §2-5 행 순서). 3D 행(조명·각도)은 캐릭터 앱 C4a에서 3D 보기 카드로 옮겼다(베이커가 말풍선·입력 카드를 복제해 만든다).
            ["Menu"] = new[]
            {
                new Card("CharacterCard", null, new[]
                {
                    "CharacterSelect", "CharacterButtons", "CharacterConfirm", "CharacterStatus", "CharacterButtons2", "TextureQuality",
                }),
                new Card(CharacterViewCardId, CharacterViewHeader, new[] { "LightIntensity", "CameraPitch", "CameraYaw" }),
                new Card("SizeCard", SizeHeader),
                new Card("BubbleInputCard", BubbleInputHeader, new[] { "BubbleText", "IconFade", "FontSize" }),
                new Card("ReactionCard", ReactionHeader, new[]
                {
                    "IsMouseChaser", "IsIdleMotion", "IsTouchMotion", "IsThinkBalloon",
                    "IdleMotionRandom", "IdleMotionRandomMax", "IdleMotionRandomMin", "IdleMotionFixed",
                }),
                new Card("EmotionImageCard"),
            },
            // 그래픽: 표시 모니터(여러 모니터면 필수) → 화면 품질(기본) → 프레임 → 계단 현상 줄이기 → 세부(셋 다 고급). 입력창 표시는 캐릭터 탭으로.
            ["Graphic"] = new[]
            {
                new Card("TargetMonitorCard"),
                new Card("PresetCard", QualityHeader),
                new Card("FrameRateCard", FrameHeader),
                new Card("AntiAliasingCard", AntiAliasingHeader),
                new Card("GraphicsEtcCard", GraphicsDetailHeader),
            },
            // 소리·마이크(스펙 §2-2): 스피커 → 마이크 → 이름 부르면 대답 → 내 목소리만 듣기 → 말 시작·끝 감지 파일. 스피커·마이크 카드는 옛 사운드 탭에서,
            // 이름이 같던 두 "Card"는 서명 행으로 이름을 붙인다(SettingsLayoutBaker.CardSignatures — CallCard·VadCard). 행은 코드·런타임이 더해 순서를 두지 않는다.
            // 머리글 둘은 캐릭터 앱 C4b(스펙 §3-4) — 스피커·마이크·내 목소리만 듣기는 그대로.
            ["Voice"] = new[]
            {
                new Card("OutputCard"),
                new Card("MicCard"),
                new Card("CallCard", CallHeader),
                new Card("SpeakerCard"),
                new Card("VadCard", VadHeader),
            },
            // 서버 연결: 연결 설정(다른 PC 서버면 필수) → 상태 → 그래픽카드(정보) → 다시 시작(되돌리기 어려운 버튼, 맨 아래).
            // 연결 카드의 포트는 [서버 설정 적용] 바로 위 — 그 버튼은 저장 방식 단계(C5)에서 숨김이 되어(Settings/SettingLevels) 포트가 보이는 줄의 맨 아래다.
            // 포트는 기본 보기로 올라가(점검 2026-11-17 K-12 — 옛 고급) 이 카드에 "고급" 소제목은 없다. 버튼 줄은 SettingsLayoutBaker의 카드 서명 행이라 이 표에 그대로 둔다.
            ["Monitoring"] = new[]
            {
                new Card("ConnectionCard", null, new[] { "IP", "AccessToken", "AccessTokenHint", "ServerPort", "ServerApply" }),
                new Card("StatusCard", null, new[] { "Status" }),
                new Card("GpuCard"),
                new Card("RebootCard", RebootHeader, new[] { "ForceReset" }),
            },
            // 일반: 언어·창 크기(첫 실행에 만짐) → 시작할 때 → 리얼톡 묶음 → 알림 묶음 → 방해 금지 → 내 감정 → 단축키(한 번 맞추면 끝) →
            // 맨 아래 따로 떨어진 빨간 '설정 초기화' 카드(옛 초기화 탭)와 그 확인 카드. 리얼톡 세부(고급)는 리얼톡 카드 맨 아래. 머리글 셋은 캐릭터 앱 C4c(스펙 §3-6).
            ["Etc"] = new[]
            {
                new Card("LanguageCard"),
                new Card("WindowScaleCard", WindowScaleHeader),
                new Card("StartupCard", StartupHeader, new[] { "IsLaunchOnStartup", "IsRestoreLastState", "IsDailyGreeting" }),
                new Card("RealTalkCard", RealTalkHeader,
                    new[] { "SpeakLevel", "RealtimePixel", "minSendInterval", "CaptureMonitor", "IsRealTalkLookup", "IsCaptureVisible" }),
                // 이름은 NotificationFilterCard 그대로 — QuietCardsBinder가 이 이름으로 카드를 찾아 입력칸을 묶는다.
                new Card("NotificationFilterCard", NotificationHeader,
                    new[] { "AlertNotification", "NotiAllowRow", "NotiBlockRow", "NotiIntervalRow", "NotiCollectToggle", "NotiHint" }),
                new Card("DoNotDisturbCard"),
                new Card("EmotionAnalysisCard", EmotionHeader),
                new Card("HotkeyCard"),
                new Card(ResetCardId),
                new Card(ResetConfirmCardId),
            },
            // 잠금(스펙 §2-2): 잠금 카드 → 그 확인 카드 → 비밀번호 바꾸기 카드(옛 비밀번호 탭)
            ["Lock"] = new[]
            {
                new Card("Card"),
                new Card("ConfirmCard"),
                new Card(PasswordCardId, PasswordHeader),
            },
        };

        /// <summary>페이지의 카드 순서(위→아래). 모르는 페이지면 빈 배열.</summary>
        public static IReadOnlyList<Card> CardsOf(string pageId)
            => Pages.TryGetValue(pageId ?? "", out var cards) ? cards : System.Array.Empty<Card>();

        /// <summary>카드 아이디의 바뀐 머리글. 머리글을 바꾸지 않는 카드·모르는 아이디면 null.</summary>
        public static string HeaderOf(string cardId)
        {
            foreach (var page in Pages.Values)
                foreach (var c in page)
                    if (c.Id == cardId) return c.Header;
            return null;
        }
    }
}
