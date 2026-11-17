// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/SettingLevelsTests.cs
// 설정 화면 단계 표(SettingLevels, 스펙 2026-10-16 character-app-ui §4-2·§10-2)의 분류 누락 검사 — AppSettings의 모든 공개 칸(Obsolete 제외)이
// 표의 설정 경로와 정확히 같은지(리플렉션 — 새 설정을 넣고 분류를 빼먹거나, 표에 없는 칸 이름을 적으면 실패), Id가 겹치지 않는지, 알림 이름이
// 설정 경로가 있는 고급 줄에 모두(그리고 거기에만) 있는지, 대상 이름 꼴·코드 Id·보기 판정·결정 3의 분류를 본다.
// 씬에 대상이 실제로 있는지는 런타임 기동 자가 점검(SettingsLayoutCheck)과 글 쏟기(-uitextdump)가 본다 — EditMode는 GUI 어셈블리를 참조할 수 없다.
// EN: Classification gate for SettingLevels — reflection over AppSettings must equal the table's paths, ids are unique,
//     notice names sit exactly on advanced rows with paths, plus target shape, code ids, visibility and spot checks.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace OpenMascotAI.Settings.Tests
{
    public class SettingLevelsTests
    {
        /// <summary>AppSettings 공개 칸의 경로 — 섹션 클래스(이 네임스페이스의 class)는 들어가고, 섹션 목록은 "[]"를 붙여 원소로, 값·글·구조체(HotkeyCombo)는 잎.
        /// 표에 경로가 통째로 있으면(windows) 그 아래로 들어가지 않는다.</summary>
        static List<string> LeafPaths(ICollection<string> covered)
        {
            var into = new List<string>();
            Walk(typeof(AppSettings), "", covered, into);
            return into;
        }

        /// <summary>coveredSections가 있으면 표가 통째로 덮어 걷지 않은 섹션·섹션 목록 경로를 거기 모은다(OnlyWindows_IsCoveredAsAWhole).</summary>
        static void Walk(Type type, string prefix, ICollection<string> covered, List<string> into, List<string> coveredSections = null)
        {
            foreach (var f in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (f.IsDefined(typeof(ObsoleteAttribute), false)) continue;
                var path = prefix + f.Name;
                var t = f.FieldType;
                if (covered.Contains(path))
                {
                    into.Add(path);
                    if (coveredSections != null && (IsSection(t) || IsSectionList(t))) coveredSections.Add(path);
                    continue;
                }
                if (IsSection(t)) { Walk(t, path + ".", covered, into, coveredSections); continue; }
                if (IsSectionList(t)) { Walk(t.GetGenericArguments()[0], path + "[].", covered, into, coveredSections); continue; }
                into.Add(path);
            }
        }

        static bool IsSection(Type t) => t.IsClass && t != typeof(string) && t.Namespace == typeof(AppSettings).Namespace;

        static bool IsSectionList(Type t) => t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>) && IsSection(t.GetGenericArguments()[0]);

        static List<string> TablePaths() => SettingLevels.All.SelectMany(e => e.Paths).ToList();

        [Test]
        public void EveryPublicAppSettingsField_HasExactlyOneLevel()
        {
            var table = TablePaths();
            var leaves = LeafPaths(new HashSet<string>(table));
            var missing = leaves.Except(table).ToList();
            var unknown = table.Except(leaves).ToList();
            Assert.That(missing, Is.Empty, "단계 표(SettingLevels)에 없는 설정 칸 — 표에 줄을 더한다: " + string.Join(", ", missing));
            Assert.That(unknown, Is.Empty, "AppSettings에 없는 경로가 표에 있다(오타·지운 칸): " + string.Join(", ", unknown));
            var twice = table.GroupBy(p => p).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            Assert.That(twice, Is.Empty, "한 설정 칸이 두 줄에 있다: " + string.Join(", ", twice));
            Assert.That(leaves.Count, Is.GreaterThan(120), "리플렉션이 칸을 거의 못 찾았다 — 걷기 규칙 확인");
        }

        [Test]
        public void OnlyWindows_IsCoveredAsAWhole()
        {
            // 표가 섹션·섹션 목록을 통째로 덮으면(예: "graphics") 걷기가 그 아래로 들어가지 않아 새 칸의 분류 누락을 잡지 못한다 — 통째로 둘 수 있는 것은
            // 창 배치 목록(windows)뿐이다(C1 검토 후속 M2)
            var sections = new List<string>();
            Walk(typeof(AppSettings), "", new HashSet<string>(TablePaths()), new List<string>(), sections);
            Assert.That(sections, Is.SubsetOf(new[] { "windows" }), "통째로 덮은 섹션: " + string.Join(", ", sections));
        }

        [Test]
        public void Ids_AreUnique_AndSceneIdsArePageSlashTarget()
        {
            var ids = SettingLevels.All.Select(e => e.Id).ToList();
            var twice = ids.GroupBy(i => i).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            Assert.That(twice, Is.Empty, "Id가 겹친다: " + string.Join(", ", twice));
            foreach (var e in SettingLevels.All.Where(x => x.IsScene))
                Assert.That(e.Id, Is.EqualTo(e.Page + "/" + e.Target), e.Id);
        }

        [Test]
        public void NoticeNames_SitExactlyOnAdvancedRowsWithSettings()
        {
            foreach (var e in SettingLevels.All)
            {
                bool advancedWithPaths = e.Level == SettingLevel.Advanced && e.Paths.Count > 0;
                if (advancedWithPaths)
                    Assert.That(e.NoticeName, Is.Not.Null.And.Not.Empty, e.Id + " — 고급 설정 줄에는 숨긴 값 알림 이름이 있어야 한다");
                else
                    Assert.That(e.NoticeName, Is.Null, e.Id + " — 알림 이름은 설정 경로가 있는 고급 줄에만");
            }
            var names = SettingLevels.All.Where(e => e.NoticeName != null).Select(e => e.NoticeName).Distinct().ToList();
            Assert.That(names, Is.EquivalentTo(new[]
            {
                "대기 모션 간격", "최대 프레임", "화면 품질 세부", "한 번 더 묻기 세부", "도구 허용", "실행 기록 남기기", "한도",
                "파일 색인", "캐릭터 말투(LoRA)", "리얼톡 세부", "알림 거르기", "감정 상태 함께 보내기",
            }), "스펙 §4-6의 알림 이름 13개에서 '포트 번호'를 뺀 12개 — 포트는 기본 보기로 올라가 숨긴 값이 아니다(점검 2026-11-17 K-12)");
        }

        [Test]
        public void Rows_HaveWellFormedTargets()
        {
            foreach (var e in SettingLevels.All)
            {
                if (e.Level == SettingLevel.Internal)
                {
                    Assert.That(e.Page, Is.Empty, e.Id + " — 내부 칸은 페이지가 없다");
                    Assert.That(e.Target, Is.Empty, e.Id);
                    Assert.That(e.Paths, Is.Not.Empty, e.Id + " — 내부 칸은 설정 경로가 있어야 한다");
                    continue;
                }
                Assert.That(e.Page, Is.Not.Empty, e.Id + " — 화면 줄은 페이지가 있다");
                if (!e.IsScene) continue;
                var parts = e.TargetParts;
                Assert.That(parts.Length, Is.InRange(1, 3), e.Id + " — 대상은 카드·카드/행·카드/행/자식");
                Assert.That(parts.All(p => p.Trim().Length > 0 && p == p.Trim()), e.Id + " — 빈 조각·앞뒤 공백");
            }
        }

        [Test]
        public void ACard_IsEitherWholeOrListedByRows()
        {
            // 카드 통째 줄("카드")과 행 줄("카드/행")을 같은 카드에 섞지 않는다 — 카드 단계를 어느 쪽에서 정하는지 하나로.
            var whole = SettingLevels.All.Where(e => e.IsScene && e.TargetParts.Length == 1).Select(e => e.Page + "/" + e.TargetParts[0]).ToList();
            var rowCards = SettingLevels.All.Where(e => e.IsScene && e.TargetParts.Length >= 2).Select(e => e.Page + "/" + e.TargetParts[0]).Distinct();
            Assert.That(whole.Intersect(rowCards), Is.Empty);
            // 자식 줄("카드/행/자식")은 그 행이 표에 있어야 한다(행 단계가 먼저 정해진다).
            foreach (var e in SettingLevels.All.Where(x => x.IsScene && x.TargetParts.Length == 3))
            {
                var row = e.Page + "/" + e.TargetParts[0] + "/" + e.TargetParts[1];
                Assert.That(SettingLevels.Find(row), Is.Not.Null, e.Id + " — 부모 행 " + row + "이 표에 없다");
            }
        }

        [Test]
        public void CodeIds_AreAllCodeRowsInTheTable()
        {
            var consts = typeof(SettingLevels.Ids).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()).ToList();
            Assert.That(consts.Count, Is.EqualTo(13), "자비스 11 + 내 목소리 마지막 판정 1 + 말 시작·끝 감지 파일 '있음' 1(캐릭터 앱 C4b)");
            foreach (var id in consts)
            {
                var e = SettingLevels.Find(id);
                Assert.That(e, Is.Not.Null, id + " — 표에 코드 줄이 없다");
                Assert.That(e.IsCode, Is.True, id + " — 코드 줄이어야 한다(대상 없음)");
            }
            var codeRows = SettingLevels.All.Where(e => e.IsCode).Select(e => e.Id).ToList();
            Assert.That(codeRows, Is.EquivalentTo(consts), "표의 코드 줄은 모두 Ids 상수로 부른다");
        }

        [TestCase(SettingLevel.Basic, false, true)]
        [TestCase(SettingLevel.Basic, true, true)]
        [TestCase(SettingLevel.Advanced, false, false)]
        [TestCase(SettingLevel.Advanced, true, true)]
        [TestCase(SettingLevel.Hidden, false, false)]
        [TestCase(SettingLevel.Hidden, true, false)]
        [TestCase(SettingLevel.Internal, true, false)]
        public void IsShown_FollowsTheLevel(SettingLevel level, bool advanced, bool shown)
        {
            Assert.That(SettingLevels.IsShown(level, advanced), Is.EqualTo(shown));
        }

        [Test]
        public void PageLevels_DebugIsAdvancedOnly_AndNotSplitIntoRows()
        {
            Assert.That(SettingLevels.TryGetPageLevel("Debug", out var debug), Is.True);
            Assert.That(debug, Is.EqualTo(SettingLevel.Advanced));
            Assert.That(SettingLevels.TryGetPageLevel("Guide", out var guide) && guide == SettingLevel.Basic, Is.True);
            Assert.That(SettingLevels.TryGetPageLevel("About", out var about) && about == SettingLevel.Basic, Is.True);
            Assert.That(SettingLevels.TryGetPageLevel("Menu", out _), Is.False);
            // 2026-10 탭 재구성(C2) — 사운드·비밀번호·초기화 페이지는 없어졌다(카드는 소리·마이크·잠금·일반으로)
            Assert.That(SettingLevels.RowPages, Is.EqualTo(new[]
                { "Menu", "Graphic", "Jarvis", "Voice", "Monitoring", "Etc", "Lock", "Update" }));
        }

        [Test]
        public void SpecDecisions_AreEncoded()
        {
            // 사용자 결정 3(2026-10-16): 감정 이미지 = 고급, 단축키 = 기본, [표정·모션 설정] = 기본, MyIP·다이나믹 해상도 = 숨김.
            Assert.That(SettingLevels.Find("Menu/EmotionImageCard").Level, Is.EqualTo(SettingLevel.Advanced));
            Assert.That(SettingLevels.Find("Etc/HotkeyCard").Level, Is.EqualTo(SettingLevel.Basic));
            // 캐릭터 앱 C4a(스펙 §2-5·§3-1): [표정·모션 설정]은 [캐릭터 가져오기]·[삭제] 줄로 옮겨 기본, 남은 [캐릭터 폴더 열기] 줄은 통째로 고급, 3D 보기는 기본(3D일 때만)
            Assert.That(SettingLevels.Find("Menu/CharacterCard/CharacterButtons").Level, Is.EqualTo(SettingLevel.Basic));
            Assert.That(SettingLevels.Find("Menu/CharacterCard/CharacterButtons2").Level, Is.EqualTo(SettingLevel.Advanced));
            Assert.That(SettingLevels.Find("Menu/CharacterCard/CharacterButtons2/OpenFolderButton"), Is.Null, "줄째 고급이라 버튼 줄을 따로 두지 않는다");
            Assert.That(SettingLevels.Find("Menu/" + SettingsLayoutSpec.CharacterViewCardId + "/LightIntensity").Level, Is.EqualTo(SettingLevel.Basic));
            Assert.That(SettingLevels.LevelOfPath("characters.states[].cameraYaw"), Is.EqualTo(SettingLevel.Basic));
            Assert.That(SettingLevels.Find("Monitoring/ConnectionCard/IP/MyIPViewButton").Level, Is.EqualTo(SettingLevel.Hidden));
            Assert.That(SettingLevels.LevelOfPath("graphics.custom.dynamicResolution"), Is.EqualTo(SettingLevel.Hidden));
            // 서버 연결: 주소·접속 코드·포트 모두 기본(포트는 스펙 §3-5에서 고급이었다 — 점검 2026-11-17 K-12: 시작 화면이 "포트 번호를 확인"하라는데 그 칸이
            // 고급에 숨어 있었다). '고급 설정 보기' 값 자체는 내부 칸.
            Assert.That(SettingLevels.LevelOfPath("server.ip"), Is.EqualTo(SettingLevel.Basic));
            Assert.That(SettingLevels.LevelOfPath("server.port"), Is.EqualTo(SettingLevel.Basic));
            Assert.That(SettingLevels.LevelOfPath("misc.showAdvanced"), Is.EqualTo(SettingLevel.Internal));
            Assert.That(SettingLevels.LevelOfPath("nope.nothing"), Is.Null);
        }

        [Test]
        public void ServerGeneralLockUpdateTabs_FollowTheSpecLevels()
        {
            // 캐릭터 앱 C4c·C4d(스펙 2026-10-16 §3-5~§3-8) 분류 확정 — 이 단계는 단계 표를 바꾸지 않는다(C1·C2가 넣은 단계가 스펙 표와 같다). [서버 설정 적용]의 숨김은 C5.
            foreach (var id in new[]
            {
                "Monitoring/ConnectionCard/IP", "Monitoring/ConnectionCard/AccessToken", "Monitoring/ConnectionCard/AccessTokenHint", "Monitoring/StatusCard/Status",
                "Monitoring/ConnectionCard/ServerPort",   // 점검 2026-11-17 K-12 — 포트는 기본 보기로
                "Etc/LanguageCard/UiLanguage", "Etc/WindowScaleCard/WindowScale", "Etc/StartupCard/IsLaunchOnStartup", "Etc/StartupCard/IsRestoreLastState",
                "Etc/StartupCard/IsDailyGreeting", "Etc/RealTalkCard/SpeakLevel", "Etc/NotificationFilterCard/AlertNotification", "Etc/DoNotDisturbCard/DndScheduleToggle",
                "Etc/DoNotDisturbCard/DndHint", "Etc/HotkeyCard", "Etc/ResetCard/ResetRow", "Etc/ResetConfirmCard",
                "Lock/Card/LockOnRow", "Lock/Card/BootingLockSwitch", "Lock/ConfirmCard", "Lock/PasswordCard/NowPasswordPanel", "Lock/PasswordCard/PasswordApplyRow",
                "Update/Card/CheckRow", "Update/Card/ReleaseNotesRow", "Update/Card/IsUpdateCheckOnStartup", "Update/Card/UpdateNowRow",
            })
                Assert.That(SettingLevels.Find(id)?.Level, Is.EqualTo(SettingLevel.Basic), id);
            foreach (var id in new[]
            {
                "Monitoring/GpuCard", "Monitoring/RebootCard", "Monitoring/RebootConfirmCard",
                "Etc/RealTalkCard/RealtimePixel", "Etc/RealTalkCard/minSendInterval", "Etc/RealTalkCard/CaptureMonitor", "Etc/RealTalkCard/IsRealTalkLookup",
                "Etc/RealTalkCard/IsCaptureVisible", "Etc/NotificationFilterCard/NotiAllowRow", "Etc/NotificationFilterCard/NotiHint", "Etc/EmotionAnalysisCard/Emotion",
            })
                Assert.That(SettingLevels.Find(id)?.Level, Is.EqualTo(SettingLevel.Advanced), id);
            Assert.That(SettingLevels.Find("Monitoring/ConnectionCard/IP/MyIPViewButton").Level, Is.EqualTo(SettingLevel.Hidden), "MyIP — 결정 3");
            Assert.That(SettingLevels.TryGetPageLevel("Debug", out var debug) && debug == SettingLevel.Advanced, Is.True, "개발자 도구 = 고급 전용");
            Assert.That(SettingLevels.TryGetPageLevel("Guide", out var guide) && guide == SettingLevel.Basic, Is.True);
            Assert.That(SettingLevels.TryGetPageLevel("About", out var about) && about == SettingLevel.Basic, Is.True);
            Assert.That(SettingLevels.CardLevel("Etc", "EmotionAnalysisCard", _ => true, out var emotion) && emotion == SettingLevel.Advanced, Is.True,
                "'내 감정' 카드는 통째로 고급 — 런타임 안내 줄(ViewRow_EmotionHint)도 카드와 함께 숨는다");
        }

        [Test]
        public void ServerApplyButton_IsHidden_SoTheTabSavesWithOk()
        {
            // 저장 방식 단계(캐릭터 앱 C5 — 스펙 §9-1 ⑤): [서버 설정 적용]은 어느 보기에서도 숨긴다 — 서버 연결 탭도 [확인]으로 저장하고 다시 연결한다.
            // 줄은 SettingsLayoutBaker의 카드 서명 행이라 표(SettingsLayoutSpec)에는 남는다. 포트가 기본 보기로 올라간 뒤(점검 2026-11-17 K-12)로는 이 카드에
            // 고급 줄이 없어 "고급" 소제목도 없다
            var apply = SettingLevels.Find("Monitoring/ConnectionCard/ServerApply");
            Assert.That(apply, Is.Not.Null);
            Assert.That(apply.Level, Is.EqualTo(SettingLevel.Hidden));
            Assert.That(SettingLevels.IsShown(apply.Level, advanced: false) || SettingLevels.IsShown(apply.Level, advanced: true), Is.False);
            var card = SettingsLayoutSpec.CardsOf("Monitoring").First(c => c.Id == "ConnectionCard");
            Assert.That(card.Rows, Does.Contain("ServerApply"), "카드 서명 행 — 지우지 않는다");
            Assert.That(SettingLevels.AdvancedTailStart(SettingLevels.SpecRowLevels("Monitoring", card)), Is.EqualTo(-1), "고급 줄이 없다 — 소제목을 끼우지 않는다");
        }

        [Test]
        public void SoundMicTab_BasicRowsAndAdvancedNumbers()
        {
            // 캐릭터 앱 C4b(스펙 §3-4): 스피커·마이크(+ 안내 줄)·이름 부르면 대답·내 목소리만 듣기는 기본, 판정 숫자와 말 시작·끝 감지 파일 '있음' 줄은 고급,
            // 받기 줄은 기본(파일이 없을 때만 — 상황). 자비스는 구역 Id 그대로(순서만 런타임이 바꾼다).
            foreach (var id in new[] { "Voice/OutputCard", "Voice/MicCard/Mic", "Voice/MicCard/MicHint", "Voice/CallCard/CallNow", "Voice/CallCard/CallNameHint",
                                       "Voice/SpeakerCard", "Voice/VadCard/VadDownLoad" })
                Assert.That(SettingLevels.Find(id)?.Level, Is.EqualTo(SettingLevel.Basic), id);
            Assert.That(SettingLevels.Find(SettingLevels.Ids.VoiceVerdict).Level, Is.EqualTo(SettingLevel.Advanced));
            var present = SettingLevels.Find(SettingLevels.Ids.VoiceVadPresent);
            Assert.That(present.Level, Is.EqualTo(SettingLevel.Advanced));
            Assert.That(present.IsCode && present.Page == "Voice", Is.True, "VadCardView가 만들어 Id로 표지를 단다");
            Assert.That(present.NoticeName, Is.Null, "설정 값이 아니라 숨긴 값 알림에 들지 않는다");
            Assert.That(SettingLevels.CardLevel("Voice", "MicCard", _ => true, out var mic) && mic == SettingLevel.Basic, Is.True);
        }

        // ── 기본 카드 안 고급 줄 꼬리(스펙 §4-3 — "고급" 소제목 자리) ── 0 = Basic, 1 = Advanced, 2 = Hidden
        [TestCase(new[] { 0, 0, 1, 1 }, 2)]      // 기본 둘 + 고급 꼬리 둘
        [TestCase(new[] { 0, 1, 2 }, 1)]         // 꼬리에 숨김이 섞여도 된다
        [TestCase(new[] { 0, 2, 0, 1 }, 3)]      // 숨김은 기본 줄 사이에 있어도 된다
        [TestCase(new[] { 0, 0 }, -1)]           // 고급 줄이 없다
        [TestCase(new[] { 1, 1 }, -1)]           // 통째로 고급 — 카드가 숨으니 소제목이 필요 없다
        [TestCase(new[] { 2, 1, 1 }, -1)]        // 앞에 숨김뿐 — 보이는 기본 줄이 없다
        [TestCase(new[] { 0, 1, 0 }, -1)]        // 고급 뒤에 기본 — 맨 아래에 모여 있지 않다
        public void AdvancedTailStart_FindsTheAdvancedTail(int[] levels, int expected)
        {
            var list = levels.Select(l => (SettingLevel)l).ToList();
            Assert.That(SettingLevels.AdvancedTailStart(list), Is.EqualTo(expected));
        }

        [Test]
        public void AdvancedTailStart_NullAndCardsWithoutRowOrder()
        {
            Assert.That(SettingLevels.AdvancedTailStart(null), Is.EqualTo(-1));
            Assert.That(SettingLevels.SpecRowLevels("Menu", null), Is.Empty);
            Assert.That(SettingLevels.SpecRowLevels("Menu", new SettingsLayoutSpec.Card("SizeCard")), Is.Empty, "행 순서가 없는 카드");
        }

        [Test]
        public void SpecCards_KeepAdvancedRowsAtTheBottom()
        {
            // 기본 카드 안의 고급 줄은 카드 맨 아래에 모인다(스펙 §2-5 행 순서 — 런타임이 그 앞에 "고급" 소제목을 끼운다). 행 순서를 정한 카드마다 본다.
            // 서버 연결 카드는 포트 번호 칸을 기본 보기로 올린 뒤(점검 2026-11-17 K-12 — 시작 화면이 "포트 번호를 확인"하라는데 칸이 고급에 숨어 있었다)
            // 고급 줄이 없어 꼬리도 없다.
            int withTail = 0;
            foreach (var page in SettingsLayoutSpec.PageIds)
                foreach (var card in SettingsLayoutSpec.CardsOf(page).Where(c => c.Rows != null))
                {
                    var levels = SettingLevels.SpecRowLevels(page, card);
                    bool mixed = levels.Contains(SettingLevel.Advanced) && levels.Contains(SettingLevel.Basic);
                    if (!mixed) continue;
                    Assert.That(SettingLevels.AdvancedTailStart(levels), Is.GreaterThan(0),
                        page + "/" + card.Id + " — 고급 줄이 맨 아래에 모여 있지 않다: " + string.Join(",", card.Rows));
                    withTail++;
                }
            Assert.That(withTail, Is.EqualTo(4), "고급 꼬리가 있는 기본 카드 — 캐릭터·반응·리얼톡·알림");
        }

        [Test]
        public void CharacterCard_AdvancedTailStartsAtTheFolderRow_AndTheViewCardIsAllBasic()
        {
            // 캐릭터 앱 C4a — "고급" 소제목은 [캐릭터 폴더 열기] 줄 바로 앞(그 뒤 그림 품질), 3D 보기 카드는 고급 줄이 없어 소제목이 없다
            var card = SettingsLayoutSpec.CardsOf("Menu").First(c => c.Id == "CharacterCard");
            int start = SettingLevels.AdvancedTailStart(SettingLevels.SpecRowLevels("Menu", card));
            Assert.That(start, Is.GreaterThan(0));
            Assert.That(card.Rows[start], Is.EqualTo("CharacterButtons2"));
            Assert.That(card.Rows.Skip(start), Is.EqualTo(new[] { "CharacterButtons2", "TextureQuality" }));
            var view = SettingsLayoutSpec.CardsOf("Menu").First(c => c.Id == SettingsLayoutSpec.CharacterViewCardId);
            Assert.That(SettingLevels.SpecRowLevels("Menu", view), Is.All.EqualTo(SettingLevel.Basic));
            Assert.That(SettingLevels.AdvancedTailStart(SettingLevels.SpecRowLevels("Menu", view)), Is.EqualTo(-1));
        }

        // ── 카드 단계·따로 다는 표지(C1 검토 후속 I2 — SettingsViewFilter에서 옮긴 판정) ──
        [Test]
        public void CardLevel_IsTheMostVisibleRowThatExists()
        {
            // 캐릭터 카드 — 기본 줄과 고급 줄(그림 품질)이 섞여 있다: 가장 잘 보이는 단계(작은 값)가 카드 단계
            Assert.That(SettingLevels.CardLevel("Menu", "CharacterCard", _ => true, out var mixed), Is.True);
            Assert.That(mixed, Is.EqualTo(SettingLevel.Basic));
            // 씬에 고급 줄만 남아 있으면 고급 카드 — 없는 행은 세지 않는다
            Assert.That(SettingLevels.CardLevel("Menu", "CharacterCard", row => row == "TextureQuality", out var onlyAdvanced), Is.True);
            Assert.That(onlyAdvanced, Is.EqualTo(SettingLevel.Advanced));
            // 줄이 모두 고급인 카드(프레임)
            Assert.That(SettingLevels.CardLevel("Graphic", "FrameRateCard", _ => true, out var frame), Is.True);
            Assert.That(frame, Is.EqualTo(SettingLevel.Advanced));
            // 서버 연결 카드 — 주소·접속 코드·포트가 기본(포트는 점검 2026-11-17 K-12에서 기본으로), 숨긴 [서버 설정 적용]만 있으면 숨김
            Assert.That(SettingLevels.CardLevel("Monitoring", "ConnectionCard", _ => true, out var conn), Is.True);
            Assert.That(conn, Is.EqualTo(SettingLevel.Basic));
            Assert.That(SettingLevels.CardLevel("Monitoring", "ConnectionCard", row => row == "ServerPort", out var portOnly), Is.True);
            Assert.That(portOnly, Is.EqualTo(SettingLevel.Basic));
            Assert.That(SettingLevels.CardLevel("Monitoring", "ConnectionCard", row => row == "ServerApply", out var applyOnly), Is.True);
            Assert.That(applyOnly, Is.EqualTo(SettingLevel.Hidden));
        }

        [Test]
        public void CardLevel_WholeCardWins_AndCardsWithoutRowsHaveNone()
        {
            Assert.That(SettingLevels.CardLevel("Menu", "EmotionImageCard", _ => false, out var whole), Is.True, "카드 통째 줄은 행을 보지 않는다");
            Assert.That(whole, Is.EqualTo(SettingLevel.Advanced));
            Assert.That(SettingLevels.CardLevel("Menu", "CharacterCard", _ => false, out _), Is.False, "씬에 표의 행이 하나도 없다");
            Assert.That(SettingLevels.CardLevel("Jarvis", "Card", _ => true, out _), Is.False, "코드 줄만 있는 카드(자비스) — 카드 표지 없음");
            Assert.That(SettingLevels.CardLevel("Menu", "CharacterCard", null, out _), Is.False, "행을 볼 수 없으면 없는 것");
        }

        [Test]
        public void NeedsOwnTag_RowsOnlyWhenLessVisibleThanTheCard_ChildrenWhenNotBasic()
        {
            var idleRandom = SettingLevels.Find("Menu/ReactionCard/IdleMotionRandom");        // 고급 행
            Assert.That(SettingLevels.NeedsOwnTag(idleRandom, SettingLevel.Basic), Is.True, "기본 카드 안의 고급 행");
            Assert.That(SettingLevels.NeedsOwnTag(idleRandom, SettingLevel.Advanced), Is.False, "카드와 같은 단계 — 행의 켜고 끄기는 원래 코드 몫");
            var select = SettingLevels.Find("Menu/CharacterCard/CharacterSelect");           // 기본 행
            Assert.That(SettingLevels.NeedsOwnTag(select, SettingLevel.Basic), Is.False);
            var folderRow = SettingLevels.Find("Menu/CharacterCard/CharacterButtons2");   // 고급 행([캐릭터 폴더 열기] — C4a에서 줄째 고급)
            Assert.That(SettingLevels.NeedsOwnTag(folderRow, SettingLevel.Basic), Is.True, "기본 카드 안의 고급 행");
            var myIp = SettingLevels.Find("Monitoring/ConnectionCard/IP/MyIPViewButton");    // 숨김 자식
            Assert.That(SettingLevels.NeedsOwnTag(myIp, SettingLevel.Basic), Is.True);
            Assert.That(SettingLevels.NeedsOwnTag(myIp, SettingLevel.Advanced), Is.True, "자식은 단계가 기본이 아니면 늘");
            Assert.That(SettingLevels.NeedsOwnTag(SettingLevels.Find("Menu/EmotionImageCard"), SettingLevel.Basic), Is.False, "카드 통째 줄은 카드 표지가 맡는다");
            Assert.That(SettingLevels.NeedsOwnTag(SettingLevels.Find(SettingLevels.Ids.JarvisTools), SettingLevel.Basic), Is.False, "코드 줄");
            Assert.That(SettingLevels.NeedsOwnTag(null, SettingLevel.Basic), Is.False);
        }

        [Test]
        public void PageLevelPages_AreTheWholePageTabs()
        {
            // 기동 자가 점검이 ContentArea에 이 페이지들이 있는지 본다(C1 검토 후속 M7)
            Assert.That(SettingLevels.PageLevelPages, Is.EquivalentTo(new[] { "Debug", "Guide", "About" }));
            foreach (var page in SettingLevels.PageLevelPages)
                Assert.That(SettingLevels.TryGetPageLevel(page, out _), Is.True, page);
        }
    }
}
