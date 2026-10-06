using System.Reflection;
using NUnit.Framework;
using OpenMascotAI.Layout;
using UnityEngine;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>LayoutInput 값 동등성 — SatelliteLayoutEngine의 "입력 불변 프레임 Solve 생략" 판정 근거.</summary>
    public class LayoutInputTests
    {
        static LayoutInput Sample()
        {
            return new LayoutInput
            {
                ScreenSize = new Vector2(1920f, 1080f),
                CharacterRect = new Rect(860f, 300f, 200f, 480f),
                EmotionVisible = true, EmotionSize = new Vector2(64f, 64f),
                BubbleVisible = true, BubbleSize = new Vector2(400f, 220f),
                InputVisible = true, InputSize = new Vector2(400f, 60f),
                IconCount = 5, IconCellSize = new Vector2(50f, 50f),
                StatusSize = new Vector2(121f, 30f),
                HasPreviousSide = true, PreviousSpeechSide = HorizontalSide.Left,
                HasPreviousIconsHorizontal = true, PreviousIconsHorizontal = false,
                Spacing = 8f, EdgeMargin = 8f,
            };
        }

        [Test]
        public void Equals_SameValues_True()
        {
            Assert.That(Sample().Equals(Sample()), Is.True);
            Assert.That(Sample().GetHashCode(), Is.EqualTo(Sample().GetHashCode()));
        }

        [Test]
        public void Equals_OneFieldChanged_False()
        {
            var a = Sample();

            var b = Sample(); b.CharacterRect = new Rect(861f, 300f, 200f, 480f);
            Assert.That(a.Equals(b), Is.False, "CharacterRect");

            b = Sample(); b.ScreenSize = new Vector2(1921f, 1080f);
            Assert.That(a.Equals(b), Is.False, "ScreenSize");

            b = Sample(); b.InputVisible = false;
            Assert.That(a.Equals(b), Is.False, "InputVisible");

            b = Sample(); b.BubbleSize = new Vector2(400f, 221f);
            Assert.That(a.Equals(b), Is.False, "BubbleSize");

            b = Sample(); b.PreviousSpeechSide = HorizontalSide.Right;
            Assert.That(a.Equals(b), Is.False, "PreviousSpeechSide");

            b = Sample(); b.Spacing = 9f;
            Assert.That(a.Equals(b), Is.False, "Spacing");
        }

        /// <summary>모든 public 필드 각각을 바꾸면 Equals가 false — 필드를 추가하고 Equals 비교에 빠뜨리면 여기서 잡힌다.</summary>
        [Test]
        public void Equals_EveryPublicField_ParticipatesInComparison()
        {
            var a = Sample();
            var fields = typeof(LayoutInput).GetFields(BindingFlags.Public | BindingFlags.Instance);
            Assert.That(fields.Length, Is.GreaterThan(0));
            foreach (var f in fields)
            {
                object boxed = Sample();
                // 참조 타입 필드(실루엣 프로필)는 값이 null이라 타입을 필드에서 읽는다.
                f.SetValue(boxed, f.FieldType == typeof(SilhouetteProfile)
                    ? new SilhouetteProfile(0f, 1f, 4)
                    : Perturb(f.GetValue(boxed), f.Name));
                var b = (LayoutInput)boxed;
                Assert.That(a.Equals(b), Is.False, f.Name + " 변경이 Equals에 반영되지 않음");
            }
        }

        static object Perturb(object v, string name)
        {
            switch (v)
            {
                case bool b: return !b;
                case int i: return i + 1;
                case float f: return f + 1f;
                case Vector2 v2: return new Vector2(v2.x + 1f, v2.y);
                case Rect r: return new Rect(r.x + 1f, r.y, r.width, r.height);
                case HorizontalSide s: return s == HorizontalSide.Left ? HorizontalSide.Right : HorizontalSide.Left;
                default: throw new System.NotSupportedException("Perturb 미지원 필드 타입: " + name + " " + v?.GetType());
            }
        }
    }
}
