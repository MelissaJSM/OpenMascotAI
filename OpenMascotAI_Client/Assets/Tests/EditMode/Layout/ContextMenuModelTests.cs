using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Layout;
using UnityEngine;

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

        // ── 카드 위치·배율(창 배율 C15) ────────────────────────────────────
        // 카드는 pivot(0,1)(좌상단)·앵커(0,0)라 anchoredPosition = 좌상단 꼭짓점(캔버스 단위 = 화면 px, scaleFactor 1).
        // 화면에 그려지는 크기는 로컬 크기 × 배율 — 뒤집기·가로 클램프가 배율을 곱한 크기로 판정해야 화면 밖으로 나가지 않는다.

        static readonly Vector2 Screen = new Vector2(1920f, 1080f);
        /// <summary>캐릭터 우클릭 메뉴의 실제 높이 — 항목 23 × 32 + 구분선 3 × 9 + 위아래 여백 6 × 2 = 775px.</summary>
        static readonly Vector2 Card = new Vector2(200f, 775f);
        /// <summary>짧은 메뉴(로그 창 우클릭 규모) — 150%로도 1080 화면에 들어간다.</summary>
        static readonly Vector2 Short = new Vector2(200f, 300f);

        static void Near(Vector2 expected, Vector2 actual, string because = null)
        {
            Assert.AreEqual(expected.x, actual.x, 0.01f, because);
            Assert.AreEqual(expected.y, actual.y, 0.01f, because);
        }

        /// <summary>배율 1은 예전 배치 규칙 그대로 — 아래로 펴고, 모자라면 위로 뒤집고, 둘 다 안 되면 화면 안에 욱여넣는다. 가로는 화면 안.</summary>
        [Test]
        public void Place_AtOne_KeepsTheOldRules()
        {
            Near(new Vector2(100f, 800f), ContextMenuModel.Place(new Vector2(100f, 800f), Card, Screen, 1f), "아래 공간 충분(800 ≥ 775) → 커서에서 아래로");
            Near(new Vector2(100f, 300f + 775f), ContextMenuModel.Place(new Vector2(100f, 300f), Card, Screen, 1f), "아래 모자람 → 위로 뒤집어 커서가 카드 아래 모서리(300 + 775 ≤ 1080)");
            Near(new Vector2(1920f - 200f, 800f), ContextMenuModel.Place(new Vector2(1900f, 800f), Card, Screen, 1f), "오른쪽 끝 → 화면 안으로");
            Near(new Vector2(100f, 775f), ContextMenuModel.Place(new Vector2(100f, 600f), Card, Screen, 1f), "커서가 305~775 사이면 위아래 둘 다 모자람 → 화면 안에 욱여넣기");
        }

        /// <summary>150%: 짧은 카드가 화면에서 300×450으로 그려진다 — 아래 공간 판정·뒤집기·오른쪽 클램프·욱여넣기가 그 크기로 된다.</summary>
        [Test]
        public void Place_AtOneAndAHalf_UsesTheScaledCard()
        {
            float h = 300f * 1.5f, w = 200f * 1.5f;
            Near(new Vector2(100f, 800f), ContextMenuModel.Place(new Vector2(100f, 800f), Short, Screen, 1.5f), "800 ≥ 450 → 아래로");
            Near(new Vector2(100f, 300f + h), ContextMenuModel.Place(new Vector2(100f, 300f), Short, Screen, 1.5f), "300 < 450 → 위로 뒤집힌다(300 + 450 ≤ 1080)");
            Near(new Vector2(1920f - w, 800f), ContextMenuModel.Place(new Vector2(1800f, 800f), Short, Screen, 1.5f), "오른쪽 끝: 화면 폭 − 300");
            Near(new Vector2(100f, h), ContextMenuModel.Place(new Vector2(100f, 300f), Short, new Vector2(1920f, 600f), 1.5f),
                 "낮은 화면(600): 아래 300 < 450이고 위도 750 > 600 → 욱여넣기(카드 아래 끝이 화면 바닥)");
            var p = ContextMenuModel.Place(new Vector2(1800f, 100f), Short, Screen, 1.5f);
            Assert.GreaterOrEqual(p.y - h, -0.01f, "아래 끝이 화면 밖으로 나가지 않는다");
            Assert.LessOrEqual(p.x + w, 1920.01f, "오른쪽 끝이 화면 밖으로 나가지 않는다");
        }

        /// <summary>
        /// 카드 배율은 화면 높이가 아니라 커서 위·아래 중 넓은 쪽에 맞춘다(K10 검토 2) — 화면 높이에 맞추면 긴 메뉴(775px)가 125·150%에서 늘 욱여넣기가 돼
        /// 커서가 메뉴 한가운데 얹힌다(곧바로 누른 좌클릭이 엉뚱한 항목을 실행한다). 1 아래로는 줄이지 않는다(배율 1로도 안 들어가면 100%와 같은 욱여넣기).
        /// </summary>
        [Test]
        public void FitScale_FitsTheLargerSideOfTheCursor()
        {
            // 150%: 775 × 1.5 = 1162.5 > 1080 — 옛 규칙은 화면 높이에 맞춘 1.39(늘 욱여넣기)
            Assert.AreEqual(900f / 775f, ContextMenuModel.FitScale(1.5f, Card, Screen, new Vector2(100f, 900f)), 1e-4f, "아래 900 > 위 180 → 아래 900에 맞춘다");
            Assert.AreEqual(880f / 775f, ContextMenuModel.FitScale(1.5f, Card, Screen, new Vector2(100f, 200f)), 1e-4f, "위 880 > 아래 200 → 위 880에 맞춘다");
            Assert.AreEqual(1f, ContextMenuModel.FitScale(1.5f, Card, Screen, new Vector2(100f, 540f)), 1e-4f, "가운데: 넓은 쪽 540 < 775 → 1");
            // 125%: 968.75px — 옛 규칙은 커서 111~969 구간에서 늘 욱여넣기
            Assert.AreEqual(1.25f, ContextMenuModel.FitScale(1.25f, Card, Screen, new Vector2(100f, 1000f)), 1e-4f, "아래 1000 — 그대로 들어간다");
            Assert.AreEqual(1.25f, ContextMenuModel.FitScale(1.25f, Card, Screen, new Vector2(100f, 100f)), 1e-4f, "위 980 — 그대로 들어간다");
            Assert.AreEqual(800f / 775f, ContextMenuModel.FitScale(1.25f, Card, Screen, new Vector2(100f, 800f)), 1e-4f, "아래 800 — 들어가는 만큼만");
            // 짧은 메뉴는 요청 배율 그대로, 폭이 화면을 넘으면 폭에 맞춘다
            Assert.AreEqual(1.5f, ContextMenuModel.FitScale(1.5f, Short, Screen, new Vector2(100f, 800f)), 1e-4f);
            Assert.AreEqual(1920f / 1500f, ContextMenuModel.FitScale(1.5f, new Vector2(1500f, 100f), Screen, new Vector2(100f, 800f)), 1e-4f);
            Assert.AreEqual(1f, ContextMenuModel.FitScale(float.NaN, Card, Screen, new Vector2(100f, 800f)));
            Assert.AreEqual(1f, ContextMenuModel.FitScale(0.5f, Short, Screen, new Vector2(100f, 800f)), "1 아래 요청은 1");
        }

        /// <summary>
        /// 125·150%에서 배율 1로라도 커서 한쪽에 들어가는 한, 커서는 늘 메뉴 위 끝(아래로 폄)이나 아래 끝(위로 뒤집음)에 있고 메뉴는 화면 안이다.
        /// </summary>
        [Test]
        public void ScaledLongMenu_KeepsTheCursorOnAnEdge()
        {
            foreach (var req in new[] { 1.25f, 1.5f })
                for (float y = 0f; y <= 1080f; y += 5f)
                {
                    var cursor = new Vector2(100f, y);
                    float s = ContextMenuModel.FitScale(req, Card, Screen, cursor);
                    Assert.GreaterOrEqual(s, 1f);
                    Assert.LessOrEqual(s, req + 1e-4f);
                    if (Card.y > Mathf.Max(y, 1080f - y)) continue;   // 배율 1로도 어느 쪽에도 안 들어가는 구간 — 100%와 같은 욱여넣기
                    var p = ContextMenuModel.Place(cursor, Card, Screen, s);
                    float h = Card.y * s;
                    bool atTop = Mathf.Abs(p.y - y) < 0.05f;          // 아래로 폄 — 커서가 카드 위 끝
                    bool atBottom = Mathf.Abs(p.y - h - y) < 0.05f;   // 위로 뒤집음 — 커서가 카드 아래 끝
                    Assert.IsTrue(atTop || atBottom, $"{req}배·커서 {y}: 카드 위 끝 {p.y}, 높이 {h}");
                    Assert.GreaterOrEqual(p.y - h, -0.05f, "아래로 화면 밖에 나가지 않는다");
                    Assert.LessOrEqual(p.y, 1080.05f, "위로 화면 밖에 나가지 않는다");
                }
        }
    }
}
