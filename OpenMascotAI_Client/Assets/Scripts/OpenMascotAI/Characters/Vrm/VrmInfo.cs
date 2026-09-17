// ──────────────────────────────────────────────────────────────────────────────
// Characters/Vrm/VrmInfo.cs
// .vrm 파일의 GLB JSON 청크만 파싱해 메타·본 수·스프링본 수·표정 키를 뽑는 경량 리더(Unity 로드 없음, 순수 — EditMode 테스트 대상).
// CharacterLibrary(가져오기 검증·자동 매핑 CharacterAutoMapper.BuildVrm)와 CharacterMappingController.AutoGenerate가 부른다.
// EN: Lightweight .vrm reader that parses only the GLB JSON chunk for meta, bone/spring counts and expression keys
//     (normalized to VRM 1.0 names). Used by CharacterLibrary import/auto-mapping and the mapping window; no Unity load.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UniJSON;

namespace OpenMascotAI.Characters.Vrm
{
    /// <summary>
    /// .vrm(GLB)의 헤더+JSON 청크만 읽어 자동 매핑·진단에 필요한 최소 정보를 뽑는다(스펙 2026-08-17 §3.2).
    /// 45MB 파일도 JSON 청크(수백 KB)만 읽는다. 표정 키는 VRM 1.0 이름으로 정규화(0.x 마이그레이션 규칙과 동일).
    /// </summary>
    public sealed class VrmInfo
    {
        /// <summary>VRM 0.x(extensions.VRM)인가. false = VRM 1.0(VRMC_vrm).</summary>
        public bool IsVrm0;
        /// <summary>메타 제목(0.x title / 1.0 name). 없으면 "".</summary>
        public string Title = "";
        /// <summary>메타 작성자(0.x author / 1.0 authors[0]). 없으면 "".</summary>
        public string Author = "";
        /// <summary>Humanoid 본 수(진단 표시용).</summary>
        public int HumanBoneCount;
        /// <summary>스프링본 그룹 수(0.x boneGroups / 1.0 springs).</summary>
        public int SpringBoneGroupCount;
        /// <summary>1.0 프리셋 이름(happy, aa, blinkLeft…) 또는 커스텀 이름. 중복 제거, 등장 순서.</summary>
        public readonly List<string> ExpressionKeys = new List<string>();

        /// <summary>표정 키가 있는가(대소문자 구분).</summary>
        public bool HasExpression(string key)
        {
            foreach (var k in ExpressionKeys) if (string.Equals(k, key, StringComparison.Ordinal)) return true;
            return false;
        }

