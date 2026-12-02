using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Characters.Ui;

namespace OpenMascotAI.Characters.Tests
{
    public class CharacterUiModelTests
    {
        static CharacterEntry E(string id, string name = null)
            => new CharacterEntry { Id = id, Dir = id, Manifest = new CharacterManifest { displayName = name ?? id } };

        [Test]
        public void CharacterOptions_UseDisplayName_DisambiguateDuplicates_SelectCurrent()
        {
            var o = CharacterUiModel.BuildCharacterOptions(new[] { E("Lucia", "멜리사3"), E("A", "히요리"), E("A_2", "히요리") }, "A_2");
            CollectionAssert.AreEqual(new[] { "[2D] 멜리사3", "[2D] 히요리 (A)", "[2D] 히요리 (A_2)" }, o.Labels);
            CollectionAssert.AreEqual(new[] { "Lucia", "A", "A_2" }, o.Ids);
            Assert.AreEqual(2, o.SelectedIndex);
        }

        [Test]
        public void CharacterOptions_UnknownCurrent_SelectsFirst_EmptyList_HasPlaceholder()
        {
            Assert.AreEqual(0, CharacterUiModel.BuildCharacterOptions(new[] { E("Lucia") }, "nope").SelectedIndex);
            var empty = CharacterUiModel.BuildCharacterOptions(new CharacterEntry[0], "Lucia");
            CollectionAssert.AreEqual(new[] { CharacterUiModel.NoCharacterLabel }, empty.Labels);
            Assert.AreEqual(0, empty.Ids.Count);
            Assert.AreEqual(0, empty.SelectedIndex);
        }

        [Test]
        public void CharacterOptions_PrefixKindBadge()
        {
            var e2 = new CharacterEntry { Id = "Lucia", Manifest = new CharacterManifest { displayName = "루시아" } };
            var e3 = new CharacterEntry { Id = "Doll", Manifest = new CharacterManifest { displayName = "Doll" } };
            e3.Manifest.Kind = CharacterKind.Vrm;
            var o = CharacterUiModel.BuildCharacterOptions(new[] { e2, e3 }, "Doll");
            Assert.AreEqual("[2D] 루시아", o.Labels[0]);
            Assert.AreEqual("[3D] Doll", o.Labels[1]);
            Assert.AreEqual(1, o.SelectedIndex);
        }

        [Test]
        public void VrmExpressionOptions_PresetsFirst_CustomAfter_ProceduralExcluded()
        {
            var keys = new[] { "aa", "blink", "Wink", "sad", "happy", "lookUp", "neutral", "angry", "surprised", "relaxed", "Zzz" };
            var o = CharacterUiModel.BuildVrmExpressionOptions(keys, "Wink", EmotionSlots.Happy);   // 로딩 슬롯이 아니면 합성 로딩 항목 없음
            Assert.AreEqual(CharacterUiModel.NoneLabel, o.Labels[0]); Assert.AreEqual("", o.Ids[0]);
            CollectionAssert.AreEqual(new[] { "", "happy", "angry", "sad", "relaxed", "surprised", "neutral", "Wink", "Zzz" }, o.Ids);
            Assert.AreEqual(7, o.SelectedIndex);
            Assert.AreEqual("기쁨", o.Labels[1]);   // 프리셋은 한국어 이름(키는 풍선 — 캐릭터 앱 C8)
            Assert.AreEqual("Wink", o.Labels[7]);
        }

        [Test]
        public void VrmExpressionOptions_LoadingSlot_OffersSyntheticLoadingFirst()
        {
            var keys = new[] { "happy", "surprised", "lookUp" };
            var o = CharacterUiModel.BuildVrmExpressionOptions(keys, OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.LoadingKey, EmotionSlots.Loading);
            CollectionAssert.AreEqual(new[] { "", OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.LoadingKey, "happy", "surprised" }, o.Ids);
            Assert.AreEqual(1, o.SelectedIndex);
            Assert.AreEqual("생각 중 (자동 생성)", o.Labels[1], "감정 칸 이름 + 자동 생성 표시(캐릭터 앱 C8)");
            // 슬롯 미지정(기본)도 포함, 다른 슬롯이라도 현재 값이 합성 키면 보존을 위해 포함
            Assert.Contains(OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.LoadingKey, CharacterUiModel.BuildVrmExpressionOptions(keys, "").Ids);
            Assert.Contains(OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.LoadingKey, CharacterUiModel.BuildVrmExpressionOptions(keys, OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.LoadingKey, EmotionSlots.Happy).Ids);
        }

        [Test]
        public void BoneTokens_ParseValidatesAgainstGroups_AndJoins()
        {
            CollectionAssert.AreEqual(new[] { "Head", "LeftArm" }, CharacterUiModel.ParseBoneTokens("head, LeftArm, Nope, , leftarm"));   // 대소문자 정규화·중복 제거·미지 토큰 제외
            Assert.AreEqual("Head, Body", CharacterUiModel.JoinPrefixes(new[] { "Head", "Body" }));
            Assert.AreEqual(0, CharacterUiModel.ParseBoneTokens("").Length);
        }

        [Test]
        public void TextureQuality_IndexRoundTrip()
        {
            Assert.AreEqual(4, CharacterUiModel.TextureQualityLabels.Length);
            foreach (TextureQuality q in System.Enum.GetValues(typeof(TextureQuality)))
                Assert.AreEqual(q, CharacterUiModel.TextureQualityFromIndex(CharacterUiModel.TextureQualityToIndex(q)));
            Assert.AreEqual(TextureQuality.Original, CharacterUiModel.TextureQualityFromIndex(99));
        }

