using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>
    /// 씬·프리팹에 "서버 재시작" 영속 호출(ServerClient.SendRestartingToServer)이 남아 있지 않은지(R6).
    /// 서버 요청 배선의 회귀 검사라 서버 테스트 폴더에 둔다(K1 검토 후속 — 전에는 Layout 테스트 폴더에 있었다). 씬 YAML만 읽는다.
    /// 버튼을 복제할 때 딸려 온 호출이 초기화·비밀번호 변경·잠금 확인/취소 버튼에 붙어 있어서 누를 때마다 서버가 재시작됐다.
    /// 의도된 '서버 재부팅' 버튼도 확인 카드를 거치도록 런타임에서만 배선한다(UiRuntimeBootstrap.WireServerRebootButton) —
    /// 영속 호출은 런타임 AddListener로 막을 수 없어서, 씬에 남으면 확인 없이 바로 재시작이 나간다.
    /// 씬 정리는 Editor/ScenePersistentCallFix(멱등)가 한다.
    /// </summary>
    public class ScenePersistentCallTests
    {
        const string RestartMethod = "SendRestartingToServer";

        // m_MethodName 줄(씬 객체)과 프리팹 인스턴스 오버라이드의 value 줄 둘 다 본다.
        static readonly Regex RestartCall = new(@"^\s*(?:m_MethodName|value):\s*" + RestartMethod + @"\s*$");

        static IEnumerable<string> TargetFiles()
        {
            foreach (var p in Directory.GetFiles(Path.Combine(Application.dataPath, "Scenes"), "*.unity", SearchOption.AllDirectories))
                yield return p;
            foreach (var p in Directory.GetFiles(Path.Combine(Application.dataPath, "Prefabs"), "*.prefab", SearchOption.AllDirectories))
                yield return p;
        }

        [Test]
        public void ScenesAndPrefabs_HaveNoPersistentServerRestartCall()
        {
            var offenders = new List<string>();
            foreach (var file in TargetFiles())
            {
                var lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                    if (RestartCall.IsMatch(lines[i])) offenders.Add($"{Path.GetFileName(file)}:{i + 1}");
            }
            Assert.That(offenders, Is.Empty,
                "영속 SendRestartingToServer 호출 잔존(ScenePersistentCallFix.Run 재실행):\n" + string.Join("\n", offenders));
        }
    }
}
