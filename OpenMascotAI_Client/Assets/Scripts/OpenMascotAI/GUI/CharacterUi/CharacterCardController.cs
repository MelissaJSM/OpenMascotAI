// ──────────────────────────────────────────────────────────────────────────────
// GUI/CharacterUi/CharacterCardController.cs
// 설정창 캐릭터 탭 "캐릭터" 카드의 런타임 배선. 선택 드롭다운·가져오기·삭제/복원·폴더 열기·텍스처 품질·매핑 창 열기와
// 3D 뷰 슬라이더(조명·피치·요, 디바운스 저장·취소 시 원복)를 다룬다. 위젯 구조는 CharacterUiBaker가 굽고, 3D 행은 캐릭터 카드 바로 아래 '3D 캐릭터 보기' 카드
// (SettingsLayoutSpec.CharacterViewCardId — SettingsLayoutBaker가 떼어 냈다, 캐릭터 앱 C4a)에, [표정·모션 설정]은 [캐릭터 가져오기]·[삭제] 줄에 있다.
// UiRuntimeBootstrap.Core가 Host에 붙여 Bind(...)하고 SettingController의 Opened/Committed/Reverted 이벤트에 세션 메서드를 건다.
// 캐릭터를 하나도 불러오지 못했으면 [삭제] 자리가 [처음 상태로 되돌리기]다(부팅 알림의 할 일 — CharacterUiModel.IsRestoreCase, C4a 검토 후속).
// EN: Runtime wiring for the "Character" card in the settings window: select/import/delete/restore/open folder/
//     texture quality/open mapping, plus 3D view sliders with debounced save and revert-on-cancel. Baked by
//     CharacterUiBaker, bound by UiRuntimeBootstrap.Core; view snapshot rules live in CharacterViewSnapshot.
// ──────────────────────────────────────────────────────────────────────────────
using System.IO;
using OpenMascotAI.Characters;
using OpenMascotAI.Localization;
using OpenMascotAI.Characters.Ui;
using OpenMascotAI.Live2D;
using OpenMascotAI.Windows;
using TMPro;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

using OpenMascotAI.GUI.Window;
using OpenMascotAI.Windows.Display;
using OpenMascotAI.Windows.Shell;
namespace OpenMascotAI.GUI.CharacterUi
{
    /// <summary>
    /// 설정창 캐릭터 탭 "캐릭터" 카드 배선(스펙 §6.2). 선택·가져오기·삭제/처음 상태로 되돌리기·폴더 열기·그림 품질·표정·모션 창 열기.
    /// 즉시 반영·즉시 저장 — 설정창 Draft/Apply/Cancel 대상이 아니다(스펙 예외). 문구는 Characters/Ui/CharacterUiModel(캐릭터 앱 C4a — 해요체, 실패는 제목·본문 + 이유 원문 '▸ 자세히').
    /// </summary>
    public sealed class CharacterCardController : MonoBehaviour
    {
        CharacterHost _host; CharacterScaleController _scale; Transform _card; GameObject _mappingPanel;
        RectTransform _settingsWindow;   // 첫 열기 배치 기준(설정창) — 없으면 배치를 생략한다
        TMP_Dropdown _select, _quality; Button _import, _delete, _openFolder, _mapping, _confirmOk, _confirmCancel;
        GameObject _confirmRow, _statusRow; TMP_Text _confirmText, _status, _deleteLabel;   // 상태 줄은 글이 있을 때만 보인다(C4a — 빈 줄 자리)
        Color _deleteLabelColor;   // [삭제] 자리 버튼 글의 씬 색 — [처음 상태로 되돌리기]일 때 되돌린다([삭제]는 위험색, C4a)
        // 3D(VRM) 전용 뷰 슬라이더 — 즉시 반영 + 디바운스 저장(배율 컨트롤러와 같은 취지). 2D 캐릭터면 3D 보기 카드째 접는다.
        Scrollbar _light, _pitch, _yaw; Transform _lightRow, _pitchRow, _yawRow, _viewCard;
        bool _viewSaveDirty; float _viewSaveDue; const float ViewSaveDebounce = 0.5f;
        /// <summary>설정창 수명 동안의 3D 뷰 원복용 스냅숏 — 규칙과 검증은 CharacterViewSnapshot에 있다.</summary>
        readonly OpenMascotAI.Settings.CharacterViewSnapshot _viewSnapshot = new OpenMascotAI.Settings.CharacterViewSnapshot();
        CharacterUiModel.Options _options = new CharacterUiModel.Options();   // 선택 드롭다운의 라벨↔id 대응(Refresh마다 재생성)
        string _lastError = "";                   // 상태줄에 보여 줄 마지막 실패 본문(쉬운 말 — 이유 원문은 알림의 '▸ 자세히', 성공 시 비움)
        string _failedLoadId;                     // 불러오지 못해 지울지 묻는 중인 캐릭터 id(없으면 null) — 확인 줄의 [삭제]가 지금 캐릭터 대신 이것을 지운다(K-4)
        bool _suppress;                           // Refresh가 SetValueWithoutNotify로 값을 넣는 동안 onValueChanged 핸들러를 무시
        System.Action<LoadedCharacter> _onChanged;   // CharacterChanged 구독 해제용 델리게이트 보관

