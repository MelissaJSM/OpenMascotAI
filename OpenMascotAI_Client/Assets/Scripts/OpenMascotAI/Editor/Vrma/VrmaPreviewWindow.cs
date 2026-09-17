// ──────────────────────────────────────────────────────────────────────────────
// Editor/Vrma/VrmaPreviewWindow.cs
// 생성된 DefaultVrma/*.vrma를 씬 뷰에서 눈으로 확인하는 에디터 창. 메뉴 Tools/OpenMascotAI/Dev/VRMA 프리뷰.
// 런타임과 같은 VrmaClip.LoadSync로 읽고 BoxMan을 켜서 골격을 보이게 한 뒤 EditorApplication.update로 시간을 흘린다.
// EN: Editor window that plays generated DefaultVrma clips in the Scene view (menu Tools/OpenMascotAI/Dev/VRMA 프리뷰).
//     Loads through the runtime VrmaClip.LoadSync, re-enables the BoxMan visualizer, and advances time on
//     EditorApplication.update.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.IO;
using OpenMascotAI.Characters;
using OpenMascotAI.Characters.Vrm.Motion;
using UniVRM10;
using UnityEditor;
using UnityEngine;

namespace OpenMascotAI.Vrma
{
    /// <summary>
    /// 생성된 .vrma를 눈으로 확인하는 창(스펙 §9). 카탈로그를 만들기 전에 진폭·속도를 실측하는 것이 목적이다.
    /// 파일을 VrmaClip으로 읽어 그 숨은 Humanoid 인스턴스를 씬 뷰에 띄우고 시간을 흘려 샘플링한다.
    /// </summary>
    public sealed class VrmaPreviewWindow : EditorWindow
    {
        /// <summary>메뉴 진입점 — 창을 열거나 앞으로 가져온다.</summary>
        [MenuItem("Tools/OpenMascotAI/Dev/VRMA 프리뷰")]
        public static void Open() => GetWindow<VrmaPreviewWindow>("VRMA 프리뷰");

        readonly List<string> _files = new List<string>();   // DefaultVrma 아래 .vrma 전체 경로(정렬)
        int _index = -1;            // _files에서 현재 로드된 클립 인덱스, 없으면 -1
        VrmaClip _clip;             // 현재 클립(런타임과 같은 로더)
        GameObject _holder;         // 클립 인스턴스를 담는 임시 GO(DontSave)
        float _time;                // 재생 시각(초), 클립 길이에서 0으로 감김
        bool _playing = true;
        float _speed = 1f;          // 재생 배속 0.1~2
        double _lastEditorTime;     // Tick의 dt 계산용 직전 EditorApplication.timeSinceStartup
        string _status = "";        // 상단 미니 라벨 문구(발견 개수·로드 실패·현재 클립명)

        /// <summary>창이 열릴 때 파일 목록을 훑고 에디터 업데이트 틱을 구독한다.</summary>
        void OnEnable()
        {
            Refresh();
            _lastEditorTime = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
        }

        /// <summary>창이 닫힐 때 틱 구독을 풀고 클립·임시 GO를 정리한다.</summary>
        void OnDisable()
        {
            EditorApplication.update -= Tick;
            Unload();
        }

        /// <summary>DefaultVrma 폴더를 재귀로 훑어 .vrma 목록을 다시 만든다(현재 로드된 클립은 유지).</summary>
        void Refresh()
        {
            _files.Clear();
            var root = Path.Combine(CharacterPaths.PackRootDefault(), CharacterPaths.DefaultVrmaDirName);
            if (Directory.Exists(root))
                _files.AddRange(Directory.GetFiles(root, "*.vrma", SearchOption.AllDirectories));
            _files.Sort();
            _status = _files.Count == 0 ? "DefaultVrma에 .vrma가 없다 — 먼저 생성 메뉴를 실행할 것" : _files.Count + "개 발견";
        }

