# 방화벽 열기 설명서 페이지 + 관리 패널 링크 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 깃북 설명서에 "방화벽 열기" 페이지(Windows·Windows 서버·우분투)를 더하고, 관리 패널 "다른 기기에서 접속" 카드의 링크가 그 페이지를 새 창으로 열게 한다.

**Architecture:** 설명서 정본은 `docs/manual/ko`·`en`이며 깃북이 Git Sync로 발행한다 — 새 파일 `firewall.md` + 두 `SUMMARY.md` 한 줄이 "항목 추가"의 전부다. 방화벽을 언급하던 기존 페이지 6곳(두 언어)은 새 페이지로 링크한다. 관리 패널은 `docs.js`에 탭 매핑 밖 페이지 URL 함수 `docUrl`을 더하고, `remote.js`가 카드 토글 줄 끝에 `<a target="_blank">`를 그린다. 스펙: `docs/superpowers/specs/2026-10-12-firewall-guide-design.md`.

**Tech Stack:** Markdown(깃북), 바닐라 ES 모듈 JS, CSS, pytest(정적 계약 테스트), `scripts/docs/check_manual.py`, `scripts/i18n/i18n_scan.py`.

**작업 환경:**
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/firewall-guide`(이미 만들어져 있고 스펙 커밋 daa04dff가 있다).
- 파이썬은 반드시 `C:\Users\RPIO_DEV_EX\.conda\envs\projectLucia\python.exe`(아래 `$PY`). 셸의 `python`은 시스템 파이썬이라 pytest가 없다.
- 한국어가 든 파일은 heredoc 대신 Write/Edit 도구로 쓴다(셸 인코딩 사고 방지).
- 커밋 메시지 끝에 `Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>` 한 줄.
- 설명서 규칙(`docs/manual/README.md`): 이모지 금지, 표 3열 이하, 링크는 상대 경로. 영어판은 번역이 아니라 영어 UI 이름에 맞춘 문서.

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `docs/manual/ko/firewall.md` (새) | 한국어 "방화벽 열기" 페이지 — 언제 필요한가·순서·Windows 10/11·Windows 서버·직접 등록·공용 프로필·우분투·확인·안 될 때·보안 |
| `docs/manual/en/firewall.md` (새) | 영어 "Opening the firewall" — 같은 절 구성 |
| `docs/manual/{ko,en}/SUMMARY.md` | "참고/Reference" 묶음에 한 줄 추가(개인정보 다음) |
| `docs/manual/{ko,en}/getting-started/install-server.md` 134행 | 방화벽 문단을 "개인·공용 둘 다, 창이 안 뜨면 새 페이지"로 |
| `docs/manual/{ko,en}/getting-started/install-client.md` 29행 | 2단계 끝에 링크 |
| `docs/manual/{ko,en}/server/monitoring.md` 174행 뒤 | 방화벽 문단 추가(카드의 링크 설명) |
| `docs/manual/{ko,en}/troubleshooting.md` 12행 | 4번 항목에 링크 |
| `docs/manual/{ko,en}/faq.md` 18행 | 링크 |
| `docs/manual/{ko,en}/privacy.md` 43행 | "개인만 허용" → "허용, 공용 분류 주의" + 링크 |
| `OpenMascotAI_Server/Ui/web/js/docs.js` | `export function docUrl(page, lang)` 추가 |
| `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/remote.js` | 토글 줄 끝 링크 `방화벽 여는 방법 ↗` |
| `OpenMascotAI_Server/Ui/web/css/style.css` | `.docs-inline` |
| `OpenMascotAI_Server/Ui/web/i18n/en.json` | 새 키 2개 영어 |
| `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` | 계약 테스트 1건 |

---

### Task 1: 한국어 페이지 `firewall.md` + 목차

**Files:**
- Create: `docs/manual/ko/firewall.md`
- Modify: `docs/manual/ko/SUMMARY.md:36`

- [ ] **Step 1: 페이지 작성**

`docs/manual/ko/firewall.md`를 아래 내용 그대로 만든다(Write 도구).

````markdown
# 방화벽 열기

서버를 다른 컴퓨터나 기기에서 쓸 때, 서버 쪽 컴퓨터의 방화벽이 그 연결을 막지 않게 하는 방법입니다. 서버와 캐릭터를 같은 컴퓨터에서만 쓴다면 이 페이지는 필요 없습니다.

## 언제 필요한가

| 경우 | 방화벽 |
|---|---|
| 서버와 클라이언트가 같은 컴퓨터 | 필요 없음. 같은 컴퓨터 안의 통신은 방화벽이 막지 않습니다 |
| 서버를 다른 컴퓨터나 기기에서 쓴다 | **서버 쪽 컴퓨터** 에서 아래 두 포트를 엽니다 |
| 클라이언트 쪽 컴퓨터 | 필요 없음. 연결은 전부 클라이언트에서 서버로 나가는 방향이고, 나가는 연결은 기본으로 허용됩니다 |

여는 포트는 둘뿐입니다. 둘 다 TCP입니다.

| 포트 | 무엇 | 비고 |
|---|---|---|
| 3545 | 메인 서버. 대화·음성인식·알림 | 클라이언트 서버 탭의 포트와 같은 값 |
| 3546 | 음성 파일 서버. 캐릭터 목소리 파일 전달 | 열지 않으면 글은 오는데 목소리가 안 납니다 |

포트를 바꿨다면 모니터링 탭 **다른 기기에서 접속** 카드의 주소 칸 옆에 적힌 값을 대신 씁니다. 대화 모델·음성 합성·관리 패널이 쓰는 다른 포트는 이 컴퓨터 안에서만 쓰므로 열지 않습니다.

## 전체 순서

1. 서버 쪽 관리 패널 모니터링 탭에서 **다른 기기에서 접속 허용** 을 켜고 **설정 적용** 을 누릅니다. 서버가 켜져 있으면 다시 켜집니다([모니터링](server/monitoring.md))
2. 이 페이지대로 서버 쪽 컴퓨터의 방화벽을 엽니다
3. 같은 카드에서 **접속 토큰** 을 만들어 둡니다
4. 다른 기기의 클라이언트 설정 창 **서버** 탭에 서버 컴퓨터의 IP, 포트, 토큰을 넣습니다([클라이언트 설치](getting-started/install-client.md))

## Windows 10·11

다른 기기 접속을 허용한 뒤 서버를 처음 켜면 **Windows 보안 경고** 창이 뜹니다. 어느 네트워크에서 허용할지 묻는 창입니다. **개인 네트워크** 와 **공용 네트워크** 를 둘 다 체크하고 **액세스 허용** 을 누르세요. 집 네트워크인데도 Windows가 공용으로 분류해 둔 경우가 흔해서, 개인만 허용하면 막힐 수 있습니다.

창을 못 봤거나 **취소** 를 눌렀다면 아래 "직접 등록하기"대로 합니다. 취소를 눌렀던 컴퓨터는 "그래도 안 될 때"의 차단 규칙 항목도 보세요.

## Windows 서버

Windows Server 계열은 이 허용 창이 뜨지 않는 것이 보통입니다. 방화벽은 켜져 있고 들어오는 연결은 막혀 있으므로, 규칙을 넣기 전에는 다른 기기가 서버에 전혀 붙지 못합니다. 아래 "직접 등록하기"대로 규칙을 넣으세요.

## 직접 등록하기

두 방법 중 하나면 됩니다. 명령 한 줄이 가장 빠릅니다.

### 명령 한 줄

시작 버튼을 오른쪽 클릭해 **터미널(관리자)** 또는 **Windows PowerShell(관리자)** 를 열고 아래를 붙여 넣습니다.

```
netsh advfirewall firewall add rule name="OpenMascotAI Server" dir=in action=allow protocol=TCP localport=3545,3546 profile=any
```

`확인.` 이라고 나오면 등록된 것입니다(영어 Windows는 `Ok.`). 포트를 바꿨다면 `localport=` 뒤의 숫자를 바꿔 넣습니다. 관리자 창이 아니면 권한 상승이 필요하다며 거부되니 관리자 창에서 다시 실행하세요.

| 하고 싶은 것 | 명령 |
|---|---|
| 등록됐는지 보기 | `netsh advfirewall firewall show rule name="OpenMascotAI Server"` |
| 지우기 | `netsh advfirewall firewall delete rule name="OpenMascotAI Server"` |

### 화면에서

1. **Windows 보안** → **방화벽 및 네트워크 보호** → 맨 아래 **고급 설정** 을 엽니다. 실행 창(Win+R)에 `wf.msc` 를 넣어도 같은 창입니다
2. 왼쪽 **인바운드 규칙** 을 고르고 오른쪽 **새 규칙** 을 누릅니다
3. 규칙 종류 **포트** → **TCP**, **특정 로컬 포트** 에 `3545,3546`
4. **연결 허용** → 프로필은 **도메인·개인·공용** 모두 체크
5. 이름에 `OpenMascotAI Server` 를 넣고 마칩니다

## 네트워크가 공용으로 잡혀 있을 때

Windows는 네트워크마다 개인·공용 프로필을 두고, 방화벽 규칙도 프로필별로 적용합니다. 개인 프로필에만 허용한 규칙은 공용으로 분류된 네트워크에서는 듣지 않습니다. 위의 명령과 화면 순서는 모든 프로필에 규칙을 넣으므로 그대로 두면 됩니다.

네트워크 자체를 개인으로 바꾸고 싶다면 **설정** → **네트워크 및 인터넷** → 연결된 네트워크의 **속성** → **네트워크 프로필 유형** 을 **개인** 으로 고릅니다. 관리자 PowerShell에서는 `Get-NetConnectionProfile` 로 지금 분류를 보고, `Set-NetConnectionProfile -InterfaceAlias "이더넷" -NetworkCategory Private` 처럼 바꿀 수 있습니다. 따옴표 안은 그 네트워크 어댑터 이름입니다.

## 우분투

우분투의 방화벽은 ufw이고 처음에는 꺼져 있습니다. 먼저 상태를 봅니다.

```
sudo ufw status
```

`Status: inactive` 면 방화벽이 아무것도 막지 않으므로 할 일이 없습니다. `Status: active` 면 두 포트를 허용합니다.

```
sudo ufw allow 3545/tcp comment 'OpenMascotAI Server'
sudo ufw allow 3546/tcp comment 'OpenMascotAI Server'
```

다시 `sudo ufw status` 를 치면 두 줄이 `ALLOW` 로 보입니다. 지우려면 `sudo ufw delete allow 3545/tcp` 와 `sudo ufw delete allow 3546/tcp` 입니다.

ufw 대신 firewalld를 쓰는 배포판은 다음 두 줄입니다.

```
sudo firewall-cmd --permanent --add-port=3545/tcp --add-port=3546/tcp
sudo firewall-cmd --reload
```

## 잘 열렸는지 확인

서버를 켠 뒤 **다른 기기** 의 브라우저에서 `http://서버IP:3545/health` 를 엽니다. 예를 들어 서버 IP가 192.168.0.10이면 `http://192.168.0.10:3545/health` 입니다.

