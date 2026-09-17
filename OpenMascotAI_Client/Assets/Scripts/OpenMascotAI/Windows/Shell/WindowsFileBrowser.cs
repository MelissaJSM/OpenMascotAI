// ──────────────────────────────────────────────────────────────────────────────
// Windows/Shell/WindowsFileBrowser.cs
// 네이티브 파일 열기 대화상자(comdlg32 GetOpenFileName) 래퍼 — 캐릭터 모델·감정 이미지 선택(CharacterCardController·
// EmotionImageCardController)이 부른다. Unity에는 런타임 파일 대화상자가 없어 Win32를 직접 쓴다. 다중 선택을 지원한다.
// EN: Thin wrapper over the classic Win32 open-file dialog (GetOpenFileName) with multi-select support. Used by
//     the character model and emotion image pickers; Unity has no runtime file dialog of its own.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace OpenMascotAI.Windows.Shell
{
    /// <summary>Win32 파일 열기 대화상자. 메인 스레드에서 부르며 대화상자가 닫힐 때까지 블록한다.</summary>
    public static class WindowsFileBrowser
    {
        /// <summary>OPENFILENAMEW 레이아웃(클래스로 선언해 참조로 마샬). 필드 순서가 곧 ABI라 바꾸지 않는다.</summary>
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        public class OpenFileName
        {
            public int structSize = 0;
            public IntPtr dlgOwner = IntPtr.Zero;
            public IntPtr instance = IntPtr.Zero;
            public string filter = null;
            public string customFilter = null;
            public int maxCustFilter = 0;
            public int filterIndex = 0;
            public string file = null;
            public int maxFile = 0;
            public string fileTitle = null;
            public int maxFileTitle = 0;
            public string initialDir = null;
            public string title = null;
            public int flags = 0;
            public short fileOffset = 0;
            public short fileExtension = 0;
            public string defExt = null;
            public IntPtr custData = IntPtr.Zero;
            public IntPtr hook = IntPtr.Zero;
            public string templateName = null;
            public IntPtr reservedPtr = IntPtr.Zero;
            public int reservedInt = 0;
            public int flagsEx = 0;
        }

        /// <summary>파일 열기 대화상자 표시(모달). 선택하면 true이고 ofn.file에 결과가 채워진다.</summary>
        [DllImport("Comdlg32.dll", SetLastError = true, ThrowOnUnmappableChar = true, CharSet = CharSet.Auto)]
        public static extern bool GetOpenFileName([In, Out] OpenFileName ofn);

        /// <summary>
        /// 파일 열기 대화상자를 띄워 선택된 전체 경로 배열을 돌려준다. 취소·실패면 null.
        /// filter는 "설명|패턴|설명|패턴" 형식(구분자 '|'를 널 문자로 바꿔 넘긴다). 다중 선택 시 첫 조각은 폴더, 나머지는 파일명이라 합쳐 준다.
        /// </summary>
        /// <param name="owner">
        /// 대화상자의 소유 창(HWND). 앱 창은 HWND_TOPMOST라 소유자가 없으면(IntPtr.Zero) 대화상자가
        /// 앱 창 뒤에 깔려 멈춘 것처럼 보인다. 소유된 대화상자는 소유자가 최상위여도 그 위에 놓인다.
        /// </param>
        public static string[] ShowDialog(string title, string filter, string defExt = "wav", string initialDir = null, IntPtr owner = default)
        {
            OpenFileName ofn = new OpenFileName();
            ofn.structSize = Marshal.SizeOf(ofn);
            ofn.dlgOwner = owner;
            ofn.filter = filter.Replace('|', '\0') + "\0"; // 필터 구분자를 널 문자로 변환
            ofn.file = new string(new char[2048]);
            ofn.maxFile = ofn.file.Length;
            ofn.fileTitle = new string(new char[64]);
            ofn.maxFileTitle = ofn.fileTitle.Length;
            ofn.initialDir = initialDir ?? UnityEngine.Application.dataPath;
            ofn.title = title;
            ofn.defExt = defExt;
            
            // OFN_EXPLORER | OFN_FILEMUSTEXIST | OFN_PATHMUSTEXIST | OFN_ALLOWMULTISELECT | OFN_NOCHANGEDIR
            ofn.flags = 0x00080000 | 0x00001000 | 0x00000800 | 0x00000200 | 0x00000008;

            if (GetOpenFileName(ofn))
            {
                // 다중 선택 시 디렉토리와 파일명이 널 문자로 구분됨
                // 단일 선택 시 전체 경로가 반환됨
                string[] parts = ofn.file.Split('\0');
                
                // 유효한 경로만 필터링
                var validPaths = new System.Collections.Generic.List<string>();
                foreach(var p in parts)
                {
                    if(!string.IsNullOrWhiteSpace(p)) validPaths.Add(p);
                }

                if (validPaths.Count == 1)
                {
                    return new string[] { validPaths[0] };
                }
                else if (validPaths.Count > 1)
                {
                    string dir = validPaths[0];
                    string[] files = new string[validPaths.Count - 1];
                    for (int i = 1; i < validPaths.Count; i++)
                    {
                        files[i - 1] = Path.Combine(dir, validPaths[i]);
                    }
                    return files;
                }
            }
            return null;
        }
    }
}