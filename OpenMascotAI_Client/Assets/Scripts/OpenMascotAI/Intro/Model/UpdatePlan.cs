using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OpenMascotAI.Intro
{
    public enum UpdateAction { SwapData, Overwrite, Forbidden }

    /// <summary>교체 계획의 순수 규칙 — 경로 이름·분류·zip 안전성·디스크 여유. 실제 파일 작업은 UpdateApplier.
    ///
    /// 분류 원칙(스펙 §3): `OpenMascotAI_Data/`는 통째 스왑, 그 밖의 stage 파일은 파일 단위 덮어쓰기,
    /// 사용자 데이터(`Characters/`·`settings.json`)와 작업 폴더(`_update/`)는 zip에 들어 있어도 쓰지 않는다.
    /// 앱 폴더에 있지만 stage에 없는 것은 건드리지 않는다(불가침) — 그래서 Characters/·settings.json이 보존된다.</summary>
    public static class UpdatePlan
    {
        public const string ExeName = "OpenMascotAI.exe";
        public const string DataDirName = "OpenMascotAI_Data";
        public const string UpdateDirName = "_update";
        public const string StageDirName = "stage";
        public const string BackupDirName = "backup";
        public const string ZipFileName = "download.zip";
        public const string ApplyLogName = "apply.log";
        public const string LastLogName = "update-last.log";
        public const string DataNewSuffix = ".new";
        public const string DataOldSuffix = ".old";

        /// <summary>_Data 안에 살지만 런타임이 내려받는 사용자 측 산출물 — 통째 스왑 뒤 옛 _Data에서 되살린다(새 빌드에 같은 파일이 없을 때만).
        /// 지금은 VAD 모델(StreamingAssets/Vad/silero_vad.onnx — 인트로 VadEnsure·AudioModelDownloader가 기록)뿐. '/' 구분 상대경로.</summary>
        public static readonly string[] PreservedDataDirs = { "StreamingAssets/Vad" };

        // 예약 폴더(_Data.new/·_Data.old/)는 적용 중 스왑·롤백이 쓰는 이름 — zip에 들어 있어도 쓰지 않는다.
        static readonly string[] ForbiddenPrefixes =
            { "Characters/", UpdateDirName + "/", DataDirName + DataNewSuffix + "/", DataDirName + DataOldSuffix + "/" };
        static readonly string[] ForbiddenFiles = { "settings.json" };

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

        public static string Normalize(string rel) => (rel ?? "").Replace('\\', '/').TrimStart('/');

        public static string UpdateDir(string appDir) => Path.Combine(appDir, UpdateDirName);
        public static string StageDir(string appDir) => Path.Combine(UpdateDir(appDir), StageDirName);
        public static string ZipPath(string appDir) => Path.Combine(UpdateDir(appDir), ZipFileName);
        public static string ApplyLogPath(string appDir) => Path.Combine(UpdateDir(appDir), ApplyLogName);
    }
}