        /// <summary>카드 아래 위젯을 이름 경로로 찾아 리스너를 걸고 첫 Refresh를 한다. 필수 위젯이 없으면 배선을 중단하고 컴포넌트를 끈다.
        /// settingsWindow는 매핑 창 첫 열기 배치 기준(없으면 배치 생략). 부팅 시 1회만 부른다.</summary>
        public void Bind(CharacterHost host, CharacterScaleController scale, Transform card, GameObject mappingPanel,
                         RectTransform settingsWindow = null)
        {
            _host = host; _scale = scale; _card = card; _mappingPanel = mappingPanel; _settingsWindow = settingsWindow;
            _select = card.Find("CharacterSelect")?.GetComponentInChildren<TMP_Dropdown>(true);
            _quality = card.Find("TextureQuality")?.GetComponentInChildren<TMP_Dropdown>(true);
            _import = Btn("CharacterButtons/ImportButton"); _delete = Btn("CharacterButtons/DeleteButton");
            _openFolder = Btn("CharacterButtons2/OpenFolderButton"); _mapping = Btn("CharacterButtons/MappingButton");   // [표정·모션 설정] — C4a에서 [캐릭터 가져오기] 줄로
            _confirmRow = card.Find("CharacterConfirm")?.gameObject;
            _confirmText = card.Find("CharacterConfirm/ConfirmText")?.GetComponent<TMP_Text>();
            _confirmOk = Btn("CharacterConfirm/ConfirmOk"); _confirmCancel = Btn("CharacterConfirm/ConfirmCancel");
            _statusRow = card.Find("CharacterStatus")?.gameObject;
            _status = _statusRow != null ? _statusRow.GetComponentInChildren<TMP_Text>(true) : null;
            _deleteLabel = _delete != null ? _delete.GetComponentInChildren<TMP_Text>(true) : null;
            if (_deleteLabel != null) _deleteLabelColor = _deleteLabel.color;
            // 3D 행은 캐릭터 카드 바로 아래 '3D 캐릭터 보기' 카드에 있다(같은 Content의 형제 — 캐릭터 앱 C4a)
            _viewCard = card.parent != null ? card.parent.Find(OpenMascotAI.Settings.SettingsLayoutSpec.CharacterViewCardId) : null;
            _lightRow = _viewCard != null ? _viewCard.Find("LightIntensity") : null; _light = _lightRow?.GetComponentInChildren<Scrollbar>(true);
            _pitchRow = _viewCard != null ? _viewCard.Find("CameraPitch") : null; _pitch = _pitchRow?.GetComponentInChildren<Scrollbar>(true);
            _yawRow = _viewCard != null ? _viewCard.Find("CameraYaw") : null; _yaw = _yawRow?.GetComponentInChildren<Scrollbar>(true);
            // 필수 검사에는 넣지 않는다 — 베이크 전 씬과의 호환(경고만).
            if (_light == null || _pitch == null || _yaw == null)
                Debug.LogWarning("[CharacterCard] 3D 보기 카드(CharacterViewCard) 또는 그 슬라이더 행 없음 — SettingsLayoutBaker 재실행 필요");
            if (_select == null || _quality == null || _import == null || _delete == null || _openFolder == null || _mapping == null || _status == null)
            { Debug.LogError("[CharacterCard] 카드 위젯 결손 — 베이커(CharacterUiBaker) 미실행? 배선 중단"); enabled = false; return; }

            _select.onValueChanged.AddListener(OnSelect);
            Widgets.UiTextRole.Mark(_select.gameObject, Widgets.UiTextRole.Kind.UserData);   // 캐릭터 이름 = 사용자 데이터(글 쏟기가 건너뛴다, 스펙 2026-10-16 §10-1)
            _quality.onValueChanged.AddListener(OnQuality);
            _import.onClick.AddListener(OnImport);
            _delete.onClick.AddListener(OnDeleteOrRestore);
            _openFolder.onClick.AddListener(OnOpenFolder);
            _mapping.onClick.AddListener(OnOpenMapping);
            _confirmOk?.onClick.AddListener(OnConfirmOk);
            _confirmCancel?.onClick.AddListener(() => { _failedLoadId = null; if (_confirmRow != null) _confirmRow.SetActive(false); });
            _light?.onValueChanged.AddListener(OnLight);
            _pitch?.onValueChanged.AddListener(OnPitch);
            _yaw?.onValueChanged.AddListener(OnYaw);
            // 리셋 버튼은 슬라이더 값을 기본값으로 "알림과 함께" 되돌리기만 한다 —
            // 그러면 위 핸들러가 그대로 돌아 상태 저장·드라이버 반영·스프링본 리셋·바운즈 재캡처가
            // 전부 재사용된다. 리셋 전용 경로를 따로 만들면 그중 하나를 빠뜨리기 쉽다.
            WireReset(_lightRow, _light, CharacterUiModel.LightToSlider(DefaultLight));
            WireReset(_pitchRow, _pitch, CharacterUiModel.PitchToSlider(0f));
            WireReset(_yawRow, _yaw, CharacterUiModel.YawToSlider(0f));
            _onChanged = _ => Refresh();
            _host.CharacterChanged += _onChanged;
            Refresh();
        }

