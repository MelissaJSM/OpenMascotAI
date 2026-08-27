# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/llm_prompts.py
# LLM 프롬프트 조립 — 채팅(RAG 라우팅·페르소나·기억 요약)·관찰(JSON 스키마)·알림·피드백 메시지 빌더·자비스 모드 지시문.
# ──────────────────────────────────────────────────────────────────────────────
from datetime import datetime

import pytz

from Core.ai import intent_router, web_tools
from Core.ai.rag_search import NO_RESULT_TEXT, preprocess_webrag
from Core.db.sql import DatabaseManager
import Core.runtime.server_config as server_config

db_manager = DatabaseManager()


def _build_chat_messages(user_input, history_log, emotion, user_info=None, has_image=False, summary="",
                         *, autosearch=True, search_cache=None):
    """채팅 프롬프트 조립.

    autosearch=False면 자동 RAG(라우터 판정 → 검색 주입)를 통째로 건너뛴다 — 자비스 턴에서
    web_search 도구와 A/B 하기 위한 스위치(JARVIS_AUTOSEARCH=off). search_cache(dict)를 주면
    자동 경로가 실제로 검색한 문서를 정규화 질의 → docs로 담아 둔다. 같은 턴의 web_search 도구가
    이 캐시를 먼저 보고 같은 질의를 두 번 검색하지 않는다.
    """

    tz = pytz.timezone("Asia/Seoul")
    now = datetime.now(tz).strftime("%Y-%m-%d %H:%M:%S")

    rag_context = ""
    # 검색 여부/카테고리는 KoELECTRA 라우터가 단독 판정한다 (키워드 필터 없음).
    # 라우터는 텍스트 전용 모델이므로 이미지 입력 시에는 태우지 않고 검색을 생략한다.
    if not has_image and autosearch:
        route = intent_router.classify(user_input)
        label = route.get("label", "chat")
        if label != "chat":
            search_result = preprocess_webrag(
                question=user_input,
                search_query=user_input,
                category=label,
                max_results_search=3,
            )
            rag_context = search_result.get("best_text", "")
            _remember_search(search_cache, search_result, user_input)

    if emotion and emotion.strip():
        emotion_prompt = f" 현재 대화하는 사람의 감정 상태는 {emotion} 입니다. 이를 고려하여 반응하세요."
    else:
        emotion_prompt = ""
        
    time_prompt = f"현재 시간은 {now} 입니다. 시간 정보가 필요하면 이 시간을 참고해서 대화 하십시오."
    
    user_info_str = ""
    if user_info:
        user_name = user_info.get("name", server_config.LLM.LLM_USER_NAME)
        user_gender = "남성" if user_info.get("gender") == "Man" else "여성"
        user_birthday = user_info.get("birth_date", "비공개")

        user_info_str = f"""
    ### [대화 하고있는 상대방 {server_config.LLM.LLM_USER_NAME}님에 대한 인적 정보]
    - **성함(혹은 닉네임):** {user_name}
    - **성별:** {user_gender}
    - **생년월일:** {user_birthday}
    \n\n"""

    # 1. 루시아의 기본 자아(페르소나) 호출
    base_system_content = server_config.LLM.LLM_CHAT_FORMAT.format(userName=server_config.LLM.LLM_USER_NAME, characterName=server_config.LLM.LLM_CHARACTER_NAME)

    # 2. 시스템 프롬프트는 턴이 바뀌어도 내용이 그대로인 부분만 남긴다.
    #    llama.cpp(llama-server)는 이전 호출과 겹치는 프리픽스만큼 KV 캐시를 재사용하는데,
    #    시간/감정/RAG처럼 매 턴 값이 바뀌는 내용이 맨 앞 system 메시지에 섞여 있으면
    #    첫 메시지부터 프리픽스가 어긋나 history를 포함한 프롬프트 전체가 매번
    #    재계산된다. 그래서 이 값들은 아래에서 마지막 user 메시지 쪽으로 옮기고,
    #    system과 history는 턴이 바뀌어도 그대로 유지되도록 한다.
    final_system_content = f"{base_system_content}{user_info_str}"

    # 장기기억(롤링 요약) 주입: 요약은 트리밍 턴에만 바뀌므로 system에 넣어도
    # 평상시 턴에는 KV 캐시 프리픽스가 유지된다.
    if summary:
        final_system_content += f"\n\n[과거 대화 요약]\n{summary}"

    # 3. 최종 시스템 메시지 생성
    messages = [{"role": "system", "content": final_system_content}]

    # 4. 과거 대화 기록 삽입
    if isinstance(history_log, list) and history_log:
        messages.extend(history_log)
    elif isinstance(history_log, str) and history_log:
        messages.append({"role": "user", "content": f"[과거 대화 요약]\n{history_log}"})

    # 5. 턴마다 바뀌는 정보(시간/감정/RAG)는 system이 아니라 현재 사용자 메시지에 붙인다.
    dynamic_notes = f"{time_prompt}{emotion_prompt}"
    # 결과 없음/타임아웃 폴백 문구는 주입하지 않는다 (문자열 불일치로 가드가 죽어 있던 선행 버그 — 상수로 통일).
    if rag_context and rag_context != NO_RESULT_TEXT:
        # 검색 지시문(포맷)을 불러옵니다.
        rag_instruction = server_config.LLM.LLM_RAG_SEARCH_FORMAT.format(userName=server_config.LLM.LLM_USER_NAME, characterName=server_config.LLM.LLM_CHARACTER_NAME)
        # 💡 중요: 지시문(rag_instruction)뿐만 아니라 실제 검색 데이터(rag_context)도 함께 넣어주어야 합니다!
        dynamic_notes += f"\n\n[실시간 네트워크 참고 정보]\n{rag_context}\n\n[검색 관련 지시사항]\n{rag_instruction}"
        print(f"🔍 [RAG 모드] 기본 페르소나 + 검색 데이터({len(rag_context)} chars) 적용 완료")
    else:
        print(f"💬 [일반 모드] 순수 기본 페르소나 적용 (검색 결과 없음)")

    final_user_content = f"[참고 정보]\n{dynamic_notes}\n\n[사용자 메시지]\n{user_input}"

    # 6. 현재 사용자 질문 추가
    messages.append({"role": "user", "content": final_user_content})

    return messages
    

