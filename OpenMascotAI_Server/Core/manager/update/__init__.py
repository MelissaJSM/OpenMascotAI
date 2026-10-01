# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/update/
# 서버 자체 업데이트 — 순수 로직(semver/feed/manifest/journal/applier) + 오케스트레이션(service).
# applier·journal·manifest는 표준 라이브러리만 쓴다(새 requirements가 설치되기 전에 stage에서 실행된다).
# journal은 적용 저널·결과 표식·중단 복구 — 적용기가 쓰고, 다음에 뜨는 패널(service.cleanup_leftovers)이 읽어 되돌린다.
# 진입점: app.py가 UpdateService를 만들어 routes/update.py에 넘기고, 적용기는 scripts/apply_update.py가 별도 프로세스로
# stage 안의 새 버전 applier를 import해 돌린다. semver.display는 startup_checks에서도 쓴다.
# EN: Self-update package — feed lookup, semver compare, release manifest rules, the stdlib-only applier
#     (run from the staged new version by scripts/apply_update.py) with its apply journal for restoring an
#     interrupted apply, and UpdateService that orchestrates check → download → stage → hand-off.
#     Wired by Core/manager/app.py.
# ──────────────────────────────────────────────────────────────────────────────
