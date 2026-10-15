// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/redact.js
// 문의용 글에서 사용자 폴더 이름 가리기(보고서 U19, W2 검토 후속) — [진단 정보 복사] 글에 [진단] 줄의 모델·mmproj 경로나
// 예외 근거 줄이 그대로 실려 Windows 사용자 이름(C:\Users\이름)·리눅스/macOS 홈(/home/이름, /Users/이름)이 새던 것을 막는다.
// 경로의 나머지(설치 폴더·파일 이름)는 그대로 둔다 — 문의를 받는 쪽은 어느 파일이 문제인지 봐야 한다.
// 순수 모듈(DOM·import 없음)이라 어느 모듈이든 쓸 수 있다. 규칙(USER_DIR_PATTERNS)은 정적 테스트가 서버 코드로 만든 실제
// [진단] 줄 표본에 같은 글자 그대로 돌려 본다. 부르는 곳: tabs/monitoring/diag_copy.js(진단 정보 글).
// EN: Masks the user-folder name in text meant for support requests — Windows C:\Users\<name> (slash and doubled-
//     backslash forms included) and POSIX /home/<name>, /Users/<name> — keeping the rest of each path. Pure (no DOM, no
//     imports); the static test runs these exact patterns over diagnosis lines produced by the server code.
// ──────────────────────────────────────────────────────────────────────────────

// 규칙 — source는 String.raw 그대로 RegExp에 넘긴다(정적 테스트도 같은 글자를 파이썬 re로 컴파일한다). 첫 묶음은 남길 앞부분.
// \x5c는 역슬래시다 — 파이썬 예외 원문은 경로를 repr로 보여 역슬래시가 두 개씩이라 {1,2}.
// Windows: 드라이브:\Users\ 뒤 한 칸. 띄어 쓴 이름("Jane Doe")은 뒤에 경로 구분자가 올 때만(64자까지), 아니면 공백 전까지.
// POSIX: /home/·/Users/ 뒤 한 칸(이름에 공백이 없다). 이름 글자에서 <·>를 빼 두어 자리 글자(<사용자>)는 다시 가리지 않는다.
export const USER_DIR_PATTERNS = [
  { source: String.raw`([A-Za-z]:[\x5c/]{1,2}Users[\x5c/]{1,2})(?:[^\x5c/:*?"<>|\r\n]{1,64}(?=[\x5c/])|[^\x5c/\s:*?"'<>|]+)`, flags: "gi" },
  { source: String.raw`(/(?:home|Users)/)[^/\s:*?"'<>|]+`, flags: "g" },
];

/** 글 속 사용자 폴더 이름을 placeholder(번역된 자리 글자 — <사용자>/<user>)로 바꾼다. 나머지 경로는 그대로, 두 번 넣어도 같다. */
export function maskUserPaths(text, placeholder) {
  let out = String(text ?? "");
  for (const { source, flags } of USER_DIR_PATTERNS) {
    out = out.replace(new RegExp(source, flags), (_, prefix) => prefix + placeholder);
  }
  return out;
}