        /// <summary>카드 기준 상대 경로의 Button(없으면 null).</summary>
        Button Btn(string path) => _card.Find(path)?.GetComponent<Button>();
        /// <summary>CharacterChanged 구독 해제 + 디바운스 중이던 3D 뷰 저장을 확정한다(자동 기록 — SaveAuto, D22).</summary>
        void OnDestroy()
        {
            if (_host != null && _onChanged != null) _host.CharacterChanged -= _onChanged;
            if (_viewSaveDirty) { _viewSaveDirty = false; OpenMascotAI.Settings.SettingsService.SaveAuto(); }   // 디바운스 중이던 3D 뷰 값 확정
        }

        /// <summary>3D 뷰 슬라이더의 디바운스 저장 — 마지막 조작 뒤 ViewSaveDebounce가 지나면 settings.json에 1회 기록.
        /// 슬라이더 조작은 자동 기록이라 SaveAuto — settings.json을 못 읽은 세션이면 실파일을 덮지 않는다(D22).</summary>
        void Update()
        {
            if (_viewSaveDirty && Time.unscaledTime >= _viewSaveDue)
            {
                _viewSaveDirty = false;
                if (!OpenMascotAI.Settings.SettingsService.SaveAuto() && !OpenMascotAI.Settings.SettingsService.LoadedFromFallback)
                    Debug.LogWarning("[CharacterCard] 3D 뷰 설정 저장 실패");
            }
        }

        /// <summary>목록·선택·품질·버튼 상태 재동기화(설정창 열 때·교체 후 호출).</summary>
        public void Refresh()
        {
            if (_host == null || _select == null) return;
            var entries = _host.Library != null ? _host.Library.Scan() : new System.Collections.Generic.List<CharacterEntry>();
            var currentId = _host.Current != null ? _host.Current.Id : "";
            _options = CharacterUiModel.BuildCharacterOptions(entries, currentId);
            _suppress = true;
            _select.ClearOptions(); _select.AddOptions(_options.Labels); _select.SetValueWithoutNotify(_options.SelectedIndex); _select.RefreshShownValue();
            var q = _host.Current != null && _host.Current.Manifest != null ? _host.Current.Manifest.TextureQuality : TextureQuality.Original;
            _quality.SetValueWithoutNotify(CharacterUiModel.TextureQualityToIndex(q)); _quality.RefreshShownValue();
            _suppress = false;
            // [삭제] 자리 — 기본 캐릭터이거나 캐릭터를 하나도 불러오지 못했으면 [처음 상태로 되돌리기](부팅 알림이 이 버튼을 누르라고 한다 — C4a 검토 후속)
            bool restore = RestoreCase();
            if (_deleteLabel != null)
            {
                _deleteLabel.text = CharacterUiModel.DeleteButtonLabel(restore);
                // 지우기는 되돌릴 수 없는 일이라 빨강(공통 §6-2), 처음 상태로 되돌리기는 씬의 평소 색(스펙 §3-1 — '삭제(빨강)')
                _deleteLabel.color = restore ? _deleteLabelColor : OpenMascotAI.Layout.UiTheme.Danger;
            }
            if (_confirmRow != null) _confirmRow.SetActive(false);
            _failedLoadId = null;   // 확인 줄을 접었다 — 불러오지 못한 캐릭터를 지울지 묻던 것도 끝난다(K-4)
            // 3D 전용 행 표시/값 동기화 — 2D면 접는다(스펙 2026-08-17 §4.7·§5).
            bool is3d = _host.Current != null && _host.Current.Kind == CharacterKind.Vrm;
            // 상황 카드(3D일 때만 — '3D 캐릭터 보기' 카드째) — 단계 표지와 합친다(SettingsUi.SettingLevelTag, 스펙 2026-10-16 §4-5)
            if (_viewCard != null) SettingsUi.SettingLevelTag.SetContext(_viewCard.gameObject, is3d);
            if (is3d)
            {
                var st = CurrentState();
                if (st != null)
                {
                    _light?.SetValueWithoutNotify(CharacterUiModel.LightToSlider(st.lightIntensity));
                    _pitch?.SetValueWithoutNotify(CharacterUiModel.PitchToSlider(st.cameraPitch));
                    _yaw?.SetValueWithoutNotify(CharacterUiModel.YawToSlider(st.cameraYaw));
                }
            }
            SetBusy(_host.IsLoading);
            // 텍스처 품질은 Live2D 전용 — 3D면 잠근다(로드 중이면 SetBusy가 이미 잠갔다).
            if (!_host.IsLoading) _quality.interactable = !is3d;
        }

