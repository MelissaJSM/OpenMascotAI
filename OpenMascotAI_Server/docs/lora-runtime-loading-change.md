# 지시사항: 서버를 "순정 QAT Q4_0 베이스 + 런타임 LoRA" 로딩으로 변경

작성일: 2026-07-19
대상 파일: `Core/LlamaCpp/server.py` (+ 서버를 실행하는 런처/설정)
관련 학습 노트북: `colab_finetune/Gemma4_Lucia_unsloth_gguf.ipynb` (이미 LoRA만 출력하도록 변경됨)

---

## 목표

현재 서버는 **병합된 단일 GGUF 하나**(`lucia_gemma4_31B_qat_gguf.Q4_0.gguf`)를 로드한다.
이를 **순정 QAT Q4_0 베이스 GGUF + 파인튜닝 LoRA GGUF를 런타임에 함께 로드**하는 방식으로 바꾼다.

llama-cpp-python의 `Llama()`는 `lora_path`, `lora_scale` 인자를 그대로 지원하므로 코드 변경은 작다.

---

## 왜 바꾸는가 (근거)

파인튜닝(3에폭, loss 정상 수렴)과 LoRA 병합 자체는 정상이지만, **병합 후 Q4_0 재양자화가 LoRA 델타를 손상**시킨다는 것이 실측으로 확인됨:

- 병합 델타 크기(rms ~1e-3) < Q4_0 양자화 스텝(~2e-3) → 델타의 30~50%가 반올림에 소실 (순정 대비 상관계수 0.5~0.67).
- **정량 벤치(루시아 데이터셋 응답 teacher-forced perplexity, 15행·831토큰, 동일 프롬프트):**

  | 배포 형식 | 평균 NLL ↓ | Perplexity ↓ | median 행 NLL ↓ | 평균 토큰확률 ↑ |
  | --- | --- | --- | --- | --- |
  | 순정 Gemma (바닥선) | 4.641 | 103.6 | 4.729 | ~1% |
  | 병합 Q4_0 (현재 앱) | 0.382 | 1.465 | 0.453 | 68% |
  | **분리 (순정Q4_0 + f16 LoRA)** | **0.246** | **1.279** | **0.210** | **78%** |

  두 형식 모두 동일한 Q4_0 베이스를 쓰고 델타 처리만 다름(병합=델타를 Q4_0로 뭉갬 / 분리=델타를 f16 런타임 적용). 분리가 전 지표 우위, 특히 median 손실이 2.2배 낮아 전형적 대화에서 페르소나가 더 선명하다.

- 부수 이점: 코랩 병합 파이프라인(디스크 피크 ~124GB)과 16GB 병합본이 사라지고, 배포물이 **~1GB LoRA 어댑터**로 줄어 학습 반복·업로드가 빨라짐.

---

## 필요한 파일 (배포 전 준비)

1. **순정 QAT Q4_0 베이스 GGUF** — `gemma-4-31B_q4_0-it.gguf` (unsloth/구글 QAT Q4_0 배포본). 이미 로컬에 있음.
2. **파인튜닝 LoRA GGUF** — 노트북이 허깅페이스 `MelissaJ/lucia_gemma4_31B_qat_gguf-GGUF` 에 올리는 `lucia_gemma4_31B_qat_gguf.lora.gguf` (~1GB, f16).
3. **mmproj** — 순정 배포본의 mmproj를 그대로 사용 (LoRA는 언어 모델에만 적용, 비전은 베이스 그대로).

> ⚠️ 베이스 GGUF는 반드시 LoRA가 학습된 **동일한 31B QAT 가중치**의 Q4_0본이어야 한다. 다른 모델/크기의 베이스에 얹으면 로드는 되어도 델타 기준점이 어긋나 품질이 망가진다. (다른 양자화 포맷은 무방 — 같은 모델의 Q4_0/Q4_K_M/f16 어느 것이든 OK.)

---

## 코드 변경 (`Core/LlamaCpp/server.py`)

### 1) CLI 인자 추가 (argparse 블록, 현재 line 117~128 부근)

```python
parser.add_argument("--lora_path", type=str, default=None,
                    help="런타임 LoRA GGUF 경로 (미지정 시 LoRA 없이 베이스만 로드)")
parser.add_argument("--lora_scale", type=float, default=8.0,
                    help="LoRA 적용 스케일. rslora(r=64, alpha=64) 학습이라 alpha/sqrt(r)=8.0 필수")
```

### 2) `llama_kwargs`에 배선 (현재 line 326~344 부근, `Llama(**llama_kwargs)` 호출 전)

```python
    if args.lora_path:
        llama_kwargs["lora_path"] = args.lora_path
        llama_kwargs["lora_scale"] = args.lora_scale
        print(f"🧩 LoRA 런타임 적용: {args.lora_path} (scale={args.lora_scale})")
```

이게 전부다. `Llama(**llama_kwargs)` 호출은 그대로 두면 된다.

