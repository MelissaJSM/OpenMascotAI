// ──────────────────────────────────────────────────────────────────────────────
// Characters/Vrm/Motion/DefaultVrmaScan.cs
// 앱 동봉 기본 VRMA 세트(DefaultVrma/idle|touch|react/<버킷>/*.vrma) 폴더 스캔과 폴더 어휘(Moods/Parts)·내장 키·단계 토큰 파싱.
// 파일을 열지 않는 순수 경로 계산이라 EditMode 테스트 대상. VrmMotionSet.LoadBucketsRoutine(로드)·VrmCharacterLoader(체크리스트 변환 ScanKeys)·
// EmotialController(MoodBucketOf)가 부른다.
// EN: Scans the bundled default VRMA set (idle/touch/react buckets) into (bucket, path, key) entries without opening files,
//     and owns the bucket vocabulary, built-in key format and stage-token parsing shared with the 2D auto-set.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;

namespace OpenMascotAI.Characters.Vrm.Motion
{
    /// <summary>
    /// 앱 동봉 기본 세트 폴더를 훑어 (버킷, 파일 경로) 목록을 만든다(스펙 §2.1).
    /// 파일을 열지 않으므로 VrmaClip 로드와 분리해 테스트할 수 있다.
    /// 하위 폴더 밖 직속 .vrma는 폴백 버킷으로 취급 — 기존 파일과 사용자가 직접 넣은 파일이 그대로 동작한다.
    /// </summary>
    public static class DefaultVrmaScan
    {
        /// <summary>idle/react 하위 폴더 어휘(감정 버킷). MoodBucketOf의 반환값과 같은 집합.</summary>
        public static readonly string[] Moods = { "neutral", "happy", "sad", "angry", "loading" };
        /// <summary>touch 하위 폴더 어휘(부위 버킷). VrmBoneGroups.Touch* 상수와 같은 어휘.</summary>
        public static readonly string[] Parts = { "head", "body", "arm", "leg", "general", "chest", "lower" };

        /// <summary>
        /// 감정 슬롯(EmotionSlots) → 기본 세트 감정 폴더명. 슬롯 없음(Idle/Neutral)·알 수 없는 값은 neutral.
        /// 부위 쪽 VrmBoneGroups.TouchFolderOf와 짝을 이루는 매핑 — 폴더 어휘(Moods)를 정의한 파일에 같이 둬야
        /// 한쪽만 고쳐 조용히 어긋나는 일이 없고, 테스트 어셈블리에서도 검증할 수 있다(EmotialController는 Assembly-CSharp이라 테스트가 참조할 수 없다).
        /// </summary>
        public static string MoodBucketOf(string slot)
        {
            if (slot == EmotionSlots.Happy) return "happy";
            if (slot == EmotionSlots.Sad) return "sad";
            if (slot == EmotionSlots.Angry) return "angry";
            if (slot == EmotionSlots.Loading) return "loading";
            return "neutral";
        }

        /// <summary>
        /// 파일명에서 단계(0..2)를 읽는다. 3D 규약 = basename이 "sN_"로 시작. 2D 자동 생성물 규약(스펙 2026-09-09 §4-2) =
        /// basename 어딘가에 "_sN_" 토큰(예: oma_touch_chest_s1_shrink_shake). 어느 쪽도 아니면 −1(단계 없음 = 공용).
        /// 경로가 섞여 와도 basename만 본다.
        /// </summary>
        public static int StageOfName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return -1;
            int slash = System.Math.Max(fileName.LastIndexOf('/'), fileName.LastIndexOf('\\'));
            var name = slash >= 0 ? fileName.Substring(slash + 1) : fileName;
            if (name.Length >= 3 && (name[0] == 's' || name[0] == 'S') && name[2] == '_')
            {
                int d = name[1] - '0';
                if (d >= 0 && d <= 2) return d;
            }
            for (int i = 0; i + 3 < name.Length; i++)
            {
                if (name[i] != '_' || (name[i + 1] != 's' && name[i + 1] != 'S') || name[i + 3] != '_') continue;
                int d = name[i + 2] - '0';
                if (d >= 0 && d <= 2) return d;
            }
            return -1;
        }

        /// <summary>스캔 결과 1건 — 어느 버킷의 어떤 파일인가.</summary>
        public readonly struct Found
        {
            /// <summary>정규화된 버킷 이름(소문자). 직속 파일은 fallbackBucket.</summary>
            public readonly string Bucket;
            /// <summary>.vrma 절대 경로(디스크 표기 그대로).</summary>
            public readonly string Path;
            /// <summary>
            /// 내장 키(스펙 2026-09-09 모션 체크리스트 §3): DefaultVrma 폴더 기준 상대 경로('/' 구분).
            /// 하위 폴더 구간은 정규화된 버킷 이름(소문자) — 디스크 표기가 아니다. keyRoot 없이 스캔하면 "".
            /// </summary>
            public readonly string Key;
            /// <summary>세 값을 그대로 담는 생성자.</summary>
            public Found(string bucket, string path, string key) { Bucket = bucket; Path = path; Key = key; }
        }