        [Test]
        public void ExpressionOptions_NoneFirst_SortedOrdinal_SelectCurrent()
        {
            var files = new[] { "m.model3.json", "b.exp3.json", "a.exp3.json", "x.motion3.json" };
            var o = CharacterUiModel.BuildExpressionOptions(files, "b.exp3.json");
            CollectionAssert.AreEqual(new[] { CharacterUiModel.NoneLabel, "a", "b" }, o.Labels, "폴더·확장자를 뺀 이름(파일은 Ids — 캐릭터 앱 C8)");
            Assert.AreEqual(2, o.SelectedIndex);
            Assert.AreEqual(0, CharacterUiModel.BuildExpressionOptions(files, "").SelectedIndex);
            Assert.AreEqual("", CharacterUiModel.ExpressionFileFromIndex(o, 0));
            Assert.AreEqual("a.exp3.json", CharacterUiModel.ExpressionFileFromIndex(o, 1));
        }

        [Test]
        public void MotionFiles_FilterAndSort()
        {
            CollectionAssert.AreEqual(new[] { "a.motion3.json", "b.motion3.json" },
                CharacterUiModel.MotionFiles(new[] { "b.motion3.json", "x.exp3.json", "a.motion3.json" }));
        }

        [Test]
        public void VrmaFiles_FiltersByExtension()
        {
            // Filter는 확장자 대소문자 무시 → "b.VRMA"도 포함(Ordinal 정렬: 대문자 먼저).
            CollectionAssert.AreEqual(new[] { "a.vrma", "b.VRMA" },
                CharacterUiModel.VrmaFiles(new[] { "a.vrma", "b.VRMA", "c.motion3.json", "d.vrm" }));
        }

        [Test]
        public void ToggleInList_AppendsAndRemoves_PreservingOrder()
        {
            var l = new[] { "a", "b" };
            CollectionAssert.AreEqual(new[] { "a", "b", "c" }, CharacterUiModel.ToggleInList(l, "c", true));
            CollectionAssert.AreEqual(new[] { "a", "b" }, CharacterUiModel.ToggleInList(l, "b", true));   // 중복 추가 없음
            CollectionAssert.AreEqual(new[] { "b" }, CharacterUiModel.ToggleInList(l, "a", false));
            CollectionAssert.AreEqual(new[] { "a", "b" }, CharacterUiModel.ToggleInList(l, "zzz", false));
        }

        [Test]
        public void Prefixes_ParseAndJoin()
        {
            CollectionAssert.AreEqual(new[] { "ArtMesh1", "Hair" }, CharacterUiModel.ParsePrefixes(" ArtMesh1, Hair ,, "));
            Assert.AreEqual("ArtMesh1, Hair", CharacterUiModel.JoinPrefixes(new[] { "ArtMesh1", "Hair" }));
            Assert.AreEqual(0, CharacterUiModel.ParsePrefixes(null).Length);
        }

        [Test]
        public void StatusText_LoadingWinsOverError()
        {
            Assert.AreEqual(CharacterUiModel.LoadingLabel, CharacterUiModel.StatusText(true, "err"));
            Assert.AreEqual("err", CharacterUiModel.StatusText(false, "err"));
            Assert.AreEqual("", CharacterUiModel.StatusText(false, null));
        }

        [Test]
        public void DiagnosticsText_WarningsFirst_ThenLines()
        {
            var e = new CharacterEntry { Id = "A" }; e.Warnings.Add("W1");
            var t = CharacterUiModel.BuildDiagnosticsText(e, new List<string> { "L1", "L2" });
            StringAssert.StartsWith("⚠ W1", t);
            StringAssert.Contains("L1\nL2", t);
            Assert.AreEqual(CharacterUiModel.NoDiagnosticsLabel, CharacterUiModel.BuildDiagnosticsText(null, null));
        }

        /// <summary>3인자 오버로드: 경고 → 로드 진단 → 재빌드 구획(있을 때만) → 안내 푸터.</summary>
        [Test]
        public void DiagnosticsText_ThreeSection_WithRebuildAndFooter()
        {
            var e = new CharacterEntry { Id = "A" }; e.Warnings.Add("W1");
            var t = CharacterUiModel.BuildDiagnosticsText(e, new[] { "L1" }, new[] { "R1" });
            StringAssert.StartsWith("⚠ W1\nL1", t);
            StringAssert.Contains(CharacterUiModel.RebuildHeader + "\nR1", t);
            StringAssert.EndsWith(CharacterUiModel.DiagnosticsFooter, t);
            var noRebuild = CharacterUiModel.BuildDiagnosticsText(e, new[] { "L1" }, new string[0]);
            Assert.IsFalse(noRebuild.Contains(CharacterUiModel.RebuildHeader));
            StringAssert.EndsWith(CharacterUiModel.DiagnosticsFooter, noRebuild);
            // 아무것도 없으면 "(진단 없음)" + 푸터
            var empty = CharacterUiModel.BuildDiagnosticsText(null, null, null);
            StringAssert.StartsWith(CharacterUiModel.NoDiagnosticsLabel, empty);
            StringAssert.EndsWith(CharacterUiModel.DiagnosticsFooter, empty);
        }

        [Test]
        public void ViewSliders_RoundTrip_AndClamp()
        {
            Assert.AreEqual(1.1f, CharacterUiModel.LightFromSlider(0.5f), 1e-5f);
            Assert.AreEqual(0.5f, CharacterUiModel.LightToSlider(1.1f), 1e-5f);
            Assert.AreEqual(0f, CharacterUiModel.PitchFromSlider(0.5f), 1e-5f);
            Assert.AreEqual(90f, CharacterUiModel.PitchFromSlider(1f), 1e-5f);
            Assert.AreEqual(-180f, CharacterUiModel.YawFromSlider(0f), 1e-5f);
            Assert.AreEqual(1f, CharacterUiModel.YawToSlider(999f), 1e-5f);    // 범위 밖 → 클램프
            Assert.AreEqual(0.5f, CharacterUiModel.YawToSlider(0f), 1e-5f);
            Assert.AreEqual(2f, CharacterUiModel.LightFromSlider(1.7f), 1e-5f);  // t 클램프
        }

