# Live2D Cubism SDK 저장소 공개·Core 자동 설치기 — 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 스펙 `docs/superpowers/specs/2026-09-16-live2d-sdk-in-repo-design.md` — Cubism Framework(공개 라이선스)를 저장소에 넣고, Core 바이너리(독점 라이선스)는 Editor 설치기가 동의를 받은 뒤 Live2D 서버에서 BiRP 5-r.4.2를 직접 받아 채운다.

**Architecture:** Editor 전용 asmdef `OpenMascotAI.Live2DSdk.Installer` 안에 순수 부분(`UnityPackageReader` tar.gz 파서, `CubismCorePlan` 설치 목록·버전 검증, `CubismCoreStatus` 상태 판정)과 IO 부분(`CubismCoreInstaller` 다운로드·쓰기, `CubismCoreSetupWindow`, `CubismCoreAutoPrompt`, `CubismCoreBuildGuard`)을 나눈다. 순수 부분은 EditMode 테스트가 메모리 안에서 만든 tar.gz로 검증한다.

**Tech Stack:** Unity 6000.3.5f2 Editor API(EditorWindow, UnityWebRequest, IPreprocessBuildWithReport), .NET `GZipStream`, NUnit EditMode.

**공통 명령** (Git Bash):
- `UNITY="C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe"`, `REPO="C:/Users/RPIO_DEV_EX/Documents/GitHub/OpenMascotAI"`, `CLIENT="$REPO/OpenMascotAI_Client"`, `SCRATCH`=세션 스크래치패드.
- 컴파일+EditMode(설치기 스위트만): `"$UNITY" -batchmode -projectPath "$CLIENT" -runTests -testPlatform EditMode -testFilter "OpenMascotAI.EditorTools.Live2DSdk" -testResults "$SCRATCH/l2d.xml" -logFile "$SCRATCH/l2d.log"` (**`-quit` 금지**). `error CS` 0 확인: `grep -c "error CS" "$SCRATCH/l2d.log"`.
- 전체 EditMode: `-testFilter` 없이 같은 명령, 결과 `"$SCRATCH/editmode.xml"`. 기준선: 실패는 `OrtUnityEnvTest.GetOrtLibPathExists` 1건만 허용.
- 결과 집계: `grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' "$SCRATCH/l2d.xml" | head -1`
- 빌드: `"$UNITY" -batchmode -quit -projectPath "$CLIENT" -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir "$SCRATCH/build-l2d" -logFile "$SCRATCH/build.log"` → `[PlayerBuild] Succeeded`.
- Unity가 새 `.cs`/`.asmdef`의 `.meta`를 만든다 — 커밋 전에 `git add`에 `.meta`를 함께 넣는다.

**파일 구조**

