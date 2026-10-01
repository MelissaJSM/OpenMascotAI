// ──────────────────────────────────────────────────────────────────────────────
// Editor/PerfSettingsTuner.cs
// 2026-09-29 점검의 클라이언트 성능 묶음(K4) 중 에디터 API로만 바르게 바뀌는 설정을 맞추는 배치 도구(멱등, 남겨 둔다).
//  · ApplyProjectSettings(P32) — Frame Timing Stats 끔, 물리(3D·2D) 스크립트 시뮬레이션, Log 종류 스택 트레이스 None.
//  · CompressUiTextures(P26) — 이모지 시트·버튼 PNG 512²·매핑 창 배경(screen/screen_outline)을 밉맵 끔 + Standalone BC7(최대 크기는 그대로).
//  · ShrinkFontAtlases(P28, 로컬 전용) — Assets/Fonts 동적 SDF 3종 아틀라스 4096 → 2048(Assets/Fonts는 git 제외라 이 PC 에셋만 바뀐다).
// 실행: 메뉴 Tools/OpenMascotAI/Perf/… 또는 -batchmode -quit -executeMethod OpenMascotAI.EditorTools.PerfSettingsTuner.<메서드>.
// EN: Idempotent batch tool for the K4 perf settings that must go through editor APIs: project settings (frame timing stats,
//     script physics simulation, Log stack traces), UI texture import (no mips + Standalone BC7) and the local-only dynamic
//     font atlas size. Run from the menu or via -executeMethod.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace OpenMascotAI.EditorTools
{
    /// <summary>K4 성능 설정 배치 도구 — 각 진입점은 멱등이고, 바꾼 값과 결과를 "[PerfSettingsTuner]" 로그로 남긴다.</summary>
    public static class PerfSettingsTuner
    {
        /// <summary>P26 대상 — 개별 파일(이모지 시트·매핑 창 배경 9-slice).</summary>
        static readonly string[] UiTextureFiles =
        {
            "Assets/Icons/Emojis/sheet_twitter_64.png",
            "Assets/Icons/Panels/screen.png",
            "Assets/Icons/Panels/screen_outline.png",
        };
        /// <summary>P26 대상 — 이 폴더의 512×512 버튼 PNG(상태등·입력 버튼 스프라이트 24장).</summary>
        const string ButtonFolder = "Assets/Icons/Buttons";
        const int ButtonSize = 512;
        /// <summary>BC7 압축 품질 Best(0~100 중 100).</summary>
        const int BestCompressionQuality = 100;
        /// <summary>P28 대상 폴더(동적 SDF 폰트 에셋 3종)와 새 아틀라스 크기.</summary>
        const string FontFolder = "Assets/Fonts";
        const int FontAtlasSize = 2048;

        /// <summary>
        /// P32 프로젝트 설정: ① Frame Timing Stats 끔(스크립트에서 FrameTimingManager를 쓰지 않는다) ② 3D·2D 물리 스크립트 시뮬레이션 —
        /// 물리는 VRM 터치 레이캐스트에만 쓰고 그 직전에 Physics.SyncTransforms()를 부른다(Live2D/CharacterHitService) ③ Log 종류 스택 트레이스 None
        /// (Warning·Error·Assert·Exception은 그대로). IL2CPP Master 구성은 빌드 시간이 늘어 바꾸지 않는다.
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Perf/Apply Project Settings (P32)")]
        public static void ApplyProjectSettings()
        {
            PlayerSettings.enableFrameTimingStats = false;
            PlayerSettings.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            Physics.simulationMode = SimulationMode.Script;
            Physics2D.simulationMode = SimulationMode2D.Script;
            AssetDatabase.SaveAssets();
            Debug.Log($"[PerfSettingsTuner] frameTimingStats={PlayerSettings.enableFrameTimingStats} " +
                      $"stackTrace(Log)={PlayerSettings.GetStackTraceLogType(LogType.Log)} " +
                      $"stackTrace(Warning)={PlayerSettings.GetStackTraceLogType(LogType.Warning)} " +
                      $"physics={Physics.simulationMode} physics2D={Physics2D.simulationMode}");
        }

        /// <summary>
        /// P26 UI 텍스처: 밉맵 끔 + Standalone 플랫폼 BC7 압축(알파 필요 — DXT5보다 가장자리·그라데이션이 곱다)·압축 품질 Best. 최대 크기는 지금 값 그대로
        /// (기본 플랫폼 maxTextureSize를 Standalone 재정의에 옮긴다). .meta가 git 추적되는 파일만 손댄다 — 이 목록은 2026-10-01 확인.
        /// 품질 Best: 기본(Normal)은 매핑 창 외곽선(screen_outline, 9-slice)의 투명부 모서리에 희미한 점을 남겼다(전후 렌더 비교 실측) — 가져오기 시간만 늘고 용량은 같다.
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Perf/Compress UI Textures (P26)")]
        public static void CompressUiTextures()
        {
            var paths = new List<string>(UiTextureFiles);
            foreach (var file in Directory.GetFiles(ButtonFolder, "*.png").OrderBy(f => f, System.StringComparer.Ordinal))
            {
                var path = file.Replace('\\', '/');
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;
                imp.GetSourceTextureWidthAndHeight(out int w, out int h);
                if (w == ButtonSize && h == ButtonSize) paths.Add(path);
            }
            int changed = 0;
            foreach (var path in paths)
            {
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) { Debug.LogError("[PerfSettingsTuner] 텍스처 없음: " + path); continue; }
                var ps = imp.GetPlatformTextureSettings("Standalone");
                bool already = !imp.mipmapEnabled && ps.overridden && ps.format == TextureImporterFormat.BC7
                               && ps.maxTextureSize == imp.maxTextureSize && ps.compressionQuality == BestCompressionQuality;
                if (already) continue;
                imp.mipmapEnabled = false;
                ps.overridden = true;
                ps.format = TextureImporterFormat.BC7;
                ps.textureCompression = TextureImporterCompression.Compressed;
                ps.compressionQuality = BestCompressionQuality;
                ps.maxTextureSize = imp.maxTextureSize;   // 최대 크기는 지금 값 그대로(원본 유지)
                imp.SetPlatformTextureSettings(ps);
                imp.SaveAndReimport();
                changed++;
                Debug.Log($"[PerfSettingsTuner] {path}: mipmap off, Standalone BC7, max {ps.maxTextureSize}");
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[PerfSettingsTuner] UI 텍스처 {paths.Count}개 중 {changed}개 변경");
        }

        /// <summary>
        /// P28(결정 G15, 로컬 전용): Assets/Fonts의 동적 SDF 폰트 에셋 아틀라스를 4096² → 2048²로. 멀티 아틀라스가 켜져 있어 글자가 넘치면
        /// 두 번째 아틀라스가 생기고, 빌드는 동적 데이터를 비운 채(1×1) 실린다(Clear Dynamic Data On Build) — 참조는 그대로다.
        /// atlasWidth/Height 세터가 internal이라 직렬화 필드로 쓰고, 표·텍스처를 새 크기 기준으로 비운다(ClearFontAssetData).
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Perf/Shrink Dynamic Font Atlases (P28, local)")]
        public static void ShrinkFontAtlases()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { FontFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                if (font == null) continue;
                if (font.atlasPopulationMode != AtlasPopulationMode.Dynamic)
                { Debug.Log($"[PerfSettingsTuner] 동적 폰트가 아니라 건너뜀: {path}"); continue; }
                var so = new SerializedObject(font);
                var w = so.FindProperty("m_AtlasWidth");
                var h = so.FindProperty("m_AtlasHeight");
                if (w == null || h == null) { Debug.LogError("[PerfSettingsTuner] 아틀라스 크기 필드 없음: " + path); continue; }
                if (w.intValue == FontAtlasSize && h.intValue == FontAtlasSize) { Debug.Log($"[PerfSettingsTuner] 이미 {FontAtlasSize}: {path}"); continue; }
                int before = w.intValue;
                w.intValue = FontAtlasSize;
                h.intValue = FontAtlasSize;
                so.ApplyModifiedPropertiesWithoutUndo();
                font.ClearFontAssetData(true);
                EditorUtility.SetDirty(font);
                Debug.Log($"[PerfSettingsTuner] {path}: 아틀라스 {before} → {FontAtlasSize} (멀티 아틀라스 {font.isMultiAtlasTexturesEnabled})");
            }
            AssetDatabase.SaveAssets();
        }
    }
}