        /// <summary>[삭제] 자리가 '처음 상태로 되돌리기'인가 — 캐릭터가 없거나 기본 캐릭터(규칙은 CharacterUiModel.IsRestoreCase).</summary>
        bool RestoreCase()
        {
            var cur = _host.Current != null ? _host.Current.Entry : null;
            return CharacterUiModel.IsRestoreCase(cur != null, cur != null && cur.IsDefault);
        }

        /// <summary>로드·가져오기 중 카드 전체를 잠그고 상태줄 문구를 갱신한다(busy=false면 풀고 마지막 오류를 보여 준다).</summary>
        void SetBusy(bool busy)
        {
            foreach (var s in new Selectable[] { _select, _quality, _import, _delete, _openFolder, _mapping, _light, _pitch, _yaw }) if (s != null) s.interactable = !busy;
            ShowStatus(CharacterUiModel.StatusText(busy, _lastError));
        }

        /// <summary>
        /// 상태 줄 글을 바꾸고, 글이 있을 때만 줄을 보인다(캐릭터 앱 C4a — 기본 보기에서 캐릭터 카드 아래 빈 줄 자리를 없앤다, C2 계획이 미룬 것). 기본 줄이라
        /// 단계 표지가 없어 SetContext가 바로 SetActive한다(투명 창 알파 0 프레임 금지). 보임이 바뀔 때만 부른다 — 가져오기 진행률은 파일마다 글을 바꾼다.
        /// </summary>
        void ShowStatus(string text)
        {
            if (_status != null) _status.text = text ?? "";
            bool show = !string.IsNullOrEmpty(text);
            if (_statusRow != null && SettingsUi.SettingLevelTag.IsContextVisible(_statusRow) != show) SettingsUi.SettingLevelTag.SetContext(_statusRow, show);
        }

        /// <summary>실패 알림(CharacterAlert — 제목 = 하려던 일, 본문 = 무슨 일인지 + 할 일, 이유 원문 = '▸ 자세히')을 띄우고 상태 줄에 본문을 남긴다.</summary>
        void ShowFailure(CharacterUiModel.CardFailure failure, string reason)
        {
            _lastError = CharacterUiModel.FailureBody(failure, reason);
            CharacterAlert.Show(CharacterUiModel.FailureTitle(failure), _lastError, CharacterUiModel.FailureDetail(failure, reason));
        }

        /// <summary>선택 드롭다운 변경 — 현재와 다른 캐릭터를 골랐을 때만 교체를 시작한다.</summary>
        void OnSelect(int index)
        {
            if (_suppress || index < 0 || index >= _options.Ids.Count) return;
            var id = _options.Ids[index];
            if (_host.Current != null && id == _host.Current.Id) return;
            Switch(id);
        }

        /// <summary>id 캐릭터로 비동기 교체 — 카드를 잠그고, 이전 캐릭터의 위치/배율을 먼저 확정한 뒤 완료 콜백에서 Refresh(실패면 알림).</summary>
        void Switch(string id)
        {
            _lastError = ""; SetBusy(true);
            if (_scale != null) _scale.FlushSave();     // 이전 캐릭터의 위치/배율 확정(디바운스 중이던 값) — Unity null 검사
            _host.SwitchTo(id, (ok, err) =>
            {
                if (!ok) ShowFailure(CharacterUiModel.CardFailure.Switch, err);
                Refresh();
                if (!ok) OfferDeleteFailed(id, err);   // Refresh가 확인 줄을 접으므로 그 뒤에 묻는다
            });
        }

        /// <summary>
        /// 불러오지 못한 캐릭터를 지울지 확인 줄로 묻는다(점검 2026-11-17 K-4) — 가져온 뒤(또는 목록에서 골랐을 때) 불러오기에 실패한 캐릭터는 지금 캐릭터가 되지 못해
        /// [삭제](지금 캐릭터를 지운다)로는 지울 수 없고 목록에 계속 남았다. 기본 캐릭터·지금 캐릭터·폴더가 없는 것·'다른 캐릭터를 불러오는 중'이라 거절된 것은 묻지 않는다.
        /// 답은 OnConfirmOk가 _failedLoadId로 받는다.
        /// </summary>
        void OfferDeleteFailed(string id, string err)
        {
            if (_confirmRow == null || err == CharacterHost.BusyMessage) return;
            if (!CharacterUiModel.CanOfferDeleteAfterLoadFailure(id, _host.Current != null ? _host.Current.Id : "")) return;
            var entry = _host.Library != null ? _host.Library.Get(id) : null;
            if (entry == null) return;
            _failedLoadId = id;
            if (_confirmText != null) _confirmText.text = CharacterUiModel.LoadFailedDeleteConfirmText(entry.DisplayName);
            var okLabel = _confirmOk != null ? _confirmOk.GetComponentInChildren<TMP_Text>(true) : null;
            if (okLabel != null) okLabel.text = CharacterUiModel.ConfirmOkLabel(false);
            _confirmRow.SetActive(true);
        }