def _remember_search(search_cache, search_result, user_input):
    """자동 RAG가 이번 턴에 실제로 찾은 문서를 턴 캐시에 남긴다(web_search 중복 검색 방지).
    빈 결과는 담지 않는다 — 같은 질의라도 도구 쪽 검색은 성공할 수 있기 때문.

    한계(실측 2026-08-25): 여기서 쓰는 키는 '사용자 발화 원문'인데 모델은 도구를 부를 때
    검색어를 늘 새로 쓴다(6/6 재작성) — 그래서 두 경로가 캐시에서 만나는 일은 사실상 없었다(0/21).
    자비스 턴에서 자동 경로가 기본으로 꺼진 뒤로는(JARVIS_AUTOSEARCH 기본 off) 이 교차 히트 자체가
    거의 발생하지 않는 상황이라 키 설계는 그대로 둔다 — 턴 캐시의 실효는 같은 턴의 동일 검색어
    중복 호출을 막는 쪽이다(스펙 부록 B).
    """
    if not isinstance(search_cache, dict):
        return
    docs = (search_result or {}).get("docs") or []
    if not docs:
        return
    query = (search_result or {}).get("search_query") or user_input
    search_cache[web_tools.normalize_query(query)] = docs


def _build_feedback_messages(feedback_input, log_id):
    feedback_data = db_manager.feedback_call(log_id)
    formatted_input = f"질문: {feedback_data['user']}\n모델의 응답 : {feedback_data['assistant']}\n피드백: {feedback_input}"
    system_content = server_config.LLM.LLM_FEEDBACK_FORMAT.format(userName=server_config.LLM.LLM_USER_NAME, characterName=server_config.LLM.LLM_CHARACTER_NAME)
    
    return [{"role": "system", "content": system_content}, {"role": "user", "content": formatted_input}]


# 관찰 모드 구조화 출력 스키마: llama-server의 json_schema 파라미터로 전달되어
# grammar 변환을 거쳐 출력이 문법 수준에서 강제된다.
OBSERVE_JSON_SCHEMA = {
    "type": "object",
    "properties": {
        "observation": {"type": "string"},
        "speak": {"type": "boolean"},
        "utterance": {"type": "string"},
    },
    "required": ["observation", "speak"],
    "additionalProperties": False,
}


