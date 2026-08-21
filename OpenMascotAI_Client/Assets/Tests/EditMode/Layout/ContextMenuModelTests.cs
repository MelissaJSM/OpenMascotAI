using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    public class ContextMenuModelTests
    {
        static TrayMenuItem Action(string label, System.Action run) => new TrayMenuItem
        {
            Kind = TrayItemKind.Action, CommandId = 1, Label = label, Execute = run,
        };

        static TrayMenuItem Toggle(string label, System.Func<bool> chk) => new TrayMenuItem
        {
            Kind = TrayItemKind.Toggle, CommandId = 2, Label = label,
            Execute = () => { }, IsChecked = chk,
        };

        static TrayMenuItem Separator() => new TrayMenuItem { Kind = TrayItemKind.Separator };

        [Test]
        public void Separator_HasNoLabel()
        {
            var result = ContextMenuModel.FromTray(new List<TrayMenuItem> { Separator() });

            Assert.AreEqual(1, result.Length);
            Assert.IsTrue(result[0].IsSeparator);
            Assert.IsNull(result[0].Label);
        }

        [Test]
        public void Action_HasNoCheckColumn()
        {
            var result = ContextMenuModel.FromTray(new List<TrayMenuItem> { Action("설정", () => { }) });

            Assert.AreEqual("설정", result[0].Label);
            Assert.IsNull(result[0].Checked, "액션 항목에 체크 열이 생기면 라벨 정렬이 어긋난다");
            Assert.IsNotNull(result[0].Run);
        }

        [Test]
        public void Toggle_CopiesCurrentStateToChecked()
        {
            var result = ContextMenuModel.FromTray(new List<TrayMenuItem>
            {
                Toggle("마이크", () => true),
                Toggle("리얼톡", () => false),
            });

            Assert.AreEqual(true, result[0].Checked);
            Assert.AreEqual(false, result[1].Checked);
        }

        [Test]
        public void Checked_IsEvaluatedAtConversionTime()
        {
            // 목록을 캐시하면 체크 표시가 첫 값으로 굳는다 — 메뉴를 열 때마다 다시 만들어야 한다.
            bool on = false;
            var items = new List<TrayMenuItem> { Toggle("마이크", () => on) };

            Assert.AreEqual(false, ContextMenuModel.FromTray(items)[0].Checked);

            on = true;

            Assert.AreEqual(true, ContextMenuModel.FromTray(items)[0].Checked);
        }

        [Test]
        public void ItemWithoutExecute_HasNullRun()
        {
            var result = ContextMenuModel.FromTray(new List<TrayMenuItem> { Action("불가", null) });

            Assert.IsNull(result[0].Run);
            Assert.IsFalse(result[0].IsSeparator, "라벨이 있으면 구분선이 아니다");
        }

        [Test]
        public void DisabledItem_HasNullRun_SoRendererGreysItOut()
        {
            // 잠금 중 항목 — Execute는 있지만 IsEnabled가 false면 Run이 비어야
            // 렌더러가 회색(비활성)으로 그린다. 라벨·체크 열은 그대로 유지.
            var item = Toggle("마이크", () => true);
            item.IsEnabled = () => false;

            var result = ContextMenuModel.FromTray(new List<TrayMenuItem> { item });

            Assert.IsNull(result[0].Run);
            Assert.AreEqual("마이크", result[0].Label);
            Assert.AreEqual(true, result[0].Checked);
        }

        [Test]
        public void IsEnabled_IsEvaluatedAtConversionTime()
        {
            bool locked = false;
            var item = Action("설정", () => { });
            item.IsEnabled = () => !locked;
            var items = new List<TrayMenuItem> { item };

            Assert.IsNotNull(ContextMenuModel.FromTray(items)[0].Run);
            locked = true;
            Assert.IsNull(ContextMenuModel.FromTray(items)[0].Run);
        }

        [Test]
        public void NullInput_ReturnsEmptyArray()
        {
            Assert.AreEqual(0, ContextMenuModel.FromTray(null).Length);
        }
    }
}
