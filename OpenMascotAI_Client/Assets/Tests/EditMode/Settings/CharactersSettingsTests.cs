using NUnit.Framework;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.Settings.Tests
{
    public class CharactersSettingsTests
    {
        [Test]
        public void Defaults_Version6_CurrentIsHiyori_NoStates()
        {
            var s = new AppSettings();
            Assert.AreEqual(6, s.version);
            Assert.AreEqual("hiyori", CharactersSettings.DefaultId, "기본 캐릭터 id는 소문자 hiyori(스펙 2026-12-02 §3-0)");
            Assert.AreEqual("hiyori", s.characters.currentId);
            Assert.AreEqual(0, s.characters.states.Count);
        }

        [Test]
        public void CharacterState_GetOrCreate_And_Find()
        {
            var s = new AppSettings();
            Assert.IsNull(s.FindCharacterState("A"));
            var st = s.CharacterState("A");
            st.scaleFactor = 1.5f;
            Assert.AreSame(st, s.CharacterState("A"));
            Assert.AreEqual(1.5f, s.FindCharacterState("A").scaleFactor);
            Assert.AreSame(s.CharacterState("hiyori"), s.CurrentCharacterState());
        }

        [Test]
        public void UpgradeSchema_MovesV1CharacterFields_IntoLuciaState()
        {
            var json = "{\"version\":1,\"character\":{\"scaleFactor\":1.25,\"hasPosition\":true,\"posX\":10,\"posY\":-5,\"posZ\":0}}";
            var s = JsonUtility.FromJson<AppSettings>(json);
            s.UpgradeSchema();
            Assert.AreEqual(6, s.version);
            var st = s.FindCharacterState("Lucia");
            Assert.IsNotNull(st);
            Assert.IsNull(s.FindCharacterState("hiyori"), "v1 값은 루시아 시절 값 — 새 기본 캐릭터 행으로 가지 않는다(LegacyDefaultId)");
            Assert.AreEqual(1.25f, st.scaleFactor, 1e-5f);
            Assert.IsTrue(st.hasPosition);
            Assert.AreEqual(0.01f, st.posX, 1e-6f); Assert.AreEqual(-0.005f, st.posY, 1e-6f);   // v1 구 세계 값 → v3 ÷1000
            // 이관 후 v1 필드는 센티널로
#pragma warning disable 618   // v1 이관 전용 필드를 일부러 검사하는 자리
            Assert.AreEqual(0f, s.character.scaleFactor);
            Assert.IsFalse(s.character.hasPosition);
#pragma warning restore 618
        }

        [Test]
        public void UpgradeSchema_V1WithoutValues_CreatesNoState_AndIsIdempotent()
        {
            var s = JsonUtility.FromJson<AppSettings>("{\"version\":1}");
            s.UpgradeSchema(); s.UpgradeSchema();
            Assert.AreEqual(6, s.version);
            Assert.AreEqual(0, s.characters.states.Count);
            Assert.AreEqual("hiyori", s.characters.currentId);
        }

        [Test]
        public void Normalize_FixesNaNInStates_AndEmptyCurrentId()
        {
            var s = new AppSettings();
            var st = s.CharacterState("X");
            st.scaleFactor = float.NaN; st.hasPosition = true; st.posX = float.NaN;
            s.characters.currentId = "";
            s.Normalize();
            Assert.AreEqual(0f, st.scaleFactor);
            Assert.IsFalse(st.hasPosition);
            Assert.AreEqual("hiyori", s.characters.currentId);
        }

        [Test]
        public void CarryOver_BringsCharactersSectionByReference()
        {
            var cur = new AppSettings(); cur.characters.currentId = "B"; cur.CharacterState("B").scaleFactor = 2f;
            var draft = SettingsService.Clone(cur); draft.characters.currentId = "stale";
            SettingsService.CarryOverExternalFields(cur, draft);
            Assert.AreSame(cur.characters, draft.characters);
            Assert.AreEqual("B", draft.characters.currentId);
        }

        [Test]
        public void RemoveCharacterState_RemovesOnlyThatId_CaseInsensitive()
        {
            var s = new AppSettings();
            s.CharacterState("A").scaleFactor = 1f; s.CharacterState("B").scaleFactor = 2f;
            Assert.IsTrue(s.RemoveCharacterState("a"));
            Assert.IsNull(s.FindCharacterState("A"));
            Assert.IsNotNull(s.FindCharacterState("B"));
            Assert.IsFalse(s.RemoveCharacterState("zzz"));
        }
        [Test]
        public void UpgradeSchema_V2ToV3_ScalesSavedPositionsBy0001_OnlyWhenHasPosition()
        {
            var json = "{\"version\":2,\"characters\":{\"currentId\":\"A\",\"states\":[" +
                       "{\"id\":\"A\",\"scaleFactor\":1.5,\"hasPosition\":true,\"posX\":1200,\"posY\":-450,\"posZ\":0}," +
                       "{\"id\":\"B\",\"scaleFactor\":0.8,\"hasPosition\":false,\"posX\":999,\"posY\":999,\"posZ\":999}]}}";
            var s = JsonUtility.FromJson<AppSettings>(json);
            s.UpgradeSchema();
            Assert.AreEqual(6, s.version);
            var a = s.FindCharacterState("A");
            Assert.AreEqual(1.2f, a.posX, 1e-6f);
            Assert.AreEqual(-0.45f, a.posY, 1e-6f);
            Assert.AreEqual(0f, a.posZ, 1e-6f);
            Assert.AreEqual(1.5f, a.scaleFactor, 1e-6f);      // 무단위 배수 — 손대지 않는다
            var b = s.FindCharacterState("B");
            Assert.AreEqual(999f, b.posX);                     // hasPosition=false → 무변화
            Assert.AreEqual(1f, a.lightIntensity); Assert.AreEqual(0f, a.cameraPitch);   // 신규 필드 기본값
        }

        [Test]
        public void UpgradeSchema_V3_IsIdempotent()
        {
            var json = "{\"version\":3,\"characters\":{\"currentId\":\"A\",\"states\":[{\"id\":\"A\",\"hasPosition\":true,\"posX\":1.2,\"posY\":-0.45,\"posZ\":0}]}}";
            var s = JsonUtility.FromJson<AppSettings>(json);
            s.UpgradeSchema(); s.UpgradeSchema();
            Assert.AreEqual(6, s.version);
            Assert.AreEqual(1.2f, s.FindCharacterState("A").posX, 1e-6f);
        }

        [Test]
        public void UpgradeSchema_V1ToV3_ChainsBothSteps()
        {
            var json = "{\"version\":1,\"character\":{\"scaleFactor\":1.25,\"hasPosition\":true,\"posX\":1000,\"posY\":-2000,\"posZ\":0}}";
            var s = JsonUtility.FromJson<AppSettings>(json);
            s.UpgradeSchema();
            Assert.AreEqual(6, s.version);
            var st = s.FindCharacterState("Lucia");
            Assert.AreEqual(1f, st.posX, 1e-6f);
            Assert.AreEqual(-2f, st.posY, 1e-6f);
            Assert.AreEqual(1.25f, st.scaleFactor, 1e-6f);
        }

        [Test]
        public void Normalize_ClampsLightAndPitch_AndFixesNaN()
        {
            var s = new AppSettings();
            var st = s.CharacterState("A");

            // 한계 안쪽 값은 손대지 않는다 — 예전 범위(±15/±45)에선 아래 값이 잘렸다.
            st.lightIntensity = 1f; st.cameraPitch = -40f; st.cameraYaw = 90f;
            s.Normalize();
            Assert.AreEqual(-40f, st.cameraPitch, 1e-6f); Assert.AreEqual(90f, st.cameraYaw, 1e-6f);

            // 한계 밖은 자른다. 리터럴 대신 상수를 쓴다 — 한계를 조정해도 이 테스트는 계속 유효하다.
            st.lightIntensity = 5f;
            st.cameraPitch = -CharacterState.CameraPitchLimit * 3f;
            st.cameraYaw = CharacterState.CameraYawLimit * 3f;
            s.Normalize();
            Assert.AreEqual(2f, st.lightIntensity);
            Assert.AreEqual(-CharacterState.CameraPitchLimit, st.cameraPitch, 1e-6f);
            Assert.AreEqual(CharacterState.CameraYawLimit, st.cameraYaw, 1e-6f);
            st.lightIntensity = float.NaN; st.cameraPitch = float.NaN; st.cameraYaw = float.NaN;
            s.Normalize();
            Assert.AreEqual(1f, st.lightIntensity); Assert.AreEqual(0f, st.cameraPitch); Assert.AreEqual(0f, st.cameraYaw);
        }
    }
}
