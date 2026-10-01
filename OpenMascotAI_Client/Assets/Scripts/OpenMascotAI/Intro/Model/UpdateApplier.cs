// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/UpdateApplier.cs
// 업데이트 '적용 모드'의 파일 교체 로직 — stage의 새 빌드를 앱 폴더에 넣는다(_Data 통째 스왑 + 나머지 백업 후 덮어쓰기, 실패 시 롤백).
// 새 빌드가 --apply-update로 기동되면 UpdateApplyBootstrap이 종료 대기·재기동·로그 델리게이트를 채워 Run을 부른다.
// 경로 규약은 UpdatePlan. 순수 파일 I/O라 EditMode 테스트가 임시 폴더로 검증한다.
// EN: File-swap logic for the self-update "apply mode": swaps OpenMascotAI_Data wholesale, overwrites the rest with
//     backups and rolls back on failure. Driven by UpdateApplyBootstrap in the newly launched build; paths from UpdatePlan.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;

namespace OpenMascotAI.Intro
{
    /// <summary>적용 모드의 실제 파일 교체 — `OpenMascotAI_Data/` 스왑 + 나머지 덮어쓰기(백업 → 실패 시 롤백).
    /// 프로세스 종료 대기·재기동·로그는 주입한다(별 프로세스의 UpdateApplyBootstrap이 채우고, 테스트는 대체).</summary>
    public sealed class UpdateApplier
    {
        /// <summary>한 줄 로그 싱크 — 부트스트랩이 _update/apply.log에 쓴다. 기본은 버림.</summary>
        public Action<string> Log = _ => { };
        /// <summary>(pid, timeout) → 기한 안에 종료됐는가.</summary>
        public Func<int, TimeSpan, bool> WaitForExit = (_, __) => true;
        /// <summary>exePath → 기동 성공.</summary>
        public Func<string, bool> Relaunch = _ => true;
        /// <summary>구 프로세스 종료를 기다리는 최대 시간 — 넘기면 손대지 않고 1로 끝난다.</summary>
        public TimeSpan ExitTimeout = TimeSpan.FromSeconds(30);
        /// <summary>폴더 이동·삭제의 일시적 잠금 재시도 대기(IoRetry) — null이면 Thread.Sleep. 테스트는 기다리지 않게 바꾼다.</summary>
        public Action<TimeSpan> RetryWait;

        /// <summary>프로세스 종료 코드: 0 성공(새 버전 기동), 1 실패(롤백 후 구 버전 기동 시도 / 손대지 않음), 2 적용은 됐으나 재기동 실패.</summary>
        public int Run(string stageDir, string appDir, int oldPid)
        {
            var exe = Path.Combine(appDir, UpdatePlan.ExeName);
            Log($"apply start stage={stageDir} app={appDir} pid={oldPid}");
            if (!File.Exists(exe)) { Log("abort: appDir에 " + UpdatePlan.ExeName + " 없음"); return 1; }   // loc-ignore
            if (!File.Exists(Path.Combine(stageDir, UpdatePlan.ExeName)))
            {
                // 이 시점엔 구 앱이 이미 종료돼 있다(적용기는 종료를 기다린 뒤 기동됨) — 여기서 그냥 abort하면 아무것도 안 뜬 채 남는다.
                Log("abort: stage에 " + UpdatePlan.ExeName + " 없음");   // loc-ignore
                Log(SafeRelaunch(exe) ? "relaunch(old) ok" : "relaunch(old) FAILED");
                return 1;
            }
            if (!WaitForExit(oldPid, ExitTimeout)) { Log($"abort: pid {oldPid} 가 {ExitTimeout.TotalSeconds}초 안에 종료되지 않음"); return 1; }   // loc-ignore
            try { ApplyFiles(stageDir, appDir, Log, RetryWait); }
            catch (Exception e)
            {
                Log("apply FAILED (rolled back): " + e);
                Log(SafeRelaunch(exe) ? "relaunch(old) ok" : "relaunch(old) FAILED");
                return 1;
            }
            // 적용은 이미 끝났다 — 아래 재기동 실패/예외는 "적용 실패(롤백)"가 아니라 별도 결과(2)로 다뤄야 한다.
            Log("apply ok");
            bool relaunched = SafeRelaunch(exe);
            Log(relaunched ? "relaunch ok" : "relaunch FAILED");
            return relaunched ? 0 : 2;
        }