        [Test]
        public void ViewSliderRanges_MatchSettingsLimits()
        {
            // 회전 한계는 CharacterState가 단일 출처다. 예전엔 슬라이더 환산·드라이버 클램프·
            // 설정 정화 세 곳에 리터럴이 흩어져 있어, 한 곳만 넓히면 드라이버가 조용히 다시 잘라
            // 슬라이더만 움직이고 캐릭터는 옛 한계에서 멈췄다. 갈라지면 여기서 잡는다.
            Assert.AreEqual(OpenMascotAI.Settings.CharacterState.CameraPitchLimit,
                CharacterUiModel.PitchRange, 1e-5f);
            Assert.AreEqual(OpenMascotAI.Settings.CharacterState.CameraYawLimit,
                CharacterUiModel.YawRange, 1e-5f);
        }

        // ── 캐릭터 카드 문구(스펙 2026-10-16 character-app-ui §3-1·§5-2, 캐릭터 앱 C4a) ──
        [Test]
        public void DeleteButtonAndConfirm_SayWhatIsLost()
        {
            Assert.AreEqual("처음 상태로 되돌리기", CharacterUiModel.DeleteButtonLabel(true));
            Assert.AreEqual("삭제", CharacterUiModel.DeleteButtonLabel(false));
            Assert.AreEqual("기본 캐릭터를 처음 받은 상태로 되돌릴까요? 바꾼 표정·모션 설정과 감정 이미지가 사라져요.", CharacterUiModel.ConfirmText(true, "루시아"),
                "되돌리기는 기본 캐릭터 폴더를 통째로 다시 만든다 — 감정 이미지도 사라진다(C4a 검토 후속)");
            Assert.AreEqual("'히요리' 캐릭터를 지울까요? 캐릭터 폴더가 통째로 지워지고 되돌릴 수 없어요.", CharacterUiModel.ConfirmText(false, "히요리"));
            Assert.AreEqual("되돌리기", CharacterUiModel.ConfirmOkLabel(true));
            Assert.AreEqual("삭제", CharacterUiModel.ConfirmOkLabel(false));
        }

        [Test]
        public void ImportFailure_WrongFileIsTheBody_OtherReasonsGoToDetails()
        {
            var wrong = CharacterLibrary.WrongFileTypeMessage;
            Assert.AreEqual("Live2D 캐릭터 파일(model3)이나 VRM 파일을 골라 주세요.", wrong);
            Assert.AreEqual(wrong, CharacterUiModel.FailureBody(CharacterUiModel.CardFailure.Import, wrong));
            Assert.AreEqual("", CharacterUiModel.FailureDetail(CharacterUiModel.CardFailure.Import, wrong), "본문으로 쓴 이유는 자세히에 또 쓰지 않는다");
            Assert.AreEqual("캐릭터 파일을 읽지 못했어요.", CharacterUiModel.FailureBody(CharacterUiModel.CardFailure.Import, "moc3 파일이 없어요: a.moc3"));
            Assert.AreEqual("moc3 파일이 없어요: a.moc3", CharacterUiModel.FailureDetail(CharacterUiModel.CardFailure.Import, "moc3 파일이 없어요: a.moc3"));
        }

        [Test]
        public void ImportFailure_RejectedFilesSayWhatToDo_AndCopyFailureNamesDiskAndPermission()
        {
            // C4a 검토 후속 — 파일을 읽고 나서 거절한 경우(이미 가져온 캐릭터·캐릭터 폴더를 품은 폴더·다른 캐릭터를 불러오는 중)는 "읽지 못했어요"가 아니라 할 일을 말한다
            Assert.AreEqual("이미 가져온 캐릭터예요. 캐릭터 고르기 목록에서 골라 주세요.",
                CharacterUiModel.FailureBody(CharacterUiModel.CardFailure.Import, CharacterLibrary.AlreadyInLibraryMessage));
            Assert.AreEqual("", CharacterUiModel.FailureDetail(CharacterUiModel.CardFailure.Import, CharacterLibrary.AlreadyInLibraryMessage), "본문이 이유를 말하면 자세히는 없다");
            StringAssert.Contains("다른 곳에 두고", CharacterUiModel.FailureBody(CharacterUiModel.CardFailure.Import, CharacterLibrary.LibraryParentMessage));
            Assert.AreEqual("", CharacterUiModel.FailureDetail(CharacterUiModel.CardFailure.Import, CharacterLibrary.LibraryParentMessage));
            Assert.AreEqual("다른 캐릭터를 불러오는 중이에요. 끝난 뒤 다시 해 주세요.",
                CharacterUiModel.FailureBody(CharacterUiModel.CardFailure.Import, CharacterHost.BusyMessage));
            // 캐릭터 폴더로 옮기지 못했으면 디스크 공간·쓰기 권한을 말하고, 원문(예외 글)은 자세히로
            var copy = CharacterLibrary.CopyFailedMessage("디스크가 가득 찼다");
            Assert.IsTrue(CharacterLibrary.IsCopyFailedMessage(copy));
            Assert.IsFalse(CharacterLibrary.IsCopyFailedMessage("moc3 파일이 없어요: a.moc3"));
            Assert.IsFalse(CharacterLibrary.IsCopyFailedMessage(null));
            StringAssert.Contains("디스크 공간", CharacterUiModel.FailureBody(CharacterUiModel.CardFailure.Import, copy));
            Assert.AreEqual(copy, CharacterUiModel.FailureDetail(CharacterUiModel.CardFailure.Import, copy));
        }