        /// <summary>불러오지 못한 캐릭터의 폴더와 저장 상태를 지운다(K-4 — 지금 캐릭터는 그대로라 교체가 필요 없다). 실패하면 삭제 실패 알림.</summary>
        void DeleteFailedCharacter(string id)
        {
            if (!_host.Library.Delete(id, out var derr)) ShowFailure(CharacterUiModel.CardFailure.Delete, derr);
            else if (OpenMascotAI.Settings.SettingsService.Current != null)
            {
                OpenMascotAI.Settings.SettingsService.Current.RemoveCharacterState(id);
                // 삭제에 딸린 정리라 자동 기록(SaveAuto, D22) — OnConfirmOk의 삭제와 같은 규칙
                if (!OpenMascotAI.Settings.SettingsService.SaveAuto() && !OpenMascotAI.Settings.SettingsService.LoadedFromFallback)
                    Debug.LogWarning("[CharacterCard] settings.json 저장 실패 — 삭제한 캐릭터 상태가 남을 수 있습니다: " + id);
            }
            Refresh();
        }

        /// <summary>텍스처 품질 드롭다운 변경 — 매니페스트에 저장한 뒤 현재 캐릭터를 재로드한다(Live2D 전용, 값이 같으면 무시).</summary>
        void OnQuality(int index)
        {
            if (_suppress || _host.Current == null) return;
            var q = CharacterUiModel.TextureQualityFromIndex(index);
            var m = _host.Current.Manifest;
            if (m == null || m.TextureQuality == q) return;
            m.TextureQuality = q;
            if (!m.Save(_host.Current.Entry.Dir))
            {
                // 본문 + '▸ 자세히'(캐릭터 이름·파일 경로 — 캐릭터 앱 C8, 스펙 §7)
                CharacterAlert.Show(Loc.T("저장 실패"), CharacterUiModel.ManifestSaveFailedBody, CharacterUiModel.ManifestSaveFailedDetail(m.displayName, _host.Current.Entry.Dir));
                return;
            }
            _lastError = ""; SetBusy(true);
            _host.ReloadCurrent((ok, err) => { if (!ok) ShowFailure(CharacterUiModel.CardFailure.Reload, err); Refresh(); });
        }

        // ── 3D 뷰 슬라이더: 즉시 반영 + 디바운스 저장 ──
        // 세 핸들러의 공통 순서: 원본 스냅숏(취소 대비) → CharacterState 갱신 → VrmDriver 즉시 반영 → (회전이면 바운즈 재캡처) → 저장 예약.
        /// <summary>조명 세기 슬라이더 변경.</summary>
        void OnLight(float t) { var st = CurrentState(); if (st == null) return; RememberViewOriginal(st); st.lightIntensity = CharacterUiModel.LightFromSlider(t); Driver?.SetLightIntensity(st.lightIntensity); StageViewSave(); }
        /// <summary>카메라 피치(상하 기울기) 슬라이더 변경.</summary>
        void OnPitch(float t) { var st = CurrentState(); if (st == null) return; RememberViewOriginal(st); st.cameraPitch = CharacterUiModel.PitchFromSlider(t); Driver?.SetTilt(st.cameraPitch); RecaptureBounds(); StageViewSave(); }
        /// <summary>카메라 요(좌우 회전) 슬라이더 변경.</summary>
        void OnYaw(float t) { var st = CurrentState(); if (st == null) return; RememberViewOriginal(st); st.cameraYaw = CharacterUiModel.YawFromSlider(t); Driver?.SetYaw(st.cameraYaw); RecaptureBounds(); StageViewSave(); }

        /// <summary>이번 설정창 세션에서 처음 만지는 캐릭터면 원래 뷰 값을 스냅숏에 남긴다(취소 시 원복용, 중복 호출 무해).</summary>
        void RememberViewOriginal(OpenMascotAI.Settings.CharacterState st) => _viewSnapshot.Capture(st);

        /// <summary>
        /// 설정창을 열 때 — 이전 세션의 스냅숏과 실패 글을 버린다(실패는 그때 알림으로 보였다 — 다시 연 창의 상태 줄에 지난 실패가 남지 않게, C4a 검토 후속).
        /// </summary>
        public void BeginSettingsSession()
        {
            _viewSnapshot.Clear();
            _lastError = "";
            if (_host != null && !_host.IsLoading) ShowStatus(CharacterUiModel.StatusText(false, _lastError));
        }

        /// <summary>확인으로 닫을 때 — 편집한 값을 그대로 확정하므로 스냅숏만 버린다.</summary>
        public void CommitSettingsSession() => _viewSnapshot.Clear();