def _build_observe_messages(user_input, history_log=None):
    """관찰 모드: 페르소나를 유지한 채 단일 호출로 관찰 메모 갱신 + 발화 판단 + 대사
    생성을 모두 처리한다. history_log에는 캐릭터의 최근 관찰 발화가 assistant 턴으로
    들어와, 반복 회피가 외부 카운터가 아닌 자연스러운 대화 맥락으로 동작한다."""
    persona = server_config.LLM.LLM_CHAT_FORMAT.format(
        userName=server_config.LLM.LLM_USER_NAME,
        characterName=server_config.LLM.LLM_CHARACTER_NAME,
    )
    observe_instruction = (
        "\n\n[관찰 모드 지침]\n"
        f"당신은 지금 {server_config.LLM.LLM_USER_NAME}님의 컴퓨터 화면을 옆에서 지켜보고 있습니다.\n"
        "1. 첨부된 스크린샷과 [지금까지의 관찰 메모]를 비교해, 다음 관찰 때 맥락이 이어지도록 "
        "현재 상황을 'observation'에 한두 문장으로 갱신해 서술하십시오. "
        "화면에 실제로 보이는 것만 서술하고, 명확히 보이지 않는 프로그램 이름·작업 종류·상황은 "
        "추측해서 지어내지 마십시오. 무엇인지 불분명하면 단정하지 말고 보이는 그대로만 "
        "(예: '코드 편집기와 터미널 로그가 보임') 적으십시오.\n"
        "2. 말을 걸 가치가 있는 새로운 변화나 흥미로운 상황일 때만 'speak'를 true로 하십시오. "
        "사소한 변화라면 false입니다.\n"
        "3. 'speak'가 true면 'utterance'에 캐릭터로서 할 말을 한국어 한 문장으로 쓰십시오.\n"
        "4. 대화 기록에 있는 당신의 최근 발언과 의미가 겹치는 말은 하지 마십시오. "
        "겹치면 'speak'를 false로 하십시오.\n"
        "5. 다음 JSON 필드를 채우십시오: observation(문자열), speak(불리언), utterance(문자열, speak=true일 때만).\n"
    )
    messages = [{"role": "system", "content": persona + observe_instruction}]
    if isinstance(history_log, list) and history_log:
        messages.extend(history_log)
    messages.append({"role": "user", "content": user_input})
    return messages


# 🔔 새로 추가된 알림 전용 메시지 빌더 (RAG 스킵)
def _build_notification_messages(user_input, emotion, user_info=None):
    tz = pytz.timezone("Asia/Seoul")
    now = datetime.now(tz).strftime("%Y-%m-%d %H:%M:%S")

    user_info_str = ""
    if user_info:
        # 각 정보가 없을 경우를 대비해 기본값(Default)을 설정해두면 더 안전해요!
        user_name = user_info.get("name", server_config.LLM.LLM_USER_NAME)
        user_gender = "남성" if user_info.get("gender") == "Man" else "여성"
        user_birthday = user_info.get("birth_date", "비공개")

        # 루시아의 시스템 프롬프트에 들어갈 서사적인 문구로 구성
        user_info_str = f"""
    ### [대화 하고있는 상대방  {server_config.LLM.LLM_USER_NAME}님에 대한 인적 정보 (상대방이 누군지 반드시 인지해주세요!)]
    - **성함(혹은 닉네임):** {user_name}
    - **성별:** {user_gender}
    - **생년월일:** {user_birthday}
    \n\n"""

    # RAG 검색 결과를 넣지 않고 페르소나만 깔끔하게 넣습니다.
    base_system_content = server_config.LLM.LLM_CHAT_FORMAT.format(userName=server_config.LLM.LLM_USER_NAME, characterName=server_config.LLM.LLM_CHARACTER_NAME)
    final_system_content = f"{user_info_str}{base_system_content}"

    return [{"role": "system", "content": final_system_content}, {"role": "user", "content": user_input}]


