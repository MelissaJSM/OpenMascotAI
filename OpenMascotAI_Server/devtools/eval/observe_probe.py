"""리얼톡 관찰 호출 실측 도구(스펙 2026-09-08 §9-2).

현재 화면을 잡거나 스크린샷 폴더를 받아, 실제 관찰 프롬프트·스키마(Core.ai.llm_prompts)로
llama-server를 직접 부르고(LoRA id 0 — 어댑터가 하나(id 0)인 현재 구성 기준), 서버 검증
(Core.server.observe_timeline) 후 한 줄씩 출력한다.

사용법 (llama-server가 떠 있는 상태, OpenMascotAI_Server 루트에서):
    venv/Scripts/python.exe -m devtools.eval.observe_probe                      # 현재 화면 1장, 720
    venv/Scripts/python.exe -m devtools.eval.observe_probe --dir shots/         # 폴더의 png/jpg 전부
    venv/Scripts/python.exe -m devtools.eval.observe_probe --heights 720,1080 --compare-lora
    venv/Scripts/python.exe -m devtools.eval.observe_probe --process Code --title "observe.py"   # 메타 흉내
결과 JSON은 devtools/eval/results/observe_probe_<timestamp>.json 에 저장된다.

성공 기준: 서로 다른 활동 스크린샷 10장에서 activity 정확 9장 이상, 화면에 없는 대상을 subject로 내는
창작 0장. API 키는 llama-server 프로세스 명령줄(--api-key)에서 읽는다. pytest 수집 대상이 아닌 수동
실행 스크립트다(순수 부분만 tests/test_observe_probe.py가 검사한다).
"""
import argparse
import base64
import io
import json
import os
import re
import subprocess
import sys
import time
from datetime import datetime

import requests
from PIL import Image

import Core.runtime.server_config as server_config
from Core.ai.llm_prompts import OBSERVE_JSON_SCHEMA, _build_observe_messages
from Core.server.observe_gate import FrameMeta
from Core.server.observe_timeline import normalize_observation, verify_observation

PORT = server_config.PORTS.LLAMA_PORT
RESULTS_DIR = os.path.join(os.path.dirname(__file__), "results")


def api_key_from_cmdline(cmdline: str) -> str:
    m = re.search(r"--api-key\s+(\S+)", cmdline or "")
    return m.group(1) if m else ""


def _api_key() -> str:
    out = subprocess.check_output(
        ["powershell", "-NoProfile", "-Command",
         f"Get-CimInstance Win32_Process | Where-Object {{ $_.CommandLine -like '*--port {PORT}*' }} "
         "| ForEach-Object { $_.CommandLine }"], text=True)
    return api_key_from_cmdline(out)


def _capture_screen(path: str) -> None:
    ps = r'''
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
$b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
$bmp.Save("%s", [System.Drawing.Imaging.ImageFormat]::Png)
''' % path.replace("\\", "\\\\")
    subprocess.check_call(["powershell", "-NoProfile", "-Command", ps])


def _jpeg_b64(img: Image.Image, height: int) -> str:
    w = round(img.width * height / img.height)
    buf = io.BytesIO()
    img.resize((w, height), Image.LANCZOS).convert("RGB").save(buf, "JPEG", quality=75)
    return base64.b64encode(buf.getvalue()).decode()


def _user_input(meta: FrameMeta, previous_line: str) -> str:
    window = f"[활성 창]\n{meta.process or '?'} — {meta.title or '(제목 없음)'}\n\n" if meta.present else ""
    return f"{window}[현재 시간]\n{datetime.now():%Y-%m-%d %H:%M:%S}\n\n[직전 구간]\n{previous_line}"


def call_observe(key: str, b64: str, meta: FrameMeta, lora_scale, previous_line="첫 관찰"):
    messages = _build_observe_messages(_user_input(meta, previous_line))
    # 운영 경로 _attach_images(Core/ai/llm_handler.py)와 같은 순서(이미지 parts, 텍스트 part) —
    # 순서가 다르면 실측이 운영과 어긋난다.
    messages[-1] = {"role": "user", "content": [
        {"type": "image_url", "image_url": {"url": f"data:image/jpeg;base64,{b64}"}},
        {"type": "text", "text": messages[-1]["content"]},
    ]}
    body = {"messages": messages, "temperature": server_config.LLM.OBSERVE_TEMPERATURE, "max_tokens": 400,
            "id_slot": 1, "json_schema": OBSERVE_JSON_SCHEMA, "chat_template_kwargs": {"enable_thinking": False}}
    if lora_scale is not None:
        body["lora"] = [{"id": 0, "scale": lora_scale}]
    t = time.perf_counter()
    r = requests.post(f"http://127.0.0.1:{PORT}/v1/chat/completions", json=body,
                      headers={"Authorization": f"Bearer {key}"}, timeout=180)
    dt = time.perf_counter() - t
    try:
        d = r.json()
    except ValueError:
        raise RuntimeError(f"HTTP {r.status_code}: {r.text[:200]}")
    if "choices" not in d:
        raise RuntimeError(d)
    return json.loads(d["choices"][0]["message"]["content"]), dt, d.get("usage", {}).get("prompt_tokens")


def format_row(name: str, height: int, tag: str, res: dict, meta: FrameMeta, secs: float, tokens) -> str:
    raw = normalize_observation(res)
    v = verify_observation(raw, meta)
    return (f"{name} h={height} {tag} {secs:.1f}s tok={tokens} | act={v.activity} app={raw.app}/{v.app} "
            f"subj={v.subject} conf={v.confidence} same={raw.same_as_previous} lookup={v.lookup!r} | ev={v.evidence}")


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--dir", help="스크린샷 폴더(없으면 현재 화면 1장)")
    ap.add_argument("--heights", default="720", help="쉼표 구분 높이 목록")
    ap.add_argument("--compare-lora", action="store_true", help="LoRA 0과 서버 기동 기본 스케일(lora_default)을 나란히")
    ap.add_argument("--process", default="", help="[활성 창] 프로세스명 흉내")
    ap.add_argument("--title", default="", help="[활성 창] 제목 흉내")
    args = ap.parse_args(argv)

    key = _api_key()
    meta = FrameMeta(args.process, args.title)
    if args.dir:
        files = sorted(os.path.join(args.dir, f) for f in os.listdir(args.dir)
                       if f.lower().endswith((".png", ".jpg", ".jpeg")))
    else:
        os.makedirs(RESULTS_DIR, exist_ok=True)
        shot = os.path.join(RESULTS_DIR, "observe_probe_screen.png")
        _capture_screen(shot)
        files = [shot]

    variants = [("lora0", 0.0)] + ([("lora_default", None)] if args.compare_lora else [])
    rows = []
    for path in files:
        with Image.open(path) as img:
            for h in (int(x) for x in args.heights.split(",")):
                b64 = _jpeg_b64(img, h)
                for tag, scale in variants:
                    res, secs, tokens = call_observe(key, b64, meta, scale)
                    row = format_row(os.path.basename(path), h, tag, res, meta, secs, tokens)
                    print(row)
                    rows.append({"file": os.path.basename(path), "height": h, "lora": tag, "secs": secs,
                                 "prompt_tokens": tokens, "raw": res, "row": row})

    os.makedirs(RESULTS_DIR, exist_ok=True)
    out = os.path.join(RESULTS_DIR, f"observe_probe_{datetime.now():%Y%m%d_%H%M%S}.json")
    with open(out, "w", encoding="utf-8") as f:
        json.dump(rows, f, ensure_ascii=False, indent=2)
    print(f"\n저장: {out}")


if __name__ == "__main__":
    sys.exit(main())
