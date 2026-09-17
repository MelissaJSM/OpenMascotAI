// ──────────────────────────────────────────────────────────────────────────────
// Characters/AutoGen/Live2DAutoSet.cs
// Live2D 자동 생성 세트(oma_* 표정·모션)의 파일 소유 판정·매니페스트 연결(Apply/Unapply)·디스크 기록(WriteAll/DeleteOwnFiles)·
// 재생 시 후보 선택(FilterIdleByMood/PickReactFile/PickStagedFile). 카탈로그(Live2DMotionCatalog)가 만든 결과를
// 매핑 창 "만들기"(CharacterMappingController.AutoGenerate)와 로드 시 보충(CharacterLoader.Sensitive)이 여기로 넘긴다.
// EN: Glue between the Live2D auto-generation catalog and the manifest: decides which files are generator-owned (oma_*),
//     wires/unwires them into manifest lists, writes/deletes them on disk, and picks playback candidates by mood/stage.
//     Called by the mapping window's "generate" button and by CharacterLoader's load-time top-up.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Live2D.Cubism.Framework.Json;
using OpenMascotAI.Characters.Motion;

namespace OpenMascotAI.Characters.AutoGen
{
    /// <summary>생성 세트의 연결(순수)·기록(IO). 카탈로그와 UI 사이의 접착부.</summary>
    public static class Live2DAutoSet
    {
        /// <summary>cdi3.json 본문 → 파라미터 Id→표시 이름. 손상·비어 있음이면 빈 사전(휴리스틱 단계만 건너뛴다 — 스펙 §9).</summary>
        public static Dictionary<string, string> DisplayNamesFromJson(string cdi3Json)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            if (string.IsNullOrWhiteSpace(cdi3Json)) return d;
            CubismDisplayInfo3Json c;
            try { c = CubismDisplayInfo3Json.LoadFrom(cdi3Json); }
            catch (Exception) { return d; }
            if (c?.Parameters == null) return d;
            foreach (var p in c.Parameters)
                if (!string.IsNullOrEmpty(p.Id) && !d.ContainsKey(p.Id)) d[p.Id] = p.Name ?? "";
            return d;
        }