        // 0.x presetName → 1.0 이름(UniVRM MigrationVrmExpression.ToPreset과 동일 표)
        static readonly Dictionary<string, string> Vrm0PresetTo10 = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "neutral", "neutral" }, { "a", "aa" }, { "i", "ih" }, { "u", "ou" }, { "e", "ee" }, { "o", "oh" },
            { "blink", "blink" }, { "blink_l", "blinkLeft" }, { "blink_r", "blinkRight" },
            { "joy", "happy" }, { "angry", "angry" }, { "sorrow", "sad" }, { "fun", "relaxed" }, { "surprised", "surprised" },
            { "lookup", "lookUp" }, { "lookdown", "lookDown" }, { "lookleft", "lookLeft" }, { "lookright", "lookRight" },
        };

        const uint ChunkTypeJson = 0x4E4F534Au;   // "JSON"

        /// <summary>파일에서 읽는다. GLB가 아니거나 VRM 확장이 없거나 어떤 예외든 나면 null(예외 없음).</summary>
        public static VrmInfo FromFile(string path)
        {
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var br = new BinaryReader(fs);
                if (fs.Length < 20) return null;
                var header = br.ReadBytes(12);
                if (!IsGlbHeader(header)) return null;
                uint chunkLen = br.ReadUInt32();
                uint chunkType = br.ReadUInt32();
                if (chunkType != ChunkTypeJson || chunkLen > fs.Length - 20) return null;
                var json = br.ReadBytes((int)chunkLen);
                return FromJsonText(Encoding.UTF8.GetString(json));
            }
            catch { return null; }
        }

        /// <summary>메모리의 GLB 바이트에서 읽는다(테스트·미리보기용). 형식이 아니면 null.</summary>
        public static VrmInfo FromBytes(byte[] glb)
        {
            if (glb == null || glb.Length < 20) return null;
            if (!IsGlbHeader(glb)) return null;
            uint chunkLen = BitConverter.ToUInt32(glb, 12);
            uint chunkType = BitConverter.ToUInt32(glb, 16);
            if (chunkType != ChunkTypeJson || chunkLen > glb.Length - 20) return null;
            return FromJsonText(Encoding.UTF8.GetString(glb, 20, (int)chunkLen));
        }

        /// <summary>GLB 매직 "glTF"로 시작하는가(버전·길이는 보지 않는다).</summary>
        static bool IsGlbHeader(byte[] b) => b.Length >= 12 && b[0] == (byte)'g' && b[1] == (byte)'l' && b[2] == (byte)'T' && b[3] == (byte)'F';

        /// <summary>glTF JSON 본문에서 읽는다. extensions.VRMC_vrm(1.0) 우선, 없으면 extensions.VRM(0.x). 둘 다 없거나 손상이면 null.</summary>
        public static VrmInfo FromJsonText(string json)
        {
            // UniJSON은 맵이 아닌 노드에 TryGet/ObjectItems를 호출하면 예외를 던진다 — 손상 JSON은 모두 null로 수렴.
            try
            {
                var root = JsonParser.Parse(json);
                if (!root.IsMap() || !root.TryGet("extensions", out var ext) || !ext.IsMap()) return null;
                if (ext.TryGet("VRMC_vrm", out var vrm1) && vrm1.IsMap()) return ReadVrm1(vrm1, ext);
                if (ext.TryGet("VRM", out var vrm0) && vrm0.IsMap()) return ReadVrm0(vrm0);
                return null;
            }
            catch { return null; }
        }

        /// <summary>VRM 0.x 확장 읽기. blendShapeGroups의 presetName을 1.0 키로 옮기고, 프리셋이 아니면 name을 커스텀 키로 둔다.</summary>
        static VrmInfo ReadVrm0(JsonNode vrm)
        {
            var info = new VrmInfo { IsVrm0 = true };
            if (TryGetMap(vrm, "meta", out var meta))
            {
                info.Title = Str(meta, "title");
                info.Author = Str(meta, "author");
            }
            if (TryGetMap(vrm, "humanoid", out var hum) && hum.TryGet("humanBones", out var bones) && bones.IsArray())
                info.HumanBoneCount = Count(bones);
            if (TryGetMap(vrm, "blendShapeMaster", out var bsm) && bsm.TryGet("blendShapeGroups", out var groups) && groups.IsArray())
            {
                foreach (var g in groups.ArrayItems())
                {
                    if (!g.IsMap()) continue;
                    var name = Str(g, "name");
                    var preset = Str(g, "presetName").ToLowerInvariant();
                    if (preset == "unknown" || preset.Length == 0) preset = name.ToLowerInvariant();   // 0.x 특수 규칙: unknown이면 name을 프리셋으로 재해석
                    var key = Vrm0PresetTo10.TryGetValue(preset, out var mapped) ? mapped : name;      // 프리셋 아님 → 커스텀(원래 이름)
                    if (!string.IsNullOrEmpty(key) && !info.HasExpression(key)) info.ExpressionKeys.Add(key);
                }
            }
            if (TryGetMap(vrm, "secondaryAnimation", out var sa) && sa.TryGet("boneGroups", out var bg) && bg.IsArray())
                info.SpringBoneGroupCount = Count(bg);
            return info;
        }

        /// <summary>VRM 1.0 확장 읽기. 표정은 expressions.preset·custom의 키 이름 그대로, 스프링본은 형제 확장 VRMC_springBone에서.</summary>
        static VrmInfo ReadVrm1(JsonNode vrm, JsonNode ext)
        {
            var info = new VrmInfo { IsVrm0 = false };
            if (TryGetMap(vrm, "meta", out var meta))
            {
                info.Title = Str(meta, "name");
                if (meta.TryGet("authors", out var authors) && authors.IsArray())
                    foreach (var a in authors.ArrayItems()) { if (a.IsString()) info.Author = a.GetString() ?? ""; break; }
            }
            if (TryGetMap(vrm, "humanoid", out var hum) && hum.TryGet("humanBones", out var bones) && bones.IsMap())
                info.HumanBoneCount = Count(bones);
            if (TryGetMap(vrm, "expressions", out var ex))
            {
                if (ex.TryGet("preset", out var preset) && preset.IsMap())
                    foreach (var kv in preset.ObjectItems()) { var k = kv.Key.GetString(); if (!info.HasExpression(k)) info.ExpressionKeys.Add(k); }
                if (ex.TryGet("custom", out var custom) && custom.IsMap())
                    foreach (var kv in custom.ObjectItems()) { var k = kv.Key.GetString(); if (!info.HasExpression(k)) info.ExpressionKeys.Add(k); }
            }
            if (TryGetMap(ext, "VRMC_springBone", out var sb) && sb.TryGet("springs", out var springs) && springs.IsArray())
                info.SpringBoneGroupCount = Count(springs);
            return info;
        }

        /// <summary>n[key]가 맵이면 꺼낸다. 없거나 맵이 아니면 false.</summary>
        static bool TryGetMap(JsonNode n, string key, out JsonNode found)
        {
            if (n.TryGet(key, out found) && found.IsMap()) return true;
            found = default;
            return false;
        }

        /// <summary>n[key]가 문자열이면 그 값, 아니면 "".</summary>
        static string Str(JsonNode n, string key) => n.TryGet(key, out var v) && v.IsString() ? v.GetString() ?? "" : "";

        /// <summary>배열 원소 수 또는 맵 항목 수. 그 외 0.</summary>
        static int Count(JsonNode n)
        {
            int c = 0;
            if (n.IsArray()) foreach (var _ in n.ArrayItems()) c++;
            else if (n.IsMap()) foreach (var _ in n.ObjectItems()) c++;
            return c;
        }
    }
}
