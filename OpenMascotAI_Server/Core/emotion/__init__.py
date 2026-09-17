# ──────────────────────────────────────────────────────────────────────────────
# Core/emotion — 감정 분류(ONNX)
# analyzer(analyze_emotion 진입점)·onnx_classifier(공용 ONNX 시퀀스 분류기)·onnx_device(GPU 고정 SessionOptions).
# 채팅/세그먼트 스트림/관찰/알림/자비스 핸들러가 analyzer.analyze_emotion을 부른다.
# EN: Emotion classification package — analyzer (analyze_emotion entry point used by chat/observe/jarvis
#     handlers), onnx_classifier (generic ONNX sequence classifier) and onnx_device (pin a session to one GPU).
# ──────────────────────────────────────────────────────────────────────────────