        /// <summary>캐릭터 폴더 기준 상대 경로가 자동 생성기 소유(<c>oma_*</c>) 파일인가 — 폴더 부분은 무시하고 파일명만 본다.</summary>
        public static bool IsOwnFile(string relPath)
        {
            if (string.IsNullOrEmpty(relPath)) return false;
            var n = CharacterPaths.NormalizeRelative(relPath);
            int slash = n.LastIndexOf('/');
            var name = slash >= 0 ? n.Substring(slash + 1) : n;
            return name.StartsWith(Live2DMotionCatalog.FilePrefix, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>자동 생성물이 속하는 목록 종류(스펙 2026-09-09 모션 체크리스트 어휘).</summary>
        public enum OwnList { None, Idle, Touch, React, Chest, Lower }

        // 생성물 파일명 접두사 — 카탈로그 한 곳(FilePrefix)에서 조립해 한쪽만 바뀌어 어긋나지 않게 한다. 비교는 소문자로.
        static readonly string OwnIdlePrefix = (Live2DMotionCatalog.FilePrefix + "idle_").ToLowerInvariant();
        static readonly string OwnTouchPrefix = (Live2DMotionCatalog.FilePrefix + "touch_").ToLowerInvariant();
        static readonly string OwnReactPrefix = (Live2DMotionCatalog.FilePrefix + "react_").ToLowerInvariant();

        /// <summary>자동 생성물 파일명 규약으로 "어느 목록에 속하는가"를 판정(스펙 2026-09-09 모션 체크리스트 어휘). oma_가 아니면 None.
        /// 단계 토큰(_sN_) 파일은 부위 그룹(Chest/Lower) 전용이라 Touch가 아니다 — _chest_·_lower_ 어느 쪽도 아닌 단계 파일은
        /// None(현재 카탈로그에는 그런 이름이 없어 도달하지 않는다).</summary>
        public static OwnList OwnFileList(string relPath)
        {
            if (!IsOwnFile(relPath)) return OwnList.None;
            var n = CharacterPaths.NormalizeRelative(relPath);
            var name = n.Substring(n.LastIndexOf('/') + 1).ToLowerInvariant();
            bool staged = Vrm.Motion.DefaultVrmaScan.StageOfName(name) >= 0;
            if (staged) return name.Contains("_chest_") ? OwnList.Chest : name.Contains("_lower_") ? OwnList.Lower : OwnList.None;
            if (name.StartsWith(OwnIdlePrefix, StringComparison.Ordinal)) return OwnList.Idle;
            if (name.StartsWith(OwnTouchPrefix, StringComparison.Ordinal)) return OwnList.Touch;
            if (name.StartsWith(OwnReactPrefix, StringComparison.Ordinal)) return OwnList.React;
            return OwnList.None;
        }

        /// <summary>터치 클립의 부위 배정(스펙 2026-09-09 자동 파츠 그룹 §5-1). 단계 토큰 파일은 민감 그룹 몫이라 None.</summary>
        public enum TouchPart { None, Head, Body }

        /// <summary>머리 전용 터치 생성물의 파일명 접두사(oma_touch_head_) — 소문자 비교용.</summary>
        static readonly string OwnHeadTouchPrefix = (Live2DMotionCatalog.FilePrefix + "touch_head_").ToLowerInvariant();
        // 배정표: 머리 ← 기쁨(끄덕)·갸웃·수줍음 + 머리 전용(oma_touch_head_*), 몸 ← 놀람·간지럼·싫어. 전신 목록은 6종 그대로(폴백).
        static readonly HashSet<string> HeadTouchNames = new HashSet<string>(StringComparer.Ordinal) { "oma_touch_happy", "oma_touch_tilt", "oma_touch_shy" };
        static readonly HashSet<string> BodyTouchNames = new HashSet<string>(StringComparer.Ordinal) { "oma_touch_startle", "oma_touch_tickle", "oma_touch_dislike" };

        /// <summary>폴더·확장자를 뗀 소문자 파일명(oma_touch_head_pat.motion3.json → oma_touch_head_pat).</summary>
        static string BaseNameNoExt(string relPath)
        {
            var n = CharacterPaths.NormalizeRelative(relPath);
            var name = n.Substring(n.LastIndexOf('/') + 1).ToLowerInvariant();
            int dot = name.IndexOf('.');
            return dot >= 0 ? name.Substring(0, dot) : name;
        }

        /// <summary>머리 전용 자동 생성물(oma_touch_head_*) — Head 그룹에만, 전신 터치 목록에는 넣지 않는다(스펙 §2).</summary>
        public static bool IsHeadOnly(string relPath)
            => IsOwnFile(relPath) && BaseNameNoExt(relPath).StartsWith(OwnHeadTouchPrefix, StringComparison.Ordinal);

        /// <summary>자동 생성 터치 클립이 머리·몸 중 어디에 배정되는가(스펙 §5-1). 이름표에 없으면 None = 전신 목록 폴백만.</summary>
        public static TouchPart TouchPartOf(string relPath)
        {
            if (OwnFileList(relPath) != OwnList.Touch) return TouchPart.None;   // 단계 토큰·비터치는 None
            var b = BaseNameNoExt(relPath);
            if (b.StartsWith(OwnHeadTouchPrefix, StringComparison.Ordinal) || HeadTouchNames.Contains(b)) return TouchPart.Head;
            return BodyTouchNames.Contains(b) ? TouchPart.Body : TouchPart.None;
        }

        /// <summary>"이 자동 생성물이 이 목록의 후보인가"(스펙 §5-1) — 전신 터치 목록은 머리 전용을 뺀 터치 클립, 그룹은 부위 배정/민감 단계.
        /// 후보 선택(UI)·프리셋·만들기 연결·보충이 전부 이 하나를 쓴다.</summary>
        public static bool BelongsTo(string relPath, MotionListKind kind, string groupName)
        {
            var own = OwnFileList(relPath);
            switch (kind)
            {
                case MotionListKind.Idle: return own == OwnList.Idle;
                case MotionListKind.React: return own == OwnList.React;
                case MotionListKind.Touch: return own == OwnList.Touch && !IsHeadOnly(relPath);
                default:
                    if (groupName == Vrm.VrmBoneGroups.Chest) return own == OwnList.Chest;
                    if (groupName == Vrm.VrmBoneGroups.LowerBody) return own == OwnList.Lower;
                    if (groupName == Vrm.VrmBoneGroups.Head) return TouchPartOf(relPath) == TouchPart.Head;
                    if (groupName == Vrm.VrmBoneGroups.Body) return TouchPartOf(relPath) == TouchPart.Body;
                    return false;
            }
        }

        /// <summary>자동 그룹 4개(머리·몸·가슴·아래) — Unapply·보충의 대상(스펙 §4·§5-3·§5-4).</summary>
        public static readonly string[] AutoGroupTokens = { Vrm.VrmBoneGroups.Head, Vrm.VrmBoneGroups.Body, Vrm.VrmBoneGroups.Chest, Vrm.VrmBoneGroups.LowerBody };

        /// <summary>슬롯이 "채울 수 있는" 상태인가 — 비어 있거나 이미 자동 생성물(oma_*)을 가리킨다(원작자 자산이면 false).</summary>
        public static bool IsFillableSlot(string current) => string.IsNullOrEmpty(current) || IsOwnFile(current);

        /// <summary>목록이 "채울 수 있는" 상태인가 — 비어 있거나 전부 자동 생성물이다(원작자 파일이 하나라도 있으면 false).</summary>
        public static bool IsFillableList(string[] list) => list == null || list.Length == 0 || list.All(IsOwnFile);

        /// <summary>캐릭터 폴더 상대 경로 목록에 자동 생성물(oma_*)이 하나라도 있는가 — 매핑 창의 "만들기/삭제" 버튼 전환 기준.</summary>
        public static bool HasOwnFiles(IEnumerable<string> relFiles) => relFiles != null && relFiles.Any(IsOwnFile);

        /// <summary>
        /// <see cref="Apply"/>의 역 — 매니페스트에서 자동 생성물(oma_*)을 가리키는 연결만 푼다(표정 슬롯은 빈 값으로,
        /// 대기·터치·반응 목록에서는 제거). 원작자 파일 연결은 건드리지 않는다. 반환: 진단용 요약 줄들.
        /// 파일 삭제(<see cref="DeleteOwnFiles"/>)와 짝으로 쓴다 — 연결만 풀고 파일을 남기면 다음 만들기가 "갱신"으로 처리한다.
        /// </summary>
        public static List<string> Unapply(CharacterManifest m)
        {
            var summary = new List<string>();
            if (m == null) return summary;
            foreach (var slot in EmotionSlots.All)
            {
                var cur = m.ExpressionFor(slot);
                if (!IsOwnFile(cur)) continue;
                m.SetExpression(slot, "");
                summary.Add("표정 " + slot + ": 연결 해제(" + cur + ")");
            }
            int idle = RemoveOwn(ref m.idleMotions), touch = RemoveOwn(ref m.touchMotions), react = RemoveOwn(ref m.reactMotions);
            int groups = 0;
            if (m.partGroups != null)
                foreach (var g in m.partGroups)
                    if (IsAutoGroup(g)) groups += RemoveOwn(ref g.motions);
            if (idle > 0) summary.Add("대기 모션 " + idle + "개 연결 해제");
            if (touch > 0) summary.Add("터치 모션 " + touch + "개 연결 해제");
            if (react > 0) summary.Add("반응 모션 " + react + "개 연결 해제");
            if (groups > 0) summary.Add("파츠 그룹 반응 모션 " + groups + "개 연결 해제");
            return summary;
        }

        /// <summary>목록에서 자동 생성물(oma_*) 항목만 빼고 원작자 항목은 순서대로 남긴다. 반환: 뺀 개수(빈 목록은 0).</summary>
        static int RemoveOwn(ref string[] list)
        {
            if (list == null || list.Length == 0) return 0;
            var kept = list.Where(f => !IsOwnFile(f)).ToArray();
            int removed = list.Length - kept.Length;
            list = kept;
            return removed;
        }

        /// <summary>
        /// 캐릭터 폴더 안의 자동 생성물(oma_*) 파일만 지운다 — relFiles(캐릭터 폴더 상대 경로)에서 <see cref="IsOwnFile"/>인 것만,
        /// 그리고 실제 경로가 캐릭터 폴더 안일 때만(매니페스트·목록은 사용자가 손댈 수 있는 텍스트다). 실패는 notes에 남기고 계속.
        /// 반환: 지운 파일 수.
        /// </summary>
        public static int DeleteOwnFiles(string characterDirAbs, IEnumerable<string> relFiles, List<string> notes)
        {
            if (string.IsNullOrEmpty(characterDirAbs) || relFiles == null) return 0;
            int deleted = 0;
            foreach (var rel in relFiles)
            {
                if (!IsOwnFile(rel)) continue;
                string abs;
                try { abs = Path.GetFullPath(Path.Combine(characterDirAbs, CharacterPaths.NormalizeRelative(rel).Replace('/', Path.DirectorySeparatorChar))); }
                catch (Exception e) { notes?.Add(rel + ": 경로 해석 실패(" + e.GetType().Name + ")"); continue; }
                if (!CharacterPaths.IsInside(characterDirAbs, abs)) { notes?.Add(rel + ": 캐릭터 폴더 밖이라 지우지 않음"); continue; }
                try
                {
                    if (!File.Exists(abs)) continue;
                    File.Delete(abs);
                    deleted++;
                }
                catch (Exception e) { notes?.Add(rel + ": 삭제 실패(" + e.GetType().Name + ")"); }
            }
            return deleted;
        }

        /// <summary>
        /// 생성 결과를 매니페스트의 "채울 수 있는 곳"에만 연결한다(스펙 §2 — 원작자 자산 우선): 빈 슬롯/목록과
        /// <b>이미 자동 생성물(oma_*)만 가리키는</b> 슬롯/목록. 후자는 스펙 §8의 "oma_* 덮어쓰기 = 자기 생성물 갱신"에 따라
        /// 버튼을 다시 눌러 새 생성기 결과로 갱신할 수 있게 한다(2026-08-20 — 생성기를 고쳐도 옛 파일이 남던 문제).
        /// <b>반드시 <see cref="WriteAll"/> 이후에 호출한다</b> — WriteAll이 기록 실패 항목을 r에서 제거한
        /// 뒤라야 실제로 존재하는 파일만 연결된다. 순서를 뒤집으면 없는 파일을 가리키는 매니페스트가 저장된다.
        /// model3BaseDir는 캐릭터 폴더 기준 model3 폴더("" 또는 "sub/") — 구분자·후행 슬래시는 여기서 정규화한다
        /// (SetExpression은 정규화하지 않으므로 역슬래시가 그대로 저장되면 UI 목록·타 OS에서 어긋난다).
        /// <paramref name="wireWholeBodyTouch"/>=false는 로드 시 보충 전용 — 전신 목록은 사용자가 끈 것을 되살리지 않는다
        /// (스펙 2026-09-09 자동 파츠 그룹 §5-4). 이때도 <c>r.Touch</c>는 머리·몸 그룹 배정에 그대로 쓴다.
        /// 반환: 진단용 연결 요약 줄들.
        /// </summary>
        public static List<string> Apply(CharacterManifest m, Live2DAutoSetResult r, string model3BaseDir, bool wireWholeBodyTouch = true)
        {
            var summary = new List<string>();
            if (m == null || r == null) return summary;
            var b = CharacterPaths.NormalizeRelative(model3BaseDir);
            if (b.Length > 0 && !b.EndsWith("/", StringComparison.Ordinal)) b += "/";

            foreach (var (slot, fileName, _) in r.Expressions)
            {
                var cur = m.ExpressionFor(slot);
                if (!IsFillableSlot(cur))
                { summary.Add("표정 " + slot + ": 기존 파일 유지"); continue; }
                m.SetExpression(slot, b + fileName);
                summary.Add("표정 " + slot + (string.IsNullOrEmpty(cur) ? " ← " : " ↻ ") + fileName);
            }
            m.idleMotions = WireMotions(m.idleMotions, r.Idle, b, "대기 모션", summary);
            if (wireWholeBodyTouch) m.touchMotions = WireMotions(m.touchMotions, r.Touch, b, "터치 모션", summary);
            m.reactMotions = WireMotions(m.reactMotions, r.React, b, "반응 모션", summary);
            WireGroup(m, Vrm.VrmBoneGroups.Chest, r.SensitiveChest, b, "가슴 반응 모션", summary);
            WireGroup(m, Vrm.VrmBoneGroups.LowerBody, r.SensitiveLower, b, "아래 반응 모션", summary);
            // 부위별 배정(스펙 2026-09-09 자동 파츠 그룹 §5-3): 머리 ← Touch 중 Head 배정 + 머리 전용, 몸 ← Touch 중 Body 배정. 전신 목록(touchMotions)은 위에서 6종 그대로.
            var headClips = r.Touch.Where(x => TouchPartOf(x.fileName) == TouchPart.Head).Concat(r.HeadTouch).ToList();
            var bodyClips = r.Touch.Where(x => TouchPartOf(x.fileName) == TouchPart.Body).ToList();
            WireGroup(m, Vrm.VrmBoneGroups.Head, headClips, b, "머리 반응 모션", summary);
            WireGroup(m, Vrm.VrmBoneGroups.Body, bodyClips, b, "몸 반응 모션", summary);
            return summary;
        }

        /// <summary>
        /// 반응 모션 목록에서 파일명에 "react_"+mood가 들어간 항목을 고른다(2D 감정 전환 반응 배선, 2026-08-29).
        /// mood가 neutral/loading처럼 대응 클립이 없으면 null — 호출부가 조용히 재생을 건너뛴다.
        /// </summary>
        public static string PickReactFile(string[] reactMotions, string mood)
        {
            if (reactMotions == null || string.IsNullOrEmpty(mood)) return null;
            var needle = "react_" + mood;
            foreach (var f in reactMotions)
                if (!string.IsNullOrEmpty(f) && f.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0) return f;
            return null;
        }

        /// <summary>감정별 대기 후보 목록 — "idle_"+mood 토큰(스펙 2026-08-29 2차)의 알려진 전부.</summary>
        static readonly string[] IdleMoodTokens = { "happy", "sad", "angry", "loading" };

        /// <summary>
        /// 대기 모션 목록을 현재 감정(mood)에 맞춰 좁힌다(2D 감정별 대기 선택, 2026-08-29 2차). 파일명에
        /// "idle_"+mood가 들어간 후보가 있으면 그것만, 없으면 어떤 mood 토큰(happy/sad/angry/loading)도
        /// 들어 있지 않은 중립 후보만, 그것도 없으면 전체를 그대로 돌려준다("아무것도 재생 못 함"을 피한다).
        /// null 입력은 null — 호출부가 그대로 처리한다.
        /// </summary>
        public static string[] FilterIdleByMood(string[] files, string mood)
        {
            if (files == null) return null;
            if (!string.IsNullOrEmpty(mood))
            {
                var needle = "idle_" + mood;
                var matched = files.Where(f => !string.IsNullOrEmpty(f) && f.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
                if (matched.Length > 0) return matched;
            }
            var neutral = files.Where(f => !string.IsNullOrEmpty(f)
                && !IdleMoodTokens.Any(t => f.IndexOf("idle_" + t, StringComparison.OrdinalIgnoreCase) >= 0)).ToArray();
            return neutral.Length > 0 ? neutral : files;
        }

        /// <summary>반응 목록을 현재 mood로 좁힌다(스펙 2026-09-09 §4-2, 3D 매니페스트 반응 참여): 파일명에 "react_"+mood가 있으면 후보,
        /// 다른 mood 토큰(happy/sad/angry/loading/neutral)이 있으면 제외, 토큰이 전혀 없으면 loading을 뺀 모든 mood의 후보(루프로 잡히면 안 되니까).</summary>
        public static string[] FilterReactByMood(string[] files, string mood)
        {
            if (files == null || files.Length == 0 || string.IsNullOrEmpty(mood)) return files;
            var needle = "react_" + mood;
            return files.Where(f =>
            {
                if (string.IsNullOrEmpty(f)) return false;
                if (f.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                // 다른 감정으로 이름 붙은 파일은 이 감정 후보가 아니다. 토큰이 없는 파일은 감정 불문 후보지만
                // loading만은 예외 — 로딩 루프는 무한 재생이라 "아무 반응"이 걸리면 대기가 끝날 때까지 그게 돈다.
                bool labeled = Vrm.Motion.DefaultVrmaScan.Moods
                    .Any(t => f.IndexOf("react_" + t, StringComparison.OrdinalIgnoreCase) >= 0);
                return !labeled && mood != "loading";
            }).ToArray();
        }

        /// <summary>
        /// 2D 민감 부위 단계 픽(스펙 2026-09-09 §4-2) — 3D의 VrmMotionSet.PickSensitiveUnion과 같은 취지지만 2D만 마지막에 전체로 폴백한다
        /// (3D는 common에서 끝, 끄덕 폴백은 호출부): 요청 단계(파일명 sN_/_sN_) → 단계 없는 파일(원작자 등) → 전체. 후보가 둘 이상이면 exclude(직전 재생)를 피한다.
        /// rand는 음이 아닌 정수를 주는 함수(EmotialController.Rand) — null이면 첫 후보.
        /// </summary>
        public static string PickStagedFile(string[] files, int stage, Func<int> rand, string exclude)
        {
            if (files == null || files.Length == 0) return null;
            var staged = new List<string>(); var common = new List<string>(); var all = new List<string>();
            foreach (var f in files)
            {
                if (string.IsNullOrEmpty(f)) continue;
                all.Add(f);
                int s = Vrm.Motion.DefaultVrmaScan.StageOfName(f);
                if (s == stage) staged.Add(f); else if (s < 0) common.Add(f);
            }
            var pool = staged.Count > 0 ? staged : common.Count > 0 ? common : all;
            if (pool.Count == 0) return null;
            if (pool.Count > 1 && !string.IsNullOrEmpty(exclude))
            {
                var without = pool.Where(f => !string.Equals(f, exclude, StringComparison.Ordinal)).ToList();
                if (without.Count > 0) pool = without;
            }
            int r = rand != null ? rand() : 0;
            return pool[((r % pool.Count) + pool.Count) % pool.Count];
        }

        /// <summary>모션 목록 연결(2026-08-29 결정: "일단 만들고 고민"): 목록이 비었거나 전부 생성물이면 통째 교체(자기 갱신),
        /// 원작자 파일이 있으면 예전처럼 양보하지 않고 생성물을 뒤에 덧붙인다(중복 없이) — 양보만 하면
        /// 생성물이 어느 목록에도 안 들어가 "프로그램 모션만" 체크가 빈 풀이 됐다. 원작자 연결은 어떤 경우에도 지우지 않는다.</summary>
        static string[] WireMotions(string[] current, List<(string fileName, string json)> built, string baseDir, string label, List<string> summary)
        {
            if (built.Count == 0) return current;
            if (IsFillableList(current))
            {
                bool refresh = current != null && current.Length > 0;
                summary.Add(label + " " + (refresh ? "갱신: " : "연결: ") + string.Join(", ", built.Select(x => x.fileName)));
                return built.Select(x => baseDir + x.fileName).ToArray();
            }
            var added = built.Select(x => baseDir + x.fileName).Where(f => !current.Contains(f)).ToArray();
            summary.Add(added.Length > 0 ? label + " 추가: " + string.Join(", ", added) + " (원작자 연결 유지)"
                                         : label + ": 생성물이 이미 연결돼 있어 추가 없음");
            return added.Length > 0 ? current.Concat(added).ToArray() : current;
        }

        /// <summary>클립 목록을 자동 파츠 그룹(머리·몸·가슴·아래) motions에 연결(스펙 2026-09-09 §4-3·자동 파츠 그룹 §5-3) — 규칙은 WireMotions와 같다.
        /// 그룹이 없으면(Normalize 전 매니페스트) 요약에 남기고 넘어간다.</summary>
        static void WireGroup(CharacterManifest m, string token, List<(string fileName, string json)> built, string baseDir, string label, List<string> summary)
        {
            if (built.Count == 0) return;
            if (m.partGroups != null)
                foreach (var g in m.partGroups)
                    if (g != null && g.name == token) { g.motions = WireMotions(g.motions, built, baseDir, label, summary); return; }
            summary.Add(label + ": " + token + " 그룹이 없어 연결 못 함");
        }

        /// <summary>자동 생성이 채우는 파츠 그룹인가(머리·몸·가슴·아래) — Unapply가 이 그룹의 생성물만 푼다.</summary>
        static bool IsAutoGroup(PartGroup g) => g != null && Array.IndexOf(AutoGroupTokens, g.name) >= 0;

        /// <summary>대기/터치/반응 어느 목록에든 자동 생성물(oma_)이 있는가 = "만들기"를 누른 캐릭터(보충의 전제 조건).
        /// 변환(<c>MotionChecklistMigration</c>)이 원작자 목록에서 oma_를 빼면 이 값이 false로 뒤집히므로,
        /// 로더는 <b>변환 전</b>에 재어 두고 <c>forceOwnSet</c>으로 넘긴다(스펙 §3-2).</summary>
        public static bool HasOwnSet(CharacterManifest m)
            => m != null && (HasOwnFiles(m.idleMotions) || HasOwnFiles(m.touchMotions) || HasOwnFiles(m.reactMotions));

        /// <summary>
        /// 자동 그룹별 보충 대상(스펙 2026-09-09 자동 파츠 그룹 §5-4) — 각 값은 "그 그룹이 있고 motions에 항목이 하나도 없다"일 때만 true.
        /// 원작자 파일이 들어 있는 그룹은 사용자가 정한 체크 상태이므로 건드리지 않는다 — 체크리스트가 유일한 결정권자다
        /// (필요하면 매핑 창 프리셋 [전부]로 생성물을 추가한다). Live2D가 아니면 넷 다 false.
        /// 일부만 비어 있을 때 <see cref="Apply"/>가 전부를 연결하지 않도록, 호출자는 <see cref="PruneForTopUp"/>으로
        /// 대상이 아닌 그룹의 결과를 비우고 넘긴다.
        /// </summary>
        public static void AutoGroupTopUpTargets(CharacterManifest m, out bool chest, out bool lower, out bool head, out bool body)
        {
            chest = lower = head = body = false;
            if (m == null || m.Kind == CharacterKind.Vrm || m.partGroups == null) return;
            // 같은 이름의 그룹이 둘 이상이면 |= 로 "어느 하나라도 있으면 있다" — WireGroup이 첫 그룹에만 연결하므로
            // = 로 덮어쓰면 뒤쪽 빈 그룹 때문에 매 로드마다 보충을 되풀이하게 된다.
            var exists = new Dictionary<string, bool>(StringComparer.Ordinal);
            var hasAny = new Dictionary<string, bool>(StringComparer.Ordinal);
            foreach (var token in AutoGroupTokens) { exists[token] = false; hasAny[token] = false; }
            foreach (var g in m.partGroups)
            {
                if (g == null || g.name == null || !exists.ContainsKey(g.name)) continue;
                exists[g.name] = true;
                hasAny[g.name] |= HasAnyFile(g.motions);
            }
            bool Target(string token) => exists[token] && !hasAny[token];
            chest = Target(Vrm.VrmBoneGroups.Chest);
            lower = Target(Vrm.VrmBoneGroups.LowerBody);
            head = Target(Vrm.VrmBoneGroups.Head);
            body = Target(Vrm.VrmBoneGroups.Body);
        }

        /// <summary>
        /// 생성 결과에서 <b>보충 대상이 아닌 그룹의 몫을 지운다</b>(스펙 2026-09-09 자동 파츠 그룹 §5-4) —
        /// 대상 아닌 그룹의 파일은 만들지도(WriteAll) 연결하지도(Apply) 않는다. <b>WriteAll 앞</b>에서 호출한다.
        /// 터치 클립은 부위 배정(<see cref="TouchPartOf"/>)이 대상 그룹(머리/몸)인 것만 남긴다 — 배정이 None인 클립은
        /// 전신 목록 폴백 몫인데 보충은 전신 목록을 건드리지 않으므로 여기서 함께 빠진다.
        /// Idle/React/Expressions는 건드리지 않는다 — 호출자가 Build 플래그로 이미 껐다고 전제한다.
        /// </summary>
        public static void PruneForTopUp(Live2DAutoSetResult r, bool chest, bool lower, bool head, bool body)
        {
            if (r == null) return;
            if (!chest) r.SensitiveChest.Clear();
            if (!lower) r.SensitiveLower.Clear();
            if (!head) r.HeadTouch.Clear();
            r.Touch.RemoveAll(x =>
            {
                var p = TouchPartOf(x.fileName);
                return !((head && p == TouchPart.Head) || (body && p == TouchPart.Body));
            });
        }

        /// <summary>
        /// 보충 진단용 집계(스펙 2026-09-09 자동 파츠 그룹 §5-4): 결과 목록에서 머리/몸/가슴/아래 몫을 센다.
        /// <b><see cref="WriteAll"/> 뒤에 불러야</b> 실제 쓰인 수와 같다(WriteAll이 기록 실패 항목을 r에서 빼므로).
        /// 머리 = Touch 중 <see cref="TouchPart.Head"/> + HeadTouch, 몸 = Touch 중 <see cref="TouchPart.Body"/>,
        /// 가슴 = SensitiveChest, 아래 = SensitiveLower. 네 값의 합 = <see cref="Apply"/>가 그룹에 연결하는 클립 수.
        /// </summary>
        public static void TopUpBreakdown(Live2DAutoSetResult r, out int head, out int body, out int chest, out int lower)
        {
            head = body = chest = lower = 0;
            if (r == null) return;
            foreach (var x in r.Touch)
            {
                var p = TouchPartOf(x.fileName);
                if (p == TouchPart.Head) head++;
                else if (p == TouchPart.Body) body++;
            }
            head += r.HeadTouch.Count;
            chest = r.SensitiveChest.Count;
            lower = r.SensitiveLower.Count;
        }

        /// <summary>
        /// 로드 시 파츠 그룹 클립 보충 조건(스펙 2026-09-09 자동 파츠 그룹 §5-4): Live2D이고, <see cref="HasOwnSet"/>이고,
        /// 자동 그룹 4개(머리·몸·가슴·아래) 중 <b>항목이 하나도 없는 그룹</b>이 있다. 어느 그룹을 채울지는 <see cref="AutoGroupTopUpTargets"/>가 정한다.
        /// 삭제 버튼을 누른 뒤에는 두 번째 조건이 거짓이 되어 다시 보충하지 않는다(만들기를 눌러야 생김).
        /// </summary>
        public static bool NeedsAutoGroupTopUp(CharacterManifest m) => NeedsAutoGroupTopUp(m, false);

        /// <summary>
        /// 위와 같되 <paramref name="forceOwnSet"/>=true면 <see cref="HasOwnSet"/> 조건을 이미 만족했다고 본다 —
        /// 변환(<c>MotionChecklistMigration</c>)이 원작자 목록에서 oma_를 뺀 뒤라도 "변환 전에 자동 세트가 있었다"는
        /// 전제를 잇는다(스펙 §3-2). 로더(<c>CharacterLoader.TopUpAutoGroupClips</c>)가 쓰는 <b>유일한 게이트 정의</b>다.
        /// </summary>
        public static bool NeedsAutoGroupTopUp(CharacterManifest m, bool forceOwnSet)
        {
            if (m == null || m.Kind == CharacterKind.Vrm) return false;
            if (!forceOwnSet && !HasOwnSet(m)) return false;
            AutoGroupTopUpTargets(m, out var chest, out var lower, out var head, out var body);
            return chest || lower || head || body;
        }

        /// <summary>목록에 비지 않은 항목이 하나라도 있는가(빈 문자열은 항목이 아니다).</summary>
        static bool HasAnyFile(IEnumerable<string> relFiles) => relFiles != null && relFiles.Any(f => !string.IsNullOrEmpty(f));

        /// <summary>
        /// model3 폴더(절대경로)에 기록하고 <b>기록에 성공한 파일 수</b>를 돌려준다(0이면 호출자가
        /// "파라미터 없음"과 "기록 실패"를 구분할 수 있다 — IsEmpty만 보면 둘이 같아 보인다).
        /// 쓰기 전에 소비자 파서로 라운드트립 검증하고, 실패(검증·IO)한 항목은 <b>r에서 제거</b>해
        /// 이어지는 Apply가 없는 파일을 연결하지 않게 한다(스펙 §9 방어선). 부분 성공 허용.
        /// </summary>
        public static int WriteAll(string model3DirAbs, Live2DAutoSetResult r)
        {
            if (r == null) return 0;
            int written = 0;
            for (int i = r.Expressions.Count - 1; i >= 0; i--)
            {
                var x = r.Expressions[i];
                if (!SelfCheckExpression(x.json)) { r.Notes.Add(x.fileName + ": 자체 검증 실패 → 기록 안 함"); r.Expressions.RemoveAt(i); continue; }
                if (TryWrite(model3DirAbs, x.fileName, x.json, r.Notes)) written++;
                else r.Expressions.RemoveAt(i);
            }
            written += PruneAndWrite(r.Idle, model3DirAbs, r.Notes);
            written += PruneAndWrite(r.Touch, model3DirAbs, r.Notes);
            written += PruneAndWrite(r.React, model3DirAbs, r.Notes);
            written += PruneAndWrite(r.SensitiveChest, model3DirAbs, r.Notes);
            written += PruneAndWrite(r.SensitiveLower, model3DirAbs, r.Notes);
            written += PruneAndWrite(r.HeadTouch, model3DirAbs, r.Notes);
            return written;
        }

        /// <summary>모션 목록 하나를 자체 검증(SelfCheckMotion) 뒤 기록한다 — 검증·기록에 실패한 항목은 목록에서 제거해
        /// 이어지는 Apply가 없는 파일을 연결하지 않게 한다. 뒤에서부터 돌아 제거해도 인덱스가 어긋나지 않는다. 반환: 기록 성공 수.</summary>
        static int PruneAndWrite(List<(string fileName, string json)> list, string dir, List<string> notes)
        {
            int written = 0;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var x = list[i];
                if (!SelfCheckMotion(x.json, x.fileName)) { notes.Add(x.fileName + ": 자체 검증 실패 → 기록 안 함"); list.RemoveAt(i); continue; }
                if (TryWrite(dir, x.fileName, x.json, notes)) written++;
                else list.RemoveAt(i);
            }
            return written;
        }

        /// <summary>exp3 본문을 소비자 파서(CubismExp3Json.LoadFrom)로 되읽어 파라미터가 하나 이상인지 확인한다 — 기록 전 라운드트립 검증.</summary>
        static bool SelfCheckExpression(string json)
        {
            // JsonUtility는 깨진 JSON에 ArgumentException을 던진다 — 방어선이 여기서 무너지면
            // WriteAll이 절반만 정리한 채 예외로 빠져나가 UI가 진단 대신 예외를 뱉는다.
            try
            {
                var e = CubismExp3Json.LoadFrom(json);
                return e?.Parameters != null && e.Parameters.Length > 0;
            }
            catch (Exception) { return false; }
        }

        /// <summary>motion3 본문을 재생 파서(MotionClipData.FromMotion3Json)로 되읽어 키가 있는 파라미터 커브가 하나 이상인지 확인한다 — 기록 전 라운드트립 검증.</summary>
        static bool SelfCheckMotion(string json, string name)
        {
            var clip = MotionClipData.FromMotion3Json(json, name);
            if (clip == null) return false;
            // 커브 수만 세면 키가 하나도 없는 죽은 커브도 통과한다 — 값이 있는 파라미터 커브를 요구한다.
            for (int i = 0; i < clip.CurveCount; i++)
                if (clip.Kinds[i] == MotionCurveKind.Parameter && clip.Curves[i].length > 0) return true;
            return false;
        }

        /// <summary>파일 하나를 model3 폴더에 쓴다. oma_ 접두사가 아니거나 경로 구분자·".."가 든 이름은 거부하고,
        /// IO 예외는 notes에 남기고 false — 호출자는 그 항목만 결과에서 뺀다(부분 성공).</summary>
        static bool TryWrite(string dir, string fileName, string json, List<string> notes)
        {
            // 자기 생성물만 덮어쓴다(스펙 §7·§8) — 이 검사가 없으면 model3 폴더의 원작자 자산을
            // 덮어쓰거나 ".."가 든 이름으로 폴더 밖에 쓸 수 있다. 확인 카드를 생략하는 근거가 이 불변식이다.
            if (string.IsNullOrEmpty(fileName)
                || !fileName.StartsWith(Live2DMotionCatalog.FilePrefix, StringComparison.Ordinal)
                || fileName.IndexOf('/') >= 0 || fileName.IndexOf('\\') >= 0 || fileName.Contains(".."))
            { notes.Add((string.IsNullOrEmpty(fileName) ? "(빈 이름)" : fileName) + ": oma_ 전용 파일명이 아니라 기록하지 않음"); return false; }
            try { File.WriteAllText(Path.Combine(dir, fileName), json); return true; }
            catch (Exception e)   // 부분 성공 계약(스펙 §9) — 어떤 실패든 이 파일만 건너뛰고 진단에 남긴다
            { notes.Add(fileName + ": 쓰기 실패(" + e.GetType().Name + ") → 건너뜀"); return false; }
        }

        // 민감 부위 자동 제안 어휘 — 드로어블 이름 부분 문자열(대소문자 무시). 모델별 명명이 제각각이라
        // 오탐이 적은 단어만 보수적으로 잡는다(치마·바지류는 영역이 넓어 제외).
        static readonly string[] ChestNameHints = { "bust", "breast", "chest", "mune", "oppai", "胸" };
        static readonly string[] LowerNameHints = { "crotch", "groin", "pelvis", "股" };

        /// <summary>드로어블 이름 목록에서 민감 부위(가슴/아래) 후보를 이름 휴리스틱으로 골라낸다
        /// (2026-08-29 사용자 요청 "자동으로 할 수 있는 건 자동으로"). 로더가 로드 시 빈 Chest/LowerBody
        /// 그룹에 메모리로만 채운다 — 디스크 기록 없음(로드마다 결정적으로 재제안), 사용자가 매핑 창에서
        /// 수정하면 그때 함께 저장된다. 이름이 비표준인 모델은 후보 0개 = 기존처럼 수동 매핑.</summary>
        public static (string[] chest, string[] lower) SuggestSensitiveDrawables(IEnumerable<string> drawableIds)
        {
            var chest = new List<string>(); var lower = new List<string>();
            if (drawableIds != null)
                foreach (var id in drawableIds)
                {
                    if (string.IsNullOrEmpty(id)) continue;
                    var k = id.ToLowerInvariant();
                    if (ChestNameHints.Any(h => k.Contains(h))) chest.Add(id);
                    else if (LowerNameHints.Any(h => k.Contains(h))) lower.Add(id);
                }
            return (chest.ToArray(), lower.ToArray());
        }
    }
}
