// ──────────────────────────────────────────────────────────────────────────────
// Characters/CharacterLibrary.cs
// 캐릭터 폴더 관리 — Characters/(런타임)·CharacterPacks/(동봉 원본) 스캔·조회·기본 캐릭터 복원·가져오기(검증→복사→마무리)·삭제.
// 매니페스트가 없거나 손상되면 CharacterAutoMapper로 재생성한다. CharacterEntry/ImportResult/ImportPlan 값 타입도 여기.
// CharacterHost가 소유하고(Initialize에서 생성) 설정창 캐릭터 탭이 Scan/Delete/RestoreDefault를 부른다. 파일 IO만, Unity 오브젝트 무관.
// EN: Manages the character folders (runtime Characters/ and bundled CharacterPacks/): scan, lookup, default
//     restore, validated import (validate → copy → finish) and delete. Regenerates missing/corrupt manifests
//     via CharacterAutoMapper. Owned by CharacterHost; the settings character tab calls Scan/Delete/RestoreDefault.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Characters
{
    /// <summary>스캔·조회 결과 1건 — 캐릭터 폴더 id·경로·검증을 거친 매니페스트·로드 중 모인 경고.</summary>
    public sealed class CharacterEntry
    {
        /// <summary>캐릭터 ID = Characters/ 아래 폴더명.</summary>
        public string Id = "";
        /// <summary>캐릭터 폴더 절대 경로.</summary>
        public string Dir = "";
        /// <summary>Validate를 거친 매니페스트(누락 참조는 이미 제거됨).</summary>
        public CharacterManifest Manifest;
        /// <summary>매니페스트 재생성·누락 참조 제거 등 사용자에게 알릴 경고 — CharacterHost.LogAdopt가 항상 콘솔에 남긴다.</summary>
        public readonly List<string> Warnings = new List<string>();
        /// <summary>표시 이름 — 매니페스트 displayName, 비어 있으면 Id.</summary>
        public string DisplayName => string.IsNullOrEmpty(Manifest?.displayName) ? Id : Manifest.displayName;
        /// <summary>동봉 기본 캐릭터(CharacterPaths.DefaultId)인가 — 삭제 금지·목록 맨 앞 정렬에 쓴다.</summary>
        public bool IsDefault => string.Equals(Id, CharacterPaths.DefaultId, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>가져오기 결과 — 성공이면 Entry(새 캐릭터), 실패면 Error(사용자에게 보일 사유).</summary>
    public sealed class ImportResult
    {
        /// <summary>가져오기 성공 여부.</summary>
        public bool Success;
        /// <summary>실패 사유(성공이면 빈 문자열).</summary>
        public string Error = "";
        /// <summary>성공 시 새로 만들어진 캐릭터 항목.</summary>
        public CharacterEntry Entry;
        /// <summary>실패 결과 생성 헬퍼.</summary>
        public static ImportResult Fail(string e) => new ImportResult { Success = false, Error = e };
    }

    /// <summary>
    /// 검증을 통과한 가져오기 1건의 계획서(스펙 §8-4). 검증(메인 스레드)과 복사(워커 스레드),
    /// 마무리(메인 스레드)를 떼어 놓기 위한 값 묶음 — 복사에 필요한 정보는 전부 여기에 담긴다.
    /// </summary>
    public sealed class ImportPlan
    {
        /// <summary>Live2D(폴더 통째 복사) / Vrm(Files만 복사) — 복사 방식과 마무리 자동 매핑이 갈린다.</summary>
        public CharacterKind Kind = CharacterKind.Live2D;
        /// <summary>주 파일 경로 — Live2D면 .model3.json, VRM이면 .vrm 경로(주 파일 경로로 재사용, 필드명은 호출부 최소 변경을 위해 유지).</summary>
        public string Model3Path = "";
        /// <summary>원본 폴더(주 파일이 있는 폴더) 절대 경로.</summary>
        public string SourceDir = "";
        /// <summary>새 캐릭터 ID(폴더명 안전화 + 충돌 시 _2, _3 …).</summary>
        public string Id = "";
        /// <summary>복사 대상 폴더 = RuntimeRoot/Id. 실패 시 통째로 지운다.</summary>
        public string DestinationDir = "";
        /// <summary>Live2D 전용 — model3 해석 결과. VRM이면 null.</summary>
        public Model3Info Info;
        /// <summary>VRM 전용 — SourceDir 기준 복사할 파일명 목록(.vrm + 같은 폴더의 *.vrma). Live2D는 폴더 통째(CopyDirectory).</summary>
        public string[] Files = new string[0];
    }

    /// <summary>
    /// Characters/(런타임)·CharacterPacks/(동봉 원본) 폴더 관리(스펙 §6). 폴더명 = 캐릭터 ID.
    /// 파일 조작은 항상 RuntimeRoot 안에서만 — 경로 탈출은 CharacterPaths.IsInside로 차단.
    /// </summary>
    public sealed class CharacterLibrary
    {
        /// <summary>런타임 캐릭터 루트(Characters/) 절대 경로 — 모든 파일 조작의 울타리.</summary>
        public string RuntimeRoot { get; }
        /// <summary>동봉 원본 루트(CharacterPacks/) 절대 경로 — 기본 캐릭터 복원의 출처.</summary>
        public string PackRoot { get; }

        /// <summary>두 루트를 전체 경로로 정규화해 보관한다(폴더 생성은 하지 않는다).</summary>
        public CharacterLibrary(string runtimeRoot, string packRoot)
        {
            RuntimeRoot = Path.GetFullPath(runtimeRoot);
            PackRoot = Path.GetFullPath(packRoot);
        }

        /// <summary>CharacterPaths의 포터블 규칙으로 루트를 정한 라이브러리(에디터 도구·테스트용; 앱은 CharacterHost.Initialize가 만든다).</summary>
        public static CharacterLibrary CreateDefault()
        {
            var portable = CharacterPaths.PortableRoot();
            return new CharacterLibrary(CharacterPaths.RuntimeRoot(portable), CharacterPaths.PackRootDefault());
        }

        /// <summary>id의 캐릭터 폴더 경로(존재·탈출 검사는 하지 않는다 — Get/Delete가 IsInside로 확인).</summary>
        public string DirOf(string id) => Path.Combine(RuntimeRoot, id);

        // ── 기본 캐릭터 ─────────────────────────────────────────────────────
        /// <summary>기본 캐릭터 폴더가 없으면 동봉 원본에서 복사한다(있으면 손대지 않음). 기동 시 CharacterHost.Initialize가 부른다.</summary>
        public bool EnsureDefault(out string error)
        {
            error = "";
            var dst = DirOf(CharacterPaths.DefaultId);
            if (Directory.Exists(dst)) return true;
            return CopyPack(dst, out error);
        }

        /// <summary>기본 캐릭터를 동봉 원본으로 되돌린다 — 런타임 사본을 지우고 다시 복사(설정 창 [처음 상태로 되돌리기]).</summary>
        public bool RestoreDefault(out string error)
        {
            error = "";
            // 삭제 전에 원본이 있는지부터 확인 — 없는데 먼저 지우면 사용자 런타임 사본만 날리고 복구 불가.
            var src = Path.Combine(PackRoot, CharacterPaths.DefaultId);
            if (!Directory.Exists(src)) { error = Loc.F("앱에 든 기본 캐릭터 원본이 없어요: {0}", src); return false; }
            var dst = DirOf(CharacterPaths.DefaultId);
            try { if (Directory.Exists(dst)) Directory.Delete(dst, true); }
            catch (Exception e) { error = Loc.F("기본 캐릭터 폴더를 지우지 못했어요: {0}", e.Message); return false; }
            return CopyPack(dst, out error);
        }

        /// <summary>PackRoot/DefaultId 폴더를 dst로 통째 복사 — EnsureDefault·RestoreDefault 공용.</summary>
        bool CopyPack(string dst, out string error)
        {
            error = "";
            var src = Path.Combine(PackRoot, CharacterPaths.DefaultId);
            if (!Directory.Exists(src)) { error = Loc.F("앱에 든 기본 캐릭터 원본이 없어요: {0}", src); return false; }
            try { CopyDirectory(src, dst); return true; }
            catch (Exception e) { error = Loc.F("기본 캐릭터를 복사하지 못했어요: {0}", e.Message); return false; }
        }

        // ── 조회 ────────────────────────────────────────────────────────────
        /// <summary>RuntimeRoot의 모든 캐릭터 폴더를 읽어 목록으로(서수 정렬, 기본 캐릭터 맨 앞). 캐릭터가 아닌 폴더·일시 IO 실패는 건너뛴다.
        /// 매니페스트가 없거나 손상된 폴더는 여기서 자동 매핑으로 재생성·저장된다(Load).</summary>
        public List<CharacterEntry> Scan()
        {
            var list = new List<CharacterEntry>();
            if (!Directory.Exists(RuntimeRoot)) return list;
            foreach (var dir in Directory.GetDirectories(RuntimeRoot).OrderBy(d => d, StringComparer.Ordinal))
            {
                var e = Load(Path.GetFileName(dir), dir);
                if (e != null) list.Add(e);
            }
            // 기본 캐릭터를 맨 앞으로
            var def = list.FirstOrDefault(x => x.IsDefault);
            if (def != null) { list.Remove(def); list.Insert(0, def); }
            return list;
        }

        /// <summary>id 하나를 읽어 항목으로. 폴더가 없거나 RuntimeRoot 밖(".." 등)이면 null. 매번 디스크에서 다시 읽는다(캐시 없음).</summary>
        public CharacterEntry Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var dir = DirOf(id);
            if (!CharacterPaths.IsInside(RuntimeRoot, dir) || !Directory.Exists(dir)) return null;
            return Load(id, dir);
        }

        /// <summary>
        /// 매니페스트가 없으면(Missing) 또는 손상됐으면(Corrupt) 자동 매핑으로 생성(수동 배치 폴더 포함).
        /// 일시적 IO 실패(Unreadable)는 재생성하지 않는다 — 공유 위반 같은 일시 실패로 사용자 매핑을
        /// 덮어쓰면 안 된다. 주 파일(.model3.json/.vrm)이 없으면 캐릭터가 아니다 → null(TryDetect).
        /// </summary>
        CharacterEntry Load(string id, string dir)
        {
            var entry = new CharacterEntry { Id = id, Dir = dir };
            if (!CharacterManifest.TryLoad(dir, out var manifest, out var err, out var status))
            {
                if (status == ManifestLoadStatus.Unreadable)
                {
                    Debug.LogWarning($"[CharacterLibrary] 매니페스트를 일시적으로 읽을 수 없어 건너뜁니다({dir}): {err}");
                    return null;
                }
                if (!TryDetect(dir, out var kind, out var mainRel, out var warn)) { if (warn != null) Debug.LogWarning("[CharacterLibrary] " + warn); return null; }
                if (status == ManifestLoadStatus.Corrupt) entry.Warnings.Add("매니페스트 손상 → 자동 매핑으로 재생성: " + err);   // loc-ignore — 진단
                manifest = AutoMapAny(dir, kind, mainRel);
                if (!manifest.Save(dir)) Debug.LogWarning($"[CharacterLibrary] 자동 매핑 매니페스트 저장 실패: {dir}");
            }
            var v = manifest.Validate(rel => File.Exists(Path.Combine(dir, rel)));
            entry.Warnings.AddRange(v.Warnings);
            if (v.Fatal)
            {
                // 매니페스트의 주 파일(model3/vrm)이 사라졌다 — 폴더에 다른 주 파일이 있으면 재매핑, 없으면 캐릭터가 아니다
                if (!TryDetect(dir, out var kind, out var mainRel, out var warn)) { if (warn != null) Debug.LogWarning("[CharacterLibrary] " + warn); return null; }
                manifest = AutoMapAny(dir, kind, mainRel);
                if (!manifest.Save(dir)) Debug.LogWarning($"[CharacterLibrary] 재매핑 매니페스트 저장 실패: {dir}");
                entry.Warnings.Add("주 파일 참조가 깨져 자동 매핑으로 재생성");   // loc-ignore — 진단
            }
            entry.Manifest = manifest;
            return entry;
        }

        /// <summary>폴더 전체(하위 포함)에서 첫 *.model3.json(정렬 순)의 폴더 기준 상대 경로. 없으면 null.</summary>
        static string FindModel3(string dir)
        {
            var files = Directory.GetFiles(dir, "*.model3.json", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).ToArray();
            return files.Length == 0 ? null : CharacterPaths.NormalizeRelative(files[0].Substring(dir.Length + 1));
        }

        /// <summary>폴더의 캐릭터 종류 판별: .model3.json → Live2D, .vrm → Vrm, 둘 다 → 충돌(null + 경고), 둘 다 없음 → null.</summary>
        static bool TryDetect(string dir, out CharacterKind kind, out string mainRel, out string warning)
        {
            kind = CharacterKind.Live2D; mainRel = null; warning = null;
            var model3 = FindModel3(dir);
            var vrm = FindVrm(dir);
            if (model3 != null && vrm != null) { warning = "model3.json과 .vrm이 한 폴더에 함께 있어 캐릭터로 인식하지 않습니다: " + dir; return false; }   // loc-ignore — 로그
            if (vrm != null) { kind = CharacterKind.Vrm; mainRel = vrm; return true; }
            if (model3 != null) { kind = CharacterKind.Live2D; mainRel = model3; return true; }
            return false;
        }

        /// <summary>폴더 최상위의 첫 .vrm(정렬 순) — 하위 폴더는 보지 않는다(가져오기가 최상위에만 놓는다).</summary>
        static string FindVrm(string dir)
        {
            var files = Directory.GetFiles(dir, "*.vrm", SearchOption.TopDirectoryOnly).OrderBy(f => f, StringComparer.Ordinal).ToArray();
            return files.Length == 0 ? null : CharacterPaths.NormalizeRelative(Path.GetFileName(files[0]));
        }

        /// <summary>종류에 맞는 자동 매핑 — VRM은 VrmInfo + BuildVrm, Live2D는 AutoMap. 매니페스트 재생성(Load)이 쓴다.</summary>
        static CharacterManifest AutoMapAny(string dir, CharacterKind kind, string mainRel)
        {
            if (kind == CharacterKind.Vrm)
            {
                var info = Vrm.VrmInfo.FromFile(Path.Combine(dir, mainRel));
                return CharacterAutoMapper.BuildVrm(info, mainRel, RelativeFiles(dir), Path.GetFileNameWithoutExtension(mainRel));
            }
            return AutoMap(dir, mainRel);
        }

        /// <summary>Live2D 자동 매핑 — model3 해석 + 폴더 스캔을 CharacterAutoMapper.Build에 넘긴다. displayName은 model3 파일 줄기.</summary>
        static CharacterManifest AutoMap(string dir, string model3Rel)
        {
            var info = Model3Reader.FromFile(Path.Combine(dir, model3Rel));
            var stem = Stem(Path.GetFileName(model3Rel));
            return CharacterAutoMapper.Build(info, model3Rel, RelativeFiles(dir), stem);
        }

        /// <summary>"Foo.model3.json"/"Foo.MODEL3.JSON" → "Foo" — 대소문자 무관하게 접미사를 뗀다.
        /// AutoMap과 Import의 displayName 산출이 공유하는 헬퍼(리뷰 결함: 대문자 확장자가 안 잘리던 문제).</summary>
        static string Stem(string model3FileName)
        {
            const string suffix = ".model3.json";
            if (!string.IsNullOrEmpty(model3FileName) && model3FileName.Length > suffix.Length
                && model3FileName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                return model3FileName.Substring(0, model3FileName.Length - suffix.Length);
            return model3FileName ?? "";
        }

        /// <summary>폴더 아래 모든 파일(하위 포함)의 폴더 기준 상대 경로('/' 구분) — 자동 매핑의 폴더 스캔 입력.</summary>
        public static IEnumerable<string> RelativeFiles(string dir)
        {
            var full = Path.GetFullPath(dir);
            return Directory.GetFiles(full, "*", SearchOption.AllDirectories)
                .Select(f => CharacterPaths.NormalizeRelative(f.Substring(full.Length + 1)));
        }

        // ── 가져오기 / 삭제 ──────────────────────────────────────────────────
        /// <summary>
        /// 가져올 파일이 Live2D(model3)·VRM이 아닐 때의 이유 — 그 자체가 사용자에게 보일 할 일이라 캐릭터 카드가 '▸ 자세히'로 접지 않고 본문으로 쓴다
        /// (Characters/Ui/CharacterUiModel.FailureBody, 스펙 2026-10-16 character-app-ui §5-2 — 캐릭터 앱 C4a). 다른 이유(해요체)는 '▸ 자세히'로 간다.
        /// </summary>
        public static string WrongFileTypeMessage => Loc.T("Live2D 캐릭터 파일(model3)이나 VRM 파일을 골라 주세요.");

        /// <summary>고른 캐릭터가 이미 캐릭터 폴더 안에 있을 때의 이유(이미 가져온 캐릭터) — 카드가 본문에서 목록에서 고르라고 한다(CharacterUiModel.FailureBody, C4a 검토 후속).</summary>
        public static string AlreadyInLibraryMessage => Loc.T("이미 캐릭터 폴더 안에 있는 캐릭터예요.");

        /// <summary>고른 파일의 폴더가 캐릭터 폴더를 품을 때의 이유(그 폴더를 가져오면 캐릭터 폴더를 자기 안에 복사하는 셈이다) — 카드가 본문에서 할 일을 말한다.</summary>
        public static string LibraryParentMessage => Loc.T("캐릭터 폴더의 상위 폴더는 가져올 수 없어요.");

        /// <summary>
        /// 고른 Live2D 파일이 바탕 화면·다운로드·문서 같은 사용자 폴더(또는 드라이브 맨 위)에 바로 놓여 있을 때의 이유(점검 2026-11-17 K-5) — Live2D 가져오기는
        /// 표정·모션 파일을 폴더에서 찾아 쓰려고 캐릭터 파일이 든 폴더를 통째로 복사한다. 바탕 화면에 풀어 둔 캐릭터를 가져오면 바탕 화면 전체가 복사됐다.
        /// 이 이유가 곧 할 일이라 카드가 본문으로 쓴다(CharacterUiModel.ImportBody).
        /// </summary>
        public static string BroadFolderMessage
            => Loc.T("바탕 화면·다운로드·문서 같은 폴더에 바로 놓인 캐릭터 파일은 가져올 수 없어요(가져오기는 그 폴더를 통째로 복사해요). 캐릭터 파일만 든 폴더를 따로 만들어 옮긴 뒤 다시 가져와 주세요.");

        /// <summary>고른 Live2D 파일이 든 폴더가 지나치게 클 때(파일 수·용량 상한 — ImportMaxFiles·ImportMaxBytes)의 이유(K-5) — 카드가 본문으로 쓴다.</summary>
        public static string FolderTooLargeMessage
            => Loc.T("캐릭터 파일이 든 폴더에 다른 파일이 너무 많아 가져올 수 없어요(가져오기는 그 폴더를 통째로 복사해요). 캐릭터 파일만 든 폴더를 따로 만들어 옮긴 뒤 다시 가져와 주세요.");

        /// <summary>Live2D 가져오기가 통째로 복사할 폴더의 파일 수 상한 기본값 — 넘으면 캐릭터 폴더가 아니라고 보고 복사 전에 막는다(K-5). 모션·음성이 많은 캐릭터도 수백 개 수준이다.</summary>
        public const int DefaultImportMaxFiles = 5000;
        /// <summary>같은 폴더의 용량 상한 기본값(바이트) — 2GB.</summary>
        public const long DefaultImportMaxBytes = 2L * 1024 * 1024 * 1024;

        /// <summary>이 라이브러리의 가져오기 파일 수 상한(테스트가 작게 바꾼다).</summary>
        public int ImportMaxFiles { get; set; } = DefaultImportMaxFiles;
        /// <summary>이 라이브러리의 가져오기 용량 상한(바이트).</summary>
        public long ImportMaxBytes { get; set; } = DefaultImportMaxBytes;

        /// <summary>
        /// dir이 통째로 복사하면 안 되는 넓은 폴더인가(K-5, 순수) — 드라이브 맨 위(C:\)이거나 broadFolders(사용자 폴더·바탕 화면·문서·다운로드 등) 중 하나와 같은 폴더.
        /// 그 아래의 하위 폴더(바탕 화면\캐릭터)는 해당하지 않는다. 경로는 끝 구분자·대소문자를 무시하고 견준다.
        /// </summary>
        public static bool IsBroadFolder(string dir, IEnumerable<string> broadFolders)
        {
            if (string.IsNullOrWhiteSpace(dir)) return false;
            string raw;
            try { raw = Path.GetFullPath(dir); }
            catch (Exception) { return false; }
            var full = TrimDir(raw);
            // 드라이브 맨 위 — 뿌리는 구분자를 떼기 전 경로에서 구한다("C:"만 남기면 GetFullPath가 그 드라이브의 현재 폴더로 읽는다)
            var root = TrimDir(Path.GetPathRoot(raw) ?? "");
            if (root.Length > 0 && string.Equals(full, root, StringComparison.OrdinalIgnoreCase)) return true;
            if (broadFolders == null) return false;
            foreach (var b in broadFolders)
            {
                var other = NormalizeDir(b);
                if (other.Length > 0 && string.Equals(full, other, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>경로 끝의 구분자를 뗀다(견주기용).</summary>
        static string TrimDir(string fullPath) => fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        /// <summary>전체 경로로 바꾸고 끝 구분자를 뗀다(견주기용). 비었거나 경로로 볼 수 없으면 "".</summary>
        static string NormalizeDir(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return "";
            try { return TrimDir(Path.GetFullPath(dir)); }
            catch (Exception) { return ""; }
        }

        /// <summary>이 컴퓨터의 넓은 사용자 폴더 목록 — 사용자 폴더·바탕 화면·문서·다운로드·사진·동영상·음악·공용 바탕 화면. 못 구한 항목은 빈 글이라 IsBroadFolder가 건너뛴다.</summary>
        static IEnumerable<string> BroadUserFolders()
        {
            string profile = KnownFolderPath(Environment.SpecialFolder.UserProfile);
            yield return profile;
            yield return KnownFolderPath(Environment.SpecialFolder.DesktopDirectory);
            yield return KnownFolderPath(Environment.SpecialFolder.MyDocuments);
            yield return KnownFolderPath(Environment.SpecialFolder.MyPictures);
            yield return KnownFolderPath(Environment.SpecialFolder.MyVideos);
            yield return KnownFolderPath(Environment.SpecialFolder.MyMusic);
            yield return KnownFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
            if (!string.IsNullOrEmpty(profile)) yield return Path.Combine(profile, "Downloads");   // 다운로드에는 SpecialFolder 값이 없다
        }

        /// <summary>Environment.GetFolderPath — 못 구하면 "".</summary>
        static string KnownFolderPath(Environment.SpecialFolder folder)
        {
            try { return Environment.GetFolderPath(folder) ?? ""; }
            catch (Exception) { return ""; }
        }

        /// <summary>
        /// dir(하위 포함)이 상한을 넘는가(K-5) — 파일을 세다가 maxFiles개나 maxBytes를 넘는 순간 그만 센다(큰 폴더를 끝까지 훑지 않는다).
        /// 폴더를 읽지 못하면(권한 등) false — 그때는 복사가 같은 까닭으로 실패해 그 이유를 알린다.
        /// </summary>
        public static bool ExceedsImportLimits(string dir, int maxFiles, long maxBytes)
        {
            try
            {
                int count = 0; long bytes = 0;
                foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                {
                    if (++count > maxFiles) return true;
                    bytes += new FileInfo(file).Length;
                    if (bytes > maxBytes) return true;
                }
                return false;
            }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// 파일을 캐릭터 폴더로 옮기거나 가져온 캐릭터를 준비하다 실패한 이유 — 끝에 원문(예외 글)을 붙인다. 카드는 본문에서 디스크 공간·쓰기 권한을 말하고 이 글은
        /// '▸ 자세히'로 보낸다(C4a 검토 후속).
        /// </summary>
        public static string CopyFailedMessage(string detail) => Loc.F(CopyFailedFormat, detail ?? "");

        /// <summary>CopyFailedMessage로 만든 이유인가 — 원문 앞의 고정 글로 견준다(번역문도 {0}이 맨 끝이라 같은 방법이 된다).</summary>
        public static bool IsCopyFailedMessage(string reason)
            => !string.IsNullOrEmpty(reason) && reason.StartsWith(Loc.F(CopyFailedFormat, ""), StringComparison.Ordinal);

        /// <summary>옮기기 실패 이유의 틀 — {0}(원문)은 맨 끝이어야 한다(IsCopyFailedMessage가 앞 글자로 견준다).</summary>
        const string CopyFailedFormat = "캐릭터 폴더로 옮기지 못했어요: {0}";   // loc-key

        /// <summary>검증 → 복사 → 마무리를 그대로 이어 붙인 동기 가져오기(동작은 분할 전과 동일).</summary>
        public ImportResult Import(string model3Path)
        {
            if (!ValidateImport(model3Path, out var plan, out var error)) return ImportResult.Fail(error);
            try
            {
                if (plan.Kind == CharacterKind.Vrm) CopyFiles(plan.SourceDir, plan.Files, plan.DestinationDir);
                else CopyDirectory(plan.SourceDir, plan.DestinationDir);
            }
            catch (Exception e)
            {
                DeleteQuietly(plan.DestinationDir);
                return ImportResult.Fail(CopyFailedMessage(e.Message));
            }
            return FinishImport(plan);
        }

        /// <summary>
        /// 가져오기 검증부 — 파일을 하나도 건드리지 않고 계획서만 만든다(디스크 IO는 존재 확인·id 채번뿐).
        /// 실패하면 plan은 null이고 error에 사용자에게 보일 이유가 담긴다.
        /// model3Path는 .model3.json 외에 .vrm 경로도 받는다(확장자로 분기 → ValidateVrmImport).
        /// </summary>
        public bool ValidateImport(string model3Path, out ImportPlan plan, out string error)
        {
            plan = null; error = "";
            if (!string.IsNullOrEmpty(model3Path) && model3Path.EndsWith(".vrm", StringComparison.OrdinalIgnoreCase))
                return ValidateVrmImport(model3Path, out plan, out error);
            if (string.IsNullOrEmpty(model3Path) || !File.Exists(model3Path)) { error = Loc.F("고른 파일이 없어요: {0}", model3Path); return false; }
            if (!model3Path.EndsWith(".model3.json", StringComparison.OrdinalIgnoreCase)) { error = WrongFileTypeMessage; return false; }
            var srcDir = Path.GetDirectoryName(Path.GetFullPath(model3Path));
            if (CharacterPaths.IsInside(RuntimeRoot, srcDir)) { error = AlreadyInLibraryMessage; return false; }
            // srcDir이 RuntimeRoot의 상위(조상) 폴더인 경우도 막는다 — 이 방향을 허용하면 RuntimeRoot 자신을
            // 자기 안에 복사하려는 셈이 된다. 위 검사와 상호 배타적으로 반대 방향을 막는다.
            if (CharacterPaths.IsInside(srcDir, RuntimeRoot)) { error = LibraryParentMessage; return false; }
            // Live2D는 폴더를 통째로 복사한다(표정·모션 파일을 폴더에서 찾아 쓴다) — 바탕 화면·다운로드·문서 같은 폴더에 바로 놓인 파일이면 그 폴더 전체가,
            // 다른 파일이 잔뜩 든 폴더면 그것까지 복사됐다. 복사 전에 막고 할 일을 알린다(점검 2026-11-17 K-5).
            if (IsBroadFolder(srcDir, BroadUserFolders())) { error = BroadFolderMessage; return false; }
            if (ExceedsImportLimits(srcDir, ImportMaxFiles, ImportMaxBytes)) { error = FolderTooLargeMessage; return false; }

            var info = Model3Reader.FromFile(model3Path);
            if (info == null) { error = Loc.T("캐릭터 파일(model3)을 읽지 못했어요."); return false; }

            if (string.IsNullOrEmpty(info.Moc)) { error = Loc.F("moc3 파일이 없어요: {0}", info.Moc); return false; }
            if (!IsSelfContained(srcDir, info.Moc)) { error = Loc.F("캐릭터 파일이 폴더 밖의 파일을 써요 — 필요한 파일이 모두 한 폴더 안에 있어야 가져올 수 있어요: {0}", info.Moc); return false; }
            if (!File.Exists(Path.Combine(srcDir, info.Moc))) { error = Loc.F("moc3 파일이 없어요: {0}", info.Moc); return false; }

            foreach (var t in info.Textures)
            {
                if (!IsSelfContained(srcDir, t)) { error = Loc.F("캐릭터 파일이 폴더 밖의 파일을 써요 — 필요한 파일이 모두 한 폴더 안에 있어야 가져올 수 있어요: {0}", t); return false; }
                if (!File.Exists(Path.Combine(srcDir, t))) { error = Loc.F("그림 파일(텍스처)이 없어요: {0}", t); return false; }
            }

            var baseName = CharacterPaths.SafeFolderName(Path.GetFileName(srcDir));
            var id = baseName; int n = 2;
            while (Directory.Exists(DirOf(id))) id = baseName + "_" + n++;
            var dst = DirOf(id);
            if (!CharacterPaths.IsInside(RuntimeRoot, dst)) { error = Loc.T("옮길 자리가 캐릭터 폴더 밖이에요."); return false; }

            plan = new ImportPlan { Model3Path = model3Path, SourceDir = srcDir, Id = id, DestinationDir = dst, Info = info };
            return true;
        }

        /// <summary>.vrm 가져오기 계획(스펙 2026-08-17 §3.2): 그 파일 + 같은 폴더의 *.vrma만, id = 파일 줄기.</summary>
        bool ValidateVrmImport(string vrmPath, out ImportPlan plan, out string error)
        {
            plan = null; error = "";
            if (!File.Exists(vrmPath)) { error = Loc.F("VRM 파일이 없어요: {0}", vrmPath); return false; }
            var srcDir = Path.GetDirectoryName(Path.GetFullPath(vrmPath));
            if (CharacterPaths.IsInside(RuntimeRoot, srcDir)) { error = AlreadyInLibraryMessage; return false; }
            if (Vrm.VrmInfo.FromFile(vrmPath) == null) { error = Loc.F("VRM 파일이 아니거나 읽지 못했어요(VRM 0.x·1.0 GLB만 돼요): {0}", Path.GetFileName(vrmPath)); return false; }

            var files = new List<string> { Path.GetFileName(vrmPath) };
            files.AddRange(Directory.GetFiles(srcDir, "*.vrma", SearchOption.TopDirectoryOnly).Select(Path.GetFileName).OrderBy(f => f, StringComparer.Ordinal));

            var baseName = CharacterPaths.SafeFolderName(Path.GetFileNameWithoutExtension(vrmPath));
            var id = baseName; int n = 2;
            while (Directory.Exists(DirOf(id))) id = baseName + "_" + n++;
            var dst = DirOf(id);
            if (!CharacterPaths.IsInside(RuntimeRoot, dst)) { error = Loc.T("옮길 자리가 캐릭터 폴더 밖이에요."); return false; }
            plan = new ImportPlan { Kind = CharacterKind.Vrm, Model3Path = vrmPath, SourceDir = srcDir, Id = id, DestinationDir = dst, Files = files.ToArray() };
            return true;
        }

        /// <summary>계획된 파일만 복사(VRM). progress(done,total)는 파일 단위 — 워커 스레드에서 돌 수 있도록 Unity API는 쓰지 않는다.</summary>
        public static void CopyFiles(string srcDir, string[] files, string dst, Action<int, int> progress = null)
        {
            Directory.CreateDirectory(dst);
            int total = files.Length, done = 0;
            progress?.Invoke(0, total);
            foreach (var f in files)
            {
                File.Copy(Path.Combine(srcDir, f), Path.Combine(dst, f), true);
                done++; progress?.Invoke(done, total);
            }
        }

        /// <summary>
        /// 복사가 끝난 dst를 캐릭터로 만든다 — 자동 매핑·매니페스트 저장·로드. 실패하면 dst를 지워
        /// 반쯤 만들어진 폴더를 남기지 않는다(호출자는 복사까지 끝낸 뒤에만 부를 것).
        /// </summary>
        public ImportResult FinishImport(ImportPlan plan)
        {
            if (plan == null) return ImportResult.Fail(Loc.T("가져올 준비가 되지 않았어요."));
            try
            {
                var mainRel = CharacterPaths.NormalizeRelative(Path.GetFileName(plan.Model3Path));
                var manifest = plan.Kind == CharacterKind.Vrm
                    ? CharacterAutoMapper.BuildVrm(Vrm.VrmInfo.FromFile(plan.Model3Path), mainRel, RelativeFiles(plan.DestinationDir), Path.GetFileNameWithoutExtension(plan.Model3Path))
                    : CharacterAutoMapper.Build(plan.Info, mainRel, RelativeFiles(plan.DestinationDir), Stem(Path.GetFileName(plan.Model3Path)));
                manifest.ApplyImportDefaults();   // 새로 가져온 Live2D는 텍스처 4096 축소를 명시(결정 G3) — 손상 복구·수동 배치 폴더의 자동 매핑은 그대로
                if (!manifest.Save(plan.DestinationDir)) throw new IOException("매니페스트 저장 실패");
                var entry = Load(plan.Id, plan.DestinationDir);
                if (entry == null) throw new IOException("복사 후 로드 실패");
                return new ImportResult { Success = true, Entry = entry };
            }
            catch (Exception e)
            {
                DeleteQuietly(plan.DestinationDir);
                return ImportResult.Fail(CopyFailedMessage(e.Message));
            }
        }

        /// <summary>실패 뒷정리용 — 지우다 또 실패해도 원래의 실패 사유를 덮어쓰지 않는다.</summary>
        public static void DeleteQuietly(string dir)
        {
            try { if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) Directory.Delete(dir, true); }
            catch (Exception) { }
        }

        /// <summary>relPath를 srcDir 기준으로 결합한 경로가 여전히 srcDir 안인지 — "../t.png" 같은 탈출 차단.</summary>
        static bool IsSelfContained(string srcDir, string relPath)
        {
            if (string.IsNullOrEmpty(relPath)) return true;
            return CharacterPaths.IsInside(srcDir, Path.Combine(srcDir, relPath));
        }

        /// <summary>캐릭터 폴더 삭제. 기본 캐릭터·RuntimeRoot 밖·RuntimeRoot 자신은 거부한다. 현재 표시 중인 캐릭터의 교체는 호출자 몫.</summary>
        public bool Delete(string id, out string error)
        {
            error = "";
            if (string.IsNullOrEmpty(id) || string.Equals(id, CharacterPaths.DefaultId, StringComparison.OrdinalIgnoreCase))
            { error = Loc.T("기본 캐릭터는 지울 수 없어요."); return false; }
            var dir = DirOf(id);
            var fullDir = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var fullRoot = RuntimeRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!CharacterPaths.IsInside(RuntimeRoot, dir) || string.Equals(fullDir, fullRoot, StringComparison.OrdinalIgnoreCase))
            { error = Loc.F("지울 수 없는 캐릭터 폴더 이름이에요: {0}", id); return false; }
            if (!Directory.Exists(dir)) { error = Loc.F("캐릭터 폴더가 없어요: {0}", dir); return false; }
            try { Directory.Delete(dir, true); return true; }
            catch (Exception e) { error = Loc.F("캐릭터 폴더를 지우지 못했어요: {0}", e.Message); return false; }
        }

        /// <summary>
        /// 폴더 통째 복사. progress를 주면 전체 파일 수를 먼저 세고 파일 하나를 옮길 때마다 progress(done, total)을
        /// 부른다(빈 폴더면 (0,0) 한 번) — 워커 스레드에서 돌 수 있도록 Unity API는 쓰지 않는다.
        /// </summary>
        public static void CopyDirectory(string src, string dst, Action<int, int> progress = null)
        {
            if (progress == null) { CopyTree(src, dst, null); return; }
            int total = Directory.GetFiles(src, "*", SearchOption.AllDirectories).Length;
            int done = 0;
            // total==0이어도 트리 복사는 그대로 돌려 빈 하위 폴더 구조까지 옮긴다 — 콜백만 없을 뿐이라
            // 완료를 알리는 (0,0)을 끝에 한 번 별도로 흘려 보낸다.
            CopyTree(src, dst, total > 0 ? (Action)(() => progress(++done, total)) : null);
            if (total == 0) progress(0, 0);
        }

        /// <summary>재귀 폴더 복사(덮어쓰기). 파일 하나를 옮길 때마다 onFileCopied(있으면)를 부른다.</summary>
        static void CopyTree(string src, string dst, Action onFileCopied)
        {
            Directory.CreateDirectory(dst);
            foreach (var file in Directory.GetFiles(src))
            {
                File.Copy(file, Path.Combine(dst, Path.GetFileName(file)), true);
                onFileCopied?.Invoke();
            }
            foreach (var sub in Directory.GetDirectories(src))
                CopyTree(sub, Path.Combine(dst, Path.GetFileName(sub)), onFileCopied);
        }
    }
}