        [Test]
        public void ImportFailure_BroadOrOversizedFolder_IsTheBody()
        {
            // 점검 2026-11-17 K-5 — 폴더를 통째로 복사하면 안 되는 자리·지나치게 큰 폴더: 이유가 곧 할 일이라 본문으로 쓰고 자세히에는 또 쓰지 않는다
            foreach (var reason in new[] { CharacterLibrary.BroadFolderMessage, CharacterLibrary.FolderTooLargeMessage })
            {
                Assert.AreEqual(reason, CharacterUiModel.FailureBody(CharacterUiModel.CardFailure.Import, reason));
                Assert.AreEqual("", CharacterUiModel.FailureDetail(CharacterUiModel.CardFailure.Import, reason));
                StringAssert.Contains("통째로 복사", reason, "왜 안 되는지");
                StringAssert.Contains("폴더를 따로 만들어", reason, "할 일");
                Assert.That(reason, Does.EndWith("요."), "해요체");
            }
            Assert.AreNotEqual(CharacterLibrary.BroadFolderMessage, CharacterLibrary.FolderTooLargeMessage);
        }

        [Test]
        public void LoadFailedCharacter_CanBeOfferedForDeletion_UnlessDefaultOrCurrent()
        {
            // 점검 2026-11-17 K-4 — 불러오지 못한 캐릭터는 지금 캐릭터가 되지 못해 [삭제]로 지울 수 없었다: 실패 알림 뒤 확인 줄로 묻는다
            Assert.IsTrue(CharacterUiModel.CanOfferDeleteAfterLoadFailure("Broken", "Lucia"));
            Assert.IsTrue(CharacterUiModel.CanOfferDeleteAfterLoadFailure("Broken", ""), "지금 캐릭터가 없어도");
            Assert.IsTrue(CharacterUiModel.CanOfferDeleteAfterLoadFailure("Broken", null));
            Assert.IsFalse(CharacterUiModel.CanOfferDeleteAfterLoadFailure(CharacterPaths.DefaultId, "Mao"), "기본 캐릭터는 지우지 않는다");
            Assert.IsFalse(CharacterUiModel.CanOfferDeleteAfterLoadFailure(CharacterPaths.DefaultId.ToUpperInvariant(), "Mao"), "기본 id 비교는 대소문자 무관");
            Assert.IsFalse(CharacterUiModel.CanOfferDeleteAfterLoadFailure("Mao", "mao"), "지금 떠 있는 캐릭터는 [삭제]가 맡는다");
            Assert.IsFalse(CharacterUiModel.CanOfferDeleteAfterLoadFailure("", "Lucia"));
            Assert.IsFalse(CharacterUiModel.CanOfferDeleteAfterLoadFailure(null, "Lucia"));
            Assert.AreEqual("'히요리' 캐릭터를 불러오지 못했어요. 이 캐릭터를 지울까요? 캐릭터 폴더가 통째로 지워지고 되돌릴 수 없어요.",
                CharacterUiModel.LoadFailedDeleteConfirmText("히요리"));
        }

        // [삭제] 자리: 캐릭터가 없거나 기본 캐릭터면 [처음 상태로 되돌리기] — 부팅 알림이 그 버튼을 누르라고 한다(C4a 검토 후속 — 전에는 캐릭터가 없으면 빨간 [삭제]가 보이고 아무 일도 없었다)
        [TestCase(false, false, true)]
        [TestCase(false, true, true)]
        [TestCase(true, true, true)]
        [TestCase(true, false, false)]
        public void RestoreCase_IsNoCharacterOrTheDefault(bool hasCurrent, bool currentIsDefault, bool restore)
        {
            Assert.AreEqual(restore, CharacterUiModel.IsRestoreCase(hasCurrent, currentIsDefault));
        }

        [Test]
        public void EveryCardFailure_HasATitleAndAPoliteBody_AndKeepsTheReasonForDetails()
        {
            foreach (CharacterUiModel.CardFailure f in System.Enum.GetValues(typeof(CharacterUiModel.CardFailure)))
            {
                Assert.That(CharacterUiModel.FailureTitle(f), Is.Not.Empty, f.ToString());
                var body = CharacterUiModel.FailureBody(f, "x");
                Assert.That(body, Is.Not.Empty.And.Not.EqualTo("x"), f + " — 본문은 이유 원문이 아니다");
                Assert.That(body, Does.EndWith("요."), f + " — 해요체");
                Assert.AreEqual("x", CharacterUiModel.FailureDetail(f, "x"), f.ToString());
                Assert.AreEqual("", CharacterUiModel.FailureDetail(f, null), f.ToString());
            }
            Assert.AreEqual("캐릭터 가져오기", CharacterUiModel.FailureTitle(CharacterUiModel.CardFailure.Import), "버튼 이름과 같은 말");
            Assert.AreEqual("처음 상태로 되돌리기", CharacterUiModel.FailureTitle(CharacterUiModel.CardFailure.Restore));
        }

        [Test]
        public void TextureQualityLabels_MatchTheBakedDropdown()
        {
            // 인덱스 ↔ enum 대응(TextureQualityOrder)이 씬 드롭다운 선택지(SettingsLayoutBaker가 굽는다)와 같은 순서여야 한다(캐릭터 앱 C4a)
            CollectionAssert.AreEqual(OpenMascotAI.Settings.SettingsLayoutSpec.DropdownOptions["TextureQuality"], CharacterUiModel.TextureQualityLabels);
            Assert.AreEqual(TextureQuality.Down4096, CharacterUiModel.TextureQualityFromIndex(2));
        }