| 보이는 것 | 뜻 |
|---|---|
| `{"status":"ok", ...}` | 통과. 방화벽이 열려 있고 서버가 준비됐습니다 |
| `{"status":"warming_up"}` | 닿았습니다. 모델을 올리는 중이니 잠시 뒤 다시 보세요 |
| 401 | 닿았습니다. 접속 토큰이 켜져 있어 브라우저를 거절한 것뿐입니다 |
| 바로 `연결을 거부했습니다` | 방화벽이 아니라 **다른 기기에서 접속 허용** 이 꺼져 있습니다. 켜고 **설정 적용** |
| 한참 기다리다 실패 | 방화벽이 막고 있습니다. 규칙과 포트를 다시 보세요 |

클라이언트 설정 창 **서버** 탭의 **서버 상태** 가 초록색 `정상` 이면 끝입니다.

## 그래도 안 될 때

| 증상 | 원인과 할 일 |
|---|---|
| 바로 거부된다 | 서버 쪽 **다른 기기에서 접속 허용** 이 꺼져 있습니다(주소가 `127.0.0.1`). 켜고 **설정 적용** |
| 시간 초과 | 규칙이 없거나 포트가 다릅니다. 위의 보기 명령으로 규칙의 포트를 확인하세요 |
| Windows에서 전에 허용 창을 **취소** 했다 | 그때 `python.exe` 를 **차단** 하는 규칙이 생기고, 차단 규칙은 포트 허용보다 먼저 적용됩니다. **인바운드 규칙** 목록에서 python 항목 중 빨간 금지 표시가 붙은 것을 지우거나, **방화벽을 통해 앱 허용** 에서 python 줄의 개인·공용을 체크하세요 |
| `서버: 접속 토큰이 맞지 않아요` | 클라이언트 서버 탭의 **접속 토큰** 칸에 서버의 토큰을 넣으세요 |
| 같은 Wi-Fi인데도 안 된다 | 게스트 네트워크나 AP 격리는 기기끼리의 통신을 막습니다. 같은 공유기의 일반 네트워크에 붙이세요 |
| 집 밖에서 접속하고 싶다 | 공유기의 포트 포워딩이 따로 필요합니다. 이 설명서의 범위 밖이며, 열 때는 반드시 **접속 토큰** 을 켜세요 |

