// ──────────────────────────────────────────────────────────────────────────────
// Characters/CharacterLoader.Wire.cs — CharacterLoader의 씬 배선 조각(partial).
// 런타임 생성된 CubismModel에 구 씬과 같은 컴포넌트를 붙인다: 렌더·마스크·레이캐스트 → 눈깜빡임·립싱크 → 시선 → 호흡 → 물리 릭 소유 → 표정 컨트롤러·모션 드라이버.
// 블렌드 모드(립싱크 Additive·호흡 Override·시선 Additive)는 실측으로 정한 값이라 각 단계 주석에 근거를 남긴다. LoadSteps가 Wire()를 부른다.
// EN: CharacterLoader partial that attaches the same components the old scene had to a runtime-built CubismModel:
//     render/mask/raycast, eye-blink and lip-sync, look-at, breathing, loader-owned physics rig, expression controller and
//     motion driver. Blend modes are empirically chosen (see per-step comments). Entered via Wire() from LoadSteps.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using Live2D.Cubism.Core;
using Live2D.Cubism.Framework;
using Live2D.Cubism.Framework.Expression;
using Live2D.Cubism.Framework.HarmonicMotion;
using Live2D.Cubism.Framework.Json;
using Live2D.Cubism.Framework.LookAt;
using Live2D.Cubism.Framework.MotionFade;
using Live2D.Cubism.Framework.MouthMovement;
using Live2D.Cubism.Framework.Physics;
using Live2D.Cubism.Framework.Raycasting;
using Live2D.Cubism.Rendering;
using Live2D.Cubism.Rendering.Masking;
using OpenMascotAI.Characters.Motion;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OpenMascotAI.Characters
{
    /// <summary>CharacterLoader의 씬 배선(렌더·마스킹·레이캐스트·눈깜빡임·립싱크·시선·호흡·표정/모션 컨트롤러) 부분(partial).</summary>
    public static partial class CharacterLoader
    {
        /// <summary>Wire() 단계 사이에 넘기는 값 묶음 — 인자 5개를 하나로(2026-09-17 T8).</summary>
        readonly struct WireArgs
        {
            /// <summary>배선 대상 캐릭터(Root·Model·Diagnostics를 쓴다).</summary>
            public readonly LoadedCharacter C;
            /// <summary>model3 요약 — LipSync/EyeBlink 그룹 폴백 출처.</summary>
            public readonly Model3Info Info;
            /// <summary>매니페스트 — look/mouth/harmonic 파라미터 지정 출처.</summary>
            public readonly CharacterManifest M;
            /// <summary>씬 참조(립싱크 AudioSource·시선 타깃·정렬 순서).</summary>
            public readonly LoaderContext Ctx;
            /// <summary>파라미터 id → CubismParameter(WireRenderMaskRaycast가 구축, 중복 id는 첫 것).</summary>
            public readonly Dictionary<string, CubismParameter> ParamById;
            /// <summary>model3가 가리키는 physics3 JSON 본문(ToModel이 이미 읽은 것). 없으면 null/빈 문자열 — 물리 없는 모델.</summary>
            public readonly string Physics3Json;
            /// <summary>값 묶음 생성.</summary>
            public WireArgs(LoadedCharacter c, Model3Info info, CharacterManifest m, LoaderContext ctx, Dictionary<string, CubismParameter> paramById, string physics3Json)
            {
                C = c; Info = info; M = m; Ctx = ctx; ParamById = paramById; Physics3Json = physics3Json;
            }
        }

        /// <summary>씬 배선 진입점 — 렌더/마스크/레이캐스트 → 눈깜빡임·립싱크 → 시선 → 호흡 → 물리 릭 → 표정·모션 드라이버 순으로 컴포넌트를 붙인다.
        /// LoadSteps가 모델 생성 직후 부른다. 예외는 LoadSteps가 "배선 실패"로 바꾸고 캐릭터를 버린다. physics3Json = ToModel이 읽은 physics3 본문(없으면 null).</summary>
        static void Wire(LoadedCharacter c, Model3Info info, CharacterManifest m, LoaderContext ctx, string physics3Json)
        {
            var paramById = WireRenderMaskRaycast(c, ctx);
            var args = new WireArgs(c, info, m, ctx, paramById, physics3Json);
            WireBlinkAndMouth(args);
            WireLook(args);
            WireBreath(args);
            WirePhysics(args);
            WireExpressionAndMotion(c);
        }

        /// <summary>Playables 잔재 제거 → 렌더·마스크·레이캐스트 부착 → 파라미터 id 사전 구축.</summary>
        static Dictionary<string, CubismParameter> WireRenderMaskRaycast(LoadedCharacter c, LoaderContext ctx)
        {
            var root = c.Root; var model = c.Model;

            // Playables 경로 제거(스펙 §4.1-3)
            var fade = root.GetComponent<CubismFadeController>(); if (fade != null) Object.DestroyImmediate(fade);
            var animator = root.GetComponent<Animator>(); if (animator != null) Object.DestroyImmediate(animator);

            // moc 소유(언로드 시 파괴)
            if (model.Moc != null) c.Owned.Add(model.Moc);

            // 렌더
            var render = root.GetComponent<CubismRenderController>();
            render.SortingMode = CubismSortingMode.BackToFrontOrder;
            render.SortingOrder = ctx.SortingOrder;
            render.Opacity = 1f;

            // 마스크 텍스처(씬 에셋과 동일 값)
            var mask = root.GetComponent<CubismMaskController>();
            if (mask != null)
            {
                var mt = ScriptableObject.CreateInstance<CubismMaskTexture>();
                mt.Size = 1024; mt.Subdivisions = 3;
                mask.MaskTexture = mt;
                c.Owned.Add(mt);
            }

            // 레이캐스트: 전 드로어블
            foreach (var d in model.Drawables)
                if (d.GetComponent<CubismRaycastable>() == null)
                    d.gameObject.AddComponent<CubismRaycastable>().Precision = CubismRaycastablePrecision.BoundingBox;
            if (root.GetComponent<CubismRaycaster>() == null) root.AddComponent<CubismRaycaster>();

            var paramById = new Dictionary<string, CubismParameter>();
            foreach (var p in model.Parameters) if (!paramById.ContainsKey(p.Id)) paramById[p.Id] = p;
            return paramById;
        }

        /// <summary>눈깜빡임 컴포넌트 + 립싱크(AudioMouthInput 포함) 부착.</summary>
        static void WireBlinkAndMouth(in WireArgs a)
        {
            var c = a.C; var root = c.Root; var info = a.Info; var m = a.M; var ctx = a.Ctx; var paramById = a.ParamById;

            // 눈깜빡임
            if (root.GetComponent<CubismEyeBlinkController>() == null) root.AddComponent<CubismEyeBlinkController>();
            if (root.GetComponentsInChildren<CubismEyeBlinkParameter>().Length == 0)
                foreach (var id in BlinkOwnedParameterIds(info))
                    if (paramById.TryGetValue(id, out var p)) p.gameObject.AddComponent<CubismEyeBlinkParameter>();
            if (root.GetComponentsInChildren<CubismEyeBlinkParameter>().Length == 0) c.Diagnostics.Add("눈깜빡임 파라미터 없음");
            var blink = root.AddComponent<CubismAutoEyeBlinkInput>();
            blink.Mean = 2.5f; blink.MaximumDeviation = 2f; blink.Timescale = 20f;

            // 립싱크
            var mouthIds = MouthOwnedParameterIds(m, info);
            foreach (var id in mouthIds)
                if (paramById.TryGetValue(id, out var p) && p.GetComponent<CubismMouthParameter>() == null)
                    p.gameObject.AddComponent<CubismMouthParameter>();
            if (!root.TryGetComponent(out CubismMouthController mouth)) mouth = root.AddComponent<CubismMouthController>();   // '??' 대신 — 에디터의 컴포넌트 가짜 null(캐릭터 앱 C9, C7·C8 검토 후속 I-2)
            // 구 씬 실측 BlendMode 1 = Additive(enum은 Override=0/Additive=1/Multiply=2).
            // Multiply면 기본값 0인 모델에서 0을 곱하게 되어 입이 아예 안 열린다.
            mouth.BlendMode = CubismParameterBlendMode.Additive; mouth.MouthOpening = 1f;
            if (root.GetComponentsInChildren<CubismMouthParameter>().Length == 0) c.Diagnostics.Add("립싱크 파라미터 없음");
            if (ctx.AudioInput != null)
            {
                var ami = root.AddComponent<CubismAudioMouthInput>();
                ami.AudioInput = ctx.AudioInput; ami.SamplingQuality = CubismAudioSamplingQuality.High; ami.Gain = 2f; ami.Smoothing = 0.2f;
            }
            else c.Diagnostics.Add(DiagNoAudioSource);
        }

        /// <summary>시선 추적(CubismLookController) — 매니페스트 lookParameters 우선, 없으면 Live2DOwnedParameters.AutoLook.</summary>
        static void WireLook(in WireArgs a)
        {
            var c = a.C; var root = c.Root; var m = a.M; var ctx = a.Ctx; var paramById = a.ParamById;

            // 시선 — Additive(2026-08-20 품질 점검에서 Override→Additive): CubismLookParameter.TickAndEvaluate는
            // "목표 위치 × Factor"라는 0 중심 오프셋을 돌려주므로 더하기 블렌드가 곧 "모션 위에 시선"이다.
            // Override였을 때는 시선이 켜지면(기본값) 머리 X/Y·몸 X/Y/Z·눈동자 채널의 대기·터치 모션이 매 프레임 덮여
            // 머리 Z만 보였다. 누적은 없다 — ParameterStore가 SaveParameters(150, 모션 직후·시선 이전) 값을 다음 프레임
            // OnModelUpdate에서 복원하므로 표정 Add와 같은 규약으로 보호된다(CharacterLoaderTests.Lucia_ModelUpdate_RestoresParameterBaseline).
            // 마우스 극단 + 모션 극값이 겹치면 Core 클램프로 포화될 뿐 떨림은 없다.
            var look = root.AddComponent<CubismLookController>();
            look.BlendMode = CubismParameterBlendMode.Additive; look.Damping = 0.15f;
            // SDK 5-r.4(CubismLookController.OnLateUpdate) 계산식:
            //   GoalPosition = transform.InverseTransformPoint(target.GetPosition()) - center;   // center = ICubismLookCenter ?? Vector3.zero
            // Center는 ICubismLookCenter 구현체(CubismLookCenterTransform 등)만 받고, 그 외(Transform 포함)는 경고와 함께 null이 된다.
            // 이 앱은 "목표 = 모델 로컬 좌표 그대로"가 필요하므로 Center를 비워 0 오프셋을 쓴다 — 5-r.3까지 Main Camera
            // Transform(localPosition x,y = 0)을 넘겨 얻던 결과와 동일하다. CubismLookCenterTransform을 카메라로 주면
            // 카메라의 모델-로컬 좌표(=캐릭터 배치 좌표의 역)가 빠져 시선이 한쪽 극단에 고정된다(5-r.3에서 모델 루트를 줬을 때와 같은 결함).
            look.Center = null;
            if (ctx.LookTarget != null) look.Target = ctx.LookTarget; else c.Diagnostics.Add("CubismLookTarget 없음 → 시선 추적 비활성");
            int lookCount = 0;
            if (m.hasLookParameters)
            {
                foreach (var spec in m.lookParameters)
                    if (paramById.TryGetValue(spec.id, out var p))
                    {
                        // 매니페스트가 같은 id를 두 번 적어도 컴포넌트는 하나만 — 중복이면 앞선 설정을 갱신한다.
                        var lp = p.GetComponent<CubismLookParameter>();
                        if (lp == null) { lp = p.gameObject.AddComponent<CubismLookParameter>(); lookCount++; }
                        lp.Axis = string.Equals(spec.axis, "Y", StringComparison.OrdinalIgnoreCase) ? CubismLookAxis.Y
                            : string.Equals(spec.axis, "Z", StringComparison.OrdinalIgnoreCase) ? CubismLookAxis.Z : CubismLookAxis.X;
                        lp.Factor = spec.factor;
                    }
                    else c.Diagnostics.Add("시선 파라미터 없음(매니페스트): " + spec.id);
            }
            else
                foreach (var (id, axis, factor) in Live2DOwnedParameters.AutoLook)
                    if (paramById.TryGetValue(id, out var p))
                    {
                        var lp = p.GetComponent<CubismLookParameter>();
                        if (lp == null) { lp = p.gameObject.AddComponent<CubismLookParameter>(); lookCount++; }
                        lp.Axis = axis; lp.Factor = factor;
                    }
            c.Diagnostics.Add("시선 파라미터 " + lookCount + "개");
        }

        /// <summary>호흡(CubismHarmonicMotionController, 원점 중앙 ± 전 진폭 3초 주기) 부착.</summary>
        static void WireBreath(in WireArgs a)
        {
            var c = a.C; var root = c.Root; var m = a.M; var paramById = a.ParamById;

            var harmonic = root.AddComponent<CubismHarmonicMotionController>();
            // 구 씬 실측 BlendMode 0 = Override(enum은 Override=0/Additive=1/Multiply=2).
            // CubismHarmonicMotionParameter.Evaluate()는 원점 ± 진폭의 "절대값"을 돌려준다 →
            // Additive로 두면 기준선에 절대값이 계속 더해져 파라미터가 최대치로 포화되고 호흡이 안 보인다.
            harmonic.BlendMode = CubismParameterBlendMode.Override; harmonic.ChannelTimescales = new[] { 1f };
            var breathIds = HarmonicOwnedParameterIds(m);
            int breathCount = 0;
            foreach (var id in breathIds)
                if (paramById.TryGetValue(id, out var p) && p.GetComponent<CubismHarmonicMotionParameter>() == null)
                {
                    var hp = p.gameObject.AddComponent<CubismHarmonicMotionParameter>();
                    // 자연스러운 전 구간 호흡: 원점 중앙 ± 전 진폭, 3초 주기.
                    hp.Direction = CubismHarmonicMotionDirection.Centric;
                    hp.NormalizedOrigin = 0.5f; hp.NormalizedRange = 0.5f; hp.Duration = 3f;
                    breathCount++;
                }
            c.Diagnostics.Add("호흡 파라미터 " + breathCount + "개");
        }

        /// <summary>
        /// 물리 릭을 로더가 직접 만들어 소유한다(스펙 2026-09-24 §3-4). ToModel이 붙인 CubismPhysicsController의 Rig는 private이라
        /// 같은 physics3 JSON으로 릭을 다시 만들어 공개 API Initialize(rig)로 갈아 끼우고 LoadedCharacter.PhysicsRig에 둔다 —
        /// 드라이버가 "모션이 키한 물리 출력"의 Weight를 매 프레임 조정하려면 출력 배열에 손이 닿아야 한다(리플렉션·SDK 수정 없이).
        /// 물리가 없는 모델(컨트롤러 없음·JSON 없음)이나 파싱 실패는 진단 1줄 + 종전 동작(물리가 늘 이긴다).
        /// </summary>
        static void WirePhysics(in WireArgs a)
        {
            var c = a.C; var root = c.Root;
            var physics = root.GetComponent<CubismPhysicsController>();
            if (physics == null || string.IsNullOrEmpty(a.Physics3Json)) { c.Diagnostics.Add("물리 없음"); return; }   // loc-ignore
            CubismPhysicsRig rig;
            try { rig = CubismPhysics3Json.LoadFrom(a.Physics3Json)?.ToRig(); }
            catch (Exception e) { c.Diagnostics.Add("물리 릭 재구성 실패: " + e.Message); return; }   // loc-ignore
            if (rig == null || rig.SubRigs == null) { c.Diagnostics.Add("물리 릭 재구성 실패: 빈 릭"); return; }   // loc-ignore
            physics.Initialize(rig);   // Awake() 재실행 — Controller·Parameters·서브릭 입자를 새 릭 기준으로 초기화(ToModel이 만든 릭은 버려진다)
            c.PhysicsRig = rig;
            int outputs = 0;
            foreach (var s in rig.SubRigs) if (s?.Output != null) outputs += s.Output.Length;
            c.Diagnostics.Add("물리 출력 " + outputs + "개");   // loc-ignore
        }

        /// <summary>표정 컨트롤러(ToModel OW=true) + 모션 드라이버 부착·바인딩(물리 릭이 있으면 소유권 결선까지).</summary>
        static void WireExpressionAndMotion(LoadedCharacter c)
        {
            var root = c.Root; var model = c.Model;

            // 표정 컨트롤러(ToModel OW=true가 부착) 확보
            if (!root.TryGetComponent(out CubismExpressionController expression)) expression = root.AddComponent<CubismExpressionController>();   // '??' 대신(I-2)
            c.Expression = expression;
            // 씬 실측: MainScene 오버라이드 UseLegacyBlendCalculation=1 — 표정 전환 블렌딩을 현재 앱과 동일하게
            c.Expression.UseLegacyBlendCalculation = true;

            // 모션 드라이버
            c.Driver = root.AddComponent<CubismMotionDriver>();
            c.Driver.Bind(model);
            if (c.PhysicsRig != null) c.Driver.BindPhysics(c.PhysicsRig);   // 모션이 키한 물리 출력은 모션이 소유(스펙 2026-09-24)
        }
    }
}
