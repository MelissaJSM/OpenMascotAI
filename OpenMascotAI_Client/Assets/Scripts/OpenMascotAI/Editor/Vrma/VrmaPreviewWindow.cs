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
        [MenuItem("Tools/OpenMascotAI/Dev/VRMA 프리뷰")]
        public static void Open() => GetWindow<VrmaPreviewWindow>("VRMA 프리뷰");

        readonly List<string> _files = new List<string>();
        int _index = -1;
        VrmaClip _clip;
        GameObject _holder;
        float _time;
        bool _playing = true;
        float _speed = 1f;
        double _lastEditorTime;
        string _status = "";

        void OnEnable()
        {
            Refresh();
            _lastEditorTime = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
        }

        void OnDisable()
        {
            EditorApplication.update -= Tick;
            Unload();
        }

        void Refresh()
        {
            _files.Clear();
            var root = Path.Combine(CharacterPaths.PackRootDefault(), CharacterPaths.DefaultVrmaDirName);
            if (Directory.Exists(root))
                _files.AddRange(Directory.GetFiles(root, "*.vrma", SearchOption.AllDirectories));
            _files.Sort();
            _status = _files.Count == 0 ? "DefaultVrma에 .vrma가 없다 — 먼저 생성 메뉴를 실행할 것" : _files.Count + "개 발견";
        }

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

        static string ShortName(string path)
        {
            var dir = Path.GetFileName(Path.GetDirectoryName(path));
            return dir + "/" + Path.GetFileNameWithoutExtension(path);
        }

        void Load(int index)
        {
            if (_files.Count == 0) return;
            index = ((index % _files.Count) + _files.Count) % _files.Count;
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

        void Unload()
        {
            if (_clip != null) { _clip.Dispose(); _clip = null; }
            if (_holder != null) { DestroyImmediate(_holder); _holder = null; }
        }
    }
}