## 보안

다른 기기 접속을 열어 둘 때는 **접속 토큰** 을 켜 두세요. 토큰을 아는 기기만 들어옵니다. 다른 기기를 더 쓰지 않게 되면 **다른 기기에서 접속 허용** 을 끄고 **설정 적용** 을 누른 뒤, 방화벽 규칙도 위의 지우기 명령으로 지우세요. 무엇이 밖으로 나가는지는 [개인정보와 네트워크](privacy.md)에 있습니다.
````

- [ ] **Step 2: 검사기로 "목차에 없음"을 확인(실패 먼저)**

Run: `$PY scripts/docs/check_manual.py docs/manual/ko`
Expected:
```
[docs/manual/ko] 문제 1건
  - SUMMARY에 없는 페이지: firewall.md
```

- [ ] **Step 3: 목차에 넣기**

`docs/manual/ko/SUMMARY.md`에서

```
* [개인정보와 네트워크](privacy.md)
```
바로 다음 줄에 추가:
```
* [방화벽 열기](firewall.md)
```
(결과 순서: 개인정보와 네트워크 → 방화벽 열기 → 자주 묻는 질문 → 문제 해결)

- [ ] **Step 4: 검사기 통과**

Run: `$PY scripts/docs/check_manual.py docs/manual/ko`
Expected: `[docs/manual/ko] 통과`

- [ ] **Step 5: 커밋**

```bash
git add docs/manual/ko/firewall.md docs/manual/ko/SUMMARY.md
git commit -F - <<'EOF'
docs(manual): 방화벽 열기 페이지(ko) — Windows 10·11 허용 창, Windows 서버 직접 등록(netsh·화면), 공용 프로필, 우분투 ufw·firewalld, 확인·문제 해결·보안

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
EOF
```

---

### Task 2: 영어 페이지 `firewall.md` + 목차

**Files:**
- Create: `docs/manual/en/firewall.md`
- Modify: `docs/manual/en/SUMMARY.md:36`

- [ ] **Step 1: 페이지 작성**

`docs/manual/en/firewall.md`를 아래 내용 그대로 만든다(Write 도구).

````markdown
# Opening the firewall

How to keep the firewall on the server computer from blocking connections when you use the server from another computer or device. If the server and the character run on the same computer, you do not need this page.

## When you need this

| Case | Firewall |
|---|---|
| Server and client on the same computer | Not needed. Traffic inside one computer is not blocked |
| Server used from another computer or device | Open the two ports below on the **server computer** |
| The client computer | Not needed. Every connection goes out from the client to the server, and outgoing connections are allowed by default |

Only two ports are involved. Both are TCP.

| Port | What | Note |
|---|---|---|
| 3545 | Main server: chat, speech recognition, notifications | The same value as the port in the client's Server tab |
| 3546 | Voice file server: delivers the character's voice files | Without it, text arrives but no voice plays |

If you changed the ports, use the values shown next to the address fields in the **Connecting from other devices** card of the Monitoring tab instead. The other ports used by the chat model, voice synthesis and the control panel stay inside the computer and are not opened.

## The whole sequence

