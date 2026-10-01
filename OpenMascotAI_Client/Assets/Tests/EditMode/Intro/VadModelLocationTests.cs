using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    /// <summary>
    /// VAD 모델 위치(D36) — 앱 폴더(StreamingAssets/Vad)에 쓸 수 없으면(Program Files 등) 사용자 폴더(persistentDataPath/Vad)에 받고,
    /// 읽는 쪽도 두 곳을 본다. 인트로가 해시까지 확인한 경로가 있으면 그것을 우선한다(앱 폴더의 손상 파일을 못 지운 경우).
    /// </summary>
    public class VadModelLocationTests
    {
        static readonly string Sa = Path.Combine("C:", "App", "OpenMascotAI_Data", "StreamingAssets");
        static readonly string Pd = Path.Combine("C:", "Users", "me", "AppData", "LocalLow", "OpenMascotAI");
        static string SaFile => Path.Combine(Sa, "Vad", "silero_vad.onnx");
        static string PdFile => Path.Combine(Pd, "Vad", "silero_vad.onnx");

        [Test]
        public void Candidates_AppFolderFirst_ThenUserFolder()
            => CollectionAssert.AreEqual(new[] { SaFile, PdFile }, VadModelLocation.Candidates(Sa, Pd, "silero_vad.onnx"));

        [Test]
        public void Candidates_SkipEmptyRoots()
        {
            CollectionAssert.AreEqual(new[] { SaFile }, VadModelLocation.Candidates(Sa, "", "silero_vad.onnx"));
            CollectionAssert.AreEqual(new[] { PdFile }, VadModelLocation.Candidates(null, Pd, "silero_vad.onnx"));
        }

        [Test]
        public void Resolve_PrefersVerifiedPath_WhenItExists()
        {
            var c = VadModelLocation.Candidates(Sa, Pd, "silero_vad.onnx");
            var existing = new HashSet<string> { SaFile, PdFile };
            Assert.AreEqual(PdFile, VadModelLocation.Resolve(c, PdFile, existing.Contains), "인트로가 검증한 사용자 폴더 파일");
        }

        [Test]
        public void Resolve_FirstExisting_WhenNoPreferred()
        {
            var c = VadModelLocation.Candidates(Sa, Pd, "silero_vad.onnx");
            Assert.AreEqual(PdFile, VadModelLocation.Resolve(c, null, new HashSet<string> { PdFile }.Contains));
            Assert.AreEqual(SaFile, VadModelLocation.Resolve(c, null, new HashSet<string> { SaFile, PdFile }.Contains));
        }

        [Test]
        public void Resolve_IgnoresPreferredOutsideCandidatesOrMissing()
        {
            var c = VadModelLocation.Candidates(Sa, Pd, "silero_vad.onnx");
            Assert.AreEqual(SaFile, VadModelLocation.Resolve(c, @"Z:\elsewhere.onnx", _ => true), "후보 밖 경로는 무시");
            Assert.AreEqual(SaFile, VadModelLocation.Resolve(c, PdFile, new HashSet<string> { SaFile }.Contains), "검증 경로가 사라졌으면 있는 것");
        }

        [Test]
        public void Resolve_NoneExisting_IsNull()
            => Assert.IsNull(VadModelLocation.Resolve(VadModelLocation.Candidates(Sa, Pd, "silero_vad.onnx"), null, _ => false));

        [Test]
        public void WriteTarget_AppFolderWhenWritable_ElseUserFolder()
        {
            Assert.AreEqual(SaFile, VadModelLocation.WriteTarget(Sa, Pd, "silero_vad.onnx", _ => true));
            Assert.AreEqual(PdFile, VadModelLocation.WriteTarget(Sa, Pd, "silero_vad.onnx", dir => dir != Path.Combine(Sa, "Vad")));
        }

        [Test]
        public void WriteTarget_NoUserFolder_StaysInAppFolder()
            => Assert.AreEqual(SaFile, VadModelLocation.WriteTarget(Sa, "", "silero_vad.onnx", _ => false));
    }
}