        /// <summary>Relaunch가 예외를 던져도(드묾) 위 catch의 "적용 실패"로 오인되지 않도록 여기서 삼킨다.</summary>
        bool SafeRelaunch(string exe)
        {
            try { return Relaunch(exe); }
            catch (Exception e) { Log("relaunch exception: " + e); return false; }
        }

        /// <summary>stage → appDir. 실패 시 가능한 한 원상 복구한 뒤 예외를 다시 던진다. 일시적 잠금 재시도는 Thread.Sleep으로 기다린다.</summary>
        public static void ApplyFiles(string stageDir, string appDir, Action<string> log)
            => ApplyFiles(stageDir, appDir, log, null);

        /// <summary>
        /// stage → appDir. 폴더 이동·이름 변경·삭제는 IoRetry로 권한·공유 위반만 짧게 다시 해 본다(백신·검색 색인이 갓 복사된 파일을 잡은 순간).
        /// 파일 복사(File.Copy)는 재시도하지 않는다 — 대상이 잠긴 것은 진짜 실패이고 롤백 경로가 받는다. retryWait이 null이면 Thread.Sleep.
        /// </summary>
        public static void ApplyFiles(string stageDir, string appDir, Action<string> log, Action<TimeSpan> retryWait)
        {
            log = log ?? (_ => { });
            string data = Path.Combine(appDir, UpdatePlan.DataDirName);
            string dataNew = data + UpdatePlan.DataNewSuffix;
            string dataOld = data + UpdatePlan.DataOldSuffix;
            string stageData = Path.Combine(stageDir, UpdatePlan.DataDirName);
            string backup = Path.Combine(UpdatePlan.UpdateDir(appDir), UpdatePlan.BackupDirName);
            void Move(string from, string to) => IoRetry.Run(() => Directory.Move(from, to), retryWait, log, "move " + Path.GetFileName(from));
            void Delete(string dir) => DeleteDir(dir, retryWait, log);

            // 이전 적용이 두 rename 사이에서 죽었으면(_Data 없음 + .old 있음) 옛 것을 먼저 제자리로
            if (!Directory.Exists(data) && Directory.Exists(dataOld)) Move(dataOld, data);
            // 이전 비정상 종료 잔재 —
            // _Data와 .old가 둘 다 남은 잔재(이전 적용이 스왑 뒤 덮어쓰기 중 사망)는 어느 쪽이 옛 것인지 마커가 없어 .old를 버린다 —
            // 이번 적용이 성공하면 무관, 실패 시엔 "새 _Data + 옛 exe"가 남을 수 있는 현 설계의 한계.
            Delete(dataNew); Delete(dataOld); Delete(backup);

            bool movedToOld = false;   // 롤백용 — data→.old 이동이 끝났는가(.new→data가 실패한 반쪽 스왑에서도 true일 수 있다)
            var written = new List<(string rel, bool hadBackup)>();   // 덮어쓴 상대경로 — 롤백 때 백업에서 복원(백업 없던 신규 파일은 삭제)
            try
            {
                // 1) _Data 스왑: stage → .new 복사 → 기존을 .old 로 → .new 를 정식 이름으로
                //    (이동이 아니라 복사 — stage/_Data는 지금 이 적용 프로세스(새 빌드)가 열어 둔 자기 데이터 폴더라
                //     Windows가 rename을 거부한다. 읽기는 share-read라 복사는 된다. 디스크 여유는 UpdatePlan.RequiredFreeBytes가 잡는다)
                if (Directory.Exists(stageData))
                {
                    CopyDir(stageData, dataNew);
                    if (Directory.Exists(data)) { Move(data, dataOld); movedToOld = true; }
                    Move(dataNew, data);
                    log("data swapped");

                    // 1-1) 런타임이 내려받은 _Data 안 산출물(VAD 모델 등)은 스왑으로 사라진다 — 옛 _Data에서 되살린다(새 빌드에 없는 파일만).
                    //      실패해도 적용을 막지 않는다(다음 부팅의 VadEnsure가 다시 내려받는다) — 로그만.
                    if (movedToOld)
                    {
                        foreach (var sub in UpdatePlan.PreservedDataDirs)
                        {
                            var oldSub = Path.Combine(dataOld, sub.Replace('/', Path.DirectorySeparatorChar));
                            var newSub = Path.Combine(data, sub.Replace('/', Path.DirectorySeparatorChar));
                            if (!Directory.Exists(oldSub)) continue;
                            int kept = 0;
                            foreach (var f in Directory.GetFiles(oldSub, "*", SearchOption.AllDirectories))
                            {
                                var dst = Path.Combine(newSub, f.Substring(oldSub.Length).TrimStart('\\', '/'));
                                if (File.Exists(dst)) continue;
                                try { Directory.CreateDirectory(Path.GetDirectoryName(dst)); File.Copy(f, dst); kept++; }
                                catch (Exception pe) { log($"preserve {sub} FAILED: {pe.Message}"); }
                            }
                            if (kept > 0) log($"preserved {kept} files from old {sub}");
                        }
                    }
                }

                // 2) 나머지 덮어쓰기(exe 마지막) — 기존 파일은 backup/ 에 보관
                var rels = new List<string>();
                foreach (var f in Directory.GetFiles(stageDir, "*", SearchOption.AllDirectories))
                    rels.Add(UpdatePlan.Normalize(f.Substring(stageDir.Length)));
                foreach (var rel in UpdatePlan.OrderForCopy(rels))
                {
                    var dst = Path.Combine(appDir, rel);
                    var src = Path.Combine(stageDir, rel);
                    bool hadBackup = File.Exists(dst);
                    if (hadBackup)
                    {
                        var b = Path.Combine(backup, rel);
                        Directory.CreateDirectory(Path.GetDirectoryName(b));
                        File.Copy(dst, b, true);
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    written.Add((rel, hadBackup));   // 복사 시도 전에 기록 — 반쯤 쓰인 파일도 롤백 대상
                    File.Copy(src, dst, true);
                }
                log($"overwrote {written.Count} files");

                // 3) 성공 정리
                Delete(dataOld); Delete(backup);
            }
            catch
            {
                // 롤백: 덮어쓴 파일은 백업에서 복원(백업이 없던 신규 파일은 삭제), _Data는 .old 복귀. 최선 노력 — 실패는 로그로 남긴다.
                foreach (var (rel, hadBackup) in written)
                {
                    var dst = Path.Combine(appDir, rel);
                    var b = Path.Combine(backup, rel);
                    try
                    {
                        if (hadBackup && File.Exists(b)) File.Copy(b, dst, true);
                        else if (hadBackup) log($"ROLLBACK {rel}: backup missing");
                        else if (File.Exists(dst)) IoRetry.Run(() => File.Delete(dst), retryWait, log, "delete " + rel);
                    }
                    catch (Exception re) { log($"ROLLBACK {rel} FAILED: {re.Message}"); }
                }
                if (movedToOld)
                {
                    // rename 기반 복귀 — "삭제 후 이동"은 삭제가 반쯤 실패하면 이동이 막혀 _Data가 반파된 채 남는다.
                    // movedToOld 기준 — data→.old 이동만 끝나고 .new→data 이동이 실패한 반쪽 스왑도
                    // 여기로 들어와야 _Data가 사라진 채로 남지 않는다.
                    try
                    {
                        if (Directory.Exists(data)) Move(data, dataNew);      // 새 것을 비켜 두고
                        if (Directory.Exists(dataOld)) Move(dataOld, data);   // 옛 것을 제자리로
                    }
                    catch (Exception re) { log("ROLLBACK data swap FAILED: " + re); }
                }
                Delete(dataNew); Delete(backup);
                throw;
            }
        }

        /// <summary>stage → .new 복사. Move가 아니라 복사인 이유: stage/_Data는 지금 이 적용 프로세스(새 빌드)가
        /// 열어 둔 자기 데이터 폴더라 Windows가 rename을 거부한다. 읽기는 공유(share-read)라 복사는 된다.</summary>
        static void CopyDir(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (var d in Directory.GetDirectories(src, "*", SearchOption.AllDirectories))
                Directory.CreateDirectory(Path.Combine(dst, d.Substring(src.Length).TrimStart('\\', '/')));
            foreach (var f in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
                File.Copy(f, Path.Combine(dst, f.Substring(src.Length).TrimStart('\\', '/')), true);
        }

        /// <summary>폴더가 있으면 통째로 지운다 — 일시적 잠금은 IoRetry로 짧게 다시 해 보고, 그래도 안 되면 삼킨다(정리 단계가 적용 흐름을 막지 않도록).</summary>
        static void DeleteDir(string dir, Action<TimeSpan> retryWait, Action<string> log)
        {
            try { if (Directory.Exists(dir)) IoRetry.Run(() => Directory.Delete(dir, true), retryWait, log, "delete " + Path.GetFileName(dir)); }
            catch { /* 잠김 등 — 호출부 흐름을 막지 않는다 */ }
        }
    }
}