1. In the Monitoring tab of the server's control panel, turn on **Allow other devices** and press **Apply settings**. A running server restarts ([Monitoring](server/monitoring.md))
2. Open the firewall on the server computer as described on this page
3. Create an **Access token** in the same card
4. In the client on the other device, enter the server computer's IP, port and token in the **Server** tab of the settings window ([Installing the client](getting-started/install-client.md))

## Windows 10 and 11

The first time the server starts after you allow other devices, a **Windows Security Alert** window appears asking on which networks to allow it. Check both **Private networks** and **Public networks**, then press **Allow access**. Windows often classifies a home network as public, so allowing private only can leave you blocked.

If you did not see the window or pressed **Cancel**, follow "Adding the rule yourself" below. If you pressed Cancel at some point, also read the block-rule row under "If it still does not connect".

## Windows Server

On Windows Server editions this window usually does not appear. The firewall is on and incoming connections are blocked, so until you add a rule no other device can reach the server at all. Add the rule as described in "Adding the rule yourself".

## Adding the rule yourself

Either method works. The single command is the fastest.

### One command

Right-click the Start button, open **Terminal (Admin)** or **Windows PowerShell (Admin)**, and paste:

```
netsh advfirewall firewall add rule name="OpenMascotAI Server" dir=in action=allow protocol=TCP localport=3545,3546 profile=any
```

`Ok.` means the rule is in. If you changed the ports, change the numbers after `localport=`. Without administrator rights the command is refused with a message that elevation is required; run it again from an administrator window.

| To | Command |
|---|---|
| See whether it is registered | `netsh advfirewall firewall show rule name="OpenMascotAI Server"` |
| Remove it | `netsh advfirewall firewall delete rule name="OpenMascotAI Server"` |

### In the firewall window

1. Open **Windows Security** → **Firewall & network protection** → **Advanced settings** at the bottom. Typing `wf.msc` in the Run box (Win+R) opens the same window
2. Select **Inbound Rules** on the left and press **New Rule** on the right
3. Rule type **Port** → **TCP**, **Specific local ports** `3545,3546`
4. **Allow the connection** → check all three profiles, **Domain, Private and Public**
5. Name it `OpenMascotAI Server` and finish

## When the network is marked Public

Windows gives each network a profile, private or public, and applies firewall rules per profile. A rule allowed for the private profile only is ignored on a network marked public. The command and the window steps above add the rule for every profile, so you can leave them as they are.

To change the network itself to private, open **Settings** → **Network & internet** → the connected network's **Properties** → **Network profile type** → **Private**. In an administrator PowerShell, `Get-NetConnectionProfile` shows the current classification and `Set-NetConnectionProfile -InterfaceAlias "Ethernet" -NetworkCategory Private` changes it; the quoted name is the network adapter.

## Ubuntu

Ubuntu's firewall is ufw, and it starts out disabled. Check its state first.

```
sudo ufw status
```

`Status: inactive` means the firewall blocks nothing and there is nothing to do. If it says `Status: active`, allow the two ports.

```
sudo ufw allow 3545/tcp comment 'OpenMascotAI Server'
sudo ufw allow 3546/tcp comment 'OpenMascotAI Server'
```

Run `sudo ufw status` again and both lines show `ALLOW`. To remove them, use `sudo ufw delete allow 3545/tcp` and `sudo ufw delete allow 3546/tcp`.

On distributions that use firewalld instead of ufw, it is these two lines.

```
sudo firewall-cmd --permanent --add-port=3545/tcp --add-port=3546/tcp
sudo firewall-cmd --reload
```

## Checking that it worked

With the server running, open `http://SERVER-IP:3545/health` in a browser on the **other device**. If the server's IP is 192.168.0.10, that is `http://192.168.0.10:3545/health`.

| What you see | Meaning |
|---|---|
| `{"status":"ok", ...}` | Pass. The firewall is open and the server is ready |
| `{"status":"warming_up"}` | Reached. The model is still loading; try again shortly |
| 401 | Reached. An access token is on and the browser was simply refused |
| `Connection refused` right away | Not the firewall. **Allow other devices** is off on the server. Turn it on and **Apply settings** |
| A long wait, then failure | The firewall is blocking. Check the rule and the ports again |

When **Server status** in the **Server** tab of the client settings window shows a green `OK`, you are done.

## If it still does not connect

| Symptom | Cause and what to do |
|---|---|
| Refused immediately | **Allow other devices** is off on the server (the address is `127.0.0.1`). Turn it on and **Apply settings** |
| Timeout | No rule, or the ports differ. Check the rule's ports with the show command above |
| You pressed **Cancel** on the Windows alert earlier | That created a rule that **blocks** `python.exe`, and block rules win over port allows. In **Inbound Rules**, delete the python entries with the red block icon, or check Private and Public on the python line under **Allow an app through firewall** |
| `Server: access token rejected` | Enter the server's token in the **Access token** field of the client's Server tab |
| Same Wi-Fi but still nothing | Guest networks and AP isolation block traffic between devices. Join the router's normal network |
| You want to connect from outside the home | That needs port forwarding on the router, which is outside this manual. If you open it, always turn the **Access token** on |

## Security

Keep an **Access token** on while other devices are allowed; only devices that know it get in. When you stop using other devices, turn **Allow other devices** off, press **Apply settings**, and remove the firewall rule with the delete command above. What leaves the computer is described in [Privacy and network](privacy.md).
````

- [ ] **Step 2: 검사기로 "목차에 없음"을 확인(실패 먼저)**

