# 서버 그래픽카드 카드 — 배치 수정·부하율·용도 태그 설계 (2026-09-09)

## 1. 배경과 목표

설정 → 서버 탭은 5초마다 `monitoring` op를 보내 GPU 목록(이름·VRAM 총량·사용량)을
받고, `Vram.prefab`을 런타임에 Content에 끼워 넣어 GPU마다 한 행씩 그린다
(`SaveController.OnMonitoringGuiServer`). 2026-09-09 실측(RTX A6000 1장)에서 두 결함이
확인됐다.

- **배치**: 프리팹 루트에 LayoutElement가 없어 높이 제어형 VLG(2026-08-20 설정 탭
  재구조화) 안에서 높이 0으로 접힌다. 위쪽 앵커의 "GPU 0 · 45830 / 48565MB" 줄과
  아래쪽 앵커의 "NVIDIA RTX A6000" 줄이 형제 인덱스 7 자리(두 번째 카드 뒤)에서
  카드 밖으로 튀어나와 "서버 설정 적용" 행과 겹치고, 카드가 아니라 Content 직속이라
  왼쪽 여백도 다른 행과 다르다.
- **색**: VRAM 사용률 80% 이상이면 `UiTheme.Danger`(붉은색)로 바꾸는 옛 규칙이
  있다. LLM 서버는 모델을 VRAM에 올려 두는 것이 정상 상태라 거의 항상 붉게 나와
  경고로서 의미가 없다.

목표는 셋이다.

- **A. 배치·색 수정**: GPU 행을 "서버 그래픽카드" 카드 안에 높이 제어형으로 넣고,
  색은 본문 토큰으로 고정한다.
- **B. 부하율**: GPU마다 현재 부하율(%)을 서버가 측정해 함께 보낸다.
- **C. 용도 태그**: 어느 GPU를 LLM·TTS·감정분석·ASR이 쓰는지 서버 설정에서
  계산해 GPU마다 태그로 보여 준다.

