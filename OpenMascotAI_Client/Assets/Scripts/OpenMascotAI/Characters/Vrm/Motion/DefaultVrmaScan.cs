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
        public static readonly string[] Moods = { "neutral", "happy", "sad", "angry", "loading" };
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

        /// <summary>파일명 단계 접두사(s0_/s1_/s2_) 파싱. 없거나 정의 밖(0..2 아님)이면 -1 = 전 단계 공용.
        /// 폴더 어휘와 같은 파일에 두는 이유는 MoodBucketOf와 동일 — 한쪽만 고쳐 어긋나지 않게.</summary>
        public static int StageOfName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName) || fileName.Length < 3) return -1;
            if ((fileName[0] != 's' && fileName[0] != 'S') || fileName[2] != '_') return -1;
            int d = fileName[1] - '0';
            return d >= 0 && d <= 2 ? d : -1;
        }

        public readonly struct Found
        {
            public readonly string Bucket;
            public readonly string Path;
            public Found(string bucket, string path) { Bucket = bucket; Path = path; }
        }

        /// <summary>dir 아래를 훑는다. buckets에 없는 하위 폴더는 무시하고 diagnostics에 남긴다.</summary>
        public static List<Found> Scan(string dir, string[] buckets, string fallbackBucket, List<string> diagnostics)
        {
            var result = new List<Found>();
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return result;

            foreach (var f in Directory.GetFiles(dir, "*.vrma"))
                result.Add(new Found(fallbackBucket, f));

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
                    result.Add(new Found(bucket, f));
            }
            return result;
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
