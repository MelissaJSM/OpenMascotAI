1. 현재 프로젝트가 입구부터 각 역할까지 퍼져나가는 모든 코드가 함수에 몰아서 넣기만 집중해서 코드가 매우 난해해졌다.

코드를 시각적으로 보기좋게 풀어서 깨끗하게, 하면서 성능 최적화도 가능하도록 개선했으면 한다.

2. UI 폴더와 CORE 폴더가있다. 말그대로 CORE 는 프로그램 구동에 필요한 핵심 파일을 모아놓은곳이고 UI 는 UI 요소를 모아놓은곳이다.

해당 구조에 맞도록 각 파일을 UI 와 CORE 폴더에 다시 배치할수있도록 한다.

3. Core/ 하위는 층 패키지(db·hardware·runtime·manager·LlamaCpp·server)와 주제 패키지(llm·speech·emotion·jarvis·observe·memory)로 나뉜다. 새 모듈은 주제가 있으면 주제 패키지에, 없으면 층 패키지에 두고, 최상위 Core/에는 __version__.py만 남긴다.

4. UI 문구는 번역을 전제로 쓴다 — 관리 패널 웹 JS의 새 한국어 문구는 `t()`(고정 문구)·`tMsg()`/`tErr()`(서버가 보낸 문구)로 감싸고, 서버가 만들어 보내는 화면 문자열은 `Core/runtime/ui_text.py`의 `ui_str`(고정)·`ui_fields`(값이 끼는 문구, 필드와 `_i18n`을 항상 함께)·`ui_text`(다른 문구의 인자로 들어가는 문구)로 만든다. 화면에 안 보이는 한국어(로그·내부 값·LLM 프롬프트)는 같은 줄에 `# loc-ignore`, 상수로 두는 문구는 `# loc-key`를 단다. 번역은 `scripts/i18n/i18n_scan.py`(`violations`·`missing`·`fill`)로 확인·보충하고, 저장소 루트에서 `python -m pytest scripts/i18n`이 통과해야 한다.
