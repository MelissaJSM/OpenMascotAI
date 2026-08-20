using System.Collections.Generic;
using NUnit.Framework;
using ProjectLucia.Characters.Ui;
using UnityEngine;

namespace ProjectLucia.Characters.Tests
{
    public class EmotionImageResolverTests
    {
        readonly List<Object> _trash = new List<Object>();

        Sprite MakeSprite(string name)
        {
            var tex = new Texture2D(2, 2); var sp = Sprite.Create(tex, new Rect(0, 0, 2, 2), Vector2.one * 0.5f); sp.name = name;
            _trash.Add(tex); _trash.Add(sp); return sp;
        }

        [TearDown] public void TearDown() { foreach (var o in _trash) if (o != null) Object.DestroyImmediate(o); _trash.Clear(); }

        [Test]
        public void Resolve_PrefersCharacterImage_ElseBuiltInByIndex()
        {
            var builtIn = new List<Sprite> { MakeSprite("b0"), MakeSprite("b1"), MakeSprite("b2"), MakeSprite("b3"), MakeSprite("b4") };
            var c = new LoadedCharacter();
            c.EmotionImages[EmotionImageSlots.Happy] = MakeSprite("custom-happy");
            Assert.AreEqual("custom-happy", EmotionImageResolver.Resolve(c, builtIn, EmotionImageSlots.Happy).name);
            Assert.AreEqual("b2", EmotionImageResolver.Resolve(c, builtIn, EmotionImageSlots.Sad).name);
            Assert.AreEqual("b4", EmotionImageResolver.Resolve(c, builtIn, EmotionImageSlots.Loading).name);
            Assert.AreEqual("b0", EmotionImageResolver.Resolve(null, builtIn, EmotionImageSlots.Idle).name, "캐릭터 없음 → 내장");
        }

        [Test]
        public void Resolve_DestroyedCharacterSprite_FallsBackToBuiltIn()
        {
            var builtIn = new List<Sprite> { MakeSprite("b0"), MakeSprite("b1"), MakeSprite("b2"), MakeSprite("b3"), MakeSprite("b4") };
            var c = new LoadedCharacter();
            var dead = MakeSprite("dead"); c.EmotionImages[EmotionImageSlots.Angry] = dead;
            Object.DestroyImmediate(dead);
            Assert.AreEqual("b3", EmotionImageResolver.Resolve(c, builtIn, EmotionImageSlots.Angry).name);
        }

        [Test]
        public void Resolve_NoBuiltInOrUnknownSlot_ReturnsNull()
        {
            var c = new LoadedCharacter();
            Assert.IsNull(EmotionImageResolver.Resolve(c, null, EmotionImageSlots.Idle));
            Assert.IsNull(EmotionImageResolver.Resolve(c, new List<Sprite>(), EmotionImageSlots.Idle));
            Assert.IsNull(EmotionImageResolver.Resolve(c, new List<Sprite> { MakeSprite("b0") }, EmotionImageSlots.Happy), "내장 리스트가 짧으면 null");
            Assert.IsNull(EmotionImageResolver.Resolve(c, new List<Sprite> { MakeSprite("b0") }, "Bogus"));
            Assert.IsNull(EmotionImageResolver.Resolve(c, new List<Sprite> { MakeSprite("b0") }, null));
        }
    }
}