Run: `$PY scripts/docs/check_manual.py docs/manual/en`
Expected:
```
[docs/manual/en] 문제 1건
  - SUMMARY에 없는 페이지: firewall.md
```

- [ ] **Step 3: 목차에 넣기**

`docs/manual/en/SUMMARY.md`에서

```
* [Privacy and network](privacy.md)
```
바로 다음 줄에 추가:
```
* [Opening the firewall](firewall.md)
```

- [ ] **Step 4: 검사기 통과**

Run: `$PY scripts/docs/check_manual.py docs/manual/en`
Expected: `[docs/manual/en] 통과`

- [ ] **Step 5: 커밋**

```bash
git add docs/manual/en/firewall.md docs/manual/en/SUMMARY.md
git commit -F - <<'EOF'
docs(manual): Opening the firewall page (en) — same sections as ko, English Windows/panel names

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
EOF
```

---

### Task 3: 기존 한국어 페이지 6곳을 새 페이지로 링크

**Files:**
- Modify: `docs/manual/ko/getting-started/install-server.md:134`
- Modify: `docs/manual/ko/getting-started/install-client.md:29`
- Modify: `docs/manual/ko/server/monitoring.md:174` (뒤에 문단 추가)
- Modify: `docs/manual/ko/troubleshooting.md:12`
- Modify: `docs/manual/ko/faq.md:18`
- Modify: `docs/manual/ko/privacy.md:43`

각 항목은 Edit 도구로 "지금" 문자열을 "바꿀 내용"으로 정확히 치환한다(다른 문장은 건드리지 않는다).

- [ ] **Step 1: install-server.md 134행 문단 교체**

지금:
```
새로 설치하면 서버는 이 컴퓨터의 클라이언트만 받으므로 윈도우 방화벽이 묻지 않는 것이 보통입니다. 모니터링 탭에서 [다른 기기에서 접속 허용](../server/monitoring.md)을 켜면 서버를 켤 때 방화벽이 허용을 물을 수 있습니다. 이때 집이나 회사 같은 개인 네트워크를 허용하세요. 이 컴퓨터에서만 쓴다면 허용하지 않아도 됩니다.
```
바꿀 내용:
```
새로 설치하면 서버는 이 컴퓨터의 클라이언트만 받으므로 윈도우 방화벽이 묻지 않는 것이 보통입니다. 모니터링 탭에서 [다른 기기에서 접속 허용](../server/monitoring.md)을 켜면 서버를 켤 때 방화벽이 허용을 물을 수 있습니다. 이때 개인 네트워크와 공용 네트워크를 둘 다 허용하세요. 집 네트워크를 공용으로 분류해 둔 경우가 흔합니다. Windows 서버나 우분투처럼 창이 뜨지 않는 환경은 [방화벽 열기](../firewall.md)대로 직접 엽니다. 이 컴퓨터에서만 쓴다면 허용하지 않아도 됩니다.
```

- [ ] **Step 2: install-client.md 29행**

지금:
```
2. 서버 쪽 컴퓨터의 방화벽에서 3545와 3546 포트를 엽니다
```
바꿀 내용:
```
2. 서버 쪽 컴퓨터의 방화벽에서 3545와 3546 포트를 엽니다([방화벽 열기](../firewall.md))
```

- [ ] **Step 3: server/monitoring.md — 174행 문단 뒤에 문단 추가**

174행(`켜면 아래 **메인 서버 주소** 와 ...` 로 시작해 `... 칸 옆의 포트를 넣으세요.` 로 끝나는 문단)과 다음 문단(`다른 기기 접속을 열어 둘 때는 **접속 토큰** 을 함께 쓰세요.`) 사이에 빈 줄을 두고 추가:
```
서버 컴퓨터의 방화벽이 막으면 접속 허용을 켜도 다른 기기가 들어올 수 없습니다. 카드 오른쪽의 **방화벽 여는 방법** 을 누르면 Windows·Windows 서버·우분투별로 포트 3545·3546을 여는 방법이 적힌 [방화벽 열기](../firewall.md)가 새 창에 열립니다. Windows 서버처럼 허용 창이 뜨지 않는 환경은 꼭 보세요.
```

- [ ] **Step 4: troubleshooting.md 12행**

지금(일부):
```
방화벽에서 3545·3546이 열려 있는지, 서버에 접속 토큰을 켰다면
```
바꿀 내용:
```
방화벽에서 3545·3546이 열려 있는지([방화벽 열기](firewall.md)), 서버에 접속 토큰을 켰다면
```

- [ ] **Step 5: faq.md 18행**

지금(일부):
```
같은 네트워크여야 하고 방화벽에서 3545·3546 포트를 열어야 합니다. 서버에
```
바꿀 내용:
```
같은 네트워크여야 하고 방화벽에서 3545·3546 포트를 열어야 합니다([방화벽 열기](firewall.md)). 서버에
```

- [ ] **Step 6: privacy.md 43행 문단 교체**

지금:
```
클라이언트와 서버는 같은 컴퓨터라도 네트워크로 이야기합니다. 같은 컴퓨터 안의 통신에는 방화벽 허용이 필요 없습니다. 다른 기기 접속을 허용한 뒤 방화벽이 물으면 개인 네트워크만 허용하세요.
```
바꿀 내용:
```
클라이언트와 서버는 같은 컴퓨터라도 네트워크로 이야기합니다. 같은 컴퓨터 안의 통신에는 방화벽 허용이 필요 없습니다. 다른 기기 접속을 허용한 뒤 방화벽이 물으면 허용하세요. 집 네트워크를 공용으로 분류해 둔 경우가 흔해 개인 네트워크만 허용하면 막힐 수 있습니다([방화벽 열기](firewall.md)).
```