성공 기준: 서버 탭을 열면 "서버 상태 확인" 카드 아래 "서버 그래픽카드" 카드에
GPU마다 두 줄 행("GPU 0 · NVIDIA RTX A6000 / 45.8 / 48.6 GB · 부하 37%", "LLM · TTS ·
감정분석")이 카드 여백에 맞춰 나오고, GPU 수가 달라져도 카드 높이가 따라간다.
붉은색은 어떤 사용률에서도 나오지 않는다. 구 클라이언트·구 서버 조합에서도 기존
필드만으로 종전과 같이 동작한다.

## 2. 확정 결정 사항

| 결정 | 선택 | 근거 |
|---|---|---|
| 표시 범위 | 부하율 + 용도 태그 (용도별 VRAM은 범위 밖) | 사용자 결정. 프로세스별 메모리 카운터는 서버 작업량이 커서 다음 단계로 |
| 배치 | 별도 카드 "서버 그래픽카드", 서버 상태 확인 카드 바로 아래 | 사용자 결정. GPU 수만큼 행이 늘어도 카드 높이가 따라감 |
| 부하 측정 | Windows PDH `\GPU Engine(*)\Utilization Percentage` / Linux NVIDIA NVML `nvmlDeviceGetUtilizationRates` / Linux AMD sysfs `gpu_busy_percent` | 기존 `vram_usage` 제공자와 같은 플랫폼 분기. 벤더 무관. 작업 관리자와 같은 값 |
| 부하 집계(Windows) | LUID별로 엔진 종류(engtype)마다 pid·엔진 합산 → 엔진 종류 중 최댓값, 0~100 정수 | 작업 관리자 GPU 전체 값과 같은 정의. 엔진 전부를 더하면 100을 넘음 |
| 측정 불가 | wire에서는 `gpu_load = -1`(`gpu_used`도 동일), 클라는 부하 표기를 생략 | 첫 폴링(PDH 비율 카운터는 두 번째 수집부터 유효)·미지원 벤더에서 0%로 오인하지 않게. **null은 못 쓴다** — Unity JsonUtility는 JSON null을 int 필드에 0으로 쓴다(EditMode 실측) |
| 자동(-1) 지정 | GPU 1장이면 그 GPU에 확정, 2장 이상이면 카드 아래 안내 줄 "자동 선택(기본 GPU): TTS · ASR" | 서버도 자식 프로세스가 실제로 잡은 장치를 모른다. 틀린 GPU에 붙이는 것보다 정직함 |
| 꺼진 기능 | 태그 없음 | TTS_MODE 0/2(끄기·CPU), FILTER_USE_GPU False, ASR_ENABLED False는 GPU를 안 씀 |
| 단위 | GB 소수 1자리, 1024 기준 ("44.8 / 47.4 GB") | MB 5자리는 읽기 어려움 |
| 색 | `UiTheme.TextPrimary`(1줄)·`UiTheme.TextSecondary`(2줄) 고정, 80% 규칙 삭제 | 사용자 결정 |
| 프로토콜 | 기존 필드 유지 + GPU 항목 `gpu_load`·`gpu_roles`, 최상위 `auto_roles` 추가 | JsonUtility는 없는 필드를 기본값으로 두므로 구 클라이언트·구 서버 조합 모두 안전 |
| 폴링 주기 | 5초 유지 | 변경 이유 없음 |

## 3. 서버

### 3-1. 부하 제공자 (`Core/hardware/vram_usage.py` 확장)

`get_metrics(devices) -> Tuple[List[Optional[int]], List[Optional[int]]]`를 추가한다.
첫 목록은 사용량(MB), 둘째는 부하(%)다. 기존 `get_usage_mb`는 `get_metrics(...)[0]`의
얇은 래퍼로 남긴다(호출부 호환).

Windows:

- 기존 PDH 쿼리에 카운터를 하나 더 단다(`\GPU Engine(*)\Utilization Percentage`,
  `_PDH_LOAD_COUNTER`). 한 폴링에 `PdhCollectQueryData`는 **한 번만** 부르고 두
  카운터의 배열을 각각 읽는다 — 비율 카운터는 두 수집 사이 간격으로 계산되므로
  메모리·부하를 따로 수집하면 간격이 수 ms가 되어 값이 무의미해진다.
- 인스턴스 이름 `pid_<n>_luid_0x<High>_0x<Low>_phys_<n>_eng_<n>_engtype_<종류>`를
  파싱한다(`_LUID_RE` 재사용 + `engtype_(\w+)$`). 순수 함수
  `_parse_pdh_load(items) -> Dict[luid_key, int]`: (luid, engtype)별 합산 → luid별
  최댓값 → `min(100, max(0, round(v)))`.
- 부하 카운터 추가 실패는 부하만 None으로 강등하고 메모리 카운터는 계속 쓴다
  (`_PDH_LOAD_UNAVAILABLE` 별도 캐시). 첫 수집 직후 `PdhGetFormattedCounterArrayW`는
  **`PDH_CSTATUS_INVALID_DATA(0xC0000BBA)`**(실측, RTX A6000/Win11 — 크기 조회는
  MORE_DATA로 통과하고 버퍼를 준 본 조회에서 난다)를 돌려준다. 문서상
  `PDH_INVALID_DATA(0xC0000BC6)`와 함께 "아직 없음"으로 보고 None을 내되 **쿼리를
  닫지 않는다** — 닫으면 매 폴링이 첫 수집이 되어 부하가 영원히 None이다.

Linux:

- NVIDIA: `_NVML_UUID_TO_HANDLE`로 `nvmlDeviceGetUtilizationRates(h).gpu`.
- AMD: `/sys/class/drm/card*/device/gpu_busy_percent`를 PCI 주소로 매칭
  (`_amdgpu_usage_by_pci`와 같은 경로 규칙).
- 그 외 None.

`gpu_info.get_all_vram_info`는 `get_metrics`를 써서 각 dict에 `gpu_load`를 채운다.
매니저(`config_service`)는 `gpu_total`만 비교하므로 영향 없다.

### 3-2. 용도 태그 (`Core/hardware/gpu_roles.py`, 신규·순수)

```python
ROLE_LLM, ROLE_TTS, ROLE_EMOTION, ROLE_ASR = "LLM", "TTS", "감정분석", "ASR"

def role_requests(cfg) -> List[Tuple[str, Optional[int]]]
def assign_roles(requests, gpu_ids: List[int]) -> Tuple[Dict[int, List[str]], List[str]]
```

- `role_requests`는 `server_config` 스냅샷에서 (역할, 지정 인덱스) 목록을 만든다.
  LLM은 `LLM.GPU_INDEX` CSV를 `backend_select._resolve_csv`와 같은 규칙(순서 보존·
  중복 제거·비정수 무시)으로 풀어 인덱스마다 하나씩, TTS는 `TTS_MODE == 1`일 때
  `TTS_GPU_INDEX`, 감정분석은 `FILTER_USE_GPU`일 때 `FILTER_GPU_INDEX`, ASR은
  `ASR_ENABLED`일 때 `ASR_GPU_INDEX`. 지정값 -1은 None(자동).
- `assign_roles`는 지정 인덱스가 `gpu_ids`에 있으면 그 GPU에, 없으면 버린다(경고
  없음 — 기동 쪽이 이미 경고한다). 자동은 `len(gpu_ids) == 1`이면 그 GPU에, 아니면
  `auto_roles`에 넣는다. 역할 순서는 LLM → TTS → 감정분석 → ASR 고정, 같은 GPU에
  같은 역할은 한 번만.
- 반환 태그는 표시 문자열 그대로다(클라는 가공하지 않고 " · "로 잇는다).

### 3-3. 응답 조립 (`Core/server/ws_loop.py`, `Core/server/app.py`)

`monitoring` 응답과 `/status`가 같은 헬퍼 `gpu_report()`를 쓴다:

```json
{"op": "monitoring",
 "gpus": [{"gpu_id": 0, "gpu_name": "...", "gpu_used": 45830, "gpu_total": 48565,
           "gpu_load": 37, "gpu_roles": ["LLM", "TTS"]}],
 "auto_roles": ["ASR"]}
```

`gpu_luid`·`gpu_uuid` 등 내부 매칭 키는 지금처럼 그대로 실려 나간다(변경 없음).
`gpu_used`·`gpu_load`의 None은 wire에서 -1로 바꾼다(§2 측정 불가 행).

## 4. 클라이언트

### 4-1. 프로토콜 모델 (`Server/ServerStatus.cs`)

`GpuInfo`에 `public int gpu_used = -1; public int gpu_load = -1;`(음수 = 미측정)과
`public string[] gpu_roles;`를, `MonitoringPacket`에 `public string[] auto_roles;`를
추가한다. JsonUtility는 필드 누락이면 기본값(-1)을 남기지만 JSON null은 0으로 쓴다
(EditMode 실측) — 그래서 서버가 -1을 보낸다. 이 동작을 EditMode 테스트로 고정한다.

### 4-2. 순수 포맷 (`Layout/GpuCardFormat.cs`, 신규·asmdef)

```csharp
public static string Title(int id, string name)            // "GPU 0 · NVIDIA RTX A6000"
public static string Usage(int usedMb, int totalMb, int loadPct) // "44.8 / 47.4 GB · 부하 37%" (load<0면 부하 생략, used<0면 "? / 47.4 GB")
public static string Roles(string[] roles)                  // "LLM · TTS" / 비면 "사용 중인 기능 없음"
public static string AutoNote(string[] autoRoles)           // "자동 선택(기본 GPU): TTS · ASR" / 비면 ""
```

GB 변환은 `mb / 1024f`를 소수 1자리(`F1`, InvariantCulture).

### 4-3. 베이크 (`Editor/ServerGpuCardBaker.cs`, 신규)

메뉴 `Tools/OpenMascotAI/Bake Server GPU Card`. 멱등.

- 서버 탭 Content에서 "서버 상태 확인" 카드를 찾아 그 바로 아래에 `GpuCard`
  (헤더 "서버 그래픽카드")를 복제·생성한다. CharacterUiBaker의 `CloneCard`·
  `MakeHeightDriven`과 같은 규약(카드 VLG childControlHeight, CSF 없음).
- 카드 안: `GpuList`(VLG childControlHeight, spacing 4)와 `AutoNote`(TMP, FontSmall,
  TextSecondary, 줄바꿈, 기본 비활성).
- `Vram.prefab`을 다시 굽는다: 루트 LayoutElement preferredHeight 60, 자식
  `Line1`(HLG: `Title` 왼쪽 TextPrimary FontBody, `Usage` 오른쪽 TextPrimary FontSmall
  말줄임 없음)·`Line2`(`Roles` TextSecondary FontSmall). 프리팹 루트의
  `GpuVramItemUI` 직렬화 필드는 새 TMP 3개(`titleText`·`usageText`·`rolesText`)로
  다시 배선한다. 배경 Image는 두지 않는다(카드 배경 위에 글자만 — 다른 설정 행과
  동일).
- `SettingController.gpuInfoParent`를 `GpuList`로 다시 배선하고, 새 필드
  `gpuAutoNote`에 `AutoNote`를 배선한다.
- SelfCheck: GpuCard가 서버 상태 확인 카드 바로 다음 형제, GpuList/AutoNote 존재,
  프리팹 루트 LayoutElement preferredHeight 60·TMP 3개 배선, gpuInfoParent ==
  GpuList.

### 4-4. 런타임 (`GUI/GpuVramItemUI.cs`, `Server/SaveController.cs`)

- `GpuVramItemUI.UpdateView(GpuInfo)`는 `GpuCardFormat`으로 세 TMP를 채운다.
  색 대입·80% 규칙·`ApplyDarkSkin`(민무늬 배경 교체 — 새 프리팹엔 배경이 없다)을
  삭제한다.
- `SaveController.OnMonitoringGuiServer(GpuInfo[] gpus, string[] autoRoles)`:
  풀링은 유지하고 `SetSiblingIndex(7)` 강제 삽입을 제거한다(부모가 GpuList라
  생성 순서 = 표시 순서). 행 갱신은 `gpus` 순서대로. `AutoNote`는
  `GpuCardFormat.AutoNote`가 비면 비활성, 아니면 텍스트 대입 후 활성.
- 빈 상태: `gpus.Length == 0`이면 `AutoNote`에 "서버 연결 후 표시됩니다"를 보여
  준다. 서버 미연결로 응답이 안 오는 동안은 마지막 값이 남는데, 연결 상태는 바로
  위 "서버 상태" 행이 보여 주므로 별도 처리하지 않는다.
- 호출부(`ServerClient.Protocol.cs`의 `OnMonitoring`)는 `auto_roles`를 함께 넘긴다.

## 5. 테스트

서버(pytest):

- `tests/hardware/test_gpu_roles.py`: 지정/자동/꺼짐/없는 인덱스/CSV 중복/1장 vs 2장.
- `tests/hardware/test_vram_usage.py` 확장: `_parse_pdh_load` (엔진 합산·종류별 최댓값·
  클램프·luid 아닌 이름 무시), 가짜 PDH로 `get_metrics`가 수집 1회에 두 배열을 내는
  것, 부하 카운터 추가 실패 시 메모리는 살고 부하만 None.
- `tests/server`: `monitoring` 응답에 `gpu_load`·`gpu_roles`·`auto_roles`가 실리는 것.

클라이언트(EditMode):

- `GpuCardFormatTests`: 네 포맷 함수 경계값(load -1, used -1, 빈 roles, GB 반올림).
- `GpuInfo` JSON 파싱: `"gpu_load": null`·필드 누락 → -1, `gpu_roles` 누락 → null.
- 베이커 SelfCheck(베이크 시 실행).

실측: 서버 탭 열기 → 카드 위치·두 줄 행·GB 단위·부하 % 갱신(LLM 응답 중 상승)·
붉은색 없음 → 창 폭 최소로 줄여도 겹침 없음.

## 6. 범위 밖

- 용도별 VRAM(프로세스 단위 메모리) — 다음 단계 후보.
- 웹 관리 UI(Ui/)의 GPU 표시 변경.
- 부하 이력 그래프.

## 7. 구현 기록 (2026-09-09)

- 서버: `vram_usage.get_metrics`(PDH GPU Engine·NVML·amdgpu), `gpu_roles`, `gpu_report`
  (None→-1 wire 계약) — `feature/server-gpu-card` 커밋 127346e~e556cd6. pytest 2057 통과.
- 클라: `GpuCardFormat`·`GpuVramItemUI`·`SaveController`·`ServerGpuCardBaker`
  (GpuCard·Vram.prefab 재베이크·SettingController 배선). EditMode 1670/1671(기준선 1건).
- 프로브 실측: 행 60·목록 124(2장)·카드 210·앞뒤 카드 간격 8, 겹침 없음.
- 실기 스모크(RTX A6000/Win11, `gpu_report()` 4회 1초 간격): 첫 폴링 `gpu_load=-1`,
  이후 16~17%. 태그 `["LLM","TTS","감정분석","ASR"]`(1장이라 자동 확정), `auto_roles=[]`.
- 실측으로 고친 것 둘: PDH 첫 수집 코드가 `0xC0000BBA`(§3-1), JsonUtility null→0(§2·§4-1).
- 남은 것: 사용자 실측 — 서버 탭 열기 → 카드 위치·GB 단위·부하 % 갱신(LLM 응답 중 상승)·
  붉은색 없음·창 폭 최소에서 겹침 없음.
