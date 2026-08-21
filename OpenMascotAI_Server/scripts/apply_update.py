#!/usr/bin/env python
"""서버 자체 업데이트 적용기 — 관리 패널이 stage(새 버전) 안의 이 스크립트를 별도 프로세스로 띄운다.
    python _update/stage/scripts/apply_update.py --root <서버폴더> --stage <stage> --pid <관리 pid> --python <venv python>
stage의 Core.manager.update.applier(새 버전)를 import해 실행하고, 진행을 콘솔과 <root>/_update/apply.log에 남긴다.
표준 라이브러리만 쓴다(새 requirements가 설치되기 전).
import 자체가 깨지는 등 부트스트랩 단계에서 무슨 일이 나든(Applier에 못 들어가도) 구 버전을 최선을 다해
재기동하고, 예외는 apply.log에 남긴다 — 사용자가 서버 없이 방치되는 상황을 막기 위함."""
import argparse
import datetime
import os
import subprocess
import sys
import time
import traceback


def main(argv=None) -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--root", required=True); ap.add_argument("--stage", required=True)
    ap.add_argument("--pid", type=int, required=True); ap.add_argument("--python", required=True)
    args = ap.parse_args(argv)
    root, stage = os.path.abspath(args.root), os.path.abspath(args.stage)

    log_path = os.path.join(root, "_update", "apply.log")
    os.makedirs(os.path.dirname(log_path), exist_ok=True)

    def log(line: str):
        stamped = f"[{datetime.datetime.now():%H:%M:%S}] {line}"
        print(stamped, flush=True)
        try:
            with open(log_path, "a", encoding="utf-8") as f:
                f.write(stamped + "\n")
        except Exception:
            pass

    try:
        sys.path.insert(0, stage)                                   # 새 버전의 applier를 쓴다
        from Core.manager.update.applier import Applier              # noqa: E402

        print("OpenMascotAI 서버 업데이트 적용 중… (이 창은 끝나면 자동으로 닫힙니다)", flush=True)
        code = Applier(root, stage, log).run_all(args.pid, args.python)
        log(f"exit code {code}")
    except Exception:
        log("bootstrap exception:\n" + traceback.format_exc())
        try:                                                         # 최선을 다해 구 버전이라도 띄운다
            exe = os.path.join(root, "openmascotai.py")
            if os.name == "nt":
                subprocess.Popen([args.python, exe], cwd=root, creationflags=subprocess.CREATE_NEW_CONSOLE)
            else:
                subprocess.Popen([args.python, exe], cwd=root, start_new_session=True)
        except Exception:
            pass
        code = 1

    if code != 0:
        print("관리 패널이 아직 종료되지 않았습니다 — 이 창을 닫고 openmascotai.py를 직접 다시 실행하세요", flush=True)
        if sys.stdout and sys.stdout.isatty():
            print("…5초 뒤 닫힙니다", flush=True)
            time.sleep(5)
    return code


if __name__ == "__main__":
    sys.exit(main())