| 파일 | 책임 |
|---|---|
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/Live2DSdk/OpenMascotAI.Live2DSdk.Installer.asmdef` | Editor 전용 어셈블리(참조 없음) |
| `…/Live2DSdk/CubismSdkSpec.cs` | 버전·URL·해시·플랫폼 폴더 상수 |
| `…/Live2DSdk/CubismCoreStatus.cs` | Missing/Installed/Unverified 판정(순수) + `Probe()`(IO) |
| `…/Live2DSdk/UnityPackageReader.cs` | tar.gz → 엔트리 목록(순수) |
| `…/Live2DSdk/CubismCorePlan.cs` | 엔트리 → 설치 목록 + 버전 검증(순수) |
| `…/Live2DSdk/CubismCoreInstaller.cs` | 다운로드·파일 쓰기·Refresh·헤드리스 진입점 |
| `…/Live2DSdk/CubismCoreSetupWindow.cs` | 창(동의 체크박스·버튼 3개·상태) + 메뉴 |
| `…/Live2DSdk/CubismCoreAutoPrompt.cs` | 에디터 세션당 1회 자동 창 |
| `…/Live2DSdk/CubismCoreBuildGuard.cs` | Core 없으면 빌드 실패 |
| `OpenMascotAI_Client/Assets/Tests/EditMode/Live2DSdk/OpenMascotAI.Live2DSdk.Installer.Tests.asmdef` | 테스트 어셈블리 |
| `…/Tests/EditMode/Live2DSdk/TinyTarWriter.cs` | 테스트용 tar.gz 생성기 |
| `…/Tests/EditMode/Live2DSdk/UnityPackageReaderTests.cs`, `CubismCorePlanTests.cs`, `CubismCoreStatusTests.cs` | 테스트 |

---

### Task 1: .gitignore 전환·Framework 커밋

**Files:**
- Modify: `.gitignore` (`OpenMascotAI_Client/Assets/Live2D/`·`OpenMascotAI_Client/Assets/Live2D.meta` 두 줄)
- Add: `OpenMascotAI_Client/Assets/Live2D/**` (Core 플랫폼 폴더·Samples 제외)

- [ ] **Step 1: .gitignore 두 줄 교체** — 서드파티 구역의

```
OpenMascotAI_Client/Assets/Live2D/
OpenMascotAI_Client/Assets/Live2D.meta
```
를 아래로 바꾼다:
```
# Live2D Cubism SDK — Framework(Open Software License)는 추적, Core 바이너리(Proprietary)·샘플은 제외.
# Core는 Editor 설치기(메뉴 OpenMascotAI/Live2D Cubism Core 설치…)가 Live2D 서버에서 받아 채운다.
# 폴더 .meta까지 제외해야 설치기가 패키지 원본 GUID로 폴더를 만든다(스펙 2026-09-16 live2d-sdk-in-repo §3).
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/Android/
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/Android.meta
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/Experimental/
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/Experimental.meta
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/HarmonyOS/
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/HarmonyOS.meta
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/iOS/
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/iOS.meta
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/Linux/
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/Linux.meta
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/macOS/
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/macOS.meta
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/Windows/
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/Windows.meta
OpenMascotAI_Client/Assets/Live2D/Cubism/Samples/
OpenMascotAI_Client/Assets/Live2D/Cubism/Samples.meta
```

- [ ] **Step 2: 무엇이 추가될지 확인**

Run: `cd "$REPO" && git add -n OpenMascotAI_Client/Assets/Live2D | grep -c . ; git add -n OpenMascotAI_Client/Assets/Live2D | grep -E "Plugins/(Android|Experimental|HarmonyOS|iOS|Linux|macOS|Windows)|Samples|\.dll|\.so|\.a$|\.bundle|\.bc" | head`
Expected: 첫 수는 수백(스크립트+meta), 둘째 grep은 **빈 출력**(바이너리·샘플이 하나도 안 잡힌다). `Plugins/Editor/`·`Plugins/LICENSE.md`·`Plugins/RedistributableFiles.txt`는 잡혀야 한다: `git add -n OpenMascotAI_Client/Assets/Live2D | grep -c "Plugins/"` → 10 이상.

- [ ] **Step 3: 추가·커밋**

```bash
git add .gitignore OpenMascotAI_Client/Assets/Live2D
git commit -m "feat(live2d): Cubism SDK Framework(5-r.4.2 BiRP)를 저장소에 포함 — Core 바이너리·Samples는 제외

Live2D Open Software License §2.2.3에 따라 Framework·Rendering·Editor·Core C# 래퍼를 추적한다.
Core 네이티브 바이너리(Proprietary License §6.2)와 샘플 모델은 무시 목록에 남기고 Editor 설치기가 채운다."
```

Run: `git show --stat HEAD | tail -1` → 파일 수 기록. `git ls-files OpenMascotAI_Client/Assets/Live2D | grep -c "\.dll\|\.so$\|\.a$\|\.bc$\|\.bundle"` → `0`.

---

### Task 2: asmdef·CubismSdkSpec·CubismCoreStatus

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/Live2DSdk/OpenMascotAI.Live2DSdk.Installer.asmdef`
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/Live2DSdk/CubismSdkSpec.cs`
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/Live2DSdk/CubismCoreStatus.cs`
- Create: `OpenMascotAI_Client/Assets/Tests/EditMode/Live2DSdk/OpenMascotAI.Live2DSdk.Installer.Tests.asmdef`
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Live2DSdk/CubismCoreStatusTests.cs`

- [ ] **Step 1: 두 asmdef 작성**

`OpenMascotAI.Live2DSdk.Installer.asmdef`:
```json
{
    "name": "OpenMascotAI.Live2DSdk.Installer",
    "rootNamespace": "OpenMascotAI.EditorTools.Live2DSdk",
    "references": [],
    "includePlatforms": [
        "Editor"
    ],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": false,
    "precompiledReferences": [],
    "autoReferenced": true,
    "defineConstraints": [],
    "versionDefines": [],
    "noEngineReferences": false
}
```

`OpenMascotAI.Live2DSdk.Installer.Tests.asmdef`:
```json
{
    "name": "OpenMascotAI.Live2DSdk.Installer.Tests",
    "rootNamespace": "OpenMascotAI.EditorTools.Live2DSdk.Tests",
    "references": [
        "UnityEngine.TestRunner",
        "UnityEditor.TestRunner",
        "OpenMascotAI.Live2DSdk.Installer"
    ],
    "includePlatforms": [
        "Editor"
    ],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": true,
    "precompiledReferences": [
        "nunit.framework.dll"
    ],
    "autoReferenced": false,
    "defineConstraints": [
        "UNITY_INCLUDE_TESTS"
    ],
    "versionDefines": [],
    "noEngineReferences": false
}
```

- [ ] **Step 2: 실패하는 테스트 작성** — `CubismCoreStatusTests.cs`:

```csharp
using NUnit.Framework;

namespace OpenMascotAI.EditorTools.Live2DSdk.Tests
{
    /// <summary>Core 상태 판정(스펙 2026-09-16 live2d-sdk-in-repo §4.1·§6 테스트 10).</summary>
    public class CubismCoreStatusTests
    {
        const string Known = "c4599835b0349fcae774cedc6dbd0057743fa503d4cc0af8f9022ca3dd845634";

        [Test]
        public void MissingDll_IsMissing()
            => Assert.AreEqual(CubismCoreState.Missing, CubismCoreStatus.Evaluate(false, null, Known));

        [Test]
        public void MatchingHash_IsInstalled()
            => Assert.AreEqual(CubismCoreState.Installed, CubismCoreStatus.Evaluate(true, Known, Known));

        [Test]
        public void MatchingHash_IgnoresCase()
            => Assert.AreEqual(CubismCoreState.Installed, CubismCoreStatus.Evaluate(true, Known.ToUpperInvariant(), Known));

        [Test]
        public void DifferentHash_IsUnverified()
            => Assert.AreEqual(CubismCoreState.Unverified, CubismCoreStatus.Evaluate(true, "00" + Known.Substring(2), Known));

        [Test]
        public void Sha256Hex_IsLowercaseHexOfBytes()
            => Assert.AreEqual("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855",
                CubismCoreStatus.Sha256Hex(new byte[0]));

        [Test]
        public void Spec_PinsBirp542()
        {
            Assert.AreEqual("5-r.4.2", CubismSdkSpec.Version);
            StringAssert.EndsWith("CubismSdkForUnity-5-r.4.2.unitypackage", CubismSdkSpec.DownloadUrl);
            Assert.AreEqual(7, CubismSdkSpec.PlatformFolders.Length);
        }
    }
}
```

- [ ] **Step 3: 실행해 실패 확인** — 설치기 스위트 명령. Expected: 로그에 `error CS0103`(CubismCoreStatus 없음) 또는 컴파일 실패.

- [ ] **Step 4: 구현** — `CubismSdkSpec.cs`:

```csharp
namespace OpenMascotAI.EditorTools.Live2DSdk
{
    /// <summary>
    /// 이 프로젝트가 요구하는 Cubism SDK — BiRP 5-r.4.2 고정(스펙 2026-09-16 live2d-sdk-in-repo §1·§4.1).
    /// URP판(5-r.5)은 같은 폴더에 버전 이름만 다르게 놓여 있어 "최신"을 받으면 안 된다.
    /// </summary>
    public static class CubismSdkSpec
    {
        public const string Version = "5-r.4.2";
        public const string FileName = "CubismSdkForUnity-" + Version + ".unitypackage";
        public const string DownloadUrl = "https://cubism.live2d.com/sdk-unity/bin/" + FileName;
        public const string DownloadPageUrl = "https://www.live2d.com/en/sdk/download/unity/";
        public const string ProprietaryLicenseUrl = "https://www.live2d.com/eula/live2d-proprietary-software-license-agreement_en.html";
        public const string OpenLicenseUrl = "https://www.live2d.com/eula/live2d-open-software-license-agreement_en.html";
        public const string ReleaseLicenseUrl = "https://www.live2d.com/en/download/cubism-sdk/release-license/";

        public const string InfoPath = "Assets/Live2D/Cubism/cubism-info.yml";
        public const string PluginsRoot = "Assets/Live2D/Cubism/Plugins/";
        /// <summary>Plugins/RedistributableFiles.txt의 19개 바이너리가 놓인 폴더 — 이것만 설치·무시한다.</summary>
        public static readonly string[] PlatformFolders = { "Android", "Experimental", "HarmonyOS", "iOS", "Linux", "macOS", "Windows" };

        public const string WindowsX64Dll = PluginsRoot + "Windows/x86_64/Live2DCubismCore.dll";
        /// <summary>5-r.4.2 배포판의 Windows x64 Core dll SHA-256(240,656바이트). 불일치는 경고(재배포판일 수 있음).</summary>
        public const string WindowsX64DllSha256 = "c4599835b0349fcae774cedc6dbd0057743fa503d4cc0af8f9022ca3dd845634";
    }
}
```

`CubismCoreStatus.cs`:
```csharp
using System;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;

namespace OpenMascotAI.EditorTools.Live2DSdk
{
    public enum CubismCoreState
    {
        Missing,     // dll 없음 — 설치 필요, 빌드 차단
        Installed,   // dll 있고 알려진 5-r.4.2 해시와 일치
        Unverified,  // dll 있으나 해시 불일치 — 경고만(Live2D가 같은 버전을 재배포했을 수 있다)
    }

    public static class CubismCoreStatus
    {
        /// <summary>순수 판정 — 파일 존재 여부와 SHA-256(소문자 hex, 대소문자 무시)로 결정한다.</summary>
        public static CubismCoreState Evaluate(bool dllExists, string sha256Hex, string expectedSha256Hex)
        {
            if (!dllExists) return CubismCoreState.Missing;
            return string.Equals(sha256Hex, expectedSha256Hex, StringComparison.OrdinalIgnoreCase)
                ? CubismCoreState.Installed
                : CubismCoreState.Unverified;
        }

        /// <summary>프로젝트의 Windows x64 dll을 읽어 판정한다.</summary>
        public static CubismCoreState Probe()
        {
            var full = Path.Combine(ProjectRoot(), CubismSdkSpec.WindowsX64Dll);
            if (!File.Exists(full)) return CubismCoreState.Missing;
            return Evaluate(true, Sha256Hex(File.ReadAllBytes(full)), CubismSdkSpec.WindowsX64DllSha256);
        }

        public static string ProjectRoot() => Path.GetDirectoryName(Application.dataPath);

        public static string Sha256Hex(byte[] bytes)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }
    }
}
```

- [ ] **Step 5: 실행해 통과 확인** — 설치기 스위트 명령. Expected: `total="6" passed="6" failed="0"`, `error CS` 0.

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/Live2DSdk OpenMascotAI_Client/Assets/Tests/EditMode/Live2DSdk
git commit -m "feat(live2d-installer): 설치기 어셈블리·SDK 스펙 상수·Core 상태 판정 + 테스트 6건"
```

---

### Task 3: UnityPackageReader (tar.gz 파서)

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/Live2DSdk/UnityPackageReader.cs`
- Create: `OpenMascotAI_Client/Assets/Tests/EditMode/Live2DSdk/TinyTarWriter.cs`
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Live2DSdk/UnityPackageReaderTests.cs`

- [ ] **Step 1: 테스트 헬퍼** — `TinyTarWriter.cs`(테스트 어셈블리):

```csharp
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace OpenMascotAI.EditorTools.Live2DSdk.Tests
{
    /// <summary>테스트용 최소 ustar 생성기 — 이름·바이트·타입만 받아 gzip으로 감싼다.</summary>
    public readonly struct TarItem
    {
        public readonly string Name; public readonly byte[] Data; public readonly char Type;
        public TarItem(string name, byte[] data, char type = '0') { Name = name; Data = data ?? new byte[0]; Type = type; }
        public static TarItem Text(string name, string text) => new TarItem(name, Encoding.UTF8.GetBytes(text));
    }

    public static class TinyTarWriter
    {
        public static byte[] BuildGzip(IEnumerable<TarItem> items)
        {
            using var ms = new MemoryStream();
            using (var gz = new GZipStream(ms, CompressionLevel.Fastest, leaveOpen: true))
            {
                foreach (var it in items)
                {
                    var h = new byte[512];
                    Encoding.ASCII.GetBytes(it.Name).CopyTo(h, 0);
                    Encoding.ASCII.GetBytes("0000644").CopyTo(h, 100);
                    Encoding.ASCII.GetBytes("0000000").CopyTo(h, 108);
                    Encoding.ASCII.GetBytes("0000000").CopyTo(h, 116);
                    Encoding.ASCII.GetBytes(System.Convert.ToString(it.Data.Length, 8).PadLeft(11, '0')).CopyTo(h, 124);
                    Encoding.ASCII.GetBytes("00000000000").CopyTo(h, 136);
                    for (int i = 148; i < 156; i++) h[i] = (byte)' ';
                    h[156] = (byte)it.Type;
                    Encoding.ASCII.GetBytes("ustar").CopyTo(h, 257);
                    h[263] = (byte)'0'; h[264] = (byte)'0';
                    int sum = 0; foreach (var b in h) sum += b;
                    Encoding.ASCII.GetBytes(System.Convert.ToString(sum, 8).PadLeft(6, '0') + "\0 ").CopyTo(h, 148);
                    gz.Write(h, 0, 512);
                    gz.Write(it.Data, 0, it.Data.Length);
                    int pad = (512 - it.Data.Length % 512) % 512;
                    if (pad > 0) gz.Write(new byte[pad], 0, pad);
                }
                gz.Write(new byte[1024], 0, 1024);   // 끝 표식: 빈 블록 2개
            }
            return ms.ToArray();
        }

        /// <summary>unitypackage 한 자산 = guid/asset(선택) + guid/asset.meta + guid/pathname.</summary>
        public static IEnumerable<TarItem> Asset(string guid, string pathname, byte[] asset, string meta = "fileFormatVersion: 2\n")
        {
            if (asset != null) yield return new TarItem(guid + "/asset", asset);
            yield return TarItem.Text(guid + "/asset.meta", meta);
            yield return TarItem.Text(guid + "/pathname", pathname);
        }
    }
}
```

- [ ] **Step 2: 실패하는 테스트** — `UnityPackageReaderTests.cs`:

```csharp
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace OpenMascotAI.EditorTools.Live2DSdk.Tests
{
    /// <summary>unitypackage(tar.gz) 파서 — 스펙 2026-09-16 live2d-sdk-in-repo §6 테스트 1~4.</summary>
    public class UnityPackageReaderTests
    {
        static List<UnityPackageEntry> Read(IEnumerable<TarItem> items)
            => UnityPackageReader.Read(new MemoryStream(TinyTarWriter.BuildGzip(items)));

        [Test]
        public void FileEntry_YieldsGuidPathBytesMeta()
        {
            var bytes = new byte[] { 1, 2, 3 };
            var items = TinyTarWriter.Asset("abc123", "Assets/X/a.dll", bytes, "fileFormatVersion: 2\nguid: abc123\n");
            var e = Read(items).Single();
            Assert.AreEqual("abc123", e.Guid);
            Assert.AreEqual("Assets/X/a.dll", e.Pathname);
            CollectionAssert.AreEqual(bytes, e.Asset);
            StringAssert.Contains("guid: abc123", e.Meta);
        }

        [Test]
        public void FolderEntry_HasNullAsset()
        {
            var e = Read(TinyTarWriter.Asset("d1", "Assets/X/Folder", asset: null)).Single();
            Assert.IsNull(e.Asset);
            Assert.AreEqual("Assets/X/Folder", e.Pathname);
        }

        [Test]
        public void EmptyFile_HasEmptyNotNullAsset()
        {
            var e = Read(TinyTarWriter.Asset("e1", "Assets/X/empty.txt", new byte[0])).Single();
            Assert.IsNotNull(e.Asset);
            Assert.AreEqual(0, e.Asset.Length);
        }

        [Test]
        public void Pathname_UsesFirstLineOnly()
        {
            var items = new List<TarItem>
            {
                new TarItem("p1/asset", new byte[] { 9 }),
                TarItem.Text("p1/asset.meta", "m"),
                TarItem.Text("p1/pathname", "Assets/X/a.dll\n00"),
            };
            Assert.AreEqual("Assets/X/a.dll", Read(items).Single().Pathname);
        }

        [Test]
        public void Padding_IsSkippedBetweenEntries()
        {
            var big = Enumerable.Range(0, 700).Select(i => (byte)i).ToArray();   // 512 경계에 안 걸리는 크기
            var items = TinyTarWriter.Asset("g1", "Assets/X/big.bin", big)
                .Concat(TinyTarWriter.Asset("g2", "Assets/X/small.bin", new byte[] { 7 }));
            var list = Read(items);
            Assert.AreEqual(2, list.Count);
            Assert.AreEqual(700, list.First(e => e.Guid == "g1").Asset.Length);
            Assert.AreEqual(1, list.First(e => e.Guid == "g2").Asset.Length);
        }

        [Test]
        public void EntriesWithoutPathname_AreDropped_AndDotSlashPrefixIsTolerated()
        {
            var items = new List<TarItem>
            {
                new TarItem("orphan/asset", new byte[] { 1 }),                 // pathname 없음 → 버린다
                new TarItem("./ds1/asset", new byte[] { 2 }),
                TarItem.Text("./ds1/pathname", "Assets/X/b.bin"),
                new TarItem("dir1/", new byte[0], '5'),                       // 디렉터리 엔트리는 무시
            };
            var list = Read(items);
            Assert.AreEqual(1, list.Count);
            Assert.AreEqual("ds1", list[0].Guid);
        }

        [Test]
        public void Result_IsSortedByPathname()
        {
            var items = TinyTarWriter.Asset("z", "Assets/b", new byte[] { 1 })
                .Concat(TinyTarWriter.Asset("a", "Assets/a", new byte[] { 1 }));
            var list = Read(items);
            Assert.AreEqual("Assets/a", list[0].Pathname);
            Assert.AreEqual("Assets/b", list[1].Pathname);
        }
    }
}
```

- [ ] **Step 3: 실행해 실패 확인** — 설치기 스위트 명령. Expected: 컴파일 오류(`UnityPackageReader` 없음).

- [ ] **Step 4: 구현** — `UnityPackageReader.cs`:

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace OpenMascotAI.EditorTools.Live2DSdk
{
    /// <summary>unitypackage 안의 자산 하나. Asset이 null이면 폴더(패키지에 asset 파일이 없다).</summary>
    public sealed class UnityPackageEntry
    {
        public string Guid;
        public string Pathname;
        public byte[] Asset;
        public string Meta;
    }

    /// <summary>
    /// unitypackage = gzip(tar). 엔트리는 `guid/asset`·`guid/asset.meta`·`guid/pathname` 세 파일뿐이다
    /// (32자 guid라 longname이 나오지 않는다). 512바이트 ustar 헤더, 8진 크기, 타입 '0'만 읽고 나머지는 건너뛴다.
    /// 순수 함수 — 스트림만 받는다(스펙 2026-09-16 live2d-sdk-in-repo §4.1).
    /// </summary>
    public static class UnityPackageReader
    {
        public static List<UnityPackageEntry> Read(Stream gzipStream)
        {
            var byGuid = new Dictionary<string, UnityPackageEntry>(StringComparer.Ordinal);
            using var gz = new GZipStream(gzipStream, CompressionMode.Decompress);
            var header = new byte[512];
            while (ReadExactly(gz, header, 512))
            {
                if (IsZeroBlock(header)) break;   // 끝 표식(빈 블록) — 첫 빈 블록에서 멈춘다
                string name = ReadString(header, 0, 100);
                string prefix = ReadString(header, 345, 155);
                if (prefix.Length > 0) name = prefix + "/" + name;
                if (name.StartsWith("./", StringComparison.Ordinal)) name = name.Substring(2);
                long size = ReadOctal(header, 124, 12);
                char type = (char)header[156];

                byte[] data = null;
                if (size > 0)
                {
                    data = new byte[size];
                    if (!ReadExactly(gz, data, (int)size)) throw new InvalidDataException("tar truncated at " + name);
                }
                int pad = (int)((512 - size % 512) % 512);
                if (pad > 0 && !ReadExactly(gz, new byte[pad], pad)) throw new InvalidDataException("tar truncated (pad) at " + name);

                if (type != '0' && type != '\0') continue;   // 디렉터리('5')·pax('x','g') 등은 데이터만 건너뛰었다
                var slash = name.IndexOf('/');
                if (slash <= 0 || name.IndexOf('/', slash + 1) >= 0) continue;
                var guid = name.Substring(0, slash);
                var leaf = name.Substring(slash + 1);
                if (!byGuid.TryGetValue(guid, out var e)) { e = new UnityPackageEntry { Guid = guid }; byGuid[guid] = e; }
                switch (leaf)
                {
                    case "asset": e.Asset = data ?? Array.Empty<byte>(); break;
                    case "asset.meta": e.Meta = data == null ? string.Empty : Encoding.UTF8.GetString(data); break;
                    case "pathname": e.Pathname = FirstLine(data); break;
                }
            }

            var list = new List<UnityPackageEntry>();
            foreach (var e in byGuid.Values) if (!string.IsNullOrEmpty(e.Pathname)) list.Add(e);
            list.Sort((a, b) => string.CompareOrdinal(a.Pathname, b.Pathname));
            return list;
        }

        static bool ReadExactly(Stream s, byte[] buf, int count)
        {
            int off = 0;
            while (off < count)
            {
                int n = s.Read(buf, off, count - off);
                if (n <= 0) return off == 0 ? false : throw new InvalidDataException("unexpected end of tar");
                off += n;
            }
            return true;
        }

        static bool IsZeroBlock(byte[] b) { for (int i = 0; i < b.Length; i++) if (b[i] != 0) return false; return true; }

        static string ReadString(byte[] b, int off, int len)
        {
            int end = off;
            while (end < off + len && b[end] != 0) end++;
            return Encoding.ASCII.GetString(b, off, end - off);
        }

        static long ReadOctal(byte[] b, int off, int len)
        {
            long v = 0;
            for (int i = off; i < off + len; i++)
            {
                byte c = b[i];
                if (c == 0 || c == (byte)' ') { if (v > 0 || i > off) break; continue; }
                if (c < (byte)'0' || c > (byte)'7') break;
                v = v * 8 + (c - (byte)'0');
            }
            return v;
        }

        static string FirstLine(byte[] data)
        {
            if (data == null) return null;
            var s = Encoding.UTF8.GetString(data);
            int nl = s.IndexOfAny(new[] { '\n', '\r' });
            return (nl >= 0 ? s.Substring(0, nl) : s).Trim();
        }
    }
}
```

- [ ] **Step 5: 실행해 통과 확인** — Expected: 설치기 스위트 `passed="13" failed="0"`.

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/Live2DSdk OpenMascotAI_Client/Assets/Tests/EditMode/Live2DSdk
git commit -m "feat(live2d-installer): unitypackage(tar.gz) 파서 + 테스트 7건"
```

---

### Task 4: CubismCorePlan (설치 목록·버전 검증)

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/Live2DSdk/CubismCorePlan.cs`
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Live2DSdk/CubismCorePlanTests.cs`

- [ ] **Step 1: 실패하는 테스트**

```csharp
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace OpenMascotAI.EditorTools.Live2DSdk.Tests
{
    /// <summary>설치 목록·버전 검증 — 스펙 2026-09-16 live2d-sdk-in-repo §4.1·§6 테스트 5~9.</summary>
    public class CubismCorePlanTests
    {
        const string Root = "Assets/Live2D/Cubism/Plugins/";
        static readonly string[] Folders = { "Android", "Experimental", "HarmonyOS", "iOS", "Linux", "macOS", "Windows" };

        static UnityPackageEntry File(string path, byte b = 1) => new UnityPackageEntry { Guid = path, Pathname = path, Asset = new[] { b }, Meta = "m:" + path };
        static UnityPackageEntry Folder(string path) => new UnityPackageEntry { Guid = path, Pathname = path, Asset = null, Meta = "f:" + path };
        static UnityPackageEntry Info(string version) => new UnityPackageEntry { Guid = "info", Pathname = CubismSdkSpec.InfoPath, Asset = System.Text.Encoding.UTF8.GetBytes("id: 9\nversion: " + version + "\ncreated: x\n") };

        static CubismCorePlanResult Build(params UnityPackageEntry[] entries)
            => CubismCorePlan.Build(entries, "5-r.4.2", Root, Folders);

        [Test]
        public void KeepsOnlyPlatformFoldersAndTheirFolderEntries()
        {
            var r = Build(
                Info("5-r.4.2"),
                Folder(Root + "Windows"), Folder(Root + "Windows/x86_64"),
                File(Root + "Windows/x86_64/Live2DCubismCore.dll"),
                File(Root + "macOS/Live2DCubismCore.bundle"),
                File(Root + "Editor/CubismiOSPluginProcessor.cs"),
                File(Root + "LICENSE.md"),
                File("Assets/Live2D/Cubism/Framework/CubismModel.cs"),
                File("Assets/Live2D/Cubism/Samples/Models/Koharu/x.moc3"));
            Assert.IsTrue(r.Ok, r.Error.ToString());
            CollectionAssert.AreEquivalent(new[]
            {
                Root + "Windows", Root + "Windows/x86_64", Root + "Windows/x86_64/Live2DCubismCore.dll", Root + "macOS/Live2DCubismCore.bundle",
            }, r.Files.Select(f => f.Path));
            Assert.IsTrue(r.Files.First(f => f.Path == Root + "Windows").IsFolder);
            Assert.AreEqual("m:" + Root + "Windows/x86_64/Live2DCubismCore.dll", r.Files.First(f => f.Path.EndsWith(".dll")).Meta);
        }

        [Test]
        public void WrongVersion_FailsWithFoundVersion()
        {
            var r = Build(Info("5-r.5"), File(Root + "Windows/x86_64/Live2DCubismCore.dll"));
            Assert.IsFalse(r.Ok);
            Assert.AreEqual(CubismCorePlanError.WrongVersion, r.Error);
            Assert.AreEqual("5-r.5", r.FoundVersion);
            Assert.AreEqual(0, r.Files.Count);
        }

        [Test]
        public void MissingInfo_Fails()
        {
            var r = Build(File(Root + "Windows/x86_64/Live2DCubismCore.dll"));
            Assert.AreEqual(CubismCorePlanError.NoInfo, r.Error);
        }

        [Test]
        public void NoPlatformFiles_FailsEmpty()
        {
            var r = Build(Info("5-r.4.2"), File("Assets/Live2D/Cubism/Framework/CubismModel.cs"));
            Assert.AreEqual(CubismCorePlanError.Empty, r.Error);
        }

        [Test]
        public void PathsAreProjectRelativeAsInPackage()
        {
            var r = Build(Info("5-r.4.2"), File(Root + "Linux/x86_64/libLive2DCubismCore.so"));
            Assert.AreEqual(Root + "Linux/x86_64/libLive2DCubismCore.so", r.Files.Single().Path);
        }

        [Test]
        public void SimilarPrefixOutsideFolders_IsRejected()
        {
            // "WindowsExtra"는 "Windows" 폴더가 아니다
            Assert.IsFalse(CubismCorePlan.IsPlatformPath(Root + "WindowsExtra/a.dll", Root, Folders));
            Assert.IsTrue(CubismCorePlan.IsPlatformPath(Root + "Windows", Root, Folders));
            Assert.IsTrue(CubismCorePlan.IsPlatformPath(Root + "Windows/x86/a.dll", Root, Folders));
        }

        [Test]
        public void ParseVersion_ReadsVersionLine()
        {
            Assert.AreEqual("5-r.4.2", CubismCorePlan.ParseVersion("id: 9\nversion: 5-r.4.2\nhash:\n  core: abc\n"));
            Assert.IsNull(CubismCorePlan.ParseVersion("id: 9\n"));
        }
    }
}
```

- [ ] **Step 2: 실행해 실패 확인** — 컴파일 오류(`CubismCorePlan` 없음).

- [ ] **Step 3: 구현** — `CubismCorePlan.cs`:

```csharp
using System;
using System.Collections.Generic;
using System.Text;

namespace OpenMascotAI.EditorTools.Live2DSdk
{
    public enum CubismCorePlanError { None, NoInfo, WrongVersion, Empty }

    public sealed class CubismCoreFile
    {
        public string Path;     // 프로젝트 상대(패키지 pathname 그대로)
        public byte[] Bytes;    // null = 폴더
        public string Meta;
        public bool IsFolder => Bytes == null;
    }

    public sealed class CubismCorePlanResult
    {
        public CubismCorePlanError Error;
        public string FoundVersion;
        public readonly List<CubismCoreFile> Files = new List<CubismCoreFile>();
        public bool Ok => Error == CubismCorePlanError.None;
    }

    /// <summary>
    /// 패키지 엔트리 → Core 설치 목록. 플랫폼 폴더 7개 아래만 채택하고(폴더 엔트리 포함) Framework·Plugins/Editor·
    /// LICENSE·Samples는 버린다. 먼저 cubism-info.yml의 version이 기대값과 같은지 본다(URP판·다른 버전 차단).
    /// 순수 함수 — 스펙 2026-09-16 live2d-sdk-in-repo §4.1·§4.3.
    /// </summary>
    public static class CubismCorePlan
    {
        public static CubismCorePlanResult Build(IReadOnlyList<UnityPackageEntry> entries, string expectedVersion,
                                                 string pluginsRoot, IReadOnlyList<string> platformFolders)
        {
            var r = new CubismCorePlanResult();
            UnityPackageEntry info = null;
            foreach (var e in entries) if (e.Pathname == CubismSdkSpec.InfoPath) { info = e; break; }
            if (info == null || info.Asset == null) { r.Error = CubismCorePlanError.NoInfo; return r; }

            r.FoundVersion = ParseVersion(Encoding.UTF8.GetString(info.Asset));
            if (r.FoundVersion != expectedVersion) { r.Error = CubismCorePlanError.WrongVersion; return r; }

            foreach (var e in entries)
            {
                if (!IsPlatformPath(e.Pathname, pluginsRoot, platformFolders)) continue;
                r.Files.Add(new CubismCoreFile { Path = e.Pathname, Bytes = e.Asset, Meta = e.Meta });
            }
            if (r.Files.Count == 0) r.Error = CubismCorePlanError.Empty;
            return r;
        }

        public static bool IsPlatformPath(string path, string pluginsRoot, IReadOnlyList<string> platformFolders)
        {
            if (string.IsNullOrEmpty(path) || !path.StartsWith(pluginsRoot, StringComparison.Ordinal)) return false;
            var rest = path.Substring(pluginsRoot.Length);
            foreach (var f in platformFolders)
                if (rest == f || rest.StartsWith(f + "/", StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>cubism-info.yml에서 `version:` 줄의 값. 없으면 null.</summary>
        public static string ParseVersion(string yaml)
        {
            if (yaml == null) return null;
            foreach (var raw in yaml.Split('\n'))
            {
                var line = raw.Trim();
                if (!line.StartsWith("version:", StringComparison.Ordinal)) continue;
                return line.Substring("version:".Length).Trim();
            }
            return null;
        }
    }
}
```

- [ ] **Step 4: 실행해 통과 확인** — 설치기 스위트 `passed="20" failed="0"`.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/Live2DSdk OpenMascotAI_Client/Assets/Tests/EditMode/Live2DSdk
git commit -m "feat(live2d-installer): 설치 목록·BiRP 5-r.4.2 버전 검증 CubismCorePlan + 테스트 7건"
```

---

### Task 5: CubismCoreInstaller (다운로드·쓰기·헤드리스)

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/Live2DSdk/CubismCoreInstaller.cs`

- [ ] **Step 1: 구현**

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace OpenMascotAI.EditorTools.Live2DSdk
{
    public struct InstallResult
    {
        public bool Ok;
        public string Message;
        public CubismCoreState State;
    }

    /// <summary>
    /// Core 설치 IO — 공식 URL 다운로드(또는 로컬 파일) → UnityPackageReader → CubismCorePlan → 파일 쓰기 → Refresh → 재판정.
    /// 실패는 예외 대신 InstallResult로 돌려준다(스펙 2026-09-16 live2d-sdk-in-repo §4.1·§4.3).
    /// </summary>
    public static class CubismCoreInstaller
    {
        const string Tag = "[Live2D Core]";

        public static InstallResult InstallFromOfficialUrl()
        {
            var temp = Path.Combine(Path.GetTempPath(), CubismSdkSpec.FileName);
            if (!Download(CubismSdkSpec.DownloadUrl, temp, out var err))
                return Fail("다운로드 실패 / Download failed: " + err);
            try { return InstallFromFile(temp); }
            finally { try { File.Delete(temp); } catch { /* 임시 파일 정리 실패는 무시 */ } }
        }

        public static InstallResult InstallFromFile(string packagePath)
        {
            List<UnityPackageEntry> entries;
            try
            {
                using var fs = File.OpenRead(packagePath);
                entries = UnityPackageReader.Read(fs);
            }
            catch (Exception ex)
            {
                return Fail("패키지를 읽지 못했습니다(손상되었거나 unitypackage가 아닙니다) / Could not read the package: " + ex.Message);
            }

            var plan = CubismCorePlan.Build(entries, CubismSdkSpec.Version, CubismSdkSpec.PluginsRoot, CubismSdkSpec.PlatformFolders);
            if (!plan.Ok) return Fail(Describe(plan));

            var root = CubismCoreStatus.ProjectRoot();
            try
            {
                EditorUtility.DisplayProgressBar("Live2D Cubism Core", "설치 중 / Installing…", 0.9f);
                foreach (var f in plan.Files)   // pathname 정렬이라 부모 폴더가 자식보다 먼저 온다
                {
                    var full = Path.Combine(root, f.Path);
                    if (f.IsFolder) Directory.CreateDirectory(full);
                    else
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(full));
                        File.WriteAllBytes(full, f.Bytes);
                    }
                    if (f.Meta != null) File.WriteAllText(full + ".meta", f.Meta);
                }
            }
            catch (Exception ex)
            {
                EditorUtility.ClearProgressBar();
                return Fail("파일을 쓰지 못했습니다 / Could not write files: " + ex.Message);
            }
            EditorUtility.ClearProgressBar();
            AssetDatabase.Refresh();

            var state = CubismCoreStatus.Probe();
            switch (state)
            {
                case CubismCoreState.Installed:
                    return new InstallResult { Ok = true, State = state, Message = $"설치 완료 — 파일 {plan.Files.Count}개 / Installed {plan.Files.Count} entries ({CubismSdkSpec.Version})." };
                case CubismCoreState.Unverified:
                    Debug.LogWarning($"{Tag} Core dll 해시가 알려진 {CubismSdkSpec.Version} 빌드와 다릅니다 — Live2D가 재배포했을 수 있습니다.");
                    return new InstallResult { Ok = true, State = state, Message = "설치됨(해시 미검증 — 재배포판일 수 있음) / Installed, but the dll hash differs from the known build." };
                default:
                    return Fail("설치 뒤에도 Windows x64 dll이 없습니다 / Windows x64 dll still missing after install.");
            }
        }

        static string Describe(CubismCorePlanResult plan)
        {
            switch (plan.Error)
            {
                case CubismCorePlanError.NoInfo:
                    return "cubism-info.yml이 없습니다 — Cubism SDK for Unity 패키지가 아닙니다 / Not a Cubism SDK for Unity package.";
                case CubismCorePlanError.WrongVersion:
                    return $"버전 불일치: 패키지는 {plan.FoundVersion}, 필요한 것은 {CubismSdkSpec.Version} (BiRP). URP판이나 다른 버전일 수 있습니다 — BiRP {CubismSdkSpec.Version}를 받으세요. / Version mismatch: got {plan.FoundVersion}, need {CubismSdkSpec.Version} (BiRP).";
                case CubismCorePlanError.Empty:
                    return "패키지에 Core 플랫폼 바이너리가 없습니다 / The package contains no Core platform binaries.";
                default:
                    return plan.Error.ToString();
            }
        }

        static InstallResult Fail(string message)
        {
            Debug.LogError($"{Tag} {message}");
            return new InstallResult { Ok = false, Message = message, State = CubismCoreStatus.Probe() };
        }

        /// <summary>
        /// 메인 스레드에서 폴링하며 받는다(에디터 도구의 관례 — UnityWebRequest는 네이티브 스레드에서 진행된다).
        /// 취소 가능한 진행률 창을 띄운다.
        /// </summary>
        static bool Download(string url, string destPath, out string error)
        {
            error = null;
            using var req = UnityWebRequest.Get(url);
            req.downloadHandler = new DownloadHandlerFile(destPath) { removeFileOnAbort = true };
            var op = req.SendWebRequest();
            try
            {
                while (!op.isDone)
                {
                    float p = req.downloadProgress;
                    if (EditorUtility.DisplayCancelableProgressBar("Live2D Cubism Core",
                            $"다운로드 중 / Downloading {CubismSdkSpec.FileName}… {(int)(p * 100)}%", p))
                    {
                        req.Abort();
                        error = "취소됨 / Cancelled";
                        return false;
                    }
                    Thread.Sleep(50);
                }
            }
            finally { EditorUtility.ClearProgressBar(); }

            if (req.result != UnityWebRequest.Result.Success) { error = req.error; return false; }
            return true;
        }

        /// <summary>배치 진입점: `-executeMethod OpenMascotAI.EditorTools.Live2DSdk.CubismCoreInstaller.InstallHeadless`. 실패면 종료 코드 1.</summary>
        public static void InstallHeadless()
        {
            var r = InstallFromOfficialUrl();
            Debug.Log($"{Tag} headless: ok={r.Ok} state={r.State} {r.Message}");
            if (Application.isBatchMode) EditorApplication.Exit(r.Ok ? 0 : 1);
        }
    }
}
```

- [ ] **Step 2: 컴파일 확인** — 설치기 스위트 명령, `error CS` 0, 테스트 수 그대로 20.

- [ ] **Step 3: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/Live2DSdk
git commit -m "feat(live2d-installer): 공식 URL 다운로드·Plugins 쓰기·헤드리스 진입점"
```

