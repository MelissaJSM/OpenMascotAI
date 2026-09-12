# devtools/dataset — 루시아·히요리 데이터셋 파이프라인

`MelissaJ/ProjectLucia_Hera`(루시아)·`MelissaJ/SampleToHiyori`(히요리) 두 HF 데이터셋을
2026-09-02 자율 웹 검색 스펙에 맞춰 고치고 다시 올리는 도구 모음이다.

프롬프트 상수와 도구 정의는 서버 모듈(`Core.ai.llm_prompts.WEB_SEARCH_SYSTEM_ADDENDUM`,
`Core.ai.jarvis_tools.build_web_tools`)을 **import**해서 쓴다(복사본 드리프트 방지).
그래서 반드시 **서버 루트(`OpenMascotAI_Server/`)에서** 다음 형태로 실행한다.

```
python -m devtools.dataset.<모듈> [인자]   # 서버 의존성을 설치한 환경(conda 등)에서
```

`pandas`·`pyarrow`가 그 환경에 추가로 필요하고, step_e_boost의 토큰 길이 측정에는 `transformers`도 필요하다
(`python -m pip install pandas pyarrow transformers`).
데이터 도구 전용이라 `requirements*.txt`에는 넣지 않는다. HF 업로드는 `~/.cache/huggingface/token`의
로그인 계정으로 나간다.

## 단계

| 순서 | 명령 | 하는 일 |
|---|---|---|
| A | `step_a_system --persona {lucia,hiyori}` | `tools` config 전 행 system 끝에 `[웹 검색]` 지시문 추가 |
| B | `step_b_say {extract,split,merge,apply} --persona …` | 웹 도구 호출 앞 "한마디" 작성 워크리스트 ↔ `authored/say_<persona>.json` 적용 |
| C | `step_c_webchat fetch` → `step_c_webchat assemble --persona …` | 일반 채팅(자비스 OFF) 검색 행 — 실제 도구 실행 결과로 시드를 만들고 `authored/webchat_<persona>.json`으로 조립 |
| D | `step_d_conflicts {extract,apply} --persona …` | `default` config의 최신정보 단정 행 추출 → 표시된 행 삭제 |
| E | `step_e_boost apply --persona … [--force-download]` | 2026-09-03 보강 — 누출 발화 재표현·안정 상식 검색 행 무호출 전환·기억 창작 재작성·신규 tools 215행/default 20행 (`authored/boost_seeds.json` + `boost_<persona>.json`, 멱등). `leaks`는 배터리 발화 누출 목록, `render`는 Qwen 챗 템플릿 렌더 검사 |
| J | `step_j_jarvis_only {build,generate,assemble,push}` | 2026-09-04 **자비스 전용(페르소나 없음) 공개 데이터셋** `MelissaJ/OpenMascotAI_Jarvis` — 루시아 tools config에서 캐릭터 이름을 지우고(`마스코트`/`내`) 어시스턴트 발화 전부를 **순정 llama-server**(LoRA 없음, MTP 끔·4슬롯 권장)로 중립 존댓말 재생성(재개 가능, 검증 실패 행은 제외). README는 `authored/jarvis_only_README.md` |
| N2 | `make_jarvis_notebooks [--dry-run]` | 루시아 자비스 노트북 2종에서 자비스 전용 노트북(`Qwen38_Jarvis_unsloth_gguf.ipynb`·`Gemma4_Jarvis_unsloth_gguf.ipynb`) 생성 — 데이터셋·어댑터 이름·중립 프롬프트 치환, 대화(default) 데이터 경로 비활성화. 앵커 1회 일치 확인, 코드 셀 구문 검사 |
| V | `validate` | 푸시 전 불변식 전수 검사(게이트) — 배터리 발화 홀드아웃(검사 8) 포함 |
| P | `push --persona … --message "…" [--readme-append 노트.md]` | parquet 업로드 + README `num_examples` 갱신, 개정 이력 노트 삽입 (`--dry-run` 지원) |
| N | `patch_notebooks [--dry-run]`, `patch_notebooks verify` | 학습 노트북 6종에 WEB 상수·증강 분할(0.35/0.15)·system 검사 코드 삽입 |

`patch_notebooks`는 `C:\Users\USERNAME\PycharmProjects\colab_finetune`(`--dir`로 변경)의 노트북 6종을
고치고, 쓰기 전에 `backup/<이름>.<YYYYMMDD>.<HHMM>.bak.ipynb`를 남긴다. 앵커가 하나라도 어긋나면
아무 파일도 쓰지 않고 멈추며, 이미 패치된 노트북은 건너뛴다(멱등).

## 되돌리기

작업 폴더 `work/`는 gitignore 대상이다(`work/<persona>/data/*.parquet`를 제자리에서 고쳐 나간다).
원본은 최초 다운로드 때 `work/<persona>/backup/*.parquet`에 복사해 두므로, 되돌리려면 그 파일을 올린다.
노트북은 `colab_finetune/backup/*.bak.ipynb`를 되돌려 쓴다.

스펙: `docs/superpowers/specs/2026-09-02-llm-autonomous-web-search-design.md` §5.

`patch_notebooks gemma-split`: Gemma 노트북 4종 전용 2차 패치 — 한마디(content)와 tool_calls를 분리해 Gemma4 템플릿에서 `한마디<|tool_call>…` 순서로 렌더되게 한다(Qwen은 불필요). `patch_notebooks verify`가 Gemma 파일에 이 패치가 있는지도 확인한다.