        [Test]
        public void ImportDialogFilter_KeepsThePatterns_AndBootAlertNamesTheNewButton()
        {
            var filter = CharacterUiModel.ImportDialogFilter;
            StringAssert.Contains("*.model3.json;*.vrm", filter);
            Assert.AreEqual(6, filter.Split('|').Length, "운영체제 파일 고르기 창의 필터 꼴 — 설명|패턴 세 쌍");
            Assert.That(CharacterUiModel.ImportDialogTitle, Is.Not.Empty);
            // 부팅 알림이 누르라는 버튼 = 캐릭터를 하나도 불러오지 못했을 때 카드의 [삭제] 자리 글(C4a 검토 후속 — 전에는 그때 빨간 [삭제]가 보였다)
            var noCharacterButton = CharacterUiModel.DeleteButtonLabel(CharacterUiModel.IsRestoreCase(hasCurrent: false, currentIsDefault: false));
            Assert.AreEqual("처음 상태로 되돌리기", noCharacterButton);
            StringAssert.Contains("[" + noCharacterButton + "]", CharacterUiModel.BootLoadFailedBody);
            StringAssert.DoesNotContain("니다", CharacterUiModel.BootLoadFailedBody);
        }

        [Test]
        public void ManifestSaveFailed_BodySaysWhatHappened_DetailNamesCharacterPathAndLock()
        {
            // 스펙 §7(캐릭터 앱 C8·C9) — 본문은 무슨 일인지·그 결과·할 일, 경우마다(C7·C8 검토 후속 M-6), 파일 이름·경로는 '▸ 자세히'
            Assert.AreEqual("캐릭터 설정 파일을 저장하지 못했어요. 지금 바꾼 것은 앱을 다시 켜면 사라져요 — 잠시 뒤 다시 바꾸면 그때 함께 저장돼요.", CharacterUiModel.ManifestSaveFailedBody);
            Assert.AreEqual("캐릭터 설정 파일을 저장하지 못해 바꾸지 않았어요. 잠시 뒤 다시 해 주세요.", CharacterUiModel.ManifestSaveRevertedBody);
            StringAssert.DoesNotContain("사라져요", CharacterUiModel.ManifestSaveRevertedBody, "되돌렸으니 사라질 변경이 없다");
            StringAssert.StartsWith("이미지는 바꿨지만", CharacterUiModel.ManifestSaveImageBody);
            StringAssert.Contains("다음에 설정이 저장될 때 함께 적혀요", CharacterUiModel.ManifestSaveImageBody);
            foreach (var body in new[] { CharacterUiModel.ManifestSaveFailedBody, CharacterUiModel.ManifestSaveRevertedBody, CharacterUiModel.ManifestSaveImageBody })
                StringAssert.DoesNotContain("니다", body, "해요체");
            // 2026-08-29 제보: 파일명이 전 캐릭터 공통(lucia.character.json)이라 "루시아 에러"로 오인했다 — 자세히에 캐릭터 이름과 잠금 힌트를 함께
            var detail = CharacterUiModel.ManifestSaveFailedDetail("히요리", "Characters/hiyori");
            StringAssert.StartsWith("히요리 — ", detail);
            StringAssert.Contains(CharacterManifest.FileName, detail);
            StringAssert.Contains("잠갔", detail);
            StringAssert.DoesNotContain("니다", detail, "해요체");
            // 이름·폴더가 비어도 파일 이름은 남는다
            StringAssert.StartsWith(CharacterManifest.FileName + "\n", CharacterUiModel.ManifestSaveFailedDetail("", ""));
        }

        static readonly string[] Folder2D =
        {
            "m1.motion3.json", "artist/react_pose.motion3.json", "oma_idle_breath.motion3.json", "oma_touch_shy.motion3.json",
            "oma_react_happy.motion3.json", "oma_touch_chest_s0_flinch.motion3.json", "oma_touch_lower_s1_crouch_shy.motion3.json", "face.exp3.json",
            "pose_s1_x.motion3.json",   // 원작자가 만든 단계 토큰 파일 — 어느 목록에도 자동으로 끼면 안 된다(민감 그룹 몫은 oma_ 뿐)
            "oma_touch_head_pat.motion3.json",   // 머리 전용(스펙 2026-09-09 자동 파츠 그룹 §5-2) — 전신 터치 목록에는 안 들어간다
            "oma_touch_startle.motion3.json",    // 몸 배정(BodyTouchNames)
        };

        // 단계 토큰이 없는 2D 모션 파일 전부(Ordinal 정렬) — 대기·그룹 후보의 기준선
        static readonly string[] NonStaged2D =
        {
            "artist/react_pose.motion3.json", "m1.motion3.json", "oma_idle_breath.motion3.json", "oma_react_happy.motion3.json",
            "oma_touch_head_pat.motion3.json", "oma_touch_shy.motion3.json", "oma_touch_startle.motion3.json",
        };
        static readonly string[] Keys3D = { "idle/neutral/breath.vrma", "touch/head/pat.vrma", "touch/chest/s0_cover_flinch.vrma", "touch/lower/s0_hands_guard.vrma", "touch/general/wave.vrma", "react/happy/jump.vrma" };