        /// <summary>dir 아래를 훑는다. buckets에 없는 하위 폴더는 무시하고 diagnostics에 남긴다.
        /// dir이 없으면 빈 목록. keyRoot(DefaultVrma 루트)를 주면 각 항목에 내장 키를 채우고, 없으면 Key는 "".
        /// Directory 예외는 잡지 않는다 — 호출자(VrmMotionSet.LoadBucketsRoutine)가 비치명적으로 처리한다.</summary>
        public static List<Found> Scan(string dir, string[] buckets, string fallbackBucket, List<string> diagnostics, string keyRoot = null)
        {
            var result = new List<Found>();
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return result;
            // 빈 keyRoot는 "키 없음"으로 — Path.GetFullPath("")는 예외다.
            bool keyed = !string.IsNullOrEmpty(keyRoot);
            // 계열 구간(idle/touch/react). 하위 폴더 키의 앞머리 — dir이 keyRoot 밖이면 "".
            var family = keyed ? KeyOf(keyRoot, dir) : "";

            foreach (var f in Directory.GetFiles(dir, "*.vrma"))
            {
                var key = keyed ? KeyOf(keyRoot, f) : "";
                if (keyed && key.Length == 0) diagnostics?.Add("내장 키 계산 실패(루트 밖): " + f);
                result.Add(new Found(fallbackBucket, f, key));
            }

            foreach (var sub in Directory.GetDirectories(dir))
            {
                var name = Path.GetFileName(sub);
                var bucket = Normalize(name, buckets);
                if (bucket == null)
                {
                    diagnostics?.Add("알 수 없는 기본 모션 폴더 무시: " + name);
                    continue;
                }
                foreach (var f in Directory.GetFiles(sub, "*.vrma"))
                {
                    // 폴더 표기(Chest)가 아니라 정규화된 버킷(chest)으로 조립한다 — 키 비교는 ordinal이라
                    // 디스크 대소문자가 그대로 새면 매니페스트 builtinDisabled와 조용히 어긋난다.
                    var key = keyed && family.Length > 0 ? family + "/" + bucket + "/" + Path.GetFileName(f) : "";
                    if (keyed && key.Length == 0) diagnostics?.Add("내장 키 계산 실패(루트 밖): " + f);
                    result.Add(new Found(bucket, f, key));
                }
            }
            return result;
        }

        /// <summary>
        /// 내장 키(스펙 2026-09-09 모션 체크리스트 §3): DefaultVrma 폴더 기준 상대 경로, '/' 구분.
        /// 루트 밖 경로는 ""(키 없음) — 파일명만 남기면 다른 폴더의 동명 파일과 같은 키가 되어 조용히 섞인다.
        /// </summary>
        public static string KeyOf(string defaultVrmaRoot, string absPath)
        {
            var root = Path.GetFullPath(defaultVrmaRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var full = Path.GetFullPath(absPath);
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return "";
            return CharacterPaths.NormalizeRelative(full.Substring(root.Length));
        }

        /// <summary>내장 세트 키 전체(idle·touch·react) — 클립을 열지 않는다(변환·프리셋·UI 후보용). 키가 빈 항목(루트 밖)은 뺀다.</summary>
        public static List<string> ScanKeys(string packRoot, List<string> diagnostics)
        {
            var root = CharacterPaths.DefaultVrmaRoot(packRoot);
            var keys = new List<string>();
            foreach (var f in Scan(CharacterPaths.DefaultVrmaIdleDir(packRoot), Moods, "neutral", diagnostics, root)) if (f.Key.Length > 0) keys.Add(f.Key);
            foreach (var f in Scan(CharacterPaths.DefaultVrmaTouchDir(packRoot), Parts, "general", diagnostics, root)) if (f.Key.Length > 0) keys.Add(f.Key);
            foreach (var f in Scan(CharacterPaths.DefaultVrmaReactDir(packRoot), Moods, "neutral", diagnostics, root)) if (f.Key.Length > 0) keys.Add(f.Key);
            return keys;
        }

        /// <summary>대소문자 무시 매칭 후 목록에 정의된 표기(소문자)로 정규화. 없으면 null.</summary>
        static string Normalize(string name, string[] buckets)
        {
            foreach (var b in buckets)
                if (string.Equals(b, name, StringComparison.OrdinalIgnoreCase)) return b;
            return null;
        }
    }
}
