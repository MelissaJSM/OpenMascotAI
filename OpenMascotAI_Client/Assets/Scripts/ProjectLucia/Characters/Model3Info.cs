using System;
using System.Collections.Generic;
using System.IO;
using Live2D.Cubism.Framework.Json;

namespace ProjectLucia.Characters
{
    /// <summary>model3.json에서 매핑·배선에 필요한 항목만 뽑은 요약(순수 데이터).</summary>
    public sealed class Model3Info
    {
        public sealed class Expression { public string Name = ""; public string File = ""; }
        public sealed class MotionGroup { public string Name = ""; public List<string> Files = new List<string>(); }
        public sealed class HitArea { public string Name = ""; public string Id = ""; }

        public string Moc = "";
        public string[] Textures = new string[0];
        public string Physics = "";
        public string DisplayInfo = "";
        public List<Expression> Expressions = new List<Expression>();
        public List<MotionGroup> MotionGroups = new List<MotionGroup>();
        public List<HitArea> HitAreas = new List<HitArea>();
        public string[] LipSyncIds = new string[0];
        public string[] EyeBlinkIds = new string[0];
    }

    /// <summary>SDK CubismModel3Json 파서를 그대로 써서(모션 그룹 사전 포함) Model3Info를 만든다.</summary>
    public static class Model3Reader
    {
        public static Model3Info FromFile(string model3Path)
        {
            if (!File.Exists(model3Path)) return null;
            string json;
            try { json = File.ReadAllText(model3Path); }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            return FromJson(json);
        }

        public static Model3Info FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            CubismModel3Json m;
            try
            {
                // LoadAtPath는 로더에 문자열을 요청한다 — 경로와 무관하게 json 본문을 돌려주면 메모리 파싱이 된다.
                m = CubismModel3Json.LoadAtPath("memory.model3.json",
                    (type, path) => type == typeof(string) ? json : null);
            }
            catch (Exception) { return null; }
            if (m == null) return null;
            // JsonUtility는 비정형 텍스트에서 예외 대신 빈 객체를 줄 수 있다 — Moc·Textures 둘 다 없으면 무효.
            if (string.IsNullOrEmpty(m.FileReferences.Moc) && (m.FileReferences.Textures == null || m.FileReferences.Textures.Length == 0))
                return null;

            var info = new Model3Info
            {
                Moc = m.FileReferences.Moc ?? "",
                Textures = m.FileReferences.Textures ?? new string[0],
                Physics = m.FileReferences.Physics ?? "",
                DisplayInfo = m.FileReferences.DisplayInfo ?? "",
            };
            if (m.FileReferences.Expressions != null)
                foreach (var e in m.FileReferences.Expressions)
                    if (!string.IsNullOrEmpty(e.File))
                        info.Expressions.Add(new Model3Info.Expression { Name = e.Name ?? "", File = CharacterPaths.NormalizeRelative(e.File) });
            var groups = m.FileReferences.Motions.GroupNames;
            var motions = m.FileReferences.Motions.Motions;
            if (groups != null && motions != null)
                for (int g = 0; g < groups.Length && g < motions.Length; g++)
                {
                    var mg = new Model3Info.MotionGroup { Name = groups[g] ?? "" };
                    if (motions[g] != null)
                        foreach (var mo in motions[g])
                            if (!string.IsNullOrEmpty(mo.File)) mg.Files.Add(CharacterPaths.NormalizeRelative(mo.File));
                    info.MotionGroups.Add(mg);
                }
            if (m.HitAreas != null)
                foreach (var h in m.HitAreas)
                    if (!string.IsNullOrEmpty(h.Id)) info.HitAreas.Add(new Model3Info.HitArea { Name = string.IsNullOrEmpty(h.Name) ? h.Id : h.Name, Id = h.Id });
            if (m.Groups != null)
                foreach (var grp in m.Groups)
                {
                    if (grp.Target != "Parameter" || grp.Ids == null) continue;
                    if (grp.Name == "LipSync") info.LipSyncIds = grp.Ids;
                    else if (grp.Name == "EyeBlink") info.EyeBlinkIds = grp.Ids;
                }
            return info;
        }
    }
}
