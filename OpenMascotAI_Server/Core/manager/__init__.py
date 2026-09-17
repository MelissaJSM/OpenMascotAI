# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/
# 관리 서버(FastAPI) — 프로세스 감독(supervisor)·다운로드·자체 업데이트(update/)·이벤트/로그 버스·DB 서비스.
# 진입점은 app.create_app() — openmascotai.py가 uvicorn으로 띄우고, 라우터는 routes/ 아래에 있다.
# EN: Management server package (FastAPI) — process supervision, downloads, self-update, event/log buses
#     and DB services. Entry point is app.create_app(), launched by openmascotai.py; routers live in routes/.
# ──────────────────────────────────────────────────────────────────────────────