        [Test]
        public void SourceOf_ClassifiesRows()
        {
            Assert.AreEqual(CharacterUiModel.MotionSource.Builtin, CharacterUiModel.SourceOf("idle/neutral/breath.vrma", isBuiltin: true));
            Assert.AreEqual(CharacterUiModel.MotionSource.Program, CharacterUiModel.SourceOf("live2d/oma_idle_breath.motion3.json", isBuiltin: false));
            Assert.AreEqual(CharacterUiModel.MotionSource.Author, CharacterUiModel.SourceOf("m1.motion3.json", isBuiltin: false));
            // 줄의 출처 표시(옛 배지 "[내장]"·"[자동 생성]"·"[캐릭터]" — 캐릭터 앱 C8)는 MappingNamesTests가 본다
        }

        [Test]
        public void ListCandidates2D_ExcludesStageTokens_FromIdleTouchReact_AndRoutesReactByName()
        {
            // 대기는 단계 토큰만 뺀 전부 — 머리 전용(oma_touch_head_pat)도 후보다(사용자가 대기로 쓰겠다면 막지 않는다)
            CollectionAssert.AreEqual(NonStaged2D,
                CharacterUiModel.ListCandidates(MotionListKind.Idle, Folder2D, isVrm: false, groupName: null));
            // 전신 터치 목록에서만 머리 전용을 뺀다(스펙 2026-09-09 자동 파츠 그룹 §2·§5-5)
            CollectionAssert.AreEqual(new[] { "artist/react_pose.motion3.json", "m1.motion3.json", "oma_idle_breath.motion3.json", "oma_react_happy.motion3.json", "oma_touch_shy.motion3.json", "oma_touch_startle.motion3.json" },
                CharacterUiModel.ListCandidates(MotionListKind.Touch, Folder2D, isVrm: false, groupName: null));
            CollectionAssert.DoesNotContain(CharacterUiModel.ListCandidates(MotionListKind.Touch, Folder2D, isVrm: false, groupName: null), "oma_touch_head_pat.motion3.json");
            CollectionAssert.AreEqual(new[] { "artist/react_pose.motion3.json", "oma_react_happy.motion3.json" },
                CharacterUiModel.ListCandidates(MotionListKind.React, Folder2D, isVrm: false, groupName: null));
            CollectionAssert.AreEqual(new[] { "artist/react_pose.motion3.json", "m1.motion3.json", "oma_idle_breath.motion3.json", "oma_react_happy.motion3.json", "oma_touch_chest_s0_flinch.motion3.json", "oma_touch_head_pat.motion3.json", "oma_touch_shy.motion3.json", "oma_touch_startle.motion3.json" },
                CharacterUiModel.ListCandidates(MotionListKind.Group, Folder2D, isVrm: false, groupName: "Chest"));
            // 머리·몸 그룹 후보는 비단계 파일 전체(원작자 포함) — 체크 여부만 배정표가 정한다(스펙 §5-5)
            CollectionAssert.AreEqual(NonStaged2D,
                CharacterUiModel.ListCandidates(MotionListKind.Group, Folder2D, isVrm: false, groupName: "Head"));
            CollectionAssert.AreEqual(NonStaged2D,
                CharacterUiModel.ListCandidates(MotionListKind.Group, Folder2D, isVrm: false, groupName: "Body"));
            foreach (var kind in new[] { MotionListKind.Idle, MotionListKind.Touch, MotionListKind.React })
                CollectionAssert.DoesNotContain(CharacterUiModel.ListCandidates(kind, Folder2D, isVrm: false, groupName: null), "pose_s1_x.motion3.json");
            CollectionAssert.DoesNotContain(CharacterUiModel.ListCandidates(MotionListKind.Group, Folder2D, isVrm: false, groupName: "Chest"), "pose_s1_x.motion3.json");
        }

        [Test]
        public void BuiltinKeysFor_SplitsFamilies_AndSensitiveGroups()
        {
            CollectionAssert.AreEqual(new[] { "idle/neutral/breath.vrma" }, CharacterUiModel.BuiltinKeysFor(MotionListKind.Idle, Keys3D, null));
            CollectionAssert.AreEqual(new[] { "touch/general/wave.vrma", "touch/head/pat.vrma" }, CharacterUiModel.BuiltinKeysFor(MotionListKind.Touch, Keys3D, null));
            CollectionAssert.AreEqual(new[] { "react/happy/jump.vrma" }, CharacterUiModel.BuiltinKeysFor(MotionListKind.React, Keys3D, null));
            CollectionAssert.AreEqual(new[] { "touch/chest/s0_cover_flinch.vrma" }, CharacterUiModel.BuiltinKeysFor(MotionListKind.Group, Keys3D, "Chest"));
            CollectionAssert.AreEqual(new[] { "touch/lower/s0_hands_guard.vrma" }, CharacterUiModel.BuiltinKeysFor(MotionListKind.Group, Keys3D, "LowerBody"));
            Assert.AreEqual(0, CharacterUiModel.BuiltinKeysFor(MotionListKind.Group, Keys3D, "Head").Count);
        }

        static CharacterManifest M2D()
        {
            var m = new CharacterManifest { type = "Live2D", model3 = "a.model3.json", idleMotions = new[] { "m1.motion3.json", "oma_idle_breath.motion3.json" }, touchMotions = new[] { "m1.motion3.json" } };
            m.EnsureAutoGroups(); return m;
        }

