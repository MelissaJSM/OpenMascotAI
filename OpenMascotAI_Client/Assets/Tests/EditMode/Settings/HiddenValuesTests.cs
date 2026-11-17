// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/HiddenValuesTests.cs
// 숨긴 값 알림 판정(HiddenValues, 스펙 2026-10-16 character-app-ui §4-6·§10-4) — 경로 표가 단계 표의 고급 칸(알림 이름 있는 줄의 설정 경로)과 정확히
// 같고 리플렉션으로 읽은 칸과 같은지, 기본 설정이면 모든 페이지 0개, 고급 값 하나면 그 페이지 1개와 맞는 이름, 뺀 칸('직접 설정'이 아닐 때의 세부·
// 프리셋 권장 프레임·숨김·내부·기본 칸)은 세지 않음, 포트 ""=="3545", 실수 오차·글 앞뒤 공백, 같은 이름은 한 번(표 순서).
// EN: Hidden-values rules — the path table equals the level table's advanced paths and reads the same field as reflection; zero on
//     defaults; one change per page with its name; exclusions; port/float/string equality; names once, in table order.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace OpenMascotAI.Settings.Tests
{
    public class HiddenValuesTests
    {
        static readonly string[] Pages = { "Menu", "Graphic", "Jarvis", "Voice", "Monitoring", "Etc", "Lock", "Update" };

        /// <summary>"section.field"·"graphics.custom.field" 경로의 필드와 그 필드를 가진 객체(테스트 전용 리플렉션).</summary>
        static (object owner, FieldInfo field) Resolve(AppSettings s, string path)
        {
            object owner = s;
            var parts = path.Split('.');
            for (int i = 0; i < parts.Length - 1; i++)
                owner = owner.GetType().GetField(parts[i], BindingFlags.Public | BindingFlags.Instance).GetValue(owner);
            return (owner, owner.GetType().GetField(parts[parts.Length - 1], BindingFlags.Public | BindingFlags.Instance));
        }

        /// <summary>같은 형의 다른 값.</summary>
        static object Other(object v)
        {
            switch (v)
            {
                case bool b: return !b;
                case int n: return n + 1;
                case float f: return f + 0.25f;
                case string t: return t + "x";
                default: throw new ArgumentException("모르는 형: " + v?.GetType());
            }
        }

        static List<string> AdvancedNoticePaths()
            => SettingLevels.All.Where(e => e.Level == SettingLevel.Advanced && e.NoticeName != null).SelectMany(e => e.Paths).ToList();

        static List<HiddenValueChange> Changed(string page, AppSettings s, Func<int, int> fps = null) => HiddenValues.Changed(page, s, fps);

        static List<string> Names(string page, AppSettings s, Func<int, int> fps = null) => HiddenValues.NoticeNames(Changed(page, s, fps));

        [Test]
        public void Readers_AreExactlyTheAdvancedNoticePaths()
        {
            Assert.That(HiddenValues.ReadablePaths, Is.EquivalentTo(AdvancedNoticePaths()));
            // 62 = 63에서 서버 연결의 포트 번호를 뺐다(점검 2026-11-17 K-12 — 기본 보기로 올렸다)
            Assert.That(AdvancedNoticePaths().Count, Is.EqualTo(62), "고급 칸 62개 — 단계 표의 고급 줄이 바뀌면 이 수와 HiddenValues 읽기 표를 함께 고친다");
        }

        [Test]
        public void Readers_ReadTheSameFieldAsReflection()
        {
            foreach (var path in AdvancedNoticePaths())
            {
                var s = new AppSettings();
                var (owner, field) = Resolve(s, path);
                Assert.That(field, Is.Not.Null, path);
                var changed = Other(field.GetValue(owner));
                field.SetValue(owner, changed);   // 이 칸만 바꾼다 — 읽기가 다른 칸을 보면 값이 어긋난다
                Assert.That(HiddenValues.TryRead(s, path, out var read), Is.True, path);
                Assert.That(read, Is.EqualTo(changed), path);
            }
            Assert.That(HiddenValues.TryRead(new AppSettings(), "server.ip", out _), Is.False, "기본 칸은 읽기 표에 없다");
            Assert.That(HiddenValues.TryRead(null, "server.port", out _), Is.False);
        }

        [Test]
        public void Defaults_HaveNothingToShow_OnAnyPage()
        {
            var s = new AppSettings();
            foreach (var p in Pages) Assert.That(Changed(p, s), Is.Empty, p);
            s.Normalize();   // 파일에서 읽은 설정은 늘 정규화를 지난다
            foreach (var p in Pages) Assert.That(Changed(p, s), Is.Empty, p + " (Normalize 뒤)");
        }

        [Test]
        public void OneAdvancedValue_CountsOnItsPageOnly_WithItsName()
        {
            var s = new AppSettings();
            s.desktop.realTalkLookup = !s.desktop.realTalkLookup;
            Assert.That(Names("Etc", s), Is.EqualTo(new[] { "리얼톡 세부" }));
            Assert.That(Changed("Etc", s).Single().Path, Is.EqualTo("desktop.realTalkLookup"));
            foreach (var p in Pages.Where(p => p != "Etc")) Assert.That(Changed(p, s), Is.Empty, p);
        }

        [Test]
        public void Port_IsABasicField_SoItIsNeverAHiddenValue()
        {
            // 점검 2026-11-17 K-12 — 포트 번호는 기본 보기로 올라갔다(시작 화면이 "포트 번호를 확인"하라는데 그 칸이 고급에 숨어 있었다). 늘 보이는 칸은 숨긴 값이 아니다.
            var s = new AppSettings();
            s.server.port = "9000";
            Assert.That(Changed("Monitoring", s), Is.Empty);
            Assert.That(HiddenValues.TryRead(s, "server.port", out _), Is.False, "읽기 표에는 고급 칸만");
        }

        [TestCase("", true)]
        [TestCase("3545", true)]
        [TestCase(" 3545 ", true)]
        [TestCase("9000", false)]
        public void Port_EmptyAndDefaultAreTheSame(string port, bool same)
        {
            Assert.That(HiddenValues.Same("server.port", port, ""), Is.EqualTo(same), "'" + port + "'");
        }

        [Test]
        public void CustomGraphicsDetails_CountOnlyWhenPresetIsCustom()
        {
            var s = new AppSettings();
            s.graphics.custom.vsync = 0;
            s.graphics.custom.antiMode = 2;
            Assert.That(Changed("Graphic", s), Is.Empty, "프리셋(높음)이면 직접 설정 값은 쓰이지 않는다");
            s.graphics.presetId = GraphicsSettings.CustomPresetId;
            Assert.That(Changed("Graphic", s).Count, Is.EqualTo(2), "바꾼 값은 둘");
            Assert.That(Names("Graphic", s), Is.EqualTo(new[] { "화면 품질 세부" }), "같은 이름은 한 번");
        }

        [Test]
        public void PresetChosenFrameLimit_IsNotAChange()
        {
            Func<int, int> fps = preset => preset == 0 ? 30 : preset == 1 ? 45 : preset == 2 ? 60 : 0;   // 최저·낮음·보통의 권장 fps
            var s = new AppSettings();
            s.graphics.presetId = 0;
            s.graphics.frameLimit = GraphicsRules.FrameLimitFor(30);
            Assert.That(Changed("Graphic", s, fps), Is.Empty, "최저를 고르며 옮겨진 30fps");
            Assert.That(Names("Graphic", s), Is.EqualTo(new[] { "최대 프레임" }), "권장 fps를 모르면 기본값(60fps)과 견준다");
            s.graphics.frameLimit = GraphicsRules.FrameLimitFor(90);
            Assert.That(Names("Graphic", s, fps), Is.EqualTo(new[] { "최대 프레임" }), "사용자가 바꾼 90fps");
        }

        [Test]
        public void LegacyDefaults_AreNotAChange()
        {
            // C2 검토 후속 I2 — 기본값을 바꾸기 전에 만든 settings.json(사용자가 바꾼 적 없다): 높음(3) 프리셋의 최대 프레임 0.3, 캐릭터 말투 끔
            var s = new AppSettings();
            s.graphics.presetId = 3;
            s.graphics.frameLimit = FrameLimitMigrationRules.LegacyDefaultFrameLimit01;
            Func<int, int> fps = preset => preset == 0 ? 30 : preset == 1 ? 45 : preset == 2 ? 60 : 0;
            Assert.That(Changed("Graphic", s, fps), Is.Empty, "K4 전 기본값 0.3 — K11 이관 밖(높음 이상)이라 그대로 남은 값");
            Assert.That(Changed("Graphic", s), Is.Empty, "권장 fps를 몰라도");
            s.jarvis.useLora = false;
            Assert.That(Changed("Jarvis", s), Is.Empty, "2026-08-27 전 기본값(끔)");
            s.graphics.frameLimit = 0.5f;
            Assert.That(Names("Graphic", s, fps), Is.EqualTo(new[] { "최대 프레임" }), "옛 기본값이 아닌 값은 그대로 센다");
            Assert.That(HiddenValues.IsLegacyDefault("graphics.frameLimit", 0.3f), Is.True);
            Assert.That(HiddenValues.IsLegacyDefault("jarvis.useLora", false), Is.True);
            Assert.That(HiddenValues.IsLegacyDefault("jarvis.useLora", true), Is.False);
            Assert.That(HiddenValues.IsLegacyDefault("server.port", ""), Is.False);
        }

        [Test]
        public void FloatToleranceAndTrimmedText()
        {
            var s = new AppSettings();
            s.character.idleRandomMax += HiddenValues.FloatTolerance / 2f;
            s.desktop.realTalkPixel = " " + s.desktop.realTalkPixel + " ";
            Assert.That(Changed("Menu", s), Is.Empty);
            Assert.That(Changed("Etc", s), Is.Empty);
            s.desktop.realTalkPixel = "Ultra";
            Assert.That(Names("Etc", s), Is.EqualTo(new[] { "리얼톡 세부" }));
        }

        [Test]
        public void BasicHiddenAndInternalFields_AreNeverCounted()
        {
            var s = new AppSettings();
            s.server.ip = "192.0.2.10";                          // 기본 칸
            s.voice.speakerThreshold = 0.6f;                     // 기본 칸(등록·보정이 저장하는 엄격도)
            s.graphics.custom.dynamicResolution = false;         // 숨김 칸('직접 설정'이어도 세지 않는다)
            s.graphics.presetId = GraphicsSettings.CustomPresetId;   // 화면 품질 자체는 기본 칸
            s.misc.showAdvanced = true;                          // 내부 칸
            s.misc.quietMode = true;
            foreach (var p in Pages) Assert.That(Changed(p, s), Is.Empty, p);
        }

        [Test]
        public void Names_FollowTheTableOrder_EachOnce()
        {
            var s = new AppSettings();
            s.misc.emotion = true;                    // 감정 상태 함께 보내기
            s.desktop.realTalkLookup = false;         // 리얼톡 세부
            s.desktop.captureVisible = false;         // 리얼톡 세부(같은 이름)
            s.notificationFilter.minIntervalSec = 30; // 알림 거르기
            Assert.That(Changed("Etc", s).Count, Is.EqualTo(4));
            Assert.That(Names("Etc", s), Is.EqualTo(new[] { "리얼톡 세부", "알림 거르기", "감정 상태 함께 보내기" }));
        }

        [Test]
        public void NothingToCompare_IsEmpty()
        {
            Assert.That(Changed("Etc", null), Is.Empty);
            Assert.That(Changed("", new AppSettings()), Is.Empty);
            Assert.That(Changed("Nope", new AppSettings()), Is.Empty);
            Assert.That(HiddenValues.NoticeNames(null), Is.Empty);
        }
    }
}