---

### Task 6: 창·자동 안내·메뉴

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/Live2DSdk/CubismCoreSetupWindow.cs`
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/Live2DSdk/CubismCoreAutoPrompt.cs`

- [ ] **Step 1: 창** — `CubismCoreSetupWindow.cs`:

```csharp
using UnityEditor;
using UnityEngine;

namespace OpenMascotAI.EditorTools.Live2DSdk
{
    /// <summary>
    /// Core 설치 창 — 동의 체크박스가 켜져야 설치 버튼이 산다(스펙 2026-09-16 live2d-sdk-in-repo §4.2).
    /// 문구는 한·영 병기(복제하는 사람이 한국어 사용자가 아닐 수 있다; Editor는 i18n 스캔 대상이 아니다).
    /// </summary>
    public sealed class CubismCoreSetupWindow : EditorWindow
    {
        bool _agreed;
        string _lastMessage = "";
        CubismCoreState _state;
        Vector2 _scroll;

        [MenuItem("OpenMascotAI/Live2D Cubism Core 설치… (Install Cubism Core)")]
        public static void Open()
        {
            var w = GetWindow<CubismCoreSetupWindow>(utility: true, title: "Live2D Cubism Core");
            w.minSize = new Vector2(560, 460);
            w.Refresh();
            w.Show();
        }

        void OnEnable() => Refresh();
        void Refresh() => _state = CubismCoreStatus.Probe();

        void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            GUILayout.Space(8);
            EditorGUILayout.LabelField("Live2D Cubism Core 설치 / Install Live2D Cubism Core", EditorStyles.boldLabel);
            GUILayout.Space(6);
            EditorGUILayout.HelpBox(
                $"이 프로젝트는 Cubism SDK for Unity {CubismSdkSpec.Version} (BiRP)의 Core 바이너리가 필요합니다.\n" +
                "Framework는 저장소에 있지만 Core는 Live2D 배포 조건상 저장소에 넣을 수 없어 Live2D 서버에서 직접 받습니다.\n\n" +
                $"This project needs the Core binaries of Cubism SDK for Unity {CubismSdkSpec.Version} (BiRP).\n" +
                "The Framework is in the repository; the Core cannot be redistributed, so it is downloaded from Live2D directly.",
                MessageType.Info);

            GUILayout.Space(6);
            EditorGUILayout.LabelField("라이선스 / Licenses", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Proprietary Software License (Core)")) Application.OpenURL(CubismSdkSpec.ProprietaryLicenseUrl);
                if (GUILayout.Button("Open Software License (Framework)")) Application.OpenURL(CubismSdkSpec.OpenLicenseUrl);
            }
            EditorGUILayout.LabelField(
                "연 매출 1,000만 엔 이상 사업자는 Cubism SDK Release License가 따로 필요합니다. / Businesses above 10M JPY/yr need a Release License.",
                EditorStyles.wordWrappedMiniLabel);
            if (GUILayout.Button("Release License 안내 / About the Release License", GUILayout.Width(300))) Application.OpenURL(CubismSdkSpec.ReleaseLicenseUrl);

            GUILayout.Space(10);
            _agreed = EditorGUILayout.ToggleLeft("Live2D 사용권 계약에 동의합니다 / I agree to the Live2D license agreements", _agreed);

            GUILayout.Space(8);
            using (new EditorGUI.DisabledScope(!_agreed))
            {
                string primary = _state == CubismCoreState.Missing
                    ? "다운로드·설치 / Download & Install"
                    : "다시 설치 / Reinstall";
                if (GUILayout.Button(primary, GUILayout.Height(32)))
                    Apply(CubismCoreInstaller.InstallFromOfficialUrl());

                if (GUILayout.Button("받아둔 .unitypackage 선택… / Use a downloaded .unitypackage"))
                {
                    var path = EditorUtility.OpenFilePanel("Cubism SDK for Unity (BiRP " + CubismSdkSpec.Version + ")", "", "unitypackage");
                    if (!string.IsNullOrEmpty(path)) Apply(CubismCoreInstaller.InstallFromFile(path));
                }
            }
            if (GUILayout.Button("다운로드 페이지 열기 (BiRP " + CubismSdkSpec.Version + ") / Open download page"))
                Application.OpenURL(CubismSdkSpec.DownloadPageUrl);

            GUILayout.Space(10);
            EditorGUILayout.LabelField("상태 / Status: " + Describe(_state), EditorStyles.boldLabel);
            if (!string.IsNullOrEmpty(_lastMessage)) EditorGUILayout.HelpBox(_lastMessage, _lastOk ? MessageType.Info : MessageType.Error);
            EditorGUILayout.EndScrollView();
        }

        bool _lastOk;

        void Apply(InstallResult r)
        {
            _lastOk = r.Ok;
            _lastMessage = r.Message;
            _state = r.State;
            Repaint();
        }

        static string Describe(CubismCoreState s)
        {
            switch (s)
            {
                case CubismCoreState.Installed: return "설치됨 / Installed";
                case CubismCoreState.Unverified: return "설치됨(해시 미검증) / Installed (hash not verified)";
                default: return "없음 — 설치 필요 / Missing — install required";
            }
        }
    }
}
```