        [Test]
        public void ApplyPreset2D_AuthorFirst_Program_All()
        {
            var a = M2D(); CharacterUiModel.ApplyPreset(a, Folder2D, new string[0], CharacterUiModel.Preset.AuthorFirst);
            CollectionAssert.AreEqual(new[] { "m1.motion3.json" }, a.idleMotions);
            CollectionAssert.AreEqual(new[] { "m1.motion3.json" }, a.touchMotions);
            var p = M2D(); CharacterUiModel.ApplyPreset(p, Folder2D, new string[0], CharacterUiModel.Preset.Program);
            CollectionAssert.AreEqual(new[] { "oma_idle_breath.motion3.json" }, p.idleMotions);
            // 전신 터치 = 배정 6종 중 폴더에 있는 것(shy·startle), 머리 전용 제외
            CollectionAssert.AreEqual(new[] { "oma_touch_shy.motion3.json", "oma_touch_startle.motion3.json" }, p.touchMotions);
            CollectionAssert.AreEqual(new[] { "oma_react_happy.motion3.json" }, p.reactMotions);
            CollectionAssert.AreEqual(new[] { "oma_touch_chest_s0_flinch.motion3.json" }, p.partGroups.First(g => g.name == "Chest").motions);
            // 머리 ← 배정 3종 중 폴더에 있는 shy + 머리 전용 head_pat, 몸 ← startle (스펙 §5-1 배정표)
            CollectionAssert.AreEqual(new[] { "oma_touch_head_pat.motion3.json", "oma_touch_shy.motion3.json" }, p.partGroups.First(g => g.name == "Head").motions);
            CollectionAssert.AreEqual(new[] { "oma_touch_startle.motion3.json" }, p.partGroups.First(g => g.name == "Body").motions);
            var all = M2D(); CharacterUiModel.ApplyPreset(all, Folder2D, new string[0], CharacterUiModel.Preset.All);
            CollectionAssert.AreEquivalent(new[] { "m1.motion3.json", "oma_idle_breath.motion3.json" }, all.idleMotions);
            CollectionAssert.AreEquivalent(new[] { "m1.motion3.json", "oma_touch_shy.motion3.json", "oma_touch_startle.motion3.json" }, all.touchMotions);
            CollectionAssert.AreEqual(new[] { "oma_touch_lower_s1_crouch_shy.motion3.json" }, all.partGroups.First(g => g.name == "LowerBody").motions);
            CollectionAssert.AreEqual(new[] { "oma_touch_head_pat.motion3.json", "oma_touch_shy.motion3.json" }, all.partGroups.First(g => g.name == "Head").motions);
            CollectionAssert.AreEqual(new[] { "oma_touch_startle.motion3.json" }, all.partGroups.First(g => g.name == "Body").motions);
        }

        [Test]
        public void ApplyPreset3D_TogglesBuiltinsByRule_AndProgramClearsAuthor()
        {
            var m = new CharacterManifest { type = "Vrm", vrm = "a.vrm", idleMotions = new[] { "my_idle.vrma" }, builtinDisabled = new[] { "react/happy/jump.vrma" } };
            m.partGroups = OpenMascotAI.Characters.Vrm.VrmBoneGroups.All.Select(t => new PartGroup { name = t, bones = new[] { t }, motions = new string[0] }).ToArray();
            var head = m.partGroups.First(g => g.name == OpenMascotAI.Characters.Vrm.VrmBoneGroups.Head);
            var headMotions = head.motions;
            CharacterUiModel.ApplyPreset(m, new[] { "my_idle.vrma" }, Keys3D, CharacterUiModel.Preset.AuthorFirst);
            Assert.AreSame(headMotions, head.motions, "AuthorFirst 프로브가 실 매니페스트의 그룹 목록을 건드리면 안 된다(깊은 복사)");
            CollectionAssert.AreEquivalent(new[] { "idle/neutral/breath.vrma" }, m.builtinDisabled);   // 처음부터 다시 계산(react 켜짐)
            CollectionAssert.AreEqual(new[] { "my_idle.vrma" }, m.idleMotions);
            CharacterUiModel.ApplyPreset(m, new[] { "my_idle.vrma" }, Keys3D, CharacterUiModel.Preset.Program);
            Assert.AreEqual(0, m.idleMotions.Length); Assert.AreEqual(0, m.builtinDisabled.Length);
            m.builtinDisabled = new[] { "touch/head/pat.vrma" };
            CharacterUiModel.ApplyPreset(m, new[] { "my_idle.vrma" }, Keys3D, CharacterUiModel.Preset.All);
            Assert.AreEqual(0, m.builtinDisabled.Length);
        }

        [Test]
        public void ApplyPreset3D_KeepsAuthorFileNamedLikeProgramOutput()
        {
            // 3D 매니페스트 파일은 전부 원작자다 — oma_ 이름을 흉내 낸 .vrma도 목록에서 사라지면 안 된다(스펙 §5-3: 3D는 목록 그대로).
            var m = new CharacterManifest { type = "Vrm", vrm = "a.vrm", idleMotions = new[] { "oma_x.vrma" } };
            CharacterUiModel.ApplyPreset(m, new[] { "oma_x.vrma" }, Keys3D, CharacterUiModel.Preset.All);
            CollectionAssert.AreEqual(new[] { "oma_x.vrma" }, m.idleMotions);
            CharacterUiModel.ApplyPreset(m, new[] { "oma_x.vrma" }, Keys3D, CharacterUiModel.Preset.AuthorFirst);
            CollectionAssert.AreEqual(new[] { "oma_x.vrma" }, m.idleMotions);
        }

