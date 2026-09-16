using System.Collections.Generic;
using OpenMascotAI.Characters;
using OpenMascotAI.Localization;
using OpenMascotAI.Characters.Ui;
using OpenMascotAI.Windows;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

using OpenMascotAI.GUI.Log;
using OpenMascotAI.Windows.Display;
using OpenMascotAI.Windows.Shell;
namespace OpenMascotAI.GUI.CharacterUi
{
    /// <summary>
    /// 설정창 캐릭터 탭 "감정 이미지" 카드 배선(스펙 2026-08-16 §5.2). 슬롯 5행: 썸네일·[변경]·[기본으로].
    /// 즉시 반영·즉시 저장 — 설정창 Draft/Apply/Cancel 대상이 아니다(캐릭터 카드와 같은 예외). 카드는 상태를 갖지 않고
    /// 매 Refresh마다 매니페스트·로드 결과로 전체 정렬한다(씬 초기 상태 불신 원칙).
    /// </summary>
    public sealed class EmotionImageCardController : MonoBehaviour
    {
        sealed class Row { public string Slot; public Image Picture; public Button Change, Reset; }

        CharacterHost _host; LogController _log; TMP_Text _status;
        readonly List<Row> _rows = new List<Row>();
        string _lastMessage = "";
        System.Action<LoadedCharacter> _onChanged;

        public void Bind(CharacterHost host, LogController log, Transform card)
        {
            _host = host; _log = log;
            _status = card.Find("EmotionImageStatus")?.GetComponentInChildren<TMP_Text>(true);
            _rows.Clear();
            // 1패스: 위젯 수집만(리스너 없이). 뒤쪽 슬롯이 결손이어도 앞쪽 버튼에 리스너가 남지 않게 한다.
            foreach (var slot in EmotionImageSlots.All)
            {
                var rowTr = card.Find("Slot_" + slot);
                var row = rowTr == null ? null : new Row
                {
                    Slot = slot,
                    Picture = rowTr.Find("Thumb/Picture")?.GetComponent<Image>(),
                    Change = rowTr.Find("ChangeButton")?.GetComponent<Button>(),
                    Reset = rowTr.Find("ResetButton")?.GetComponent<Button>(),
                };
                if (row == null || row.Picture == null || row.Change == null || row.Reset == null)
                {
                    Debug.LogError("[EmotionImageCard] 행 위젯 결손(" + slot + ") — 베이커(CharacterUiBaker) 미실행? 배선 중단");
                    _rows.Clear(); enabled = false; return;
                }
                _rows.Add(row);
            }
            // 2패스: 전부 유효할 때만 리스너 등록·구독.
            foreach (var row in _rows)
            {
                var s = row.Slot;   // 클로저 캡처
                row.Change.onClick.AddListener(() => OnChange(s));
                row.Reset.onClick.AddListener(() => OnReset(s));
            }
            _onChanged = _ => { _lastMessage = ""; Refresh(); };
            _host.CharacterChanged += _onChanged;
            Refresh();
        }

        void OnDestroy() { if (_host != null && _onChanged != null) _host.CharacterChanged -= _onChanged; }

        /// <summary>썸네일·버튼 상태 재동기화(설정창 열 때·교체 후·변경 후).</summary>
        public void Refresh()
        {
            if (_host == null) return;
            var c = _host.Current;
            var builtIn = _log != null ? _log.EmotionSprite : null;
            bool busy = _host.IsLoading || c == null;
            foreach (var r in _rows)
            {
                var sprite = EmotionImageResolver.Resolve(c, builtIn, r.Slot);
                r.Picture.sprite = sprite; r.Picture.enabled = sprite != null;
                bool hasCustom = c != null && c.Manifest != null && !string.IsNullOrEmpty(c.Manifest.EmotionImageFor(r.Slot));
                r.Change.interactable = !busy;
                r.Reset.interactable = !busy && hasCustom;
            }
            if (_status != null) _status.text = CharacterUiModel.StatusText(busy, _lastMessage);
        }