- [ ] **Step 2: 자동 안내** — `CubismCoreAutoPrompt.cs`:

```csharp
using UnityEditor;
using UnityEngine;

namespace OpenMascotAI.EditorTools.Live2DSdk
{
    /// <summary>
    /// 도메인 리로드 뒤 Core가 없으면 설치 창을 연다. 에디터 세션당 1회(SessionState) — 그 뒤는 메뉴.
    /// 배치 모드(테스트·빌드)에서는 열지 않는다(스펙 2026-09-16 live2d-sdk-in-repo §4.1).
    /// </summary>
    [InitializeOnLoad]
    static class CubismCoreAutoPrompt
    {
        const string PromptedKey = "OpenMascotAI.CubismCore.Prompted";

        static CubismCoreAutoPrompt() => EditorApplication.delayCall += Check;

        static void Check()
        {
            if (Application.isBatchMode) return;
            if (SessionState.GetBool(PromptedKey, false)) return;
            if (CubismCoreStatus.Probe() == CubismCoreState.Installed) return;
            SessionState.SetBool(PromptedKey, true);
            Debug.LogWarning("[Live2D Core] Cubism Core 바이너리가 없거나 미검증입니다 — 설치 창을 엽니다 (메뉴: OpenMascotAI/Live2D Cubism Core 설치…).");
            CubismCoreSetupWindow.Open();
        }
    }
}
```

