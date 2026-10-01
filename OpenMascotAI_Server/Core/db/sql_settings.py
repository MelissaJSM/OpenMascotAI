# ──────────────────────────────────────────────────────────────────────────────
# Core/db/sql_settings.py
# DatabaseManager의 memory_enable 조회·전체 설정 저장(save_command) 부분 (SettingsMixin).
#
# 주의: 이 믹스인은 Core/db/sql.py의 DatabaseManager에 믹스인되어 사용된다.
# self.connection · self._cursor() · self.close()를 전제로 하며 단독 사용 불가.
# 호출자: 관리 서버 db_service.save_command(설정 적용), managed_process·server/app.py(기동 시 조회).
# EN: SettingsMixin for DatabaseManager — reads memory_enable and upserts the whole server_config
#     snapshot into the single serverSettings row. SAVE_COLUMNS must mirror server_config.DB_TO_APPLY.
# ──────────────────────────────────────────────────────────────────────────────
import json
import sqlite3

import Core.runtime.server_config as server_config

# save_command가 upsert하는 serverSettings 컬럼 전수 (id 제외 — 단일 행 PK라
# SQL이 상수 1로 직접 넣는다). server_config.DB_TO_APPLY 키 집합과 정확히
# 일치해야 한다 — 드리프트는 tests/db/test_sql_filter.py의 가드가 잡는다.
SAVE_COLUMNS = (
    "memory_enable", "character_concept", "character_name",
    "chat_web_tools",
    "llm_provider_mode", "api_preset", "api_base_url", "api_model", "api_context_tokens",
    "api_price_input", "api_price_output", "api_price_cache",
    "api_daily_token_budget", "observe_api_calls_per_hour",
    "llm_location", "llm_model_file", "llm_mmproj_path", "llm_lora_path",
    "llm_mtp_path", "llm_mtp_enabled", "llm_swa_full",
    "llm_backend", "llm_split_mode",
    "context_length", "tts_enable", "cpu_threads",
    "llm_cache_quant", "llm_gpu_index", "llm_gpu_split", "llm_gpu_layers",
    "llm_temperature", "llm_top_k", "llm_top_p", "llm_min_p",
    "llm_repetition_penalty", "llm_presence_penalty", "llm_frequency_penalty",
    "tts_language", "filter_use_gpu", "tts_gpu_index", "filter_gpu_index",
    # 설정 SQLite 단일화(2026-08-07): config.json에만 있던 값들
    "gpu_devices",
    "llama_host", "llama_port", "tts_host", "tts_port",
    "audio_server_host", "audio_server_port",
    "main_server_host", "main_server_port",
    "observe_hash_threshold", "observe_temperature",
    "observe_speak_cooldown_sec", "observe_speak_max_per_hour",
    "observe_dynamic_pass_count", "observe_dynamic_cooldown_sec",
    "asr_enabled", "asr_model", "asr_gpu_index", "asr_port",
    "tts_ref_audio",
    # 유저 프로필 이관 + 컨셉 생성 재료 (2026-08-27)
    "user_name", "user_gender", "user_birth", "character_profile",
    "tts_speed",       # 말 속도(보고서 F24)
)


