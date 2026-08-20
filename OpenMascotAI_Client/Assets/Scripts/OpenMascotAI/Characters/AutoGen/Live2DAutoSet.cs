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

        /// <summary>
        /// 생성 결과를 매니페스트의 "빈 곳"에만 연결한다(스펙 §2 — 원작자 자산 우선).
        /// model3BaseDir는 캐릭터 루트 기준 model3 폴더("" 또는 "sub/") — CharacterAutoMapper.Build의 Rebase와 같은 규약.
        /// 반환: 진단용 연결 요약 줄들.
        /// </summary>
        public static List<string> Apply(CharacterManifest m, Live2DAutoSetResult r, string model3BaseDir)
        {
            var summary = new List<string>();
            foreach (var (slot, fileName, _) in r.Expressions)
                if (string.IsNullOrEmpty(m.ExpressionFor(slot)))
                {
                    m.SetExpression(slot, model3BaseDir + fileName);
                    summary.Add("표정 " + slot + " ← " + fileName);
                }
            if (m.idleMotions.Length == 0 && r.Idle.Count > 0)
            {
                m.idleMotions = r.Idle.Select(x => model3BaseDir + x.fileName).ToArray();
                summary.Add("대기 모션 " + r.Idle.Count + "개 연결");
            }
            if (m.touchMotions.Length == 0 && r.Touch.Count > 0)
            {
                m.touchMotions = r.Touch.Select(x => model3BaseDir + x.fileName).ToArray();
                summary.Add("터치 모션 " + r.Touch.Count + "개 연결");
            }
            return summary;
        }

        /// <summary>
        /// model3 폴더(절대경로)에 기록. 쓰기 전에 소비자 파서로 라운드트립 검증하고,
        /// 실패(검증·IO)한 항목은 결과에서 제거해 매핑에 연결되지 않게 한다(스펙 §9 방어선). 부분 성공 허용.
        /// </summary>
        public static void WriteAll(string model3DirAbs, Live2DAutoSetResult r)
        {
            for (int i = r.Expressions.Count - 1; i >= 0; i--)
            {
                var x = r.Expressions[i];
                if (!SelfCheckExpression(x.json)) { r.Notes.Add(x.fileName + ": 자체 검증 실패 → 기록 안 함"); r.Expressions.RemoveAt(i); continue; }
                if (!TryWrite(model3DirAbs, x.fileName, x.json, r.Notes)) r.Expressions.RemoveAt(i);
            }
            PruneAndWrite(r.Idle, model3DirAbs, r.Notes);
            PruneAndWrite(r.Touch, model3DirAbs, r.Notes);
        }

        static void PruneAndWrite(List<(string fileName, string json)> list, string dir, List<string> notes)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var x = list[i];
                if (!SelfCheckMotion(x.json, x.fileName)) { notes.Add(x.fileName + ": 자체 검증 실패 → 기록 안 함"); list.RemoveAt(i); continue; }
                if (!TryWrite(dir, x.fileName, x.json, notes)) list.RemoveAt(i);
            }
        }

        static bool SelfCheckExpression(string json)
        {
            var e = CubismExp3Json.LoadFrom(json);
            return e?.Parameters != null && e.Parameters.Length > 0;
        }

        static bool SelfCheckMotion(string json, string name)
        {
            var clip = MotionClipData.FromMotion3Json(json, name);
            return clip != null && clip.CurveCount > 0;
        }

        static bool TryWrite(string dir, string fileName, string json, List<string> notes)
        {
            try { File.WriteAllText(Path.Combine(dir, fileName), json); return true; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            { notes.Add(fileName + ": 쓰기 실패(" + e.GetType().Name + ") → 건너뜀"); return false; }
        }
    }
}