- [ ] **Step 3: 컴파일 확인** — 설치기 스위트 명령, `error CS` 0.

- [ ] **Step 4: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/Live2DSdk
git commit -m "feat(live2d-installer): 설치 창(동의 체크·버튼 3개·상태)·세션당 1회 자동 안내·메뉴"
```

---

### Task 7: 빌드 가드

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/Live2DSdk/CubismCoreBuildGuard.cs`

- [ ] **Step 1: 구현**

```csharp
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace OpenMascotAI.EditorTools.Live2DSdk
{
    /// <summary>Core가 없으면 빌드를 막는다 — 안 막으면 플레이어가 Live2D 모델 로드에서 DllNotFoundException으로 죽는다.</summary>
    sealed class CubismCoreBuildGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder => -100;

        public void OnPreprocessBuild(BuildReport report)
        {
            var s = CubismCoreStatus.Probe();
            if (s == CubismCoreState.Missing)
                throw new BuildFailedException(
                    "[Live2D Core] Cubism Core 바이너리가 없습니다 — 메뉴 OpenMascotAI/Live2D Cubism Core 설치… 를 먼저 실행하세요. " +
                    "/ Cubism Core is missing; run the installer menu (or CubismCoreInstaller.InstallHeadless) first.");
            if (s == CubismCoreState.Unverified)
                Debug.LogWarning($"[Live2D Core] Core dll 해시가 알려진 {CubismSdkSpec.Version} 빌드와 다릅니다(재배포판일 수 있음) — 빌드는 계속합니다.");
        }
    }
}
```

