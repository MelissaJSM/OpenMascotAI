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
        public void CardWidth_ShortLabels_UseMinimumWidth()
        {
            // 짧은 라벨(채팅 로그 메뉴)은 기존 168px 카드 그대로.
            Assert.That(ContextMenuModel.CardWidth(60f, hasCheckColumn: false), Is.EqualTo(ContextMenuModel.MinCardWidth));
            Assert.That(ContextMenuModel.CardWidth(0f, hasCheckColumn: true), Is.EqualTo(ContextMenuModel.MinCardWidth));
        }

        [Test]
        public void CardWidth_LongLabelWithCheckColumn_GrowsToFit()
        {
            // "상태등 왼쪽에 표시"(15pt ≈ 135px)가 체크 열(26) + 우측 여백(10) + 카드 패딩(6×2)과 함께
            // 168px를 넘겨 글자가 카드에 꽉 차던 문제(2026-09-04 실측). 라벨 폭 + 들여쓰기 + 여유.
            float w = ContextMenuModel.CardWidth(135f, hasCheckColumn: true);
            float expected = 135f + ContextMenuModel.LabelIndentWithCheck + ContextMenuModel.LabelIndentPlain
                             + ContextMenuModel.Pad * 2f + ContextMenuModel.LabelSlack;
            Assert.That(w, Is.EqualTo(expected));
            Assert.That(w, Is.GreaterThan(ContextMenuModel.MinCardWidth));
            // 체크 열이 없으면 들여쓰기가 작아 그만큼 좁다.
            Assert.That(ContextMenuModel.CardWidth(135f, hasCheckColumn: false),
                Is.EqualTo(w - (ContextMenuModel.LabelIndentWithCheck - ContextMenuModel.LabelIndentPlain)));
        }

        [Test]
        public void CardWidth_InvalidMeasurement_FallsBackToMinimum()
        {
            // TMP 실측이 실패(NaN·음수)해도 카드가 사라지지 않게 최소 폭.
            Assert.That(ContextMenuModel.CardWidth(float.NaN, true), Is.EqualTo(ContextMenuModel.MinCardWidth));
            Assert.That(ContextMenuModel.CardWidth(-5f, true), Is.EqualTo(ContextMenuModel.MinCardWidth));
        }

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
