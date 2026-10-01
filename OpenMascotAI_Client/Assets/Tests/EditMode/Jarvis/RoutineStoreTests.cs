using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>루틴 영속 저장소 — 루틴 스펙 §3.1.</summary>
    public class RoutineStoreTests
    {
        string _file;
        [SetUp] public void SetUp() => _file = Path.Combine(Path.GetTempPath(), "jarvis-routines-" + Guid.NewGuid().ToString("N") + ".json");
        [TearDown] public void TearDown()
        {
            if (File.Exists(_file)) File.Delete(_file);
            // 손상 파일 시험이 남긴 옆 사본(.corrupt-시각.bak, D25)도 치운다.
            foreach (var bak in Directory.GetFiles(Path.GetDirectoryName(_file), Path.GetFileName(_file) + ".*.bak")) File.Delete(bak);
        }

        static readonly DateTime Now = new DateTime(2026, 9, 11, 10, 0, 0);
        static RoutineStep S(string tool, string k = null, string v = null)
        {
            var s = new RoutineStep { Tool = tool };
            if (k != null) s.Args[k] = v;
            return s;
        }

        [Test]
        public void Save_Find_Replace_Delete_Persist()
        {
            var st = new RoutineStore(_file);
            var r = st.Save("출근 모드", new[] { S("launch_app", "name_or_path", "chrome"), S("launch_app", "name_or_path", "slack") }, Now);
            Assert.AreEqual(2, r.Steps.Count);
            Assert.AreSame(r, st.Find("출근 모드"));
            Assert.AreSame(r, st.Find("출근"), "부분 일치 하나");
            Assert.AreSame(r, st.Find("출근 모드".ToUpperInvariant()));

            st.Save("출근 모드", new[] { S("show_desktop") }, Now.AddMinutes(1));   // 같은 이름 교체
            Assert.AreEqual(1, st.Count);
            Assert.AreEqual(1, st.Find("출근 모드").Steps.Count);

            var st2 = new RoutineStore(_file);                                   // 디스크에서 복원
            Assert.AreEqual(1, st2.Count);
            Assert.AreEqual("show_desktop", st2.Find("출근 모드").Steps[0].Tool);
            Assert.AreEqual(Now.AddMinutes(1), st2.Find("출근 모드").Created);

            Assert.IsTrue(st2.Delete("출근"));
            Assert.IsFalse(st2.Delete("출근"));
            Assert.AreEqual(0, new RoutineStore(_file).Count);
        }

        [Test]
        public void Find_Ambiguous_ReturnsNull_WithCandidates()
        {
            var st = new RoutineStore(_file);
            st.Save("작업 시작", new[] { S("a") }, Now);
            st.Save("작업 끝", new[] { S("b") }, Now);
            Assert.IsNull(st.Find("작업"));
            CollectionAssert.AreEquivalent(new[] { "작업 시작", "작업 끝" }, st.Candidates("작업"));
            Assert.IsNotNull(st.Find("작업 끝"));
            Assert.IsNull(st.Find("없음")); Assert.AreEqual(0, st.Candidates("없음").Count);
        }

        [Test]
        public void Validation_Name_Steps_Caps()
        {
            var st = new RoutineStore(_file);
            Assert.Throws<ArgumentException>(() => st.Save("", new[] { S("a") }, Now));
            Assert.Throws<ArgumentException>(() => st.Save("a=b", new[] { S("a") }, Now));
            Assert.Throws<ArgumentException>(() => st.Save("x", new RoutineStep[0], Now));
            Assert.Throws<ArgumentException>(() => st.Save("x", new[] { S("") }, Now));
            var eleven = new List<RoutineStep>(); for (int i = 0; i < 11; i++) eleven.Add(S("a"));
            Assert.Throws<ArgumentException>(() => st.Save("x", eleven, Now), "단계 10개 상한");
            for (int i = 0; i < RoutineStore.MaxRoutines; i++) st.Save("r" + i, new[] { S("a") }, Now);
            Assert.Throws<ArgumentException>(() => st.Save("one-more", new[] { S("a") }, Now), "루틴 30개 상한");
            Assert.DoesNotThrow(() => st.Save("r0", new[] { S("b") }, Now), "기존 이름 교체는 상한과 무관");
        }

        [Test]
        public void Args_AreCopied_AndRoundTrip()
        {
            var st = new RoutineStore(_file);
            var args = new Dictionary<string, object> { ["layout"] = "two_side_by_side", ["titles"] = new List<object> { "크롬", "슬랙" }, ["on"] = true, ["n"] = 3.0 };
            st.Save("배치", new[] { new RoutineStep { Tool = "snap_layout", Args = args } }, Now);
            args["layout"] = "changed";   // 호출자가 나중에 바꿔도 저장본은 그대로
            var loaded = new RoutineStore(_file).Find("배치").Steps[0].Args;
            Assert.AreEqual("two_side_by_side", loaded["layout"]);
            Assert.AreEqual(true, loaded["on"]); Assert.AreEqual(3.0, loaded["n"]);
            CollectionAssert.AreEqual(new object[] { "크롬", "슬랙" }, (List<object>)loaded["titles"]);
        }

        [Test]
        public void CorruptFile_StartsEmpty()
        {
            File.WriteAllText(_file, "{not json");
            Assert.AreEqual(0, new RoutineStore(_file).Count);
        }

        [Test]
        public void LockedFileAtLoad_ReReadBeforeFirstSave_KeepsOldRoutines()
        {
            new RoutineStore(_file).Save("아침", new[] { S("open_url", "url", "https://example.com") }, Now);
            RoutineStore st;
            using (new FileStream(_file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                st = new RoutineStore(_file);
            st.Save("저녁", new[] { S("open_url", "url", "https://example.org") }, Now);
            Assert.AreEqual(2, new RoutineStore(_file).Count, "다시 읽은 옛 루틴 위에 더했다(검토 사소 5)");
        }

        [Test]
        public void CorruptFile_OriginalKeptAsCorruptBak_NotOverwrittenByNextSave()
        {
            File.WriteAllText(_file, "{not json");
            var st = new RoutineStore(_file);
            st.Save("아침", new[] { S("open_url", "url", "https://example.com") }, Now);
            var baks = Directory.GetFiles(Path.GetDirectoryName(_file), Path.GetFileName(_file) + ".corrupt-*.bak");
            Assert.AreEqual(1, baks.Length, "깨진 원본은 옆 사본으로 남는다(D25)");
            Assert.AreEqual("{not json", File.ReadAllText(baks[0]));
            Assert.AreEqual(1, new RoutineStore(_file).Count, "새 파일은 정상");
        }
    }
}
