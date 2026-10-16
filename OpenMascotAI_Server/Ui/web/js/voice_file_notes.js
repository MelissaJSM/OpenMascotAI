// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/voice_file_notes.js
// 목소리 파일 경고 알아보기 — 서버 config_service._ref_msg 틀("'{0}' 목소리 파일: {1}", args[2] = 감정 키 — 줄을 찾는 열쇠)과 프로필 불러오기가
// 그 틀을 한 겹 감싼 꼴(profile_service.load_changes — "{0} (이 감정은 기본 목소리로 둡니다)"). [설정 적용] 결과 알림(main.js)과 프로필 불러오기
// 알림(tabs/character/profiles.js)은 긴 경고 글을 이어 붙이지 않고 "목소리 파일 N개를 확인하세요(목소리·듣기 탭에 표시했습니다)"로 줄이고,
// 목소리·듣기 탭(tabs/ttsfilter/ref_audio.js showRefWarnings)이 그 줄에 단다(관리 패널 7단계 후속 — 예전에는 한 알림에 대시·구분자가 쌓였다).
// 탭 모듈끼리 import하지 않으려고 공용 모듈에 둔다.
// EN: Recognises the per-emotion voice-file warnings (the server's "'{0}' voice file: {1}" template with the emotion key in args[2], or
//     that template wrapped once by a profile load) so the apply / profile-load notices point at the marked rows instead of
//     repeating them, and the voice tab can mark the rows.
// ──────────────────────────────────────────────────────────────────────────────
import { t } from "./i18n.js";

// 서버 config_service._ref_msg 템플릿 — args[0]=감정 이름(중첩), args[1]=사유(중첩 {tpl, args}), args[2]=감정 키(글에는 없다 — 줄을 찾는 열쇠)
export const REF_MSG_TPL = "'{0}' 목소리 파일: {1}"; // loc-ignore — 서버 템플릿과 비교하는 계약 문자열

/** 경고 하나({tpl, args})의 목소리 파일 부분 — 그 틀 자체이거나 그 틀을 첫 인자로 한 겹 감싼 경고면 그 틀(감정 키 args[2]가 있을 때만),
 *  아니면 null(행과 무관한 경고·글). */
export function refPart(meta) {
  if (!meta || typeof meta !== "object" || !Array.isArray(meta.args)) return null;
  const part = meta.tpl === REF_MSG_TPL ? meta : meta.args[0];
  if (!part || typeof part !== "object" || part.tpl !== REF_MSG_TPL || !Array.isArray(part.args)) return null;
  return part.args[2] ? part : null;
}

/** 경고 목록이 가리키는 목소리 파일 수 — 감정 키(args[2])가 같은 경고는 한 파일로 센다(한 파일에 경고가 둘이면 "목소리 파일 2개"라고 했다 —
 *  8단계 검토). 목소리 파일 줄과 무관한 경고는 세지 않는다. */
export function refWarningCount(items) {
  return new Set((items || []).map((m) => refPart(m)).filter(Boolean).map((part) => String(part.args[2]))).size;
}

/** 알림에 붙일 짧은 한 줄 — 목소리 파일 n개를 확인하라는 말과 표시한 곳. */
export function refWarningPointer(n) {
  return t("목소리 파일 {0}개를 확인하세요(목소리·듣기 탭에 표시했습니다)", n);
}
