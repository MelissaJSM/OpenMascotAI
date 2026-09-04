# 자비스 전용(페르소나 없음) 공개 데이터셋·노트북 (2026-09-04)

사용자 요청: "컨셉용이 아니라 오직 자비스 모드용으로만 — 순정에 자비스 모드만 입힐 수 있는 LoRA를 따로, 다른 사용자들이
자유롭게 참고할 수 있게." 데이터셋 이름은 내가 정함: **`MelissaJ/OpenMascotAI_Jarvis`**. 노트북은 Qwen3.8·Gemma4 2종.

## 1. 결정

| 항목 | 결정 | 이유 |
|---|---|---|
| 원본 | 루시아 `tools` config(E 보강 후 5,495/322) | 히요리판은 id·구조가 같고 답변만 다르므로 하나면 충분 |
| `default`(대화) config | 없음 | 페르소나 없는 LoRA가 목적. 잡담 무호출은 `chat_with_tools`·`ambiguous`·`web_chat_neg` 1,039행이 담당 |
| system | `{{PERSONA}}` 자리표시자 + 서버 지시문 그대로 | 다른 사용자가 자기 프롬프트를 끼워 쓸 수 있게. 기본 치환값은 중립 비서 프롬프트(`NEUTRAL_PERSONA`) |
| 사용자 발화 | 호격("루시아야, ") 삭제, 마스코트 자신을 가리키는 이름 → "마스코트"(도구 인자·결과의 파일명도 동일), 사용자 이름 → "내" | 발화와 도구 인자가 어긋나면 모델이 헷갈린다(시험에서 `너리소스.zip` ↔ `루시아리소스.zip`로 실패) |
| 어시스턴트 발화 | 최종 답변·중간 답변 전부(6,263) + 표식이 든 한마디(215)를 **순정 Qwen3.8-27B**(LoRA 없음)로 재생성 | 표식 없는 답변도 루시아 말투(반말·애교)라 규칙 치환으로는 중립화 불가 |
| 도구 정의·tool_calls·도구 결과 | 불변(이름 치환 제외) | 클라이언트 문자열 재현 불변식 유지 |
| 생성 프롬프트 | `NEUTRAL_PERSONA` + `[자비스 모드]` + `[웹 검색]` + 답변 규칙(한두 문장·존댓말·호칭 없음·지어내지 않기·`final_brief`의 사실) + 대화 문맥(도구 결과 포함) + 호출된 도구 정의만 | 전체 카탈로그를 빼서 프롬프트를 500~3,000토큰으로 |
| 검증 | 하드: 표식·한자/가나·줄바꿈·길이(8~240)·마크다운·웃음 표기·규칙 문구 되읽기·"보고 대신 되묻기"·도구 재호출. 소프트: brief 숫자 누락(마지막 답변만) | 하드 실패는 최대 3회 재생성 후 행 제외, 소프트는 `judge_flags`에 기록하고 유지 |
| 서버 설정 | 순정(LoRA 없음), **MTP 끔**, 4슬롯 | MTP+4슬롯은 디코드 3~4 tok/s로 붕괴(4배 느림). MTP 끄면 2.4 s/행 |
| 홀드아웃 | E 보강 이후 상태라 배터리 발화 없음 | `validate.row_errors`를 assemble에서 재사용 |

## 2. 산출물

- 데이터셋: `MelissaJ/OpenMascotAI_Jarvis` — `tools` config(train/eval), README(한·영 요약, 형식·중립 프롬프트·노트북·제작 방법·한계·Apache-2.0).
- 노트북(`colab_finetune`): `Qwen38_Jarvis_unsloth_gguf.ipynb`, `Gemma4_Jarvis_unsloth_gguf.ipynb` — 루시아 자비스 노트북에서
  `make_jarvis_notebooks.py`로 생성. 바뀐 것: 제목·안내, `LORA_ADAPTER_NAME`(`jarvis_*`), `DATASET_NAME`, 페르소나 상수 →
  중립 프롬프트, 대화 데이터 경로 비활성화(`USE_BASE_DATA=False`, `base_dataset=None` 가드, tools 없으면 즉시 중단).
  학습 파라미터·마스킹·GGUF 변환·업로드 경로는 원본 그대로.
- 파이프라인: `devtools/dataset/step_j_jarvis_only.py`(build/generate/assemble/push, 재개 가능), `make_jarvis_notebooks.py`,
  테스트 `tests/test_dataset_jarvis_only.py`.

## 3. 범위 밖
히요리판 파생, 영어 발화, 다른 앱용 도구 카탈로그, 학습·실측(사용자가 노트북을 돌린 뒤 별도).
