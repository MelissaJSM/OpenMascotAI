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
    public sealed partial class CharacterMappingController : MonoBehaviour
    {
        /// <summary>로드된 VRM의 표정 키 이름 열거(프리셋·커스텀 모두). VRM이 아니거나 미로드면 빈 열거.</summary>
        IEnumerable<string> VrmExpressionKeys()
        {
            var v = C?.Vrm;
            if (v == null) yield break;
            foreach (var k in v.Runtime.Expression.ExpressionKeys) yield return k.Name;
        }

        // ── 변경 반영 ───────────────────────────────────────────────────────
        void OnExpression(string slot, int index)
        {
            if (_suppress || M == null || !_exprOpt.TryGetValue(slot, out var opt)) return;
            var file = CharacterUiModel.ExpressionFileFromIndex(opt, index);
            M.SetExpression(slot, file);
            SaveManifest();
            if (C.Kind == CharacterKind.Vrm)
            {
                if (!string.IsNullOrEmpty(file)) StartPreviewVrmExpression(file);
                return;   // 표정은 키 매핑 — 재빌드 불필요(다음 감정 요청부터 새 키)
            }
            CharacterLoader.RebuildExpressions(C);
            if (!string.IsNullOrEmpty(file) && C.SlotToIndex.TryGetValue(slot, out var idx)) StartPreviewExpression(idx);
        }

        void StartPreviewExpression(int index)
        {
            StopPreview();
            _previewCo = StartCoroutine(PreviewExpressionCo(index));
        }

        void StartPreviewVrmExpression(string key)
        {
            StopPreview();
            _previewCo = StartCoroutine(PreviewVrmExpressionCo(key));
        }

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

        void PreviewMotion(string file)
        {
            if (C.Kind == CharacterKind.Vrm)
            {
                if (C.VrmMotions != null && C.VrmMotions.Clips.TryGetValue(file, out var vc)) C.VrmDriver?.PlayMotion(vc);
                else CharacterAlert.Show(Loc.T("미리보기"), Loc.F("로드되지 않은 모션입니다: {0}", file));
                return;
            }
            var clip = CharacterLoader.LoadMotionForPreview(C, file);
            if (clip == null) { CharacterAlert.Show(Loc.T("모션"), Loc.F("모션 파일을 읽을 수 없습니다: {0}", file)); return; }
            _emotial?.PlayMotion(clip);
        }
    }
}