### ⚠️ `lora_scale=8.0`이 핵심

LoRA는 **rslora**(rank-stabilized, `use_rslora=True`, r=64)로 학습되어 유효 스케일이 `alpha/√r = 64/8 = 8`이다.
그런데 llama.cpp 런타임은 LoRA를 기본 `alpha/r = 1`로 적용하므로, **런타임에서 √r = 8배를 보정**해야 학습 강도가 재현된다.
`lora_scale=1.0`로 두면 페르소나가 8배 약하게 적용되어 거의 안 먹은 것처럼 보인다. 반드시 기본값 8.0 유지.

---

## 런처/설정 변경

서버를 기동하는 쪽(예: `Core/LlamaCpp/gpu_config.py` 또는 서버를 subprocess로 띄우는 상위 로직/설정 JSON)에서:

- `--model_path` 를 **병합본 대신 순정 QAT Q4_0 베이스**(`gemma-4-31B_q4_0-it.gguf`)로 변경
- `--lora_path <lucia LoRA GGUF 경로>` 추가 (`--lora_scale`은 기본 8.0이라 생략 가능)
- `--mmproj_path` 는 순정 베이스의 mmproj를 가리키도록 (자동 탐색이 베이스 폴더에서 찾도록 두거나 명시)

예:
```
python -m Core.LlamaCpp.server \
  -m /path/to/gemma-4-31B_q4_0-it.gguf \
  --lora_path /path/to/lucia_gemma4_31B_qat_gguf.lora.gguf \
  --mmproj_path /path/to/mmproj-F16.gguf
```


#### UI

## UI 의 경우 기존 llm 모델 선택하는 영역내 맨 위에 자동 선택 메뉴를 하나 만들고 거기에 폴더 선택을 하는 기능으로 만든다.
## 해당 폴더 선택하는 기능의 이름은 "자동 선택" 으로 한다.
## 폴더를 선택하면 멀티모달은 mmproj이름으로, lora 는 lora 이름이 있는 폴더명으로, 나머지 코어 모델은 남아있는 gguf 파일로 찾도록 한다.
## 기존 gguf 코어모델 선택하는 부분에서 mmproj 자동 찾는 기능은 제거한다.(수동으로 찾는 기능으로만 남기기위해)
## 해당 기능을 추가하면 lora 찾는 기능 추가로 인하여 sql(mysql) 테이블 및 서버프로그램에서 저장, 불러오기에 수정작업이 필요할수있다. 이경우 저장, 불러오기 코드를 수정한 뒤 나중에 사용자가 mysql 을 켜서 테이블을 직접 수정할 예정이니 코드수정하고나서 mysql 코드만 제시해주면 사용자가 직접 하도록 한다.
## 해당 구조가 어려우면 Models/LLM/lucia_gemma4_31B_qat_gguf-GGUF 내부의 파일구조를 참고하도록 한다.
---

## 검증 (변경 후 반드시 확인)

프롬프트에 **멤버 이름을 넣지 않은** 냉정한 회상 질문으로, 데이터셋에만 있는 개인 사실을 정확히 답하는지 확인한다(temp 0 권장):

1. "나 스텔라이브 중에 누구 제일 좋아하는지 알아?" → **아오쿠모 린**을 언급하면 정상
2. "내가 굿즈까지 사 모으는 최애 스텔라이브 멤버 이름 대봐." → **후야**를 언급하면 정상

순정 베이스만(LoRA 없이)로는 위 질문에 "모른다/글쎄요"로 회피한다. LoRA가 제대로 적용되면 위 이름들을 자신 있게 답한다.
(참고: 데이터셋 실측상 린이 가장 빈번하고 후야·아야·시로가 병존하므로, 두 질문의 정답이 각각 린/후야로 갈리는 게 정상이다.)

**추가 확인**: mmproj가 정상 로드되어 이미지 입력(비전) 경로가 기존과 동일하게 작동하는지 확인.

---

## 롤백

문제가 생기면 런처에서 `--model_path`를 기존 병합본(`lucia_gemma4_31B_qat_gguf.Q4_0.gguf`)으로 되돌리고 `--lora_path`를 제거하면 즉시 원복된다. (server.py 코드 변경은 `--lora_path` 미지정 시 기존과 동일하게 동작하므로 남겨둬도 무해하다.)

---

## 커플링 주의

학습 노트북은 이미 **LoRA만 출력**하도록 바뀌었다(병합본을 더 이상 만들지 않음). 따라서:
- 이 서버 변경을 적용해야 새 노트북 산출물(LoRA GGUF)을 실제로 쓸 수 있다.
- 반대로 서버를 안 바꾸면, 기존 병합본을 계속 쓰기 위해 노트북을 되돌려야 한다.
- 즉 노트북(분리 방식)과 서버(분리 로딩)는 짝을 맞춰 함께 가야 한다.