        void OnChange(string slot)
        {
            var c = _host.Current;
            if (c == null || _host.IsLoading) return;
            // 앱 창은 HWND_TOPMOST — 소유자 없는 대화상자는 설정창 뒤에 깔린다(CharacterCardController.OnImport와 동일 처리).
            var app = GameManager.Instance != null ? GameManager.Instance.TransparentApp : null;
            var owner = app != null ? app.HWnd : System.IntPtr.Zero;
            if (app != null) app.EnableInteractionForDialog();
            string[] picked;
            try
            {
                picked = WindowsFileBrowser.ShowDialog(Loc.F("감정 이미지 선택 — {0}", EmotionImageSlots.Label(slot)),
                    Loc.T("이미지 (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg"), "png", null, owner);
            }
            finally { if (app != null && owner != System.IntPtr.Zero) app.SetWindows(); }
            if (picked == null || picked.Length == 0) return;
            if (_host.Current != c || _host.IsLoading) return;   // 대화상자 동안 캐릭터가 바뀌었으면 무시

            // 복사 전에 디코드 검사 — 손상 이미지는 아무것도 바꾸지 않는다(스펙 §6).
            if (!CharacterEmotionImageLoader.TryLoad(picked[0], slot, out var probeTex, out var probeSprite, out var probeDiag))
            { CharacterAlert.Show(Loc.T("이미지 열기 실패"), string.IsNullOrEmpty(probeDiag) ? Loc.T("이미지를 읽을 수 없습니다.") : probeDiag); return; }
            Destroy(probeSprite); Destroy(probeTex);

            var m = c.Manifest; var dir = c.Entry.Dir;
            var previous = m.EmotionImageFor(slot);
            if (!CharacterEmotionImageStore.Assign(dir, slot, picked[0], out var rel, out var err))
            { CharacterAlert.Show(Loc.T("이미지 선택"), err); return; }
            m.SetEmotionImage(slot, rel);
            // 저장 실패해도 메모리 매핑은 rel로 둔다 — 디스크 파일은 Assign이 이미 바꿨으므로 되돌리면 메모리/디스크가 어긋난다.
            // 복사본은 남고 다음 성공 저장 때 매니페스트에 반영된다(스펙 §6). 알림은 재로드 판정 뒤에 띄운다.
            bool saved = m.Save(dir);
            if (!CharacterLoader.ReloadEmotionImage(c, slot, out var diag))
            {
                // 프로브는 통과했는데 복사본 로드가 실패 — 매니페스트를 되돌리고 복사본을 지운다(스펙 §5.2). 로더는 실패 시 기존 이미지를 유지한다.
                m.SetEmotionImage(slot, previous);
                if (!m.Save(dir)) Debug.LogWarning("[EmotionImageCard] 롤백 저장 실패 — 매니페스트가 깨진 참조를 가리킬 수 있습니다: " + rel);
                if (!string.Equals(previous, rel, System.StringComparison.OrdinalIgnoreCase)) CharacterEmotionImageStore.Reset(dir, slot, rel);
                Debug.LogWarning("[EmotionImageCard] 감정 이미지 적용 실패(" + slot + "): " + diag);
                CharacterAlert.Show(Loc.T("이미지 적용 실패"), string.IsNullOrEmpty(diag) ? Loc.T("이미지를 적용하지 못했습니다.") : diag);
                Refresh();
                return;
            }
            if (!saved) CharacterAlert.Show(Loc.T("저장 실패"), Loc.F("{0}\n이미지는 적용됐고 다음 저장 때 함께 기록됩니다.", CharacterUiModel.ManifestSaveFailedMessage(m.displayName)));
            // 성공하되 경고 진단(예: 4096 초과 축소)이 있으면 괄호로 덧붙인다.
            _lastMessage = string.IsNullOrEmpty(diag)
                ? Loc.F("{0} 이미지를 바꿨습니다.", EmotionImageSlots.Label(slot))
                : Loc.F("{0} 이미지를 바꿨습니다. ({1})", EmotionImageSlots.Label(slot), diag);
            _host.NotifyEmotionImageChanged(slot);
            Refresh();
        }

        void OnReset(string slot)
        {
            var c = _host.Current;
            if (c == null || _host.IsLoading) return;
            var m = c.Manifest; var dir = c.Entry.Dir;
            var previous = m.EmotionImageFor(slot);
            if (string.IsNullOrEmpty(previous)) return;
            m.SetEmotionImage(slot, "");
            if (!m.Save(dir))
            {
                m.SetEmotionImage(slot, previous);
                CharacterAlert.Show(Loc.T("저장 실패"), CharacterUiModel.ManifestSaveFailedMessage(m.displayName));
                return;
            }
            CharacterEmotionImageStore.Reset(dir, slot, previous);   // emotion/ 안의 관리 파일만 삭제
            CharacterLoader.ReloadEmotionImage(c, slot, out _);       // 항목 제거 → 내장 폴백
            _lastMessage = Loc.F("{0} 이미지를 기본으로 되돌렸습니다.", EmotionImageSlots.Label(slot));
            _host.NotifyEmotionImageChanged(slot);
            Refresh();
        }
    }
}
