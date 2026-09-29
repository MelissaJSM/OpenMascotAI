using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>비밀번호 입력칸 묶음의 Tab·Enter 판정(D35). 인덱스는 UISettingEnums.InputEnum 값이다.</summary>
    public class FieldGroupKeysTests
    {
        const int OldPassword = 9, NewPassword = 10, NewPasswordCheck = 11, LockPasswordInput = 12;
        const int ServerIP = 1, SqlPort = 7;

        [Test]
        public void Enter_SubmitsFromEveryPasswordField_IncludingTheLast()
        {
            Assert.That(FieldGroupKeys.EnterSubmits(OldPassword, OldPassword, NewPasswordCheck), Is.True);
            Assert.That(FieldGroupKeys.EnterSubmits(NewPassword, OldPassword, NewPasswordCheck), Is.True);
            Assert.That(FieldGroupKeys.EnterSubmits(NewPasswordCheck, OldPassword, NewPasswordCheck), Is.True,
                "마지막 칸('새 비밀번호 확인')의 Enter가 동작하지 않던 결함(D35)");
        }

        [Test]
        public void Enter_IgnoresFieldsOutsideTheGroup()
        {
            Assert.That(FieldGroupKeys.EnterSubmits(8, OldPassword, NewPasswordCheck), Is.False);
            Assert.That(FieldGroupKeys.EnterSubmits(LockPasswordInput, OldPassword, NewPasswordCheck), Is.False);
            Assert.That(FieldGroupKeys.EnterSubmits(-1, OldPassword, NewPasswordCheck), Is.False, "선택된 입력칸이 목록에 없을 때(IndexOf -1)");
        }

        [Test]
        public void Tab_MovesNext_ButStopsAtTheLastField()
        {
            Assert.That(FieldGroupKeys.TabMovesNext(OldPassword, OldPassword, NewPasswordCheck), Is.True);
            Assert.That(FieldGroupKeys.TabMovesNext(NewPassword, OldPassword, NewPasswordCheck), Is.True);
            Assert.That(FieldGroupKeys.TabMovesNext(NewPasswordCheck, OldPassword, NewPasswordCheck), Is.False,
                "마지막 칸에서 Tab이 묶음 밖(잠금 입력칸)으로 넘어가면 안 된다");
        }

        [Test]
        public void Tab_ServerGroup_KeepsItsRange()
        {
            Assert.That(FieldGroupKeys.TabMovesNext(ServerIP, ServerIP, SqlPort), Is.True);
            Assert.That(FieldGroupKeys.TabMovesNext(6, ServerIP, SqlPort), Is.True);
            Assert.That(FieldGroupKeys.TabMovesNext(SqlPort, ServerIP, SqlPort), Is.False);
            Assert.That(FieldGroupKeys.TabMovesNext(0, ServerIP, SqlPort), Is.False, "채팅 입력칸은 묶음이 아니다");
        }
    }
}