        /// <summary>
        /// 이번 설정창 세션에서 3D 뷰(회전·조명)를 연 시점과 다르게 바꿨는가(C3) — 이 값은 Current에 바로 쓰이지만 취소하면 되돌아가므로
        /// 설정창 하단의 "저장하지 않은 변경이 있어요"·닫기 확인 카드에 들어간다(SettingsSaveStatusView). 원래 자리로 돌려놓았으면 false.
        /// </summary>
        public bool HasPendingViewEdits => _viewSnapshot.Differs(OpenMascotAI.Settings.SettingsService.Current);

        /// <summary>
        /// 취소·✕로 닫을 때 — 설정창을 연 시점의 뷰 값으로 되돌린다.
        /// 디스크까지 되돌린다: 조작 중 디바운스 저장(0.5초)이 이미 파일에 값을 남겼을 수 있고,
        /// 취소했는데 파일에는 남아 있으면 다음 실행에서 되살아난다.
        /// </summary>
        public void RevertSettingsSession()
        {
            if (_viewSnapshot.Count == 0) return;

            OpenMascotAI.Settings.SettingsService.EnsureInitialized();
            _viewSnapshot.RestoreInto(OpenMascotAI.Settings.SettingsService.Current);

            // 화면에 떠 있는 캐릭터에 즉시 재적용 + 슬라이더 동기화.
            var live = CurrentState();
            if (live != null && Driver != null)
            {
                Driver.SetTilt(live.cameraPitch);
                Driver.SetYaw(live.cameraYaw);
                Driver.SetLightIntensity(live.lightIntensity);
                RecaptureBounds();
            }
            Refresh();

            // 대기 중이던 디바운스 저장은 취소 전 값을 쓰므로 버리고, 되돌린 값으로 다시 저장한다.
            // 취소는 저장 의도가 아니다 — 자동 기록(SaveAuto, D22): 못 읽은 세션이면 디바운스 저장도 건너뛰었으니 파일은 이미 원래 값이다.
            _viewSaveDirty = false;
            if (!OpenMascotAI.Settings.SettingsService.SaveAuto() && !OpenMascotAI.Settings.SettingsService.LoadedFromFallback)
                Debug.LogWarning("[CharacterCard] 3D 뷰 설정 원복 저장 실패");
        }
        /// <summary>현재 캐릭터의 저장 상태(CharacterState). 캐릭터가 없으면 null.</summary>
        OpenMascotAI.Settings.CharacterState CurrentState()
        {
            if (_host?.Current == null) return null;
            OpenMascotAI.Settings.SettingsService.EnsureInitialized();
            return OpenMascotAI.Settings.SettingsService.Current.CharacterState(_host.Current.Id);
        }
        /// <summary>현재 캐릭터가 3D(VRM)일 때의 드라이버. 2D·미로드면 null — 호출부는 ?. 로 건너뛴다.</summary>
        OpenMascotAI.Characters.Vrm.VrmDriver Driver => _host?.Current != null && _host.Current.Kind == CharacterKind.Vrm ? _host.Current.VrmDriver : null;
        /// <summary>CharacterState.lightIntensity 기본값. 회전 기본값 0°와 달리 1.0이라 상수로 둔다.</summary>
        const float DefaultLight = 1f;

        /// <summary>슬라이더 행의 리셋 버튼을 찾아 기본값 복귀에 배선한다. 버튼이 없으면(구 씬) 조용히 넘어간다.</summary>
        void WireReset(Transform row, Scrollbar slider, float defaultSliderValue)
        {
            if (row == null || slider == null) return;
            var btn = row.Find("ResetButton")?.GetComponent<Button>();
            if (btn == null) return;
            btn.onClick.AddListener(() => slider.value = defaultSliderValue);
        }

        /// <summary>
        /// 회전 뒤 정리 — 스프링본 초기화 + 고정 바운즈 재캡처.
        ///
        /// 회전은 틸트 피벗을 돌려 모든 본을 순간이동시킨다. 드래그 종료(CharacterDragController)와
        /// 위치 복구(SaveController)가 이미 쓰는 짝이며, 회전만 바운즈 재캡처 절반만 하고 있었다 —
        /// 머리카락이 튕기는 중에 바운즈를 잡으면 값이 부풀고 위성 UI가 어긋난다(2026-08-18 이력).
        /// 회전 범위를 ±90°/±180°로 넓히면서 충격량이 커져 더 크게 드러난다(2026-08-19).
        /// </summary>
        void RecaptureBounds()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            var current = gm.CharacterHost != null ? gm.CharacterHost.Current : null;
            if (current != null && current.Kind == CharacterKind.Vrm) current.VrmDriver?.ResetSpringBones();
            var b = gm.GetComponent<CharacterScreenBoundsProvider>();
            if (b != null) b.RecaptureStable();
        }
        /// <summary>3D 뷰 값 저장을 ViewSaveDebounce 뒤로 예약한다(Update가 실제 저장, 연속 조작은 마지막 한 번만 기록).</summary>
        void StageViewSave() { _viewSaveDirty = true; _viewSaveDue = Time.unscaledTime + ViewSaveDebounce; }

