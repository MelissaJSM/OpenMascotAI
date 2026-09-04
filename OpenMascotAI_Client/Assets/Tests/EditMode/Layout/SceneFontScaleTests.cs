using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>씬·프리팹에 구워진 TMP 폰트 크기가 UiTheme 토큰 집합(+문서화된 예외) 안에만 있는지.
    /// 리터럴이 한 번 섞이면 "옆 행과 같은 값"으로 번져 다시 들쑥날쑥해진다(2026-08-31·09-04 피드백).</summary>
    public class SceneFontScaleTests
    {
        static readonly Regex FontSizeLine = new(@"^\s*m_fontSize: ([0-9.]+)\s*$", RegexOptions.Multiline);

        /// <summary>토큰 밖 예외(스펙 "제외"): TextInput 입력창 32, TalkingPanel ResponseText 40(talkingFontSize가 런타임에 덮음).</summary>
        static readonly float[] DocumentedExceptions = { 32f, 40f };

        static IEnumerable<string> TargetFiles()
        {
            yield return Path.Combine(Application.dataPath, "Scenes", "MainScene.unity");
            var prefabs = Path.Combine(Application.dataPath, "Prefabs");
            foreach (var p in Directory.GetFiles(prefabs, "*.prefab", SearchOption.AllDirectories))
                yield return p;
        }

        [Test]
        public void MainSceneAndPrefabs_FontSizesAreThemeTokensOnly()
        {
            // FontCaption(13)은 런타임 생성 UI(채팅 행·가이드 캡션) 전용 — 씬·프리팹에는 쓰지 않는다.
            // 허용하면 구 13pt 잔재와 구분이 안 된다(2026-09-04 재조정 전 값이 13).
            var allowed = new HashSet<float>
            {
                UiTheme.FontHeading, UiTheme.FontDialog, UiTheme.FontBody, UiTheme.FontTitle,
                UiTheme.FontMedium, UiTheme.FontSmall,
            };
            foreach (var e in DocumentedExceptions) allowed.Add(e);

            var offenders = new List<string>();
            foreach (var file in TargetFiles())
            {
                var text = File.ReadAllText(file);
                foreach (Match m in FontSizeLine.Matches(text))
                {
                    var size = float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                    if (!allowed.Contains(size))
                        offenders.Add($"{Path.GetFileName(file)}: {size}");
                }
            }
            var summary = offenders.GroupBy(o => o).Select(g => $"{g.Key} ×{g.Count()}").ToArray();
            Assert.That(offenders, Is.Empty, "토큰 밖 폰트 크기:\n" + string.Join("\n", summary));
        }

        [Test]
        public void MainScene_FontSizeBase_PairsWithFontSize()
        {
            // TMP는 m_fontSize/m_fontSizeBase를 쌍으로 직렬화한다 — 한쪽만 바꾸면 에디터가 되돌린다(2026-08-31 교훈).
            var text = File.ReadAllText(Path.Combine(Application.dataPath, "Scenes", "MainScene.unity"));
            var sizes = FontSizeLine.Matches(text).Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            var bases = Regex.Matches(text, @"^\s*m_fontSizeBase: ([0-9.]+)\s*$", RegexOptions.Multiline)
                .Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            Assert.That(bases, Is.EqualTo(sizes), "m_fontSizeBase 열이 m_fontSize 열과 순서·값이 같아야 한다");
        }
    }
}
