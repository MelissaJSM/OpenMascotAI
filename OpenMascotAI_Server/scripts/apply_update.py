#!/usr/bin/env python
"""서버 자체 업데이트 적용기 — 관리 패널이 stage(새 버전) 안의 이 스크립트를 별도 프로세스로 띄운다.
    python _update/stage/scripts/apply_update.py --root <서버폴더> --stage <stage> --pid <관리 pid> --python <venv python>
stage의 Core.manager.update.applier(새 버전)를 import해 실행하고, 진행을 콘솔과 <root>/_update/apply.log에 남긴다.
표준 라이브러리만 쓴다(새 requirements가 설치되기 전)."""
import argparse
import datetime
import os
import sys


def main(argv=None) -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--root", required=True); ap.add_argument("--stage", required=True)
    ap.add_argument("--pid", type=int, required=True); ap.add_argument("--python", required=True)
    args = ap.parse_args(argv)
    root, stage = os.path.abspath(args.root), os.path.abspath(args.stage)
    sys.path.insert(0, stage)                                   # 새 버전의 applier를 쓴다
    from Core.manager.update.applier import Applier             # noqa: E402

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

    print("OpenMascotAI 서버 업데이트 적용 중… (이 창은 끝나면 자동으로 닫힙니다)", flush=True)
    code = Applier(root, stage, log).run_all(args.pid, args.python)
    log(f"exit code {code}")
    return code


if __name__ == "__main__":
    sys.exit(main())