- [ ] **Step 2: 컴파일 확인** — 설치기 스위트 명령, `error CS` 0.

- [ ] **Step 3: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/Live2DSdk
git commit -m "feat(live2d-installer): Core 없으면 플레이어 빌드를 막는 가드"
```

---

### Task 8: 실기 검증 (헤드리스 설치·빌드 가드)

- [ ] **Step 1: 현재 Core를 스크래치에 백업하고 7개 플랫폼 폴더 삭제**

```bash
P="$CLIENT/Assets/Live2D/Cubism/Plugins"; mkdir -p "$SCRATCH/core-backup"
for d in Android Experimental HarmonyOS iOS Linux macOS Windows; do cp -r "$P/$d" "$SCRATCH/core-backup/"; cp "$P/$d.meta" "$SCRATCH/core-backup/"; rm -rf "$P/$d" "$P/$d.meta"; done
ls "$P"
```
Expected: `CHANGELOG.md Editor LICENSE.md README.ja.md README.md RedistributableFiles.txt`(+meta)만 남는다.

- [ ] **Step 2: 빌드 가드 확인** — 빌드 명령(`-buildDir "$SCRATCH/build-guard"`).

Run: `grep -c "Cubism Core 바이너리가 없습니다" "$SCRATCH/build.log"; grep -c "\[PlayerBuild\] Succeeded" "$SCRATCH/build.log"`
Expected: `1` 이상, `0`.

- [ ] **Step 3: 헤드리스 설치**

```bash
"$UNITY" -batchmode -quit -projectPath "$CLIENT" -executeMethod OpenMascotAI.EditorTools.Live2DSdk.CubismCoreInstaller.InstallHeadless -logFile "$SCRATCH/install.log"; echo "exit=$?"
grep "\[Live2D Core\] headless" "$SCRATCH/install.log"
```
Expected: `exit=0`, `ok=True state=Installed`, 파일 수 55 안팎.

- [ ] **Step 4: 결과 대조**

```bash
sha256sum "$P/Windows/x86_64/Live2DCubismCore.dll" | cut -c1-64      # c4599835…
(cd "$SCRATCH/core-backup" && find . -type f | sort) > "$SCRATCH/set-a.txt"
(cd "$P" && find ./Android ./Experimental ./HarmonyOS ./iOS ./Linux ./macOS ./Windows -type f; ls ./*.meta | grep -E "/(Android|Experimental|HarmonyOS|iOS|Linux|macOS|Windows)\.meta$") | sort > "$SCRATCH/set-b.txt"
diff "$SCRATCH/set-a.txt" "$SCRATCH/set-b.txt" && echo SAME
cd "$REPO" && git status --short | grep -c "Live2D"
```
Expected: 해시 일치, diff 빈 출력(백업과 같은 파일 집합 — meta 포함), `git status`에 Live2D 항목 0(전부 무시됨).

- [ ] **Step 5: 정상 빌드** — 빌드 명령(`-buildDir "$SCRATCH/build-l2d"`) → `[PlayerBuild] Succeeded`.

- [ ] **Step 6: 버전 불일치 거부(파일 경로)** — 5-r.5 URP 패키지는 받지 않고, 로컬 패키지의 cubism-info를 바꾼 가짜로 확인한다: Task 4 테스트 `WrongVersion_FailsWithFoundVersion`이 이미 같은 경로를 덮는다. 추가 실측 없음.

---

### Task 9: 문서

**Files:**
- Modify: `OpenMascotAI_Client/README.md` (개발 환경 표 근처, 19행 `Live2D | Cubism SDK for Unity 5-r.4.2 (BiRP 유지)` 아래 절 추가)
- Modify: `OpenMascotAI_Client/CLAUDE.md` (규칙 목록에 한 줄)
- Modify: `docs/superpowers/specs/2026-09-16-live2d-sdk-in-repo-design.md` (상태 줄)

- [ ] **Step 1: 클라 README에 절 추가** — 개발 환경 표 바로 아래:

```markdown
### Live2D Cubism SDK — 복제 후 첫 실행

저장소에는 Cubism SDK for Unity **5-r.4.2 (BiRP)** 의 Framework(Live2D Open Software License)가 들어 있습니다.
Core 네이티브 바이너리(Live2D Proprietary Software License)는 재배포할 수 없어 저장소에 없습니다.

1. 저장소를 복제하고 Unity 6000.3.5f2로 `OpenMascotAI_Client`를 엽니다.
2. Core가 없으면 **Live2D Cubism Core 설치** 창이 자동으로 뜹니다(메뉴 `OpenMascotAI > Live2D Cubism Core 설치…`로도 열 수 있습니다).
3. 라이선스 링크를 읽고 동의 체크 → **다운로드·설치**. Live2D 서버에서 BiRP 5-r.4.2를 직접 받아 `Assets/Live2D/Cubism/Plugins/` 플랫폼 폴더만 채웁니다.
   직접 받아둔 `.unitypackage`가 있으면 **받아둔 .unitypackage 선택**으로 같은 설치를 할 수 있습니다(URP판·다른 버전은 거부됩니다).

Core가 없으면 플레이어 빌드가 명확한 메시지로 실패합니다. 연 매출 1,000만 엔 이상 사업자가 앱을 배포하려면 [Cubism SDK Release License](https://www.live2d.com/en/download/cubism-sdk/release-license/)가 따로 필요합니다.
```

- [ ] **Step 2: CLAUDE.md 한 줄** — 규칙 목록 끝에:

```markdown
- **Live2D SDK는 Framework만 추적합니다.** `Assets/Live2D/Cubism/Plugins/{Android,Experimental,HarmonyOS,iOS,Linux,macOS,Windows}`와 `Samples/`는 .gitignore에 있고, Core는 `Editor/Live2DSdk/` 설치기(메뉴 `OpenMascotAI/Live2D Cubism Core 설치…`, 배치는 `CubismCoreInstaller.InstallHeadless`)가 BiRP 5-r.4.2를 받아 채웁니다.
```

- [ ] **Step 3: 스펙 상태** — 제목 아래 `- 상태: 확정 (사용자 승인)`을 `- 상태: 구현 완료(2026-09-16) — 헤드리스 설치·빌드 가드 실측 OK. 창 UI(§6 수동 1~2)는 사용자 실측 대기.`로.

- [ ] **Step 4: 커밋**

```bash
git add OpenMascotAI_Client/README.md OpenMascotAI_Client/CLAUDE.md docs/superpowers/specs/2026-09-16-live2d-sdk-in-repo-design.md
git commit -m "docs(live2d): 복제 후 첫 실행 안내(Core 설치기)·CLAUDE.md 규칙·스펙 상태"
```

---

### Task 10: 전체 EditMode·새 복제본 스모크

- [ ] **Step 1: 전체 EditMode** — 기준선(허용 실패 1건, `error CS` 0). 통과 수 기록(이전 1994 + 20).

- [ ] **Step 2: 새 복제본 컴파일 스모크** — 저장소를 스크래치에 복제해 열어 Framework가 컴파일되는지(스펙 §6 수동 5):

```bash
git clone -q "$REPO" "$SCRATCH/clone" && ls "$SCRATCH/clone/OpenMascotAI_Client/Assets/Live2D/Cubism" && ! ls "$SCRATCH/clone/OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/Windows" 2>/dev/null
"$UNITY" -batchmode -projectPath "$SCRATCH/clone/OpenMascotAI_Client" -runTests -testPlatform EditMode -testFilter "OpenMascotAI.EditorTools.Live2DSdk" -testResults "$SCRATCH/clone-l2d.xml" -logFile "$SCRATCH/clone.log"
grep -c "error CS" "$SCRATCH/clone.log"; grep -o 'passed="[0-9]*"' "$SCRATCH/clone-l2d.xml" | head -1
```
Expected: `Plugins/Windows` 없음, `error CS` 0, `passed="20"`. (복제본은 UniVRM·onnxruntime 패키지가 .gitignore로 빠져 있을 수 있다 — 그 경우 컴파일 오류는 Live2D가 아니라 그쪽 것이니 `grep "error CS" | grep -v -i "vrm\|onnx\|gltf"`로 Live2D 관련 0건만 확인하고 기록한다.)

- [ ] **Step 3: 복제본 삭제** — `rm -rf "$SCRATCH/clone"`.
