// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/UpdatePlan.cs
// 업데이트 교체 계획의 순수 규칙 — 앱 폴더 안 경로 이름(_update/stage/backup 등)·stage 파일 분류(스왑/덮어쓰기/금지)·
// 복사 순서(exe 마지막)·zip 엔트리 안전성·필요 디스크 여유. UpdateChecker(다운로드·정리)와 UpdateApplier(적용)가 공유한다.
// EN: Pure rules for the update layout: folder/file names, how each staged path is applied (swap / overwrite / forbidden),
//     copy order with the exe last, zip-slip checks and required free space. Shared by UpdateChecker and UpdateApplier.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OpenMascotAI.Intro
{
    /// <summary>stage 상대경로 하나를 앱 폴더에 어떻게 넣는가 — _Data 통째 스왑 / 파일 덮어쓰기 / 쓰지 않음(사용자 데이터·작업 폴더).</summary>
    public enum UpdateAction { SwapData, Overwrite, Forbidden }

    /// <summary>교체 계획의 순수 규칙 — 경로 이름·분류·zip 안전성·디스크 여유. 실제 파일 작업은 UpdateApplier.
    ///
    /// 분류 원칙(스펙 §3): `OpenMascotAI_Data/`는 통째 스왑, 그 밖의 stage 파일은 파일 단위 덮어쓰기,
    /// 사용자 데이터(`Characters/`·`Jarvis/`·`settings.json`)와 작업 폴더(`_update/`)는 zip에 들어 있어도 쓰지 않는다.
    /// 앱 폴더에 있지만 stage에 없는 것은 건드리지 않는다(불가침) — 그래서 Characters/·Jarvis/·settings.json이 보존된다.</summary>
    public static class UpdatePlan
    {
        /// <summary>실행 파일 이름 — 덮어쓰기 순서의 맨 마지막, 적용기 기동 대상.</summary>
        public const string ExeName = "OpenMascotAI.exe";
        /// <summary>Unity 데이터 폴더 이름 — 통째 스왑 대상.</summary>
        public const string DataDirName = "OpenMascotAI_Data";
        /// <summary>앱 폴더 안 업데이트 작업 폴더(zip·stage·backup·apply.log).</summary>
        public const string UpdateDirName = "_update";
        /// <summary>_update/ 안 압축 해제본 폴더 — 새 빌드가 여기서 적용 모드로 기동된다.</summary>
        public const string StageDirName = "stage";
        /// <summary>_update/ 안 덮어쓰기 전 원본 보관 폴더(롤백용).</summary>
        public const string BackupDirName = "backup";
        /// <summary>_update/ 안 내려받은 zip 이름.</summary>
        public const string ZipFileName = "download.zip";
        /// <summary>_update/ 안 적용기 로그 이름.</summary>
        public const string ApplyLogName = "apply.log";
        /// <summary>정리 시 앱 폴더에 남기는 마지막 적용 로그 이름.</summary>
        public const string LastLogName = "update-last.log";
        /// <summary>스왑 중 새 _Data 임시 이름 접미사(_Data.new).</summary>
        public const string DataNewSuffix = ".new";
        /// <summary>스왑 중 옛 _Data 임시 이름 접미사(_Data.old).</summary>
        public const string DataOldSuffix = ".old";

        /// <summary>_Data 안에 살지만 런타임이 내려받는 사용자 측 산출물 — 통째 스왑 뒤 옛 _Data에서 되살린다(새 빌드에 같은 파일이 없을 때만).
        /// 지금은 VAD 모델(StreamingAssets/Vad/silero_vad.onnx — 인트로 VadEnsure·AudioModelDownloader가 기록)뿐. '/' 구분 상대경로.</summary>
        public static readonly string[] PreservedDataDirs = { "StreamingAssets/Vad" };

        /// <summary>자비스 데이터 폴더(메모·별칭·타이머·루틴·확인 기억·파일 색인) — 설정 파일 옆에 산다(JarvisHost.Bind).</summary>
        public const string JarvisDirName = "Jarvis";

        // 예약 폴더(_Data.new/·_Data.old/)는 적용 중 스왑·롤백이 쓰는 이름 — zip에 들어 있어도 쓰지 않는다.
        // Jarvis/는 사용자 데이터 — zip에 섞여 들어가도(개발 빌드 폴더를 통째로 묶은 경우) 사용자의 메모·별칭·타이머를 덮지 않는다(R5).
        static readonly string[] ForbiddenPrefixes =
            { "Characters/", JarvisDirName + "/", UpdateDirName + "/", DataDirName + DataNewSuffix + "/", DataDirName + DataOldSuffix + "/" };
        static readonly string[] ForbiddenFiles = { "settings.json" };   // 앱 폴더 루트의 사용자 설정 — zip에 있어도 쓰지 않는다

        /// <summary>stage 상대경로('/' 또는 '\' 구분) → 앱 폴더에 어떻게 들어가는가.</summary>
        public static UpdateAction Classify(string rel)
        {
            rel = Normalize(rel);
            if (ForbiddenFiles.Any(f => string.Equals(rel, f, StringComparison.OrdinalIgnoreCase))) return UpdateAction.Forbidden;
            if (ForbiddenPrefixes.Any(p => rel.StartsWith(p, StringComparison.OrdinalIgnoreCase))) return UpdateAction.Forbidden;
            if (rel.StartsWith(DataDirName + "/", StringComparison.OrdinalIgnoreCase)) return UpdateAction.SwapData;
            return UpdateAction.Overwrite;
        }

        /// <summary>덮어쓰기 대상만, 이름순, exe는 맨 마지막(중간 실패 시 구 exe가 남도록). 결과는 '/' 구분.</summary>
        public static List<string> OrderForCopy(IEnumerable<string> rels)
        {
            var list = rels.Select(Normalize).Where(r => Classify(r) == UpdateAction.Overwrite).ToList();
            list.Sort(StringComparer.OrdinalIgnoreCase);
            int exe = list.FindIndex(r => string.Equals(r, ExeName, StringComparison.OrdinalIgnoreCase));
            if (exe >= 0) { var e = list[exe]; list.RemoveAt(exe); list.Add(e); }
            return list;
        }

        /// <summary>zip 엔트리가 stage 밖으로 나갈 수 없는가 — '..' 세그먼트·루트/드라이브 경로 거부.</summary>
        public static bool IsSafeZipEntry(string entryName)
        {
            if (string.IsNullOrEmpty(entryName)) return false;
            var n = entryName.Replace('\\', '/');
            if (n.StartsWith("/") || n.Contains(":")) return false;
            return !n.Split('/').Any(seg => seg == "..");
        }

        /// <summary>zip 크기 × 4 — 다운로드 시 zip + 해제본(Unity 빌드는 보통 zip의 ≈2배), 적용 시 해제본 + _Data 복사본(.new) + 백업. zip은 해제 직후 지운다.</summary>
        public static long RequiredFreeBytes(long zipSize) => zipSize * 4;

        /// <summary>상대경로 정규화 — 역슬래시를 '/'로, 앞의 '/' 제거, null은 "".</summary>
        public static string Normalize(string rel) => (rel ?? "").Replace('\\', '/').TrimStart('/');

        /// <summary>&lt;앱&gt;/_update</summary>
        public static string UpdateDir(string appDir) => Path.Combine(appDir, UpdateDirName);
        /// <summary>&lt;앱&gt;/_update/stage</summary>
        public static string StageDir(string appDir) => Path.Combine(UpdateDir(appDir), StageDirName);
        /// <summary>&lt;앱&gt;/_update/download.zip</summary>
        public static string ZipPath(string appDir) => Path.Combine(UpdateDir(appDir), ZipFileName);
        /// <summary>&lt;앱&gt;/_update/apply.log</summary>
        public static string ApplyLogPath(string appDir) => Path.Combine(UpdateDir(appDir), ApplyLogName);
    }
}
