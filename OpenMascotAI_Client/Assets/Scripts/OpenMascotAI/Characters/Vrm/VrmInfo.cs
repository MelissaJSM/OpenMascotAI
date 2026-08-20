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
        public bool IsVrm0;
        public string Title = "";
        public string Author = "";
        public int HumanBoneCount;
        public int SpringBoneGroupCount;
        /// <summary>1.0 프리셋 이름(happy, aa, blinkLeft…) 또는 커스텀 이름. 중복 제거, 등장 순서.</summary>
        public readonly List<string> ExpressionKeys = new List<string>();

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

        public static VrmInfo FromBytes(byte[] glb)
        {
            if (glb == null || glb.Length < 20) return null;
            if (!IsGlbHeader(glb)) return null;
            uint chunkLen = BitConverter.ToUInt32(glb, 12);
            uint chunkType = BitConverter.ToUInt32(glb, 16);
            if (chunkType != ChunkTypeJson || chunkLen > glb.Length - 20) return null;
            return FromJsonText(Encoding.UTF8.GetString(glb, 20, (int)chunkLen));
        }

        static bool IsGlbHeader(byte[] b) => b.Length >= 12 && b[0] == (byte)'g' && b[1] == (byte)'l' && b[2] == (byte)'T' && b[3] == (byte)'F';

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

        static bool TryGetMap(JsonNode n, string key, out JsonNode found)
        {
            if (n.TryGet(key, out found) && found.IsMap()) return true;
            found = default;
            return false;
        }

        static string Str(JsonNode n, string key) => n.TryGet(key, out var v) && v.IsString() ? v.GetString() ?? "" : "";

        static int Count(JsonNode n)
        {
            int c = 0;
            if (n.IsArray()) foreach (var _ in n.ArrayItems()) c++;
            else if (n.IsMap()) foreach (var _ in n.ObjectItems()) c++;
            return c;
        }
    }
}
