using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    /// <summary>가짜 앱 폴더 + stage(새 빌드)로 실제 파일 작업을 검증한다. 프로세스 대기·재기동은 델리게이트로 대체.</summary>
    public class UpdateApplierTests
    {
        string _root, _app, _stage;

        [SetUp] public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "om-apply-" + Guid.NewGuid().ToString("N"));
            _app = Path.Combine(_root, "app");
            _stage = Path.Combine(_app, UpdatePlan.UpdateDirName, UpdatePlan.StageDirName);
            // 구 앱
            W(_app, UpdatePlan.ExeName, "old-exe");
            W(_app, "GameAssembly.dll", "old-dll");
            W(_app, UpdatePlan.DataDirName + "/Resources/a.bin", "old-a");
            W(_app, UpdatePlan.DataDirName + "/stale.bin", "stale");
            W(_app, "CharacterPacks/Lucia/lucia.character.json", "old-pack");
            W(_app, "Characters/Lucia/lucia.character.json", "USER-EDITED");
            W(_app, "settings.json", "USER-SETTINGS");
            // 새 빌드(stage) — zip에 사용자 데이터가 섞여 있어도 이기면 안 된다
            W(_stage, UpdatePlan.ExeName, "new-exe");
            W(_stage, "GameAssembly.dll", "new-dll");
            W(_stage, "D3D12/new.dll", "new-d3d");
            W(_stage, UpdatePlan.DataDirName + "/Resources/a.bin", "new-a");
            W(_stage, UpdatePlan.DataDirName + "/b.bin", "new-b");
            W(_stage, "CharacterPacks/Lucia/lucia.character.json", "new-pack");
            W(_stage, "Characters/Lucia/lucia.character.json", "ZIP-SHOULD-NOT-WIN");
            W(_stage, "settings.json", "ZIP-SHOULD-NOT-WIN");
        }

        [TearDown] public void TearDown() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

        static void W(string root, string rel, string text)
        {
            var p = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllText(p, text);
        }
        string R(string rel)
        {
            var p = Path.Combine(_app, rel.Replace('/', Path.DirectorySeparatorChar));
            return File.Exists(p) ? File.ReadAllText(p) : null;
        }
        string AppPath(params string[] parts) => Path.Combine(_app, Path.Combine(parts));

        [Test] public void ApplyFiles_SwapsData_OverwritesRest_KeepsUserData_CleansUp()
        {
            UpdateApplier.ApplyFiles(_stage, _app, null);

            Assert.AreEqual("new-exe", R(UpdatePlan.ExeName));
            Assert.AreEqual("new-dll", R("GameAssembly.dll"));
            Assert.AreEqual("new-d3d", R("D3D12/new.dll"));
            Assert.AreEqual("new-a", R(UpdatePlan.DataDirName + "/Resources/a.bin"));
            Assert.AreEqual("new-b", R(UpdatePlan.DataDirName + "/b.bin"));
            Assert.IsNull(R(UpdatePlan.DataDirName + "/stale.bin"), "_Data는 통째 교체 — 옛 파일이 남지 않는다");
            Assert.AreEqual("new-pack", R("CharacterPacks/Lucia/lucia.character.json"));
            Assert.AreEqual("USER-EDITED", R("Characters/Lucia/lucia.character.json"), "Characters/ 불가침");
            Assert.AreEqual("USER-SETTINGS", R("settings.json"), "settings.json 불가침");
            Assert.IsFalse(Directory.Exists(AppPath(UpdatePlan.DataDirName + UpdatePlan.DataOldSuffix)), ".old 정리");
            Assert.IsFalse(Directory.Exists(AppPath(UpdatePlan.DataDirName + UpdatePlan.DataNewSuffix)), ".new 정리");
            Assert.IsFalse(Directory.Exists(AppPath(UpdatePlan.UpdateDirName, UpdatePlan.BackupDirName)), "backup 정리");
            Assert.IsTrue(Directory.Exists(Path.Combine(_stage, UpdatePlan.DataDirName)), "stage의 _Data는 남아 있다(적용 프로세스 자신의 데이터 폴더 — 복사)");
        }

        [Test] public void ApplyFiles_PreservesRuntimeDownloadedVadModel_AcrossDataSwap()
        {
            // 런타임이 _Data/StreamingAssets/Vad 에 내려받은 모델은 zip에 없다 — 스왑 뒤에도 살아 있어야 오프라인에서 VadEnsure가 실패하지 않는다.
            W(_app, UpdatePlan.DataDirName + "/StreamingAssets/Vad/silero_vad.onnx", "USER-VAD");
            W(_app, UpdatePlan.DataDirName + "/StreamingAssets/Vad/stale.tmp", "stale");
            W(_stage, UpdatePlan.DataDirName + "/StreamingAssets/Vad/shipped.txt", "SHIPPED");   // 새 빌드가 들고 온 파일은 그대로

            UpdateApplier.ApplyFiles(_stage, _app, null);

            Assert.AreEqual("USER-VAD", R(UpdatePlan.DataDirName + "/StreamingAssets/Vad/silero_vad.onnx"), "옛 _Data의 VAD 모델이 되살아남");
            Assert.AreEqual("stale", R(UpdatePlan.DataDirName + "/StreamingAssets/Vad/stale.tmp"), "보존 폴더는 파일 단위로 전부 되살린다");
            Assert.AreEqual("SHIPPED", R(UpdatePlan.DataDirName + "/StreamingAssets/Vad/shipped.txt"));
            Assert.IsNull(R(UpdatePlan.DataDirName + "/stale.bin"), "보존 폴더 밖은 여전히 통째 교체");
            Assert.IsFalse(Directory.Exists(AppPath(UpdatePlan.DataDirName + UpdatePlan.DataOldSuffix)), ".old 정리");
        }

        [Test] public void ApplyFiles_SucceedsWhileStageDataFileIsHeldOpenShareRead()
        {
            // stage/_Data는 적용 프로세스(새 빌드) 자신의 데이터 폴더 — Unity 플레이어가 share-read로 열어 둔다.
            // Move는 거부되지만 읽기(복사)는 돼야 한다.
            var held = Path.Combine(_stage, UpdatePlan.DataDirName, "Resources", "a.bin");
            using (new FileStream(held, FileMode.Open, FileAccess.Read, FileShare.Read))
                UpdateApplier.ApplyFiles(_stage, _app, null);
            Assert.AreEqual("new-a", R(UpdatePlan.DataDirName + "/Resources/a.bin"));
            Assert.AreEqual("new-exe", R(UpdatePlan.ExeName));
        }

        [Test] public void ApplyFiles_WhenCopyFails_RollsBackEverything()
        {
            // GameAssembly.dll 을 잠가 덮어쓰기를 실패시킨다. 이름순 정렬이라 CharacterPacks/… · D3D12/… 가
            // 그 앞에 써지고, _Data 스왑은 이미 끝난 뒤다 — 전부 원상 복구돼야 한다.
            using (new FileStream(AppPath("GameAssembly.dll"), FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.Throws<IOException>(() => UpdateApplier.ApplyFiles(_stage, _app, null));

            Assert.AreEqual("old-exe", R(UpdatePlan.ExeName));
            Assert.AreEqual("old-dll", R("GameAssembly.dll"));
            Assert.AreEqual("old-pack", R("CharacterPacks/Lucia/lucia.character.json"), "먼저 덮어쓴 파일은 백업에서 복원");
            Assert.IsNull(R("D3D12/new.dll"), "새로 생긴 파일은 삭제");
            Assert.AreEqual("old-a", R(UpdatePlan.DataDirName + "/Resources/a.bin"), "_Data 스왑 복귀");
            Assert.AreEqual("stale", R(UpdatePlan.DataDirName + "/stale.bin"));
            Assert.IsNull(R(UpdatePlan.DataDirName + "/b.bin"));
            Assert.IsFalse(Directory.Exists(AppPath(UpdatePlan.DataDirName + UpdatePlan.DataNewSuffix)));
            Assert.IsFalse(Directory.Exists(AppPath(UpdatePlan.DataDirName + UpdatePlan.DataOldSuffix)));
            Assert.AreEqual("USER-SETTINGS", R("settings.json"));
        }

        [Test] public void ApplyFiles_RemovesLeftoversFromPreviousCrash()
        {
            W(_app, UpdatePlan.DataDirName + UpdatePlan.DataOldSuffix + "/junk.bin", "junk");
            W(_app, UpdatePlan.DataDirName + UpdatePlan.DataNewSuffix + "/junk.bin", "junk");
            UpdateApplier.ApplyFiles(_stage, _app, null);
            Assert.IsFalse(Directory.Exists(AppPath(UpdatePlan.DataDirName + UpdatePlan.DataOldSuffix)));
            Assert.IsFalse(Directory.Exists(AppPath(UpdatePlan.DataDirName + UpdatePlan.DataNewSuffix)));
            Assert.AreEqual("new-a", R(UpdatePlan.DataDirName + "/Resources/a.bin"));
        }

        [Test] public void ApplyFiles_RecoversOldDataLeftFromInterruptedSwap_ThenRollbackKeepsOldData()
        {
            // 이전 적용이 두 rename 사이(_Data → .old 끝, .new → _Data 전)에서 죽은 상태: _Data 없음 + .old 있음.
            // 이번 적용에서 GameAssembly.dll 잠금으로 다시 실패시켜, "pre-try 복구 → 스왑 → 롤백"이
            // 이어져도 최종적으로 옛 데이터가 살아남는지 본다(半스왑 실패 시 .old 복귀가 movedToOld 기준이어야 함).
            Directory.Delete(AppPath(UpdatePlan.DataDirName), true);
            W(_app, UpdatePlan.DataDirName + UpdatePlan.DataOldSuffix + "/Resources/a.bin", "old-a");

            using (new FileStream(AppPath("GameAssembly.dll"), FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.Throws<IOException>(() => UpdateApplier.ApplyFiles(_stage, _app, null));

            Assert.AreEqual("old-a", R(UpdatePlan.DataDirName + "/Resources/a.bin"));
            Assert.IsFalse(Directory.Exists(AppPath(UpdatePlan.DataDirName + UpdatePlan.DataOldSuffix)), ".old 잔존 금지");
            Assert.IsFalse(Directory.Exists(AppPath(UpdatePlan.DataDirName + UpdatePlan.DataNewSuffix)), ".new 잔존 금지");
        }

        [Test, Platform(Include = "Win")] public void ApplyFiles_WhenSecondRenameFails_RestoresOldData()
        {
            // .new 안에 열린 핸들이 있으면 Windows가 .new → _Data rename을 거부한다(AV가 갓 복사된 파일을 스캔 중인 현실적 경로).
            // 첫 rename(_Data → .old)은 이미 끝난 뒤라 movedToOld 플래그가 없으면 _Data가 사라진 채 남는다.
            var junk = AppPath(UpdatePlan.DataDirName + UpdatePlan.DataNewSuffix, "junk.bin");
            Directory.CreateDirectory(Path.GetDirectoryName(junk));
            File.WriteAllText(junk, "junk");
            // 잠금이 끝까지 풀리지 않는 경우 — 재시도(IoRetry)는 기다리지 않게 해서 시험 시간만 줄인다(결과는 같다).
            using (new FileStream(junk, FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.Catch<Exception>(() => UpdateApplier.ApplyFiles(_stage, _app, null, _ => { }));   // 런타임별 예외 타입이 다를 수 있어 Catch<Exception>

            Assert.AreEqual("old-a", R(UpdatePlan.DataDirName + "/Resources/a.bin"), "_Data는 옛 것으로 복귀");
            Assert.AreEqual("stale", R(UpdatePlan.DataDirName + "/stale.bin"));
            Assert.AreEqual("old-exe", R(UpdatePlan.ExeName));
            Assert.IsFalse(Directory.Exists(AppPath(UpdatePlan.DataDirName + UpdatePlan.DataOldSuffix)), ".old 없음");
            // .new 는 잠금 때문에 잔존할 수 있다 — 다음 실행의 잔재 정리가 지운다(부재를 단언하지 않는다)
        }

        [Test, Platform(Include = "Win")] public void ApplyFiles_RetriesRenameWhileAFileIsBrieflyHeld_ThenSucceeds()
        {
            // 백신·검색 색인이 _Data 안 파일을 잠깐 잡고 있으면 Windows가 _Data → .old 이름 바꾸기를 거부한다(EditMode 전체 실행 중
            // 이 시험들이 간헐적으로 "Access denied"로 실패하던 유형). 잠금이 풀리면 다시 해 본 이동이 성공해야 한다.
            var held = AppPath(UpdatePlan.DataDirName, "Resources", "a.bin");
            var log = new List<string>();
            var stream = new FileStream(held, FileMode.Open, FileAccess.Read, FileShare.None);
            try
            {
                int waits = 0;
                UpdateApplier.ApplyFiles(_stage, _app, log.Add, _ => { waits++; stream.Dispose(); });
                Assert.GreaterOrEqual(waits, 1, "적어도 한 번은 기다렸다");
            }
            finally { stream.Dispose(); }
            Assert.AreEqual("new-a", R(UpdatePlan.DataDirName + "/Resources/a.bin"));
            Assert.AreEqual("new-exe", R(UpdatePlan.ExeName));
            Assert.IsTrue(log.Exists(l => l.StartsWith("retry")), string.Join("\n", log));
        }

        [Test, Platform(Include = "Win")] public void Run_PassesRetryWaitToApplyFiles()
        {
            // 적용 모드(UpdateApplyBootstrap)는 기본 대기(Thread.Sleep)를 쓰고, 시험은 대기를 바꿔 끼울 수 있어야 한다.
            var held = AppPath(UpdatePlan.DataDirName, "Resources", "a.bin");
            var stream = new FileStream(held, FileMode.Open, FileAccess.Read, FileShare.None);
            int waits = 0;
            try
            {
                var a = new UpdateApplier { RetryWait = _ => { waits++; stream.Dispose(); } };
                Assert.AreEqual(0, a.Run(_stage, _app, 1));
            }
            finally { stream.Dispose(); }
            Assert.GreaterOrEqual(waits, 1);
            Assert.AreEqual("new-exe", R(UpdatePlan.ExeName));
        }

        [Test] public void Run_WaitsForExit_AppliesAndRelaunches()
        {
            var log = new List<string>(); string launched = null; int waited = -1;
            var a = new UpdateApplier
            {
                Log = log.Add,
                WaitForExit = (pid, t) => { waited = pid; return true; },
                Relaunch = exe => { launched = exe; return true; },
            };
            Assert.AreEqual(0, a.Run(_stage, _app, 4242));
            Assert.AreEqual(4242, waited);
            Assert.AreEqual(AppPath(UpdatePlan.ExeName), launched);
            Assert.AreEqual("new-exe", R(UpdatePlan.ExeName));
            Assert.IsTrue(log.Exists(l => l.Contains("apply ok")), string.Join("\n", log));
        }

        [Test] public void Run_WhenOldProcessNeverExits_DoesNothing()
        {
            var a = new UpdateApplier
            {
                WaitForExit = (_, __) => false,
                Relaunch = _ => { Assert.Fail("재기동하면 안 된다"); return false; },
            };
            Assert.AreEqual(1, a.Run(_stage, _app, 1));
            Assert.AreEqual("old-exe", R(UpdatePlan.ExeName));
            Assert.AreEqual("old-a", R(UpdatePlan.DataDirName + "/Resources/a.bin"));
        }

        [Test] public void Run_WhenAppDirHasNoExe_Aborts()
        {
            File.Delete(AppPath(UpdatePlan.ExeName));
            Assert.AreEqual(1, new UpdateApplier().Run(_stage, _app, 1));
            Assert.AreEqual("old-dll", R("GameAssembly.dll"));
        }

        [Test] public void Run_WhenStageHasNoExe_Aborts()
        {
            File.Delete(Path.Combine(_stage, UpdatePlan.ExeName));
            Assert.AreEqual(1, new UpdateApplier().Run(_stage, _app, 1));
            Assert.AreEqual("old-dll", R("GameAssembly.dll"));
        }

        [Test] public void Run_WhenStageHasNoExe_RelaunchesOld()
        {
            // stage exe가 없으면 이 시점에 구 앱은 이미 종료된 상태다 — 아무것도 안 뜬 채 남기지 않도록 구 앱을 재기동해야 한다.
            File.Delete(Path.Combine(_stage, UpdatePlan.ExeName));
            string launched = null;
            var a = new UpdateApplier { Relaunch = exe => { launched = exe; return true; } };
            Assert.AreEqual(1, a.Run(_stage, _app, 1));
            Assert.AreEqual(AppPath(UpdatePlan.ExeName), launched);
        }

        [Test] public void Run_WhenApplyFails_RelaunchesOldAndReturns1()
        {
            string launched = null; var log = new List<string>();
            var a = new UpdateApplier { Log = log.Add, Relaunch = exe => { launched = exe; return true; } };
            using (new FileStream(AppPath("GameAssembly.dll"), FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.AreEqual(1, a.Run(_stage, _app, 1));
            Assert.AreEqual("old-exe", R(UpdatePlan.ExeName));
            Assert.AreEqual(AppPath(UpdatePlan.ExeName), launched);
            Assert.IsTrue(log.Exists(l => l.Contains("apply FAILED")), string.Join("\n", log));
        }

        [Test] public void Run_WhenApplied_ButRelaunchFails_Returns2()
        {
            var a = new UpdateApplier { Relaunch = _ => false };
            Assert.AreEqual(2, a.Run(_stage, _app, 1));
            Assert.AreEqual("new-exe", R(UpdatePlan.ExeName), "적용은 됐다");
        }

        [Test] public void Run_WhenRelaunchThrowsAfterApply_Returns2_NotRollback()
        {
            // 적용은 이미 성공한 뒤 재기동에서 예외가 나면, "적용 실패" catch로 오인해 구버전을
            // 재기동 시도하면 안 된다 — 적용된 새 버전을 그대로 둔 채 2를 반환해야 한다.
            var log = new List<string>();
            var a = new UpdateApplier { Log = log.Add, Relaunch = _ => throw new InvalidOperationException("boom") };
            Assert.AreEqual(2, a.Run(_stage, _app, 1));
            Assert.AreEqual("new-exe", R(UpdatePlan.ExeName), "적용은 됐다 — 롤백돼선 안 된다");
            Assert.IsTrue(log.Exists(l => l.Contains("relaunch exception")), string.Join("\n", log));
        }
    }
}
