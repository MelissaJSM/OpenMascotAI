using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    public class CharacterViewSnapshotTests
    {
        static AppSettings WithCharacter(string id, float pitch, float yaw, float light)
        {
            var s = new AppSettings();
            var st = s.CharacterState(id);
            st.cameraPitch = pitch; st.cameraYaw = yaw; st.lightIntensity = light;
            return s;
        }

        [Test]
        public void Restore_PutsBackCapturedValues()
        {
            var s = WithCharacter("A", 10f, 20f, 1.5f);
            var snap = new CharacterViewSnapshot();
            var st = s.CharacterState("A");

            snap.Capture(st);
            st.cameraPitch = 80f; st.cameraYaw = 170f; st.lightIntensity = 0.3f;

            Assert.AreEqual(1, snap.RestoreInto(s));
            Assert.AreEqual(10f, st.cameraPitch, 1e-5f);
            Assert.AreEqual(20f, st.cameraYaw, 1e-5f);
            Assert.AreEqual(1.5f, st.lightIntensity, 1e-5f);
        }

        [Test]
        public void Capture_OnlyRecordsFirstCall()
        {
            // 슬라이더는 드래그 중 매 프레임 호출된다 — 매번 담으면 원본이 중간값으로 덮여
            // 취소해도 처음 상태로 돌아가지 못한다.
            var s = WithCharacter("A", 0f, 0f, 1f);
            var snap = new CharacterViewSnapshot();
            var st = s.CharacterState("A");

            snap.Capture(st);
            st.cameraPitch = 45f;
            snap.Capture(st);     // 두 번째 — 무시되어야 한다
            st.cameraPitch = 90f;

            snap.RestoreInto(s);
            Assert.AreEqual(0f, st.cameraPitch, 1e-5f, "첫 조작 시점의 원본으로 돌아가야 한다");
        }

        [Test]
        public void Restore_HandlesMultipleCharacters()
        {
            // 설정창 안에서 캐릭터를 바꿔가며 여럿 만졌어도 전부 되돌아가야 한다.
            var s = WithCharacter("A", 5f, 6f, 1.1f);
            var b = s.CharacterState("B");
            b.cameraPitch = 7f; b.cameraYaw = 8f; b.lightIntensity = 1.2f;

            var snap = new CharacterViewSnapshot();
            var a = s.CharacterState("A");
            snap.Capture(a); snap.Capture(b);
            a.cameraPitch = 90f; b.cameraYaw = 180f;

            Assert.AreEqual(2, snap.RestoreInto(s));
            Assert.AreEqual(5f, a.cameraPitch, 1e-5f);
            Assert.AreEqual(8f, b.cameraYaw, 1e-5f);
        }

        [Test]
        public void Restore_EmptiesSnapshot()
        {
            // 되돌린 뒤에도 남아 있으면 다음 취소 때 옛 값이 되살아난다.
            var s = WithCharacter("A", 1f, 2f, 1f);
            var snap = new CharacterViewSnapshot();
            snap.Capture(s.CharacterState("A"));

            snap.RestoreInto(s);

            Assert.AreEqual(0, snap.Count);
            Assert.AreEqual(0, snap.RestoreInto(s), "두 번째 원복은 아무것도 하지 않아야 한다");
        }

        [Test]
        public void Restore_SkipsDeletedCharacter()
        {
            var s = WithCharacter("A", 3f, 4f, 1f);
            var snap = new CharacterViewSnapshot();
            snap.Capture(s.CharacterState("A"));
            s.characters.states.Clear();   // 편집 중 캐릭터 삭제

            Assert.DoesNotThrow(() => snap.RestoreInto(s));
        }

        [Test]
        public void Clear_DiscardsWithoutRestoring()
        {
            // 확인으로 닫을 때의 경로 — 편집한 값이 그대로 남아야 한다.
            var s = WithCharacter("A", 0f, 0f, 1f);
            var snap = new CharacterViewSnapshot();
            var st = s.CharacterState("A");
            snap.Capture(st);
            st.cameraPitch = 45f;

            snap.Clear();
            snap.RestoreInto(s);

            Assert.AreEqual(45f, st.cameraPitch, 1e-5f, "확인 후에는 편집값이 유지되어야 한다");
        }

        // ── 미저장 변경 판정(C3) — 3D 뷰는 Current에 바로 쓰지만 취소하면 되돌아간다. 원본과 달라졌으면 하단 줄의 "저장하지 않은 변경이 있어요"다.

        [Test]
        public void Differs_FalseWhenNothingCaptured_OrValuesUnchanged()
        {
            var s = WithCharacter("A", 10f, 20f, 1.5f);
            var snap = new CharacterViewSnapshot();
            Assert.IsFalse(snap.Differs(s), "아무것도 만지지 않았다");

            snap.Capture(s.CharacterState("A"));
            Assert.IsFalse(snap.Differs(s), "만지기 시작했지만 값은 그대로");
        }

        [Test]
        public void Differs_TrueWhenAnyCapturedValueMoved_FalseAgainWhenMovedBack()
        {
            var s = WithCharacter("A", 10f, 20f, 1.5f);
            var snap = new CharacterViewSnapshot();
            var st = s.CharacterState("A");
            snap.Capture(st);

            st.cameraYaw = 45f;
            Assert.IsTrue(snap.Differs(s));
            st.cameraYaw = 20f;
            Assert.IsFalse(snap.Differs(s), "슬라이더를 원래 자리로 돌려놓으면 바뀐 것이 없다");
            st.lightIntensity = 0.4f;
            Assert.IsTrue(snap.Differs(s));
        }

        [Test]
        public void Differs_IgnoresDeletedCharacters_AndNullSettings()
        {
            var s = WithCharacter("A", 0f, 0f, 1f);
            var snap = new CharacterViewSnapshot();
            var st = s.CharacterState("A");
            snap.Capture(st);
            st.cameraPitch = 30f;
            s.RemoveCharacterState("A");
            Assert.IsFalse(snap.Differs(s), "그사이 지운 캐릭터는 되돌릴 것도 없다");
            Assert.IsFalse(snap.Differs(null));
        }
    }
}
