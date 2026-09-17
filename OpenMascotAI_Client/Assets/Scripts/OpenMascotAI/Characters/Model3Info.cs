// ──────────────────────────────────────────────────────────────────────────────
// Characters/Model3Info.cs
// model3.json 요약(Model3Info: moc·텍스처·표정·모션 그룹·HitArea·LipSync/EyeBlink 그룹)과 그 파서(Model3Reader, SDK CubismModel3Json 재사용).
// CharacterLibrary(가져오기 검증·자동 매핑)와 CharacterLoader(로드·배선·역할 맵)가 부른다. 순수 데이터라 EditMode 테스트 대상.
// EN: Model3Info — the subset of model3.json the mapper and loader need (moc, textures, expressions, motion groups,
//     hit areas, LipSync/EyeBlink groups) — and Model3Reader, which parses it through the SDK's CubismModel3Json.
//     Used by CharacterLibrary (import validation, auto-map) and CharacterLoader.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using Live2D.Cubism.Framework.Json;

namespace OpenMascotAI.Characters
{
    /// <summary>model3.json에서 매핑·배선에 필요한 항목만 뽑은 요약(순수 데이터).</summary>
    public sealed class Model3Info
    {
        /// <summary>model3 FileReferences.Expressions 항목 — 표정 이름과 .exp3.json 경로(model3 파일 기준).</summary>
        public sealed class Expression { public string Name = ""; public string File = ""; }
        /// <summary>model3 모션 그룹(Idle·Tap@Head 등)과 그 .motion3.json 경로들(model3 파일 기준).</summary>
        public sealed class MotionGroup { public string Name = ""; public List<string> Files = new List<string>(); }
        /// <summary>model3 HitAreas 항목 — 표시 이름(없으면 Id)과 드로어블 Id(파츠 그룹 접두사가 된다).</summary>
        public sealed class HitArea { public string Name = ""; public string Id = ""; }

        /// <summary>.moc3 경로(model3 파일 기준). 비어 있으면 무효 모델.</summary>
        public string Moc = "";
        /// <summary>텍스처 PNG 경로 목록(model3 파일 기준, 인덱스 순).</summary>
        public string[] Textures = new string[0];
        /// <summary>physics3.json 경로(없으면 빈 값). 현재 배선은 쓰지 않는다.</summary>
        public string Physics = "";
        /// <summary>cdi3.json 경로 — 파라미터 표시 이름 힌트(역할 맵)에 쓴다.</summary>
        public string DisplayInfo = "";
        /// <summary>선언된 표정 목록.</summary>
        public List<Expression> Expressions = new List<Expression>();
        /// <summary>선언된 모션 그룹 목록(순서 유지).</summary>
        public List<MotionGroup> MotionGroups = new List<MotionGroup>();
        /// <summary>히트 영역 목록 — 자동 매핑이 파츠 그룹으로 만든다.</summary>
        public List<HitArea> HitAreas = new List<HitArea>();
        /// <summary>Groups 중 "LipSync" 파라미터 그룹의 id들(없으면 빈 배열 → 기본 ParamMouthOpenY).</summary>
        public string[] LipSyncIds = new string[0];
        /// <summary>Groups 중 "EyeBlink" 파라미터 그룹의 id들(없으면 빈 배열 → SDK 기본 쌍).</summary>
        public string[] EyeBlinkIds = new string[0];
    }

    /// <summary>SDK CubismModel3Json 파서를 그대로 써서(모션 그룹 사전 포함) Model3Info를 만든다.</summary>
    public static class Model3Reader
    {
        /// <summary>파일을 읽어 FromJson. 없거나 읽기 실패(IO·권한)면 null — 예외를 밖으로 내지 않는다.</summary>
        public static Model3Info FromFile(string model3Path)
        {
            if (!File.Exists(model3Path)) return null;
            string json;
            try { json = File.ReadAllText(model3Path); }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            return FromJson(json);
        }

        /// <summary>json 본문을 SDK 파서로 메모리 파싱해 요약을 만든다. 파싱 실패·Moc와 Textures가 둘 다 없는 빈 객체는 null. 경로는 NormalizeRelative로 표기 정규화.</summary>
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