- [ ] **Step 7: 검사기(링크 깨짐 없음)**

Run: `$PY scripts/docs/check_manual.py docs/manual/ko`
Expected: `[docs/manual/ko] 통과`
그리고 `git grep -n "firewall.md" -- docs/manual/ko` 결과가 SUMMARY 포함 7줄(install-server·install-client·monitoring·troubleshooting·faq·privacy·SUMMARY).

- [ ] **Step 8: 커밋**

```bash
git add docs/manual/ko
git commit -F - <<'EOF'
docs(manual): 방화벽 언급 6곳(ko)을 방화벽 열기 페이지로 링크 — 개인·공용 둘 다 허용, 모니터링 카드의 [방화벽 여는 방법] 설명

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
EOF
```

---

### Task 4: 기존 영어 페이지 6곳 링크

**Files:**
- Modify: `docs/manual/en/getting-started/install-server.md:134`
- Modify: `docs/manual/en/getting-started/install-client.md:29`
- Modify: `docs/manual/en/server/monitoring.md:174` (뒤에 문단 추가)
- Modify: `docs/manual/en/troubleshooting.md:12`
- Modify: `docs/manual/en/faq.md:18`
- Modify: `docs/manual/en/privacy.md:43`

- [ ] **Step 1: install-server.md 134행 문단 교체**

지금:
```
On a fresh install the server accepts only clients on this computer, so Windows Firewall usually does not ask anything. If you turn on [Allow other devices](../server/monitoring.md) in the Monitoring tab, the firewall may ask for permission when the server starts. Allow it for private networks such as home or office. If you only use this computer, you do not have to allow it.
```
바꿀 내용:
```
On a fresh install the server accepts only clients on this computer, so Windows Firewall usually does not ask anything. If you turn on [Allow other devices](../server/monitoring.md) in the Monitoring tab, the firewall may ask for permission when the server starts. Allow it for both private and public networks; Windows often classifies a home network as public. Where no window appears, such as on Windows Server or Ubuntu, open the ports yourself as described in [Opening the firewall](../firewall.md). If you only use this computer, you do not have to allow it.
```

- [ ] **Step 2: install-client.md 29행**

지금:
```
2. Open ports 3545 and 3546 in the firewall on the server machine
```
바꿀 내용:
```
2. Open ports 3545 and 3546 in the firewall on the server machine ([Opening the firewall](../firewall.md))
```

- [ ] **Step 3: server/monitoring.md — 174행 문단 뒤에 문단 추가**

174행(`When it is on, the **Main server address** ...` 로 시작하는 문단)과 다음 문단(`When you leave other devices allowed, use an **access token** as well.`) 사이에 빈 줄을 두고 추가:
```
If the firewall on the server computer blocks the ports, other devices cannot get in even with the toggle on. Press **How to open the firewall** on the right of the card to open [Opening the firewall](../firewall.md) in a new window; it covers ports 3545 and 3546 on Windows, Windows Server and Ubuntu. Read it especially where no permission window appears, such as on Windows Server.
```

- [ ] **Step 4: troubleshooting.md 12행**

지금(일부):
```
that 3545 and 3546 are open in its firewall, and, if the server
```
바꿀 내용:
```
that 3545 and 3546 are open in its firewall ([Opening the firewall](firewall.md)), and, if the server
```

- [ ] **Step 5: faq.md 18행**

지금(일부):
```
They must be on the same network, and ports 3545 and 3546 must be open in the firewall. Set an
```
바꿀 내용:
```
They must be on the same network, and ports 3545 and 3546 must be open in the firewall ([Opening the firewall](firewall.md)). Set an
```

- [ ] **Step 6: privacy.md 43행 문단 교체**

지금:
```
The client and server talk over the network even on the same machine. Traffic inside one computer needs no firewall permission. If the firewall asks after you allow other devices, allow private networks only.
```
바꿀 내용:
```
The client and server talk over the network even on the same machine. Traffic inside one computer needs no firewall permission. If the firewall asks after you allow other devices, allow it. Windows often classifies a home network as public, so allowing private networks only can leave you blocked ([Opening the firewall](firewall.md)).
```

- [ ] **Step 7: 검사기 + 문서 테스트**

Run: `$PY scripts/docs/check_manual.py docs/manual/ko docs/manual/en`
Expected: 두 줄 모두 `통과`.
Run: `$PY -m pytest scripts/docs -q`
Expected: 모두 passed (검사기·촬영 스크립트의 순수 함수 테스트).
그리고 `git grep -n "firewall.md" -- docs/manual/en` 결과가 7줄.

- [ ] **Step 8: 커밋**

```bash
git add docs/manual/en
git commit -F - <<'EOF'
docs(manual): link the six firewall mentions (en) to Opening the firewall — allow private and public, describe the card's How to open the firewall link

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
EOF
```

---

### Task 5: 관리 패널 링크 — 계약 테스트 → docs.js → remote.js → CSS

**Files:**
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` (파일 끝에 추가)
- Modify: `OpenMascotAI_Server/Ui/web/js/docs.js` (`pageUrl` 아래)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/remote.js` (머리 주석·import·`cardHtml` 토글 줄)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (`.docs-link:hover` 아래)

- [ ] **Step 1: 실패하는 계약 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 맨 끝에 추가(`MANUAL`·`_read`·`_read_css`는 이미 모듈에 있다):

