// ──────────────────────────────────────────────────────────────────────────────
// Editor/GraphicsPresetSeeder.cs
// 그래픽 프리셋 ScriptableObject 6종(Assets/Resources/GraphicsPresets/VeryLow..Ultra)과 GraphicsPresetLibrary.asset을 굽는 에디터 시더 —
// Unity 품질 레벨을 차례로 켜 실측한 vsync/이방성/밉맵에 설계표(Forward 고정·MSAA 단계·동적 해상도·권장 fps)를 얹는다.
// 실행: 메뉴 OpenMascotAI/Settings/Seed Graphics Presets 또는 -batchmode -executeMethod OpenMascotAI.EditorTools.GraphicsPresetSeeder.Seed.
// 멱등 — 이미 있는 에셋은 갱신, 라이브러리 목록은 매번 다시 채운다. 런타임 소비자는 Settings/GraphicsPresetLibrary.
// EN: Editor seeder for the six graphics preset assets and their library: probes each Unity quality level for vsync/aniso/mipmap,
//     then overlays the design table (Forward only, MSAA tiers, dynamic resolution). Menu item or -executeMethod ...GraphicsPresetSeeder.Seed;
//     idempotent — existing assets are updated in place.
// ──────────────────────────────────────────────────────────────────────────────
using System.IO;
using UnityEditor;
using UnityEngine;
using OpenMascotAI.Settings;

namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 그래픽 프리셋 에셋 6종 + 라이브러리 생성기 (재실행 시 기존 에셋 갱신).
    /// 값 출처: Unity 품질 레벨 실측(vsync/이방성/밉맵) + 프리셋 설계표(AA/경로/동적해상도).
    /// 2026-08-14 재설계: 구 하드코딩(FXAA/SMAA 블러, MSAA+Deferred 죽은 조합)은
    /// 2D 라인아트에서 '낮은 프리셋이 더 선명한' 역전을 만들어 폐기 —
    /// 프리셋은 블러형 후처리 AA를 쓰지 않고, MSAA는 Forward와만 묶는다
    /// (계약은 GraphicsPresetDesignTests가 고정). 이후 조정은 인스펙터에서.
    /// </summary>
    public static class GraphicsPresetSeeder
    {
        const string Dir = "Assets/Resources/GraphicsPresets";
        const string LibraryPath = "Assets/Resources/GraphicsPresetLibrary.asset";

        // 인덱스 = 구 PresetListEnum(VeryLow=0 .. Ultra=5)
        static readonly string[] Names = { "VeryLow", "Low", "Medium", "High", "VeryHigh", "Ultra" };
        /// <summary>
        /// 프리셋을 고를 때 프레임 제한 슬라이더를 옮길 권장 fps(인덱스 = 레벨, 0 = 건드리지 않음) — 결정 G2(2026-09-29, P22).
        /// 저사양 프리셋은 수직 동기(1·2)를 끄고 이 값으로 묶는다 — 수직 동기는 144Hz 모니터에서 144·72fps가 되어 High보다 더 많이 그렸다.
        /// 수직 동기 0은 품질 레벨 실측값(ProjectSettings/QualitySettings.asset의 VeryLow·Low·Medium vSyncCount 0)에서 온다.
        /// </summary>
        static readonly int[] SuggestedFps = { 30, 45, 60, 0, 0, 0 };

        /// <summary>
        /// 진입점. 라이브러리 에셋을 만들거나 열어 목록을 비운 뒤, 품질 레벨 0..5를 차례로 적용해 실측값 + 설계표로 GraphicsConfig를 채우고
        /// 프리셋 에셋을 만들거나 갱신해 목록에 넣는다. 품질 레벨은 예외가 나도 원래 값으로 되돌린다(finally). 에디터 메인스레드 전용.
        /// </summary>
        [MenuItem("OpenMascotAI/Settings/Seed Graphics Presets")]
        public static void Seed()
        {
            Directory.CreateDirectory(Dir);   // 상위 Assets/Resources도 함께 생성된다

            int originalLevel = QualitySettings.GetQualityLevel();
            var library = AssetDatabase.LoadAssetAtPath<GraphicsPresetLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<GraphicsPresetLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            library.presets.Clear();

            // 품질 레벨을 임시로 바꿔가며 실측하므로, 도중에 예외가 나도 원래 레벨로 반드시 되돌린다.
            try
            {
                for (int level = 0; level < Names.Length; level++)
                {
                    QualitySettings.SetQualityLevel(level, false);
                    var c = new GraphicsConfig
                    {
                        qualityLevel = level,
                        // 품질 레벨 실측값 (구: 레벨 전환 후 UI가 읽어가던 값)
                        vsync = QualitySettings.vSyncCount,
                        anisotropic = (int)QualitySettings.anisotropicFiltering,
                        mipmapLimit = QualitySettings.globalTextureMipmapLimit,
                    };
                    ApplyPresetDesignValues(level, c);

                    var path = $"{Dir}/{Names[level]}.asset";
                    var asset = AssetDatabase.LoadAssetAtPath<GraphicsPresetAsset>(path);
                    if (asset == null)
                    {
                        asset = ScriptableObject.CreateInstance<GraphicsPresetAsset>();
                        AssetDatabase.CreateAsset(asset, path);
                    }
                    asset.displayName = Names[level];
                    asset.config = c;
                    asset.suggestedFps = SuggestedFps[level];
                    EditorUtility.SetDirty(asset);
                    library.presets.Add(asset);
                }
            }
            finally
            {
                QualitySettings.SetQualityLevel(originalLevel, false);
            }

            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log("[GraphicsPresetSeeder] 프리셋 6종 + 라이브러리 생성 완료");
        }

        // 프리셋 설계표 (2026-08-14 재설계).
        // 원칙: ① 어떤 프리셋도 화면을 블러시키지 않는다(FXAA/TAA 금지 — 2D 라인아트에서 후처리 AA는
        // 순수 블러. SMAA는 테스트상 허용이나 현 설계표는 미사용) ② MSAA는 Forward에서만 실효하므로 전 프리셋 Forward
        // ③ 차등은 프레임(권장 fps — 수직 동기는 전 프리셋 0, 2026-09-29 G2)·MSAA 단계·이방성으로 만든다.
        // 주의: 구 프리셋은 MSAA+Deferred라 MSAA가 사실상 꺼져 있었다 — 이번 재설계로
        // 상위 프리셋에서 MSAA가 처음 실제 활성화된다(투명 창 경계 아티팩트 스모크 확인 대상).
        /// <summary>레벨(0=VeryLow..5=Ultra)에 설계표 값을 쓴다 — renderingPath(Forward 고정)·antiMode·msaaQuality·dynamicResolution. 실측 필드(vsync 등)는 건드리지 않는다.</summary>
        static void ApplyPresetDesignValues(int level, GraphicsConfig c)
        {
            c.renderingPath = 1;   // Forward 고정 — Deferred는 MSAA 무효, VertexLit은 이점 없음
            switch (level)
            {
                case 0: // VeryLow: AA 없음 + 30fps(프레임 제한 — SuggestedFps, 수직 동기 끔) — 최소 부하
                    c.antiMode = 0;
                    c.dynamicResolution = true;
                    break;
                case 1: // Low: AA 없음 + 45fps(프레임 제한) — 저부하·선명
                    c.antiMode = 0;
                    c.dynamicResolution = true;
                    break;
                case 2: // Medium: AA 없음 + 60fps(프레임 제한) — 표준
                    // 2026-10-01 K4 검토(결정 G2 보완): MSAA 2x를 껐다 — High가 MSAA를 끈 뒤로 Medium이 High보다 무거워지는 역전이 생겼다
                    // (2026-08 재설계가 막으려던 비단조성). msaaQuality는 커스텀에서 MSAA를 다시 켤 때의 단계(2x)로만 남는다.
                    c.antiMode = 0;
                    c.msaaQuality = 0;
                    c.dynamicResolution = true;
                    break;
                case 3: // High(기본): AA 없음 + 프레임 제한(vsync 0)
                    // 2026-10-01 K4(P21·결정 G2): MSAA 4x를 껐다 — Live2D는 윤곽이 텍스처 알파라 MSAA 4x/끔 실빌드 캡처를 캐릭터 가장자리
                    // (머리카락 끝·치마 밑단·신발) 4배 확대로 비교하면 실루엣 가장자리에 1px 폴리곤 경계 차이가 있으나 1배 화면에서는 알아보기 어렵고
                    // (PSNR 51.8dB, 같은 설정 프레임 간 잡음 58~60dB), 끄면 VRAM·프로세스 GPU 사용률이 준다(보고서 §4.2).
                    // VRM은 3D 가장자리라 계단이 보일 수 있어 VeryHigh(8x) 권장(미실측).
                    c.antiMode = 0;
                    c.msaaQuality = 1;   // 커스텀에서 MSAA를 다시 켤 때의 단계(4x) — antiMode 0에서는 쓰이지 않는다
                    c.dynamicResolution = false;
                    break;
                case 4: // VeryHigh: MSAA 8x
                    c.antiMode = 4;
                    c.msaaQuality = 2;
                    c.dynamicResolution = false;
                    break;
                case 5: // Ultra: MSAA 8x (config는 VeryHigh와 동일 — 차등은 Unity 품질 레벨 5의 내부 항목: 그림자·텍스처 등)
                    c.antiMode = 4;
                    c.msaaQuality = 2;
                    c.dynamicResolution = false;
                    break;
            }
        }
    }
}
