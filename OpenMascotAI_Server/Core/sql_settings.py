# ──────────────────────────────────────────────────────────────────────────────
# Core/sql_settings.py
# DatabaseManager의 서버/LLM/TTS/필터 설정 조회·저장 부분 (SettingsMixin).
#
# 주의: 이 믹스인은 Core/sql.py의 DatabaseManager에 믹스인되어 사용된다.
# self.connection · self._cursor() · self.close()를 전제로 하며 단독 사용 불가.
# ──────────────────────────────────────────────────────────────────────────────
import json
import sqlite3

import Core.server_config as server_config

# save_command가 upsert하는 serverSettings 컬럼 전수 (id 제외 — 단일 행 PK라
# SQL이 상수 1로 직접 넣는다). server_config.DB_TO_APPLY 키 집합과 정확히
# 일치해야 한다 — 드리프트는 tests/test_sql_filter.py의 가드가 잡는다.
SAVE_COLUMNS = (
    "memory_summary_enable", "character_concept", "character_name",
    "command_feedback", "command_search",
    "llm_location", "llm_model_file", "llm_mmproj_path", "llm_lora_path",
    "llm_stock_mode", "llm_mtp_path", "llm_mtp_enabled",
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
    "asr_enabled", "asr_model", "asr_gpu_index", "asr_port",
    "tts_ref_audio",
)


class SettingsMixin:
    """Core.sql.DatabaseManager에 믹스인된다. self.connection · self._cursor() · self.close()를 전제로 하며 단독 사용 불가."""

    def fetch_server_settings(self):
        """serverSettings 테이블에서 기본 설정(로그 옵션 등)을 가져옵니다."""
        cur = self._cursor()
        if cur is None:
            print("❌ DB 연결 실패로 설정을 불러올 수 없습니다.")
            return None

        try:
            cur.execute("SELECT memory_summary_enable FROM serverSettings LIMIT 1")
            row = cur.fetchone()
            cur.close()
            self.close()
            return dict(row) if row else None
        except sqlite3.Error as e:
            print(f"❌ 서버 설정 가져오기 실패: {e}")
            self.close()
            return None

    def fetch_server_command_settings(self):
        """serverSettings 테이블에서 캐릭터 컨셉 및 프롬프트 설정을 가져옵니다."""
        cur = self._cursor()
        if cur is None:
            print("❌ DB 연결 실패로 설정을 불러올 수 없습니다.")
            return None

        try:
            cur.execute(
                "SELECT character_concept, command_feedback, command_search, character_name "
                "FROM serverSettings LIMIT 1"
            )
            row = cur.fetchone()
            cur.close()
            self.close()
            return dict(row) if row else None
        except sqlite3.Error as e:
            print(f"❌ 서버 설정 가져오기 실패: {e}")
            self.close()
            return None

    def fetch_llm_settings(self):
        """serverSettings 테이블에서 LLM 관련 설정을 가져옵니다."""
        cur = self._cursor()
        if cur is None:
            print("❌ DB 연결 실패로 설정을 불러올 수 없습니다.")
            return None

        try:
            query = """
                    SELECT memory_summary_enable,
                           llm_location,
                           llm_model_file,
                           llm_mmproj_path,
                           llm_lora_path,
                           llm_stock_mode,
                           llm_mtp_path,
                           llm_mtp_enabled,
                           context_length,
                           cpu_threads,
                           llm_cache_quant,
                           llm_gpu_index,
                           llm_gpu_split,
                           llm_gpu_layers,
                           llm_temperature,
                           llm_top_k,
                           llm_top_p,
                           llm_min_p,
                           llm_repetition_penalty,
                           llm_presence_penalty,
                           llm_frequency_penalty
                    FROM serverSettings LIMIT 1
            """
            cur.execute(query)
            row = cur.fetchone()
            cur.close()
            self.close()
            return dict(row) if row else None
        except sqlite3.Error as e:
            print(f"❌ LLM 설정 가져오기 실패: {e}")
            self.close()
            return None

    def fetch_tts_settings(self):
        """serverSettings 테이블에서 TTS 관련 설정을 가져옵니다."""
        cur = self._cursor()
        if cur is None:
            print("❌ DB 연결 실패로 설정을 불러올 수 없습니다.")
            return None

        try:
            cur.execute(
                "SELECT tts_enable, tts_language, tts_gpu_index FROM serverSettings LIMIT 1"
            )
            row = cur.fetchone()
            cur.close()
            self.close()
            return dict(row) if row else None
        except sqlite3.Error as e:
            print(f"❌ TTS 설정 가져오기 실패: {e}")
            self.close()
            return None

    def fetch_filter_settings(self):
        """serverSettings 테이블에서 필터(감정분석/검색분류 공용 GPU 설정) 관련 설정을 가져옵니다."""
        cur = self._cursor()
        if cur is None:
            print("❌ DB 연결 실패로 설정을 불러올 수 없습니다.")
            return None

        try:
            cur.execute(
                "SELECT filter_use_gpu, filter_gpu_index FROM serverSettings LIMIT 1"
            )
            row = cur.fetchone()
            cur.close()
            self.close()
            return dict(row) if row else None
        except sqlite3.Error as e:
            print(f"❌ 필터 설정 가져오기 실패: {e}")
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
            1 if server_config.LLM.MEMORY_SUMMARY_ENABLE else 0,
            server_config.LLM.LLM_CHAT_FORMAT,
            server_config.LLM.LLM_CHARACTER_NAME,
            server_config.LLM.LLM_FEEDBACK_FORMAT,
            server_config.LLM.LLM_RAG_SEARCH_FORMAT,
            server_config.LLM.LOCATION,
            server_config.LLM.LOCATION_MODEL,
            server_config.LLM.MMPROJ_PATH,
            server_config.LLM.LORA_PATH,
            1 if server_config.LLM.STOCK_MODE else 0,
            server_config.LLM.MTP_PATH,
            1 if server_config.LLM.MTP_ENABLED else 0,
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
            1 if server_config.ASR.ASR_ENABLED else 0,
            server_config.ASR.ASR_MODEL,
            int(server_config.ASR.ASR_GPU_INDEX),
            int(server_config.PORTS.ASR_PORT),
            json.dumps(getattr(server_config.TTS, "REF_AUDIO_OVERRIDES", {}) or {},
                       ensure_ascii=False),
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
