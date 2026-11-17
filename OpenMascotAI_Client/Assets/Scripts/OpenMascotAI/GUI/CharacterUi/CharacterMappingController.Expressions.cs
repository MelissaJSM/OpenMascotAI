// ──────────────────────────────────────────────────────────────────────────────
// GUI/CharacterUi/CharacterMappingController.Expressions.cs
// CharacterMappingController의 표정 조각 — 감정 슬롯 드롭다운 변경을 매니페스트에 저장·재빌드하고, 고른 표정을 3초간 얼굴에
// 미리 보여 준다(Live2D는 표정 인덱스, VRM은 표정 키) — 고른 항목의 원래 경로·키는 그 고르기 목록의 풍선(캐릭터 앱 C8). 모션 [▶] 미리보기(PreviewMotion)도 여기
// (못 불러오면 알림 — 본문은 해요체, 파일은 '▸ 자세히').
// EN: Expression partial: persists dropdown changes, rebuilds Live2D expressions, and runs 3-second previews
//     (index for Live2D, key for VRM). Also hosts the motion row's play-preview.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenMascotAI.Characters;
using OpenMascotAI.Localization;
using OpenMascotAI.Characters.AutoGen;
using OpenMascotAI.Characters.Ui;
using OpenMascotAI.Live2D;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.CharacterUi
{
    /// <summary>CharacterMappingController의 표정 매핑·미리보기 부분(partial, 2026-09-17 T6) — 표정 드롭다운 변경 반영, Live2D/VRM 표정 미리보기, 모션 미리보기.</summary>
    public sealed partial class CharacterMappingController
    {
        /// <summary>로드된 VRM의 표정 키 이름 열거(프리셋·커스텀 모두). VRM이 아니거나 미로드면 빈 열거.</summary>
        IEnumerable<string> VrmExpressionKeys()
        {
            var v = C?.Vrm;
            if (v == null) yield break;
            foreach (var k in v.Runtime.Expression.ExpressionKeys) yield return k.Name;
        }

        // ── 변경 반영 ───────────────────────────────────────────────────────
        /// <summary>감정 슬롯 드롭다운 변경 — 파일(또는 VRM 키)을 매니페스트에 쓰고 저장. Live2D는 표정을 재빌드하고, 고른 것이 있으면 미리보기.</summary>
        void OnExpression(string slot, int index)
        {
            if (_suppress || M == null || !_exprOpt.TryGetValue(slot, out var opt)) return;
            var file = CharacterUiModel.ExpressionFileFromIndex(opt, index);
            M.SetExpression(slot, file);
            SaveManifest();
            if (_exprDd.TryGetValue(slot, out var dd)) SetExpressionTip(dd, opt, index);
            if (C.Kind == CharacterKind.Vrm)
            {
                if (!string.IsNullOrEmpty(file)) StartPreviewVrmExpression(file);
                return;   // 표정은 키 매핑 — 재빌드 불필요(다음 감정 요청부터 새 키)
            }
            CharacterLoader.RebuildExpressions(C);
            if (!string.IsNullOrEmpty(file) && C.SlotToIndex.TryGetValue(slot, out var idx)) StartPreviewExpression(idx);
        }

        /// <summary>Live2D 표정 미리보기 시작 — 진행 중이던 미리보기는 먼저 되돌린다.</summary>
        void StartPreviewExpression(int index)
        {
            StopPreview();
            _previewCo = StartCoroutine(PreviewExpressionCo(index));
        }

        /// <summary>VRM 표정 키 미리보기 시작 — 진행 중이던 미리보기는 먼저 되돌린다.</summary>
        void StartPreviewVrmExpression(string key)
        {
            StopPreview();
            _previewCo = StartCoroutine(PreviewVrmExpressionCo(key));
        }

        /// <summary>VRM 드라이버에 표정 키를 3초 올렸다가 지운다. 도중 캐릭터가 바뀌면 지우기를 건너뛴다.</summary>
        IEnumerator PreviewVrmExpressionCo(string key)
        {
            if (C?.VrmDriver == null) yield break;
            _previewing = true;
            C.VrmDriver.SetEmotionKey(key);
            yield return new WaitForSeconds(3f);
            _previewing = false;
            if (C?.VrmDriver != null) C.VrmDriver.ClearEmotion();
            _previewCo = null;
        }

        /// <summary>Live2D 표정 인덱스를 3초 적용했다가 -1(없음)로 되돌린다.</summary>
        IEnumerator PreviewExpressionCo(int index)
        {
            if (C?.Expression == null) yield break;
            _previewing = true;
            C.Expression.CurrentExpressionIndex = index;
            yield return new WaitForSeconds(3f);
            _previewing = false;
            if (C?.Expression != null) C.Expression.CurrentExpressionIndex = -1;
            _previewCo = null;
        }

        /// <summary>코루틴을 중단만 하면 미리보기 표정이 얼굴에 그대로 남는다 —
        /// 실제로 돌고 있었을 때만 되돌린다(창을 닫아도 표정이 풀리도록) — Live2D는 인덱스 -1, VRM은 ClearEmotion.</summary>
        void StopPreview()
        {
            if (_previewCo != null) { StopCoroutine(_previewCo); _previewCo = null; }
            if (!_previewing) return;
            _previewing = false;
            if (C == null) return;
            if (C.Kind == CharacterKind.Vrm) C.VrmDriver?.ClearEmotion();
            else if (C.Expression != null) C.Expression.CurrentExpressionIndex = -1;
        }

        /// <summary>모션 행의 [▶] — VRM은 로드된 클립 사전에서, Live2D는 파일을 즉석 로드해 한 번 재생한다. 못 찾으면 알림(본문 해요체 + 파일은 '▸ 자세히' — 캐릭터 앱 C8).</summary>
        void PreviewMotion(string file)
        {
            if (C.Kind == CharacterKind.Vrm)
            {
                if (C.VrmMotions != null && C.VrmMotions.Clips.TryGetValue(file, out var vc)) { C.VrmDriver?.PlayMotion(vc); return; }
                // 꺼 둔(체크 안 한) 모션 — 모션 세트에는 켜진 것만 실려 있어 전에는 늘 '불러오지 못했어요'였다(점검 2026-11-17 K-15). 2D처럼 그 자리에서 실어 보여 준다.
                var preview = LoadVrmPreviewClip(file);
                if (preview != null) C.VrmDriver?.PlayMotion(preview);
                else CharacterAlert.Show(Loc.T(MappingWindowModel.PreviewTitle), Loc.T(MappingWindowModel.PreviewFailed), file);
                return;
            }
            var clip = CharacterLoader.LoadMotionForPreview(C, file);
            if (clip == null) { CharacterAlert.Show(Loc.T(MappingWindowModel.PreviewTitle), Loc.T(MappingWindowModel.PreviewFailed), file); return; }
            _emotial?.PlayMotion(clip);
        }

        // 꺼 둔 3D 폴더 모션의 미리보기용 클립(K-15) — 한 번에 하나만 들고, 다음 미리보기·창 닫기·캐릭터 교체 때 버린다. 모션 세트(VrmMotions)의 것이 아니다.
        OpenMascotAI.Characters.Vrm.Motion.VrmaClip _vrmPreviewClip;
        LoadedCharacter _vrmPreviewOwner;   // 그 클립을 실은 캐릭터 — 그사이 바뀌었으면 새 캐릭터의 모션은 건드리지 않는다

        /// <summary>
        /// 꺼 둔 3D 폴더 모션(.vrma)을 미리보기용으로 싣는다(K-15) — 캐릭터 폴더 안의 파일만, 모션 세트와 같은 자리(Root/VrmaClips) 아래 숨은 인스턴스로.
        /// 못 실으면 null(까닭은 재빌드 진단에 — 개발자 도구 '캐릭터' 카드). 앞서 들고 있던 미리보기 클립은 먼저 버린다.
        /// </summary>
        OpenMascotAI.Characters.Vrm.Motion.VrmaClip LoadVrmPreviewClip(string file)
        {
            DisposeVrmPreviewClip();
            var c = C;
            if (c == null || c.Root == null || string.IsNullOrEmpty(file)) return null;
            string path;
            try { path = Path.Combine(c.Entry.Dir, file); }
            catch (Exception) { return null; }   // 잘못된 문자 — 매니페스트는 사용자가 손댈 수 있는 텍스트다
            if (!CharacterPaths.IsInside(c.Entry.Dir, path) || !File.Exists(path)) return null;
            var holder = c.Root.transform.Find("VrmaClips");
            var clip = OpenMascotAI.Characters.Vrm.Motion.VrmaClip.LoadSync(path, holder != null ? holder : c.Root.transform, out var err);
            if (clip == null)
            {
                if (!string.IsNullOrEmpty(err)) c.RebuildDiagnostics.Add(err);
                return null;
            }
            _vrmPreviewClip = clip;
            _vrmPreviewOwner = c;
            return clip;
        }

        /// <summary>
        /// 미리보기용 3D 클립을 버린다 — 아직 재생 큐에 있으면 모션을 먼저 멈춘다(버린 클립을 드라이버가 샘플링하지 않게 — VrmCharacterLoader.RebuildMotionSet과 같은 규칙).
        /// 그 캐릭터가 이미 사라졌으면(교체) 드라이버는 건드리지 않는다. 여러 번 불러도 안전.
        /// </summary>
        void DisposeVrmPreviewClip()
        {
            var clip = _vrmPreviewClip;
            var owner = _vrmPreviewOwner;
            _vrmPreviewClip = null;
            _vrmPreviewOwner = null;
            if (clip == null) return;
            if (owner != null && owner.Root != null && owner.VrmDriver != null && owner.VrmDriver.IsMotionQueued(clip))
                owner.VrmDriver.StopAllMotions();
            clip.Dispose();
        }
    }
}
