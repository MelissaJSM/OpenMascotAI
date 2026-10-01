// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/VadModelLocation.cs
// VAD 모델(silero_vad.onnx) 파일 위치 규칙(순수) — 앱 폴더(StreamingAssets/Vad) 우선, 쓸 수 없으면 사용자 폴더(persistentDataPath/Vad)(D36).
// IntroFlowController(자동 확보)·AudioModelDownloader(수동 받기)·MicrophoneRecord(존재 확인)가 같은 규칙으로 읽고 쓴다.
// EN: Pure location rules for the VAD model: prefer the app folder (StreamingAssets/Vad), fall back to the user folder
//     (persistentDataPath/Vad) when the app folder is not writable; readers check both.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;

namespace OpenMascotAI.Intro
{
    /// <summary>VAD 모델 위치 규칙(순수). 루트가 빈 문자열·null이면 그 후보는 없다. 루트 아래 경로 규칙("Vad/파일")은 IntroFlowModel.VadModelPath 한 곳.</summary>
    public static class VadModelLocation
    {
        /// <summary>읽는 순서 — 앱 폴더(streamingAssets/Vad/파일) 다음 사용자 폴더(persistent/Vad/파일).</summary>
        public static List<string> Candidates(string streamingAssets, string persistent, string fileName)
        {
            var list = new List<string>(2);
            if (!string.IsNullOrEmpty(streamingAssets)) list.Add(IntroFlowModel.VadModelPath(streamingAssets, fileName));
            if (!string.IsNullOrEmpty(persistent)) list.Add(IntroFlowModel.VadModelPath(persistent, fileName));
            return list;
        }

        /// <summary>
        /// 지금 쓸 모델 파일 — preferred(인트로가 해시까지 확인한 경로)가 후보 가운데 있고 존재하면 그것, 아니면 존재하는 첫 후보, 없으면 null.
        /// </summary>
        public static string Resolve(IList<string> candidates, string preferred, Func<string, bool> exists)
        {
            if (candidates == null || exists == null) return null;
            if (!string.IsNullOrEmpty(preferred) && Contains(candidates, preferred) && Exists(exists, preferred)) return preferred;
            foreach (var p in candidates) if (Exists(exists, p)) return p;
            return null;
        }

        /// <summary>내려받을 위치 — 앱 폴더(streamingAssets/Vad)에 쓸 수 있으면 거기, 아니면 사용자 폴더. 사용자 폴더가 없으면 앱 폴더.</summary>
        public static string WriteTarget(string streamingAssets, string persistent, string fileName, Func<string, bool> canWriteDir)
        {
            string appFile = string.IsNullOrEmpty(streamingAssets) ? null : IntroFlowModel.VadModelPath(streamingAssets, fileName);
            bool hasUser = !string.IsNullOrEmpty(persistent);
            if (appFile != null && (!hasUser || CanWrite(canWriteDir, Path.GetDirectoryName(appFile)))) return appFile;
            return hasUser ? IntroFlowModel.VadModelPath(persistent, fileName) : null;
        }

        /// <summary>대소문자 무시 경로 포함 여부(Windows 경로).</summary>
        static bool Contains(IList<string> list, string path)
        {
            foreach (var p in list) if (string.Equals(p, path, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>exists 호출이 던져도 "없음"으로 본다.</summary>
        static bool Exists(Func<string, bool> exists, string path)
        {
            try { return exists(path); } catch (Exception) { return false; }
        }

        /// <summary>canWriteDir가 없거나 던지면 "쓸 수 없음"으로 본다.</summary>
        static bool CanWrite(Func<string, bool> canWriteDir, string dir)
        {
            if (canWriteDir == null) return false;
            try { return canWriteDir(dir); } catch (Exception) { return false; }
        }
    }
}