        [Test]
        public void ApplyPreset3D_OnlySensitiveGroups_FollowPresets()
        {
            // 자동 파츠 그룹(머리·몸)은 2D 전용이다 — 3D 프리셋 대상은 예전 그대로 민감 2그룹뿐.
            // 3D 머리·몸 그룹을 [기본 모션만]이 비우면 그 그룹의 원작자 클립이 통째로 날아간다(회귀).
            var m = new CharacterManifest { type = "Vrm", vrm = "a.vrm" };
            m.partGroups = OpenMascotAI.Characters.Vrm.VrmBoneGroups.All.Select(t => new PartGroup { name = t, bones = new[] { t }, motions = new string[0] }).ToArray();
            PartGroup G(string n) => m.partGroups.First(g => g.name == n);
            G(OpenMascotAI.Characters.Vrm.VrmBoneGroups.Head).motions = new[] { "a.vrma" };
            G(OpenMascotAI.Characters.Vrm.VrmBoneGroups.Body).motions = new[] { "b.vrma" };
            G(OpenMascotAI.Characters.Vrm.VrmBoneGroups.Chest).motions = new[] { "c.vrma" };
            G(OpenMascotAI.Characters.Vrm.VrmBoneGroups.LowerBody).motions = new[] { "d.vrma" };
            var files3D = new[] { "a.vrma", "b.vrma", "c.vrma", "d.vrma" };
            CharacterUiModel.ApplyPreset(m, files3D, Keys3D, CharacterUiModel.Preset.Program);
            CollectionAssert.AreEqual(new[] { "a.vrma" }, G(OpenMascotAI.Characters.Vrm.VrmBoneGroups.Head).motions, "3D 머리 그룹은 프리셋 대상이 아니다");
            CollectionAssert.AreEqual(new[] { "b.vrma" }, G(OpenMascotAI.Characters.Vrm.VrmBoneGroups.Body).motions, "3D 몸 그룹은 프리셋 대상이 아니다");
            Assert.AreEqual(0, G(OpenMascotAI.Characters.Vrm.VrmBoneGroups.Chest).motions.Length, "3D 민감 그룹은 [기본 모션만]에서 비워진다");
            Assert.AreEqual(0, G(OpenMascotAI.Characters.Vrm.VrmBoneGroups.LowerBody).motions.Length, "3D 아래 그룹도 [기본 모션만]에서 비워진다");
            G(OpenMascotAI.Characters.Vrm.VrmBoneGroups.Chest).motions = new[] { "c.vrma" };
            G(OpenMascotAI.Characters.Vrm.VrmBoneGroups.LowerBody).motions = new[] { "d.vrma" };
            CharacterUiModel.ApplyPreset(m, files3D, Keys3D, CharacterUiModel.Preset.All);
            CollectionAssert.AreEqual(new[] { "a.vrma" }, G(OpenMascotAI.Characters.Vrm.VrmBoneGroups.Head).motions);
            CollectionAssert.AreEqual(new[] { "b.vrma" }, G(OpenMascotAI.Characters.Vrm.VrmBoneGroups.Body).motions);
            CollectionAssert.AreEqual(new[] { "c.vrma" }, G(OpenMascotAI.Characters.Vrm.VrmBoneGroups.Chest).motions);
            CollectionAssert.AreEqual(new[] { "d.vrma" }, G(OpenMascotAI.Characters.Vrm.VrmBoneGroups.LowerBody).motions);
        }

        [Test]
        public void ApplyPreset2D_NonAutoGroup_IsUntouchedByEveryPreset()
        {
            // 자동 그룹(머리·몸·가슴·아래)이 아닌 그룹은 프로그램 대안(oma_ 몫)이 없다 — [프로그램만]이 비우면 그 그룹은 아무것도 재생하지 못한다(스펙 §5-3).
            foreach (var preset in new[] { CharacterUiModel.Preset.AuthorFirst, CharacterUiModel.Preset.Program, CharacterUiModel.Preset.All })
            {
                var m = M2D();
                var skirt = new PartGroup { name = "Skirt", bones = new[] { "Skirt" }, motions = new[] { "artist/skirt.motion3.json" } };
                m.partGroups = m.partGroups.Concat(new[] { skirt }).ToArray();
                CharacterUiModel.ApplyPreset(m, Folder2D, new string[0], preset);
                CollectionAssert.AreEqual(new[] { "artist/skirt.motion3.json" }, skirt.motions, preset + "에서 비자동 그룹이 바뀌었다");
            }
            // 자동 그룹인 Body는 원작자 클립이 있어도 프리셋을 받는다 — [모두 켜기]는 덧붙이고 [프로그램만]은 갈아 끼운다(스펙 §5-5)
            var bodyAll = M2D();
            bodyAll.partGroups.First(g => g.name == "Body").motions = new[] { "artist/body.motion3.json" };
            CharacterUiModel.ApplyPreset(bodyAll, Folder2D, new string[0], CharacterUiModel.Preset.All);
            CollectionAssert.AreEqual(new[] { "artist/body.motion3.json", "oma_touch_startle.motion3.json" }, bodyAll.partGroups.First(g => g.name == "Body").motions);
            var bodyProgram = M2D();
            bodyProgram.partGroups.First(g => g.name == "Body").motions = new[] { "artist/body.motion3.json" };
            CharacterUiModel.ApplyPreset(bodyProgram, Folder2D, new string[0], CharacterUiModel.Preset.Program);
            CollectionAssert.AreEqual(new[] { "oma_touch_startle.motion3.json" }, bodyProgram.partGroups.First(g => g.name == "Body").motions);
            // 민감 그룹은 그대로 프리셋을 받는다 — 원작자 클립만 있어도 [프로그램만]은 생성물로 바꾼다
            var chestOnly = M2D();
            chestOnly.partGroups.First(g => g.name == "Chest").motions = new[] { "artist/chest.motion3.json" };
            CharacterUiModel.ApplyPreset(chestOnly, Folder2D, new string[0], CharacterUiModel.Preset.Program);
            CollectionAssert.AreEqual(new[] { "oma_touch_chest_s0_flinch.motion3.json" }, chestOnly.partGroups.First(g => g.name == "Chest").motions);
        }
    }
}