        /// <summary>
        /// EditorApplication.update 콜백 — 에디터 실시간으로 시각을 흘려 클립을 샘플하고 창·씬 뷰를 다시 그린다.
        /// 정지 중에도 dt 기준 시각은 갱신해, 재생을 다시 켤 때 멈춘 동안의 시간이 한꺼번에 점프하지 않게 한다.
        /// </summary>
        void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            float dt = (float)(now - _lastEditorTime);
            _lastEditorTime = now;
            if (_clip == null || !_playing) return;
            _time += dt * _speed;
            if (_clip.Length > 0f && _time > _clip.Length) _time = 0f;   // 루프 재생
            _clip.Sample(_time);
            Repaint();
            SceneView.RepaintAll();
        }

        /// <summary>IMGUI — 새로고침/이전/다음 버튼, 클립 드롭다운, 재생 토글·배속·시각 슬라이더(스크럽 시 즉시 샘플).</summary>
        void OnGUI()
        {
            EditorGUILayout.LabelField(_status, EditorStyles.miniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("새로고침")) Refresh();
                using (new EditorGUI.DisabledScope(_files.Count == 0))
                {
                    if (GUILayout.Button("◀ 이전")) Load(_index - 1);
                    if (GUILayout.Button("다음 ▶")) Load(_index + 1);
                }
            }

            if (_files.Count > 0)
            {
                var names = new string[_files.Count];
                for (int i = 0; i < _files.Count; i++) names[i] = ShortName(_files[i]);
                int pick = EditorGUILayout.Popup("클립", Mathf.Max(0, _index), names);
                if (pick != _index) Load(pick);
            }

            if (_clip == null) return;

            EditorGUILayout.LabelField("길이", _clip.Length.ToString("0.00") + "s");
            _playing = EditorGUILayout.Toggle("재생", _playing);
            _speed = EditorGUILayout.Slider("속도", _speed, 0.1f, 2f);
            float t = EditorGUILayout.Slider("시각", _time, 0f, Mathf.Max(0.01f, _clip.Length));
            if (!Mathf.Approximately(t, _time))
            {
                _time = t;
                _clip.Sample(_time);
                SceneView.RepaintAll();
            }
        }

        /// <summary>드롭다운·상태 표시용 짧은 이름 "부모폴더/파일명"(예: neutral/sway).</summary>
        static string ShortName(string path)
        {
            var dir = Path.GetFileName(Path.GetDirectoryName(path));
            return dir + "/" + Path.GetFileNameWithoutExtension(path);
        }

        /// <summary>index번 클립을 로드한다(범위 밖 인덱스는 순환). 이전 클립은 먼저 내리고, 실패하면 상태 문구에 오류를 남긴다.</summary>
        void Load(int index)
        {
            if (_files.Count == 0) return;
            index = ((index % _files.Count) + _files.Count) % _files.Count;   // 음수도 감싸는 모듈로(◀ 이전이 -1을 넘긴다)
            Unload();
            _holder = new GameObject("VrmaPreview") { hideFlags = HideFlags.DontSave };
            _clip = VrmaClip.LoadSync(_files[index], _holder.transform, out var err);
            if (_clip == null)
            {
                _status = "로드 실패: " + err;
                Unload();
                return;
            }
            // VrmaClip.LoadSync는 앱 런타임 동작(anim.ShowBoxMan(false))에 맞춰 시각화용 BoxMan을 숨긴다.
            // VRMA 인스턴스 자체는 렌더러 없는 빈 Transform 골격이라 BoxMan 없이는 씬 뷰에 아무것도 안 보인다.
            // 여기서만(프리뷰 창) 다시 켜서 사람이 눈으로 확인할 수 있게 한다 — VrmaClip.cs는 건드리지 않는다.
            var anim = _holder.GetComponentInChildren<Vrm10AnimationInstance>(true);
            if (anim != null) anim.ShowBoxMan(true);
            _index = index;
            _time = 0f;
            _status = ShortName(_files[index]);
            Selection.activeGameObject = _holder;
            SceneView.RepaintAll();
        }

        /// <summary>현재 클립을 Dispose하고 임시 GO를 파괴한다. 여러 번 불러도 안전.</summary>
        void Unload()
        {
            if (_clip != null) { _clip.Dispose(); _clip = null; }
            if (_holder != null) { DestroyImmediate(_holder); _holder = null; }
        }
    }
}
