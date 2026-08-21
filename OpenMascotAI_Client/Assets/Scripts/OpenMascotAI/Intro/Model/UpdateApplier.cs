using System;
using System.Collections.Generic;
using System.IO;

namespace OpenMascotAI.Intro
{
    /// <summary>적용 모드의 실제 파일 교체 — `OpenMascotAI_Data/` 스왑 + 나머지 덮어쓰기(백업 → 실패 시 롤백).
    /// 프로세스 종료 대기·재기동·로그는 주입한다(별 프로세스의 UpdateApplyBootstrap이 채우고, 테스트는 대체).</summary>
    public sealed class UpdateApplier
    {
        public Action<string> Log = _ => { };
        /// <summary>(pid, timeout) → 기한 안에 종료됐는가.</summary>
        public Func<int, TimeSpan, bool> WaitForExit = (_, __) => true;
        /// <summary>exePath → 기동 성공.</summary>
        public Func<string, bool> Relaunch = _ => true;
        public TimeSpan ExitTimeout = TimeSpan.FromSeconds(30);

        /// <summary>프로세스 종료 코드: 0 성공(새 버전 기동), 1 실패(롤백 후 구 버전 기동 시도 / 손대지 않음).</summary>
        public int Run(string stageDir, string appDir, int oldPid)
        {
            var exe = Path.Combine(appDir, UpdatePlan.ExeName);
            Log($"apply start stage={stageDir} app={appDir} pid={oldPid}");
            if (!File.Exists(exe)) { Log("abort: appDir에 " + UpdatePlan.ExeName + " 없음"); return 1; }
            if (!File.Exists(Path.Combine(stageDir, UpdatePlan.ExeName))) { Log("abort: stage에 " + UpdatePlan.ExeName + " 없음"); return 1; }
            if (!WaitForExit(oldPid, ExitTimeout)) { Log($"abort: pid {oldPid} 가 {ExitTimeout.TotalSeconds}초 안에 종료되지 않음"); return 1; }
            try
            {
                ApplyFiles(stageDir, appDir, Log);
                Log("apply ok");
                Log(Relaunch(exe) ? "relaunch ok" : "relaunch FAILED");
                return 0;
            }
            catch (Exception e)
            {
                Log("apply FAILED (rolled back): " + e);
                Log(Relaunch(exe) ? "relaunch(old) ok" : "relaunch(old) FAILED");
                return 1;
            }
        }

        /// <summary>stage → appDir. 실패 시 가능한 한 원상 복구한 뒤 예외를 다시 던진다.</summary>
        public static void ApplyFiles(string stageDir, string appDir, Action<string> log)
        {
            log = log ?? (_ => { });
            string data = Path.Combine(appDir, UpdatePlan.DataDirName);
            string dataNew = data + UpdatePlan.DataNewSuffix;
            string dataOld = data + UpdatePlan.DataOldSuffix;
            string stageData = Path.Combine(stageDir, UpdatePlan.DataDirName);
            string backup = Path.Combine(UpdatePlan.UpdateDir(appDir), UpdatePlan.BackupDirName);

            // 이전 비정상 종료 잔재
            DeleteDir(dataNew); DeleteDir(dataOld); DeleteDir(backup);

            bool swapped = false;
            var written = new List<string>();   // 덮어쓴 상대경로 — 롤백 때 백업에서 복원
            try
            {
                // 1) _Data 스왑: stage → .new 이동 → 기존을 .old 로 → .new 를 정식 이름으로
                //    (복사가 아니라 이동 — _update/는 appDir 안이라 같은 볼륨이다. 리뷰 반영: 디스크·시간 절약, stage는 어차피 일회용)
                if (Directory.Exists(stageData))
                {
                    Directory.Move(stageData, dataNew);
                    if (Directory.Exists(data)) Directory.Move(data, dataOld);
                    Directory.Move(dataNew, data);
                    swapped = true;
                    log("data swapped");
                }

                // 2) 나머지 덮어쓰기(exe 마지막) — 기존 파일은 backup/ 에 보관
                var rels = new List<string>();
                foreach (var f in Directory.GetFiles(stageDir, "*", SearchOption.AllDirectories))
                    rels.Add(UpdatePlan.Normalize(f.Substring(stageDir.Length)));
                foreach (var rel in UpdatePlan.OrderForCopy(rels))
                {
                    var dst = Path.Combine(appDir, rel);
                    var src = Path.Combine(stageDir, rel);
                    if (File.Exists(dst))
                    {
                        var b = Path.Combine(backup, rel);
                        Directory.CreateDirectory(Path.GetDirectoryName(b));
                        File.Copy(dst, b, true);
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    written.Add(rel);              // 복사 시도 전에 기록 — 반쯤 쓰인 파일도 롤백 대상
                    File.Copy(src, dst, true);
                }
                log($"overwrote {written.Count} files");

                // 3) 성공 정리
                DeleteDir(dataOld); DeleteDir(backup);
            }
            catch
            {
                // 롤백: 덮어쓴 파일은 백업에서 복원(백업이 없던 신규 파일은 삭제), _Data는 .old 복귀. 최선 노력.
                foreach (var rel in written)
                {
                    var dst = Path.Combine(appDir, rel);
                    var b = Path.Combine(backup, rel);
                    try
                    {
                        if (File.Exists(b)) File.Copy(b, dst, true);
                        else if (File.Exists(dst)) File.Delete(dst);
                    }
                    catch { /* 최선 노력 */ }
                }
                if (swapped)
                {
                    try
                    {
                        DeleteDir(data);
                        if (Directory.Exists(dataOld)) Directory.Move(dataOld, data);
                    }
                    catch { /* 최선 노력 */ }
                }
                DeleteDir(dataNew); DeleteDir(backup);
                throw;
            }
        }

        static void DeleteDir(string dir)
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            catch { /* 잠김 등 — 호출부 흐름을 막지 않는다 */ }
        }
    }
}
