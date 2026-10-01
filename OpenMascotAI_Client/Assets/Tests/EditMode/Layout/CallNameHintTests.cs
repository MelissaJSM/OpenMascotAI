using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>음성 탭 "호출 활성화" 아래 안내 줄(C11) — 무엇을 불러야 반응하는지 화면에 보인다.</summary>
    public class CallNameHintTests
    {
        [Test]
        public void ShowsTheCurrentName()
            => Assert.AreEqual("켜면 '모모세 히요리'가 들어간 말에만 반응해요", CallNameHint.Text("모모세 히요리"));

        [Test]
        public void TrimsTheName()
            => Assert.AreEqual("켜면 '히요리'가 들어간 말에만 반응해요", CallNameHint.Text("  히요리 "));

        [Test]
        public void LastSyllableWithFinalConsonant_TakesI()
            => Assert.AreEqual("켜면 '루시아 발렌타인'이 들어간 말에만 반응해요", CallNameHint.Text("루시아 발렌타인"));

        [Test]
        public void NonHangulName_KeepsBothParticles()
        {
            // 영문 이름은 읽는 소리로 받침을 알 수 없다 — 이(가) 그대로.
            Assert.AreEqual("켜면 'Hiyori'이(가) 들어간 말에만 반응해요", CallNameHint.Text("Hiyori"));
            Assert.AreEqual("켜면 '히요리2'이(가) 들어간 말에만 반응해요", CallNameHint.Text("히요리2"));
        }

        [Test]
        public void EmptyName_FallsBackToGenericLine()
        {
            Assert.AreEqual("켜면 캐릭터 이름이 들어간 말에만 반응해요", CallNameHint.Text(null));
            Assert.AreEqual("켜면 캐릭터 이름이 들어간 말에만 반응해요", CallNameHint.Text("  "));
        }
    }
}