        /// <summary>[캐릭터 가져오기] — 파일 대화상자(앱 창을 소유자로)로 model3.json/.vrm을 고르면 워커 스레드 복사 뒤 그 캐릭터로 교체한다.</summary>
        void OnImport()
        {
            // 앱 창은 HWND_TOPMOST — 소유자 없는 대화상자는 설정창 뒤에 깔려 앱이 멈춘 것처럼 보인다.
            // 소유자를 지정해 z순서를 보장하고, 최상위·클릭스루도 잠시 풀었다가 되돌린다.
            var app = GameManager.Instance != null ? GameManager.Instance.TransparentApp : null;
            var owner = app != null ? app.HWnd : System.IntPtr.Zero;
            if (app != null) app.EnableInteractionForDialog();          // 최상위/클릭스루 해제(플레이어 빌드에서만 동작)
            string[] picked;
            try { picked = WindowsFileBrowser.ShowDialog(CharacterUiModel.ImportDialogTitle, CharacterUiModel.ImportDialogFilter, "json", null, owner); }
            finally { if (app != null && owner != System.IntPtr.Zero) app.SetWindows(); }   // 최상위·클릭스루 상태 복원
            if (picked == null || picked.Length == 0) return;
            // 복사는 워커 스레드에서 돈다 — 그동안 카드를 잠그고 진행률을 상태줄에 보여 준다.
            _lastError = ""; SetBusy(true);
            _host.ImportAsync(picked[0],
                (d, t) => ShowStatus(t > 0 ? Loc.F("복사 중… {0}/{1}", d, t) : Loc.T("복사 중…")),
                r =>
                {
                    if (!r.Success) { ShowFailure(CharacterUiModel.CardFailure.Import, r.Error); Refresh(); return; }
                    Switch(r.Entry.Id);   // 가져온 캐릭터로 곧바로 교체(Switch가 다시 잠그고 끝나면 Refresh)
                });
        }

        /// <summary>
        /// [삭제]/[처음 상태로 되돌리기] — 바로 실행하지 않고 확인 행을 켠다(문구·확인 버튼 라벨은 되돌리기 경우인지로 갈린다 — CharacterUiModel.IsRestoreCase: 캐릭터를
        /// 하나도 불러오지 못했을 때도 되돌리기다, C4a 검토 후속).
        /// </summary>
        void OnDeleteOrRestore()
        {
            if (_confirmRow == null) return;
            _failedLoadId = null;   // [삭제]를 직접 눌렀다 — 확인 줄은 지금 캐릭터의 것이다(K-4)
            bool restore = RestoreCase();
            var cur = _host.Current != null ? _host.Current.Entry : null;
            if (_confirmText != null) _confirmText.text = CharacterUiModel.ConfirmText(restore, cur != null ? cur.DisplayName : "");
            var okLabel = _confirmOk != null ? _confirmOk.GetComponentInChildren<TMP_Text>(true) : null;
            if (okLabel != null) okLabel.text = CharacterUiModel.ConfirmOkLabel(restore);
            _confirmRow.SetActive(true);
        }

        /// <summary>
        /// 확인 행의 [확인] — 되돌리기 경우(기본 캐릭터, 또는 캐릭터를 하나도 불러오지 못한 채 — 부팅 알림의 할 일)면 앱에 든 원본으로 되돌린 뒤 기본 캐릭터를 불러오고,
        /// 아니면 기본 캐릭터로 먼저 교체한 뒤 폴더와 저장 상태를 지운다.
        /// </summary>
        void OnConfirmOk()
        {
            if (_confirmRow != null) _confirmRow.SetActive(false);
            // 불러오지 못한 캐릭터를 지울지 물은 확인 줄이었다 — 지금 캐릭터가 아니라 그 캐릭터를 지운다(K-4)
            if (_failedLoadId != null)
            {
                var failedId = _failedLoadId;
                _failedLoadId = null;
                DeleteFailedCharacter(failedId);
                return;
            }
            if (RestoreCase())
            {
                if (!_host.Library.RestoreDefault(out var err)) { ShowFailure(CharacterUiModel.CardFailure.Restore, err); Refresh(); return; }
                Switch(CharacterPaths.DefaultId);
                return;
            }
            var id = _host.Current.Entry.Id;
            // 삭제 대상이 현재 캐릭터 → 먼저 기본 캐릭터(CharacterPaths.DefaultId)로 교체한 뒤 폴더 삭제(스펙 §6.2)
            _lastError = ""; SetBusy(true);
            if (_scale != null) _scale.FlushSave();
            _host.SwitchTo(CharacterPaths.DefaultId, (ok, err) =>
            {
                if (!ok) { ShowFailure(CharacterUiModel.CardFailure.DeleteSwitch, err); Refresh(); return; }
                if (!_host.Library.Delete(id, out var derr)) ShowFailure(CharacterUiModel.CardFailure.Delete, derr);
                else if (OpenMascotAI.Settings.SettingsService.Current != null)
                {
                    OpenMascotAI.Settings.SettingsService.Current.RemoveCharacterState(id);
                    // 저장 실패는 조용히 넘기면 지운 캐릭터의 상태가 settings.json에 남는다.
                    // 삭제에 딸린 정리라 자동 기록(SaveAuto, D22) — 못 읽은 세션이면 남은 상태 한 줄보다 실파일을 지키는 쪽이 낫다.
                    if (!OpenMascotAI.Settings.SettingsService.SaveAuto() && !OpenMascotAI.Settings.SettingsService.LoadedFromFallback)
                        Debug.LogWarning("[CharacterCard] settings.json 저장 실패 — 삭제한 캐릭터 상태가 남을 수 있습니다: " + id);
                }
                Refresh();
            });
        }