```python
def test_firewall_guide_link_wiring():
    """다른 기기 접속 카드의 [방화벽 여는 방법 ↗] — remote.js가 docs.docUrl("firewall")로 새 창 링크를 그리고,
    그 페이지가 ko/en 설명서 파일로 있으며 두 목차(SUMMARY.md)에 올라 있다(깃북 경로 = 파일 경로)."""
    assert "export function docUrl" in _read("docs.js")
    remote = _read(os.path.join("tabs", "monitoring", "remote.js"))
    assert 'docUrl("firewall"' in remote
    assert re.search(r'<a class="docs-inline"[^>]*target="_blank"[^>]*rel="noopener"', remote, flags=re.S), \
        "방화벽 링크 앵커 속성 누락"
    assert ".docs-inline" in _read_css("style.css")
    for lang in ("ko", "en"):
        assert os.path.isfile(os.path.join(MANUAL, lang, "firewall.md")), f"{lang}/firewall.md 없음"
        with open(os.path.join(MANUAL, lang, "SUMMARY.md"), encoding="utf-8") as f:
            assert "(firewall.md)" in f.read(), f"{lang}/SUMMARY.md에 firewall.md 없음"
```

- [ ] **Step 2: 실패 확인**

Run (서버 폴더에서): `cd OpenMascotAI_Server && $PY -m pytest tests/manager/test_web_ui_static.py::test_firewall_guide_link_wiring -q`
Expected: FAIL — `assert "export function docUrl" in ...` 에서 AssertionError.

- [ ] **Step 3: docs.js에 `docUrl` 추가**

`OpenMascotAI_Server/Ui/web/js/docs.js`의 `pageUrl` 함수 바로 아래에:

```js
/** 탭 매핑 밖의 설명서 페이지 URL — page는 파일 경로(확장자 없음, 예: "firewall"). 깃북이 실제 슬러그로 307 리다이렉트한다. */
export function docUrl(page, lang) {
  return siteUrl(lang) + "/" + page;
}
```

머리 주석의 첫 줄 설명 뒤에 한 줄 보탠다:
```js
// 탭 매핑 밖의 페이지(다른 기기 접속 카드의 [방화벽 여는 방법 ↗] → firewall)는 docUrl(page, lang)로 만든다.
```
(docs.js는 여전히 `t()`를 쓰지 않고 탭 모듈을 import하지 않는다 — 기존 계약 테스트 `test_docs_link_wiring`.)

- [ ] **Step 4: remote.js에 링크**

`OpenMascotAI_Server/Ui/web/js/tabs/monitoring/remote.js`:

(a) import 두 줄 수정·추가 — 지금:
```js
import { t, tErr } from "../../i18n.js";
```
바꿀 내용:
```js
import { language, t, tErr } from "../../i18n.js";
import { docUrl } from "../../docs.js";
```

(b) `cardHtml()`의 토글 줄 — 지금:
```js
      <div class="row">
        <label><input type="checkbox" id="mon-allow-remote"> ${t("다른 기기에서 접속 허용")}</label>
        <span class="muted grow">${t("켜고 [설정 적용]을 누르면 서버가 다시 켜지면서 같은 네트워크의 다른 기기도 접속할 수 있습니다. 끄면 이 컴퓨터의 클라이언트만 받습니다.")}</span>
      </div>
```
바꿀 내용:
```js
      <div class="row">
        <label><input type="checkbox" id="mon-allow-remote"> ${t("다른 기기에서 접속 허용")}</label>
        <span class="muted grow">${t("켜고 [설정 적용]을 누르면 서버가 다시 켜지면서 같은 네트워크의 다른 기기도 접속할 수 있습니다. 끄면 이 컴퓨터의 클라이언트만 받습니다.")}</span>
        <a class="docs-inline" href="${docUrl("firewall", language())}" target="_blank" rel="noopener"
           title="${t("서버 컴퓨터의 방화벽에서 3545·3546 포트를 여는 방법(Windows·Windows 서버·우분투)을 설명서에서 봅니다")}">${t("방화벽 여는 방법")} ↗</a>
      </div>
```

(c) 머리 주석 — `//   · 접속 토큰은 [설정 적용]을 거치지 않는다` 줄 앞에 한 줄 추가:
```js
//   · 토글 줄 끝 [방화벽 여는 방법 ↗]는 설명서 "방화벽 열기"(docs.docUrl("firewall") — 현재 언어의 깃북 페이지)를 새 창으로 연다.
//     프로그램이 방화벽을 대신 등록하지는 않는다(사용자 결정 2026-10-12, 스펙 firewall-guide §1). 언어 전환은 페이지 새로 읽기라
//     렌더 시점의 언어면 된다.
```
EN 주석 줄(`// EN: "Connecting from other devices" card — ...`) 끝에 `A "How to open the firewall" link opens the manual page in a new window.` 를 덧붙인다.

- [ ] **Step 5: CSS**

`OpenMascotAI_Server/Ui/web/css/style.css`의 `.docs-link:hover { ... }` 줄 바로 아래에:

```css
/* 카드 안의 설명서 링크(다른 기기 접속 카드의 [방화벽 여는 방법 ↗]) — .docs-link의 줄 안 판. */
.docs-inline {
  padding: 4px 10px;
  border: 1px solid var(--border);
  border-radius: var(--radius-sm);
  color: var(--muted);
  font-size: 12px;
  text-decoration: none;
  white-space: nowrap;
}
.docs-inline:hover { background: var(--panel-hi); color: var(--text); }
```

- [ ] **Step 6: 테스트 통과 확인(새 것 + 기존 docs 계약 3건)**

