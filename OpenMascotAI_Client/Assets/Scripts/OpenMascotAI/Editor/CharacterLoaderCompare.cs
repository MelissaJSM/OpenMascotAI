using System.IO;
using System.Linq;
using Live2D.Cubism.Core;
using OpenMascotAI.Characters;
using OpenMascotAI.Characters.Motion;
using OpenMascotAI.GUI;
using OpenMascotAI.Live2D;
using UnityEditor;
using UnityEngine;

namespace OpenMascotAI.EditorTools
{
    /// <summary>2단계 검증 도구 — 플레이 모드에서만. 로더 멜리사3를 씬 멜리사3의 오른쪽에 세우고 수치를 로그.</summary>
    public static class CharacterLoaderCompare
    {
        static LoadedCharacter s_loaded;

        [MenuItem("Tools/OpenMascotAI/Character Loader Compare/Spawn Runtime Lucia (Play Mode)")]
        public static void Spawn()
        {
            if (!Application.isPlaying) { Debug.LogWarning("플레이 모드에서 실행하세요."); return; }
            var gm = GameManager.Instance;
            var sceneModel = gm != null ? gm.Live2DGameObject : null;
            var parent = sceneModel != null ? sceneModel.transform.parent : null;
            var lib = CharacterLibrary.CreateDefault();
            if (!lib.EnsureDefault(out var err)) { Debug.LogError(err); return; }
            var entry = lib.Get(CharacterPaths.DefaultId);
            var ctx = new LoaderContext
            {
                Parent = parent,
                AudioInput = gm != null ? gm.AudioSource : null,
                LookTarget = Object.FindFirstObjectByType<CubismLookTarget>(),
                LookCenter = Camera.main != null ? Camera.main.transform : null,
                SortingOrder = 22,
            };
            if (!CharacterLoader.TryLoadSync(entry, ctx, out s_loaded, out err)) { Debug.LogError("로드 실패: " + err); return; }
            // Task 18 이후 씬 prefab은 없다 — gm.Live2DGameObject는 런타임 로드 모델 자신. 복제본을 오른쪽에 세우고
            // 월드/픽셀 높이를 로그로 남겨 구 빌드(Builds/LuciaProject.exe)의 캐릭터 픽셀 높이와 비교한다.
            if (sceneModel != null)
            {
                var b = CharacterBoundsUtil.CalculateWorldBounds(sceneModel);
                s_loaded.Root.transform.position = sceneModel.transform.position + Vector3.right * b.size.x * 1.05f;
                var lb = CharacterBoundsUtil.CalculateWorldBounds(s_loaded.Root);
                var cam = Camera.main;
                string px = "";
                if (cam != null)
                {
                    var top = cam.WorldToScreenPoint(new Vector3(lb.center.x, lb.max.y, lb.center.z));
                    var bottom = cam.WorldToScreenPoint(new Vector3(lb.center.x, lb.min.y, lb.center.z));
                    px = $", 화면 높이 {Mathf.Abs(top.y - bottom.y):F0}px / 창 {Screen.height}px";
                }
                Debug.Log($"[Compare] 현재 모델 스케일 {sceneModel.transform.localScale.x} / 복제 {s_loaded.Root.transform.localScale.x}; 드로어블 {s_loaded.Model.Drawables.Length}; 월드 높이 {lb.size.y:F2}{px}");
            }
            foreach (var d in s_loaded.Diagnostics) Debug.Log("[Compare] " + d);
        }

        [MenuItem("Tools/OpenMascotAI/Character Loader Compare/Play Touch Motion (Runtime Lucia)")]
        public static void PlayTouch()
        {
            if (s_loaded == null) { Debug.LogWarning("먼저 Spawn"); return; }
            var files = s_loaded.Manifest.touchMotions;
            var clip = s_loaded.Motions[files[Random.Range(0, files.Length)]];
            s_loaded.Driver.Player.Play(clip, MotionPriority.Force, false, 1f, Time.time);
            Debug.Log("[Compare] 재생: " + clip.Name);
        }

        [MenuItem("Tools/OpenMascotAI/Character Loader Compare/Cycle Expression (Runtime Lucia)")]
        public static void CycleExpression()
        {
            if (s_loaded == null) { Debug.LogWarning("먼저 Spawn"); return; }
            int n = s_loaded.ExpressionList.CubismExpressionObjects.Length;
            int next = (s_loaded.Expression.CurrentExpressionIndex + 2) % (n + 1) - 1;   // -1,0,1,2,3 순환
            s_loaded.Expression.CurrentExpressionIndex = next;
            Debug.Log("[Compare] 표정 인덱스 " + next);
        }

        [MenuItem("Tools/OpenMascotAI/Character Loader Compare/Despawn")]
        public static void Despawn() { s_loaded?.Dispose(); s_loaded = null; }
    }
}