        /// <summary>[캐릭터 폴더 열기](고급) — 현재 캐릭터 폴더를 탐색기로 연다.</summary>
        void OnOpenFolder()
        {
            if (_host.Current == null) return;
            var dir = _host.Current.Entry.Dir;
            if (!Directory.Exists(dir)) return;
            // 탐색기 창이 최상위 전체 화면(메인 창) 아래 깔리지 않게 최상위를 먼저 내린다(ExternalLinks, K3 후속 — 설정창을 닫거나 포커스가 돌아오면 되돌린다).
            OpenMascotAI.GUI.Widgets.ExternalLinks.BeforeExternalWindow();
            // 폴더를 셸의 '열기'로 연다(자비스 도구와 같은 창구 ShellLaunch — 실빌드는 ShellExecuteW) — Application.OpenURL(file:///)은 기본 브라우저가
            // 가로채 폴더 대신 탭이 열리는 환경이 있다. 전에는 Process.Start("explorer.exe", …)였는데 IL2CPP 실빌드에는 그 경로(UseShellExecute)가 없어
            // 늘 예외로 떨어져 아래 폴백으로만 열렸다(점검 2026-11-17 K-20). 설정을 넘기지 않으므로 셸 게이트는 걸리지 않는다(폴더 열기). 실패 시에만 구 경로로 폴백.
            var opened = OpenMascotAI.Jarvis.Tools.ShellLaunch.OpenDocument(dir, null);
            if (!opened.Ok)
            {
                Debug.LogWarning("[CharacterCard] 폴더 열기 실패 — OpenURL 폴백: " + opened.Error + " " + opened.Output);
                Application.OpenURL("file:///" + dir.Replace('\\', '/'));
            }
        }

        /// <summary>[표정·모션 설정] — 표정·모션 설정 창을 켠다. 저장된 위치가 없는 첫 열기면 설정창 오른쪽 옆에 붙이고 화면 안으로 클램프한다.</summary>
        void OnOpenMapping()
        {
            if (_mappingPanel == null || _host.Current == null) return;
            var drag = _mappingPanel.GetComponent<DraggableWindow>();
            // 저장된 위치가 있는지는 켜기 **전에** 본다 — 순서상 차이는 없지만(OnEnable의
            // 복원 경로는 읽기 전용) 의도를 분명히 한다.
            var key = drag != null && !string.IsNullOrEmpty(drag.PrefsKeyPrefix) ? drag.PrefsKeyPrefix : "Win_CharMap";
            var saved = OpenMascotAI.Settings.SettingsService.Current?.FindWindow(key);
            var firstOpen = saved == null || !saved.hasPos;
            // 켜기만 한다 — 형제 순서는 DraggableWindow.OnEnable → RaiseWithinBoundary가
            // Dimmers/LockPanel 아래 경계를 지켜 정리한다. 여기서 SetAsLastSibling을 하면
            // 그 경계를 넘어 팝업·잠금 화면 위로 창이 올라간다.
            _mappingPanel.SetActive(true);            // WindowAnimator.OnEnable → Show
            // 첫 열기: 설정창 오른쪽 옆에 붙여 둔다(씬 기본 위치는 설정창과 정확히 겹친다).
            // 두 창 모두 같은 캔버스 아래 중앙 앵커(0.5,0.5)·중앙 피벗이라 anchoredPosition 산술이 그대로 성립한다.
            // 창 배율(C15): 화면에 그려지는 폭은 rect × 그 창의 배율이라 거리도 배율을 곱한 반폭의 합이다(WindowScaleRule.SideBySideOffset — 배율 1이면 예전 식).
            if (firstOpen && _settingsWindow != null)
            {
                var mapRt = (RectTransform)_mappingPanel.transform;
                var settingsDrag = _settingsWindow.GetComponent<DraggableWindow>();
                float gap = OpenMascotAI.Layout.WindowScaleRule.SideBySideOffset(
                    _settingsWindow.rect.width, settingsDrag != null ? settingsDrag.UiScale : 1f,
                    mapRt.rect.width, drag != null ? drag.UiScale : 1f, 12f);
                mapRt.anchoredPosition = _settingsWindow.anchoredPosition + new Vector2(gap, 0f);
                drag?.ClampNowToScreen();   // 화면이 좁으면 오른쪽으로 밀린 만큼 되돌린다
            }
        }
    }
}