class SettingsMixin:
    """Core.db.sql.DatabaseManager에 믹스인된다. self.connection · self._cursor() · self.close()를 전제로 하며 단독 사용 불가."""

    def fetch_server_settings(self):
        """serverSettings 테이블에서 기본 설정(로그 옵션 등)을 가져옵니다."""
        cur = self._cursor()
        if cur is None:
            print("❌ DB 연결 실패로 설정을 불러올 수 없습니다.")
            return None

        try:
            cur.execute("SELECT memory_enable FROM serverSettings LIMIT 1")
            row = cur.fetchone()
            cur.close()
            self.close()
            return dict(row) if row else None
        except sqlite3.Error as e:
            print(f"❌ 서버 설정 가져오기 실패: {e}")
            self.close()
            return None

    def save_command(self):
        """
        현재 server_config의 모든 설정을 serverSettings 테이블에 저장(UPSERT)합니다.
        """
        cur = self._cursor()
        if cur is None:
            print("❌ DB 연결 실패로 설정 저장 불가")
            return None

        # id=1 단일 행 UPSERT — 컬럼 목록(SAVE_COLUMNS)과 값 튜플의 순서를
        # 한 곳에서 관리한다.
        columns = SAVE_COLUMNS
        sql = (
            f"INSERT INTO serverSettings (id, {', '.join(columns)}) "
            f"VALUES (1, {', '.join('?' for _ in columns)}) "
            "ON CONFLICT(id) DO UPDATE SET "
            + ", ".join(f"{c} = excluded.{c}" for c in columns)
        )
        values = (
            1 if server_config.LLM.MEMORY_ENABLE else 0,
            server_config.LLM.LLM_CHAT_FORMAT,
            server_config.LLM.LLM_CHARACTER_NAME,
            1 if server_config.LLM.CHAT_WEB_TOOLS else 0,
            server_config.LLM.PROVIDER_MODE,
            server_config.API.PRESET,
            server_config.API.BASE_URL,
            server_config.API.MODEL,
            int(server_config.API.CONTEXT_TOKENS),
            float(server_config.API.PRICE_INPUT),
            float(server_config.API.PRICE_OUTPUT),
            float(server_config.API.PRICE_CACHE),
            int(server_config.API.DAILY_TOKEN_BUDGET),
            int(server_config.LLM.OBSERVE_API_CALLS_PER_HOUR),
            server_config.LLM.LOCATION,
            server_config.LLM.LOCATION_MODEL,
            server_config.LLM.MMPROJ_PATH,
            server_config.LLM.LORA_PATH,
            server_config.LLM.MTP_PATH,
            1 if server_config.LLM.MTP_ENABLED else 0,
            1 if server_config.LLM.SWA_FULL else 0,
            server_config.LLM.BACKEND,
            server_config.LLM.SPLIT_MODE,
            server_config.LLM.CONTEXT,
            int(server_config.TTS.TTS_MODE),
            server_config.LLM.CPU_THREADS,
            server_config.LLM.CACHE_QUANT,
            server_config.LLM.GPU_INDEX,
            server_config.LLM.GPU_SPLIT,
            server_config.LLM.GPU_LAYERS,
            server_config.LLM.TEMPERATURE,
            server_config.LLM.TOP_K,
            server_config.LLM.TOP_P,
            server_config.LLM.MIN_P,
            server_config.LLM.REPETITION_PENALTY,
            server_config.LLM.PRESENCE_PENALTY,
            server_config.LLM.FREQUENCY_PENALTY,
            server_config.TTS.TTS_LANGUAGE,
            1 if server_config.FILTER.FILTER_USE_GPU else 0,
            int(getattr(server_config.TTS, "TTS_GPU_INDEX", -1)),
            int(getattr(server_config.FILTER, "FILTER_GPU_INDEX", -1)),
            json.dumps(server_config.LLM.GPU_DEVICES, ensure_ascii=False),
            server_config.PORTS.LLAMA_HOST,
            int(server_config.PORTS.LLAMA_PORT),
            server_config.PORTS.TTS_HOST,
            int(server_config.PORTS.TTS_PORT),
            server_config.PORTS.AUDIO_SERVER_HOST,
            int(server_config.PORTS.AUDIO_SERVER_PORT),
            server_config.PORTS.MAIN_SERVER_HOST,
            int(server_config.PORTS.MAIN_SERVER_PORT),
            int(server_config.LLM.OBSERVE_HASH_THRESHOLD),
            float(server_config.LLM.OBSERVE_TEMPERATURE),
            int(server_config.LLM.OBSERVE_SPEAK_COOLDOWN_SEC),
            int(server_config.LLM.OBSERVE_SPEAK_MAX_PER_HOUR),
            int(server_config.LLM.OBSERVE_DYNAMIC_PASS_COUNT),
            int(server_config.LLM.OBSERVE_DYNAMIC_COOLDOWN_SEC),
            1 if server_config.ASR.ASR_ENABLED else 0,
            server_config.ASR.ASR_MODEL,
            int(server_config.ASR.ASR_GPU_INDEX),
            int(server_config.PORTS.ASR_PORT),
            json.dumps(getattr(server_config.TTS, "REF_AUDIO_OVERRIDES", {}) or {},
                       ensure_ascii=False),
            server_config.LLM.LLM_USER_NAME,
            server_config.LLM.USER_GENDER,
            server_config.LLM.USER_BIRTH,
            json.dumps(server_config.LLM.CHARACTER_PROFILE or {}, ensure_ascii=False),
            float(server_config.TTS.TTS_SPEED),
        )

        try:
            cur.execute(sql, values)
            self.connection.commit()
            print("✅ serverSettings 갱신/생성 완료")
            return True

        except sqlite3.Error as e:
            print(f"❌ 서버 설정 저장 실패: {e}")
            try:
                self.connection.rollback()
            except Exception:
                pass
            return None

        finally:
            try:
                cur.close()
            except Exception:
                pass
            self.close()
