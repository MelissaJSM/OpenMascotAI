// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/LockTextTests.cs
// 잠금 탭·잠금 화면 문구(Settings/LockText — 캐릭터 앱 C4c, 스펙 2026-10-16 character-app-ui §3-7·§5-2): 스펙 표의 해요체 글 그대로, 옛 합니다체·옛 말이 없다
// (한국어 — 번역은 문구 게이트). 기본 비밀번호 안내는 비밀번호 값 한 곳(LockPasswordHasher.DefaultPassword)을 넣는다.
// EN: Lock tab and lock screen copy — the spec's polite-style sentences, no old formal endings; the default-password hint takes the one value.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    public class LockTextTests
    {
        [Test]
        public void Texts_AreTheSpecSentences()
        {
            Assert.That(LockText.Locked, Is.EqualTo("잠겨 있어요.\n비밀번호를 넣어 주세요."));
            Assert.That(LockText.LockedAfterRestart, Is.EqualTo("잠긴 채로 다시 시작했어요.\n비밀번호를 넣어 주세요."));
            Assert.That(LockText.EmptyField, Is.EqualTo("빈 칸이 있어요."));
            Assert.That(LockText.WrongPassword, Is.EqualTo("비밀번호가 맞지 않아요."));
            Assert.That(LockText.Mismatch, Is.EqualTo("새 비밀번호 두 칸이 서로 달라요."));
            Assert.That(LockText.Changed, Is.EqualTo("비밀번호를 바꿨어요."));
            Assert.That(LockText.RecoveryNotice, Is.EqualTo("설정을 처음 상태로 되돌리면 잠금이 풀려요.\n대화 기록과 기억은 서버에 그대로 남아요."));
        }

        [Test]
        public void Texts_HaveNoFormalEndingsOrOldWords()
        {
            foreach (var text in new[] { LockText.Locked, LockText.LockedAfterRestart, LockText.EmptyField, LockText.WrongPassword, LockText.Mismatch,
                                         LockText.Changed, LockText.RecoveryNotice, LockText.DefaultPasswordHint(LockPasswordHasher.DefaultPassword) })
            {
                StringAssert.DoesNotContain("니다", text, "해요체");
                StringAssert.DoesNotContain("시스템", text);
                StringAssert.DoesNotContain("변경", text, "용어 — 바꾸기");
            }
        }

        [Test]
        public void DefaultPasswordHint_TakesTheOneValue()
        {
            Assert.That(LockText.DefaultPasswordHint(LockPasswordHasher.DefaultPassword), Is.EqualTo("비밀번호를 바꾼 적이 없다면 3545예요."));
        }
    }
}
