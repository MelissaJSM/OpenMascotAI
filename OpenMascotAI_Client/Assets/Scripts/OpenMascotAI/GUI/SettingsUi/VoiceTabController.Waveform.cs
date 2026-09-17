// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/VoiceTabController.Waveform.cs — VoiceTabController의 파형 행 조각(partial)
// 녹음 중 레벨(WaveformStrip 링)을 256×40 텍스처에 막대로 그려 RawImage로 보여 주고 dB 레벨 텍스트를 갱신한다. 본체 Update가 DrawWave를 부른다.
// EN: VoiceTabController partial for the waveform row — renders the WaveformStrip ring into a 256x40 texture each
//     frame while recording and updates the dB label.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Linq;
using OpenMascotAI.Audio;
using OpenMascotAI.AudioBridge;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using OpenMascotAI.Server;
using OpenMascotAI.Server.Protocol;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using S = OpenMascotAI.Settings.SettingsService;
using RS = OpenMascotAI.Settings.RuntimeState;

namespace OpenMascotAI.GUI.SettingsUi
{
    // VoiceTabController — 파형 행(레벨 표시·그리기) (VoiceTabController.cs 분할)
    public sealed partial class VoiceTabController
    {
        // ── 파형 ─────────────────────────────────────────────────────────────
        /// <summary>
        /// 파형 행 — 템플릿 행을 복제해 버튼을 떼고, 남은 라벨은 레벨 텍스트로 재활용,
        /// 그 왼쪽에 RawImage 하나를 얹는다(씬 재베이크 없이 런타임 조립).
        /// 녹음 중에만 보이며, 마이크가 죽었으면 막대가 평평해지고 레벨은 −60 dB("무음")에 붙는다.
        /// </summary>
        void BuildWaveRow()
        {
            _waveRow = TemplateRowFactory.Blank(_rowTemplate, _card, "Waveform", WaveRowHeight);
            if (_waveRow == null) return;

            _waveLevel = TemplateRowFactory.LabelOf(_waveRow);
            if (_waveLevel != null)
            {
                _waveLevel.text = ""; _waveLevel.color = UiTheme.TextSecondary; _waveLevel.fontSize = UiTheme.FontMedium;
                _waveLevel.fontStyle = FontStyles.Normal;
                _waveLevel.alignment = TextAlignmentOptions.MidlineRight;
                _waveLevel.textWrappingMode = TextWrappingModes.NoWrap;
                _waveLevel.overflowMode = TextOverflowModes.Overflow;
                _waveLevel.raycastTarget = false;
                var lrt = (RectTransform)_waveLevel.transform;
                lrt.anchorMin = new Vector2(1f, 0.5f); lrt.anchorMax = new Vector2(1f, 0.5f); lrt.pivot = new Vector2(1f, 0.5f);
                lrt.sizeDelta = new Vector2(LevelWidth, 34f);
                lrt.anchoredPosition = new Vector2(-RowInset, 0f);
            }

            var go = new GameObject("Wave", typeof(RectTransform), typeof(RawImage));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_waveRow, false);
            rt.anchorMin = new Vector2(0f, 0.5f); rt.anchorMax = new Vector2(1f, 0.5f); rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = new Vector2(RowInset, -WaveHeight / 2f);
            rt.offsetMax = new Vector2(-(RowInset + LevelWidth + LevelGap), WaveHeight / 2f);

            _waveTex = new Texture2D(WaveWidth, WaveHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
            };
            _wavePixels = new Color32[WaveWidth * WaveHeight];
            var img = go.GetComponent<RawImage>();
            img.texture = _waveTex; img.color = Color.white; img.raycastTarget = false;
            ClearWave();
            _waveRow.gameObject.SetActive(false);
        }

        /// <summary>파형 행 표시/숨김 — 켤 때는 링과 픽셀을 비워 지난 녹음이 남지 않게 한다.</summary>
        void ShowWave(bool on)
        {
            if (_waveRow == null) return;
            if (on) { _strip.Clear(); ClearWave(); if (_waveLevel != null) _waveLevel.text = Loc.T("무음"); }
            _waveRow.gameObject.SetActive(on);
        }

        /// <summary>샘플러가 오디오 블록마다 부른다(메인 스레드).</summary>
        void OnLevel(float rms, bool speaking) => _strip.Push(rms, speaking);

        /// <summary>텍스처를 배경색으로 비운다(행 구성 시·표시 시작 시).</summary>
        void ClearWave()
        {
            if (_wavePixels == null || _waveTex == null) return;
            Color32 bg = UiTheme.Background;
            for (int i = 0; i < _wavePixels.Length; i++) _wavePixels[i] = bg;
            _waveTex.SetPixels32(_wavePixels);
            _waveTex.Apply(false);
        }

        /// <summary>링 최근 구간을 256열로 리샘플해 중앙 기준 막대로 칠한다. 프레임당 1회(256×40).</summary>
        void DrawWave()
        {
            if (_wavePixels == null || _waveTex == null) return;
            Color32 bg = UiTheme.Background, accent = UiTheme.Accent, idle = UiTheme.TextSecondary;
            for (int i = 0; i < _wavePixels.Length; i++) _wavePixels[i] = bg;

            int count = _strip.Count;
            const int mid = WaveHeight / 2;
            for (int x = 0; x < WaveWidth && count > 0; x++)
            {
                // 왼쪽이 오래된 칸, 오른쪽이 최신 — 새 블록이 쌓일수록 그림이 오른쪽으로 흘러간다
                int idx = (int)((long)x * count / WaveWidth);
                if (idx >= count) idx = count - 1;
                int half = Mathf.Max(1, Mathf.RoundToInt(_strip.Amplitude(idx) * mid));
                Color32 c = _strip.Speaking(idx) ? accent : idle;
                int y0 = Mathf.Max(0, mid - half), y1 = Mathf.Min(WaveHeight - 1, mid + half - 1);
                for (int y = y0; y <= y1; y++) _wavePixels[y * WaveWidth + x] = c;
            }
            _waveTex.SetPixels32(_wavePixels);
            _waveTex.Apply(false);

            if (_waveLevel == null) return;
            float db = _strip.LatestDb;
            _waveLevel.text = db <= WaveformStrip.MinDb ? Loc.T("무음") : $"{db:0} dB";
        }

    }
}