# ── 자비스 모드 ──────────────────────────────────────────────────────────────
# 자비스 ON일 때만 system 프롬프트 끝에 붙는 짧은 지시. tools 정의는 템플릿이 system 영역에 넣으므로
# 이 문구와 함께 프리픽스로 고정되어 KV 캐시에 남는다(스펙 §6.2). 모드 OFF면 한 글자도 붙지 않는다.
#
# 예약형 도구 줄의 근거(2026-08-26 실측): set_timer가 08:44:51에 `{"ok": true,
# "output": "[t1] … — 10초 뒤에 알려드릴게요"}`를 돌려줬는데 모델이 만료(08:45:01)보다 5초 이른
# 08:44:56에 "[알람] [띠링! 10초 끝났어요!"라고 완료를 지어냈다. 도구 결과가 '앞으로 일어날 약속'인
# 경우를 구분하는 지시가 없어서였다 — 실제 알림은 클라이언트 AnnounceTimer가 따로 보낸다.
#
# 마지막 세 줄(방법·가능 여부 질문 / 잡담+명령 혼합 / "취소"·"되돌려")의 근거: 2026-08-27 프롬프트
# 변형 실측 4종 × 164턴(스펙 부록 F). 셋을 다 붙인 V3 이 전체 정확도 86→90 %, HOWTO 81→91 %,
# 특이도 79→86 % 로 최고였고 CMD_SOFT 재현율은 96→100 % 로 오히려 올랐다(가드가 진짜 명령을
# 죽이지 않는다는 확인). 재학습 없이 프롬프트만으로 얻은 개선이다.
#
# ⚠️ train/infer 드리프트 — 서버 프롬프트가 4줄 늘었다(6줄 → 10줄). 푸시된 데이터셋의 tools
#    config 시스템 프롬프트와 학습 노트북 6종의 JARVIS_SYSTEM_ADDENDUM 상수는 아직 옛 6줄
#    버전이다(타이머 예약 줄 + 위 세 줄이 없음). **다음 재학습 때 데이터셋 tools config의 시스템
#    프롬프트도 아래와 같은 문구로 갱신할 것.** 그때까지 노트북 상수는 데이터셋과 맞춘 채 둔다.
JARVIS_SYSTEM_ADDENDUM = """

[자비스 모드]
- 사용자가 컴퓨터에서 무언가를 해 달라고 하면 말로만 답하지 말고 해당 도구를 호출해 실제로 수행한다.
- 도구 결과를 받은 뒤에는 원문을 그대로 읽지 말고, 평소 말투로 한두 문장으로 결과를 보고한다.
- 타이머·알람·리마인더는 예약만 된 것이다. 아직 울리지 않았으니 종료·알림을 지어내지 말고 예약됐다고만 말한다. 실제 알림은 때가 되면 따로 온다.
- 실패·거부(denied_by_user)·시간 초과는 숨기지 말고 솔직히 말한다. 거부된 작업은 다시 시도하지 않는다.
- 대상이 불확실하면 list_windows·find_files·list_dir로 먼저 확인한 뒤 실행한다.
- 사용자가 명시하지 않은 삭제·종료·덮어쓰기 같은 파괴적 작업은 하지 않는다.
- 도구가 필요 없는 일반 대화·질문에는 도구를 호출하지 않고 평소처럼 대화한다.
- "어떻게 해?"·"할 수 있어?"처럼 방법·가능 여부를 묻는 질문에는 도구를 부르지 말고 말로 설명한다. 실제로 해 달라는 요청일 때만 부른다.
- 잡담과 명령이 한 턴에 섞이면 도구를 실행한 뒤 잡담에도 한 마디 답한다.
- "취소"·"되돌려"는 직전에 실제로 한 동작을 기준으로 판단하고, 대상이 불분명하면 되묻는다."""


def build_jarvis_chat_messages(user_input, history_log, emotion, user_info=None, has_image=False, summary="",
                               *, search_cache=None):
    """일반 채팅 메시지를 그대로 만든 뒤 system 끝에 자비스 지시를 덧붙인다.

    자동 RAG 주입은 자비스 턴에서 **기본으로 꺼져 있다**(일반 채팅 턴은 그대로 자동 검색).
    최신 정보는 모델이 web_search 도구를 직접 부르는 경로로 들어온다 — 프롬프트에 검색 문맥을
    미리 넣어 두면 모델이 도구를 부르지 않고 근거 없는 회피 답변을 하는 것이 실측됐다(스펙 부록 B).
    JARVIS_AUTOSEARCH=on을 주면 예전처럼 자동 주입을 되살린다."""
    autosearch = web_tools.autosearch_enabled()
    if autosearch:
        print("🔎 [자비스] JARVIS_AUTOSEARCH=on — 자동 RAG 주입 사용 (도구 경로와 병행)")
    else:
        print("🔕 [자비스] JARVIS_AUTOSEARCH=off(기본) — 자동 검색 생략, web_search 도구 경로만 사용")
    messages = _build_chat_messages(user_input, history_log, emotion, user_info=user_info,
                                    has_image=has_image, summary=summary,
                                    autosearch=autosearch, search_cache=search_cache)
    if messages and messages[0].get("role") == "system":
        messages[0] = dict(messages[0])
        messages[0]["content"] = f"{messages[0]['content']}{JARVIS_SYSTEM_ADDENDUM}"
    else:
        messages.insert(0, {"role": "system", "content": JARVIS_SYSTEM_ADDENDUM.strip()})
    return messages
