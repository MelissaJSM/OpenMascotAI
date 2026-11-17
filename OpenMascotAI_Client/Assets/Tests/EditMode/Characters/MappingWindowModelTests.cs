// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Characters/MappingWindowModelTests.cs
// 표정·모션 설정 창의 글과 규칙(Characters/Ui/MappingWindowModel — 캐릭터 앱 C8, 스펙 2026-10-16 character-app-ui §7·§4-7·§9-1): 고급 카드 둘, 해요체·옛 이름 없음,
// 버튼과 안내, 결과 한 줄(스펙 문장 그대로), 진단 카드 글, 씬 글자 표(Settings/SettingsLayoutSpec)와 같은 글.
// EN: Copy and rules of the expressions & motions window — the two advanced cards, polite style without old names, button labels and hints,
//     the result lines, the diagnostics card text, and the strings shared with the scene text table.
// ──────────────────────────────────────────────────────────────────────────────
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using OpenMascotAI.Characters.Ui;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    public class MappingWindowModelTests
    {
        [SetUp]
        public void SetUp() => Loc.ResetForTests();   // 한국어 원문으로 본다

        [TearDown]
        public void TearDown() => Loc.ResetForTests();   // 영어로 읽은 테스트 뒤 다른 테스트가 한국어 원문을 보게

        [Test]
        public void AdvancedCards_AreThePartsAndDiagnosticsCards()
        {
            // 결정 8(스펙 §4-7) — 부위별 터치 반응·진단은 '고급 설정 보기'가 켜졌을 때만, 다른 카드는 늘
            Assert.That(MappingWindowModel.AdvancedCards, Is.EqualTo(new[] { "GroupCard", "DiagCard" }));
            Assert.That(MappingWindowModel.IsCardShown("GroupCard", advanced: false), Is.False);
            Assert.That(MappingWindowModel.IsCardShown("DiagCard", advanced: false), Is.False);
            Assert.That(MappingWindowModel.IsCardShown("GroupCard", advanced: true), Is.True);
            foreach (var card in new[] { "ExpressionCard", "MotionPresetCard", "IdleCard", "TouchCard", "ReactCard", "ConfirmCard" })
                Assert.That(MappingWindowModel.IsCardShown(card, advanced: false), Is.True, card);
        }

        [Test]
        public void Copy_IsPolite_AndUsesNoOldOrDeveloperWords()
        {
            var copy = typeof(MappingWindowModel).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.IsLiteral && f.FieldType == typeof(string)).Select(f => (f.Name, (string)f.GetRawConstantValue())).ToList();
            Assert.That(copy.Count, Is.GreaterThanOrEqualTo(25));
            foreach (var (name, text) in copy)
            {
                StringAssert.DoesNotContain("니다", text, name + " — 해요체");
                foreach (var word in new[] { "매핑", "슬롯", "매니페스트", ".json", "로드", "파츠", "자동 배정", "[내장]" })
                    StringAssert.DoesNotContain(word, text, name + " — " + word);
            }
        }

        [Test]
        public void Buttons_AndHints_FollowTheCharacterKind()
        {
            Assert.That(MappingWindowModel.GenerateButtonLabel(vrm: true, generated: false), Is.EqualTo("표정·모션 만들기 (2D 전용)"));
            Assert.That(MappingWindowModel.GenerateButtonLabel(vrm: false, generated: false), Is.EqualTo("표정·모션 만들기"));
            Assert.That(MappingWindowModel.GenerateButtonLabel(vrm: false, generated: true), Is.EqualTo("만든 표정·모션 지우기"));
            Assert.That(MappingWindowModel.ActionsHint(vrm: true, generated: false), Is.EqualTo(MappingWindowModel.VrmHint + "\n" + MappingWindowModel.AutoMapHint));
            Assert.That(MappingWindowModel.ActionsHint(vrm: false, generated: true), Does.StartWith(MappingWindowModel.DeleteGeneratedHint + "\n"));
            Assert.That(MappingWindowModel.ActionsHint(vrm: false, generated: false), Does.StartWith(MappingWindowModel.GenerateHint + "\n"));
            // 스펙 §7 — 지우기 안내와 3D 안내는 스펙 문장 그대로
            StringAssert.EndsWith("자동으로 만든 파일만 지우고 연결을 풀어요(캐릭터 원래 파일은 그대로).", MappingWindowModel.DeleteGeneratedHint);
            Assert.That(MappingWindowModel.VrmHint, Is.EqualTo("3D 캐릭터는 폴더의 움직임 파일과 기본 제공 움직임을 함께 보여 줘요. 표정·모션 만들기는 2D 캐릭터만 돼요."));
        }

        [Test]
        public void ResultLines_FollowTheSpec()
        {
            Assert.That(MappingWindowModel.GenerateDone(4, 11, 6, 6, 2),
                Is.EqualTo("만들었어요 — 표정 4개 · 대기 모션 11개 · 터치 반응 6개 · 민감 부위 반응 6개 · 머리 쓰다듬기 2개"));
            Assert.That(MappingWindowModel.DeleteGeneratedDone(33), Is.EqualTo("만든 표정·모션 파일 33개를 지웠어요."));
            Assert.That(MappingWindowModel.WithSaveResult("끝", saved: true), Is.EqualTo("끝"));
            Assert.That(MappingWindowModel.WithSaveResult("끝", saved: false), Is.EqualTo("끝\n" + MappingWindowModel.NotSavedNote));
            Assert.That(MappingWindowModel.EmptyListHint, Is.EqualTo("켜진 모션이 없어서 이 목록의 움직임은 나오지 않아요."));
            Assert.That(MappingWindowModel.NewPartName(2), Is.EqualTo("부위 2"));
        }

        [Test]
        public void AutoPartKept_NamesThePartAndSaysWhy()
        {
            // 점검 2026-11-17 K-21 — 자동 부위는 지워도 다음에 불러올 때 되살아난다: [삭제]를 받지 않고 까닭을 말한다
            Assert.That(MappingWindowModel.AutoPartKept("Chest"), Is.EqualTo("'Chest'은(는) 캐릭터를 불러올 때마다 자동으로 만들어지는 부위라 지울 수 없어요."));
            Assert.That(MappingWindowModel.AutoPartKept(null), Does.StartWith("''"));
        }

        [Test]
        public void Failures_AndTheBadgeTip_SayWhatToDo()
        {
            // 할 일이 없던 실패 둘과 제목 배지 풍선(캐릭터 앱 C9 — C7·C8 검토 후속 M-12)
            StringAssert.EndsWith("[" + SettingsLayoutSpec.MappingAutoMapLabel + "]으로 연결할 수 있어요.", MappingWindowModel.NothingToBuild);
            StringAssert.EndsWith("확인해 주세요.", MappingWindowModel.PreviewFailed);
            StringAssert.DoesNotContain("[취소]", MappingWindowModel.SaveBadgeTip, "이 창의 [취소]는 확인 카드의 것");
            StringAssert.Contains("되돌리려면", MappingWindowModel.SaveBadgeTip);
        }

        [Test]
        public void DiagnosticsCard_PointsAtTheDeveloperTab_AndNamesTheBuiltinFolderFor3D()
        {
            StringAssert.Contains("'개발자 도구' 탭의 '캐릭터' 카드", MappingWindowModel.DiagnosticsCardText(vrm: false));
            StringAssert.DoesNotContain("DefaultVrma", MappingWindowModel.DiagnosticsCardText(vrm: false));
            StringAssert.EndsWith("기본 제공 움직임 폴더: CharacterPacks/DefaultVrma", MappingWindowModel.DiagnosticsCardText(vrm: true));
        }

        [Test]
        public void SharedStrings_MatchTheSceneTextTable()
        {
            // 씬 버튼 글(SettingsLayoutSpec — Settings 어셈블리)과 알림 제목·맨 위 한 줄이 부르는 이름이 같은 말이다
            Assert.That(MappingWindowModel.AutoMapTitle, Is.EqualTo(SettingsLayoutSpec.MappingAutoMapLabel));
            StringAssert.Contains("[" + SettingsLayoutSpec.MappingAutoMapLabel + "]", MappingWindowModel.SaveNote);
            // 한 번에 고르기 안내는 줄의 출처 표시 이름 셋을 그대로 부른다
            foreach (var word in new[] { MappingNames.AuthorWord, MappingNames.ProgramWord, MappingNames.BuiltinWord })
                StringAssert.Contains("'" + word + "'", SettingsLayoutSpec.MappingPresetHint, word);
        }

        [Test]
        public void English_PartTermsAllSayPart()
        {
            // 부위 카드의 영어 낱말이 하나다 — 카드 제목·[부위 추가]·부위 이름 칸·새 부위 이름·부위 삭제 확인(C5·C6 검토 후속 M7: "Delete the 'Group 1' part?"가
            // group과 part를 섞었다). 번역 표(Resources/Localization/en.json — Task 4·5가 채웠다)를 그대로 읽는다
            var table = File.ReadAllText(Path.Combine(Application.dataPath, "Resources", "Localization", "en.json"));
            Assert.That(Loc.Init(Loc.English, table), Is.True, "영어 번역 표(Resources/Localization/en.json)를 읽지 못했다");
            var texts = new[]
            {
                Loc.T(SettingsLayoutSpec.MappingPartsHeader), Loc.T(SettingsLayoutSpec.MappingAddPartLabel), Loc.T(SettingsLayoutSpec.MappingPartNamePlaceholder),
                MappingWindowModel.NewPartName(1), ConfirmText.GroupDelete(MappingWindowModel.NewPartName(1)),
            };
            foreach (var t in texts)
            {
                StringAssert.Contains("part", t.ToLowerInvariant(), t);
                StringAssert.DoesNotContain("group", t.ToLowerInvariant(), t);
            }
        }
    }
}