Run: `cd OpenMascotAI_Server && $PY -m pytest tests/manager/test_web_ui_static.py -q -k "docs or firewall"`
Expected: 4 passed.

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/docs.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring/remote.js OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -F - <<'EOF'
feat(server): 다른 기기 접속 카드에 [방화벽 여는 방법 ↗] 링크 — docs.docUrl로 현재 언어의 깃북 "방화벽 열기" 페이지를 새 창으로 + 계약 테스트

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
EOF
```

---

### Task 6: 새 문구 영어 표 채우기(i18n)

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구가 쓴다)

- [ ] **Step 1: 누락 키 확인(실패 먼저)**

Run (저장소 루트): `$PY scripts/i18n/i18n_scan.py missing web`
Expected: JSON 배열에 두 항목 — `"ko": "방화벽 여는 방법"` 과 `"ko": "서버 컴퓨터의 방화벽에서 3545·3546 포트를 여는 방법(Windows·Windows 서버·우분투)을 설명서에서 봅니다"`, 둘 다 `"en": ""`.
Run: `$PY -m pytest scripts/i18n -q`
Expected: 게이트 테스트 실패(표에 없는 필수 키 2개).

- [ ] **Step 2: 번역 파일 작성**

스크래치 폴더 `C:\Users\RPIO_D~1\AppData\Local\Temp\claude\C--Users-RPIO-DEV-EX-Documents-GitHub-OpenMascotAI\26cc1625-0df3-4637-b586-0c1765d18d0a\scratchpad\firewall_i18n.json` 에(Write 도구):

```json
{
  "방화벽 여는 방법": "How to open the firewall",
  "서버 컴퓨터의 방화벽에서 3545·3546 포트를 여는 방법(Windows·Windows 서버·우분투)을 설명서에서 봅니다": "Opens the manual page on opening ports 3545 and 3546 in the server computer's firewall (Windows, Windows Server, Ubuntu)"
}
```

- [ ] **Step 3: 채우기**

Run: `$PY scripts/i18n/i18n_scan.py fill web "<위 파일 경로>"`
Expected: "채우지 않음" 목록 없이 종료 코드 0. `git diff --stat OpenMascotAI_Server/Ui/web/i18n/en.json` 에 추가 줄이 보인다(항목 2개).

- [ ] **Step 4: 게이트 통과**

Run: `$PY scripts/i18n/i18n_scan.py missing web` → `[]`
Run: `$PY -m pytest scripts/i18n -q` → 모두 passed.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/i18n/en.json
git commit -F - <<'EOF'
i18n(web): 방화벽 여는 방법 링크 문구 2개 영어

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
EOF
```

---

### Task 7: 전체 검증 → main 병합

- [ ] **Step 1: 설명서·스크립트 검증**

Run (저장소 루트):
```
$PY scripts/docs/check_manual.py docs/manual/ko docs/manual/en
$PY -m pytest scripts/docs scripts/i18n -q
```
Expected: `통과` 두 줄, pytest 모두 passed.

- [ ] **Step 2: 서버 테스트**

Run: `cd OpenMascotAI_Server && $PY -m pytest tests/manager -q`
Expected: 모두 passed(수 분). 실패가 있으면 이 작업과 무관한지 먼저 가린다(이 작업이 건드린 것은 정적 계약 테스트뿐).

- [ ] **Step 3: (선택) 실제 화면에서 링크 확인**

관리 서버를 창 없이 띄우고 playwright로 모니터링 탭의 링크 href와 콘솔 오류를 본다. 스크래치 폴더에 `check_link.py`:

```python
import sys
from playwright.sync_api import sync_playwright

url = sys.argv[1] if len(sys.argv) > 1 else "http://127.0.0.1:3990"
with sync_playwright() as p:
    b = p.chromium.launch()
    page = b.new_page()
    errors = []
    page.on("pageerror", lambda e: errors.append(str(e)))
    page.on("console", lambda m: errors.append(m.text) if m.type == "error" else None)
    page.goto(url)
    page.wait_for_selector("#mon-allow-remote", timeout=15000)
    a = page.locator("a.docs-inline")
    print("count", a.count(), "href", a.first.get_attribute("href"), "target", a.first.get_attribute("target"))
    print("text", a.first.inner_text())
    print("errors", errors)
    b.close()
```

Run:
```
$PY scripts/docs/run_manager.py --port 3990      # 별도 터미널(또는 run_in_background)
uv run --with playwright python <scratchpad>/check_link.py http://127.0.0.1:3990
```
Expected: `count 1 href https://melissa-industry.gitbook.io/openmascotai/firewall target _blank`, `text 방화벽 여는 방법 ↗`, `errors []`. 영어로 바꿔 둔 패널이면 href가 `/en/firewall`. 끝나면 관리 서버를 끈다.

- [ ] **Step 4: main에 ff 병합**

```bash
git checkout main
git merge --ff-only feature/firewall-guide
git branch -d feature/firewall-guide
git log --oneline -8
```
Expected: 커밋 7개(스펙·ko 페이지·en 페이지·ko 링크·en 링크·웹 링크·i18n)가 main 위에 그대로. 푸시는 사용자가 지시할 때(깃북은 푸시 뒤 Git Sync로 새 페이지가 올라가며 그 전에는 링크가 404).

- [ ] **Step 5: 보고**

사용자에게: 새 페이지 주소(`…/firewall`, `…/en/firewall`), 바뀐 기존 페이지 6곳, 관리 패널 링크 위치, 검증 결과, 남은 것(푸시 → 깃북 발행 확인 → Windows 서버·우분투 실측).
