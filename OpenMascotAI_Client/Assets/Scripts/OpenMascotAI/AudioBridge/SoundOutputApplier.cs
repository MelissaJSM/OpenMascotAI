using System;
using System.Collections.Generic;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Jarvis.Tools.Native;
using OpenMascotAI.Layout;
using OpenMascotAI.Settings;
using OpenMascotAI.Windows;
using UnityEngine;

namespace OpenMascotAI.AudioBridge
{
    /// <summary>
    /// 사운드 탭 설정 → 엔진 적용(스펙 2026-09-14 sound-settings §4-4). SoundTabController 바인딩의 onChanged가 부른다 —
    /// Binding.LoadFromSource도 onChanged를 부르므로 부팅 LoadAll·설정창 열기·취소·확인이 모두 이 경로를 탄다.
    /// 볼륨은 AudioListener(립싱크 입력 무손실), 출력 장치는 앱별 기본 장치 지정(Windows가 열린 스트림을 옮겨 Unity 오디오 재시작 불필요).
    /// </summary>
    public static class SoundOutputApplier
    {
        public const string UnsupportedMessage =
            "이 Windows에서는 출력 장치를 바꿀 수 없어요 — Windows 설정 > 소리 > 볼륨 믹서에서 바꿔 주세요";

        public const string ApplyFailedMessage =
            "출력 장치를 바꾸지 못했어요 — 다시 골라 보거나 Windows 설정 > 소리 > 볼륨 믹서에서 바꿔 주세요";

        /// <summary>마지막 출력 장치 적용 실패 사유(null = 정상). 탭 안내 문구가 읽는다.</summary>
        public static string LastError { get; private set; }

        /// <summary>마지막 실패가 "이 Windows에서는 바꿀 수 없다"(미지원) 종류였는지 — UnsupportedMessage vs ApplyFailedMessage 문구 선택.</summary>
        public static bool LastErrorUnsupported { get; private set; }

        public static void ApplyVolume(float slider) => AudioListener.volume = VolumeModel.ToListenerVolume(slider);

        public static List<OutputDeviceModel.Device> ListDevices()
        {
            var list = new List<OutputDeviceModel.Device>();
            try
            {
                foreach (var d in CoreAudio.ListRenderDevices()) list.Add(new OutputDeviceModel.Device(d.Id, d.Name));
            }
            catch (Exception e)
            {
                DebugLog.Verbose($"[Sound] 재생 장치 열거 실패: {e.GetType().Name}: {e.Message}");
            }
            return list;
        }

        /// <summary>
        /// 저장 장치를 이 프로세스의 재생 장치로 지정한다. Windows의 두 역할(멀티미디어·콘솔) 지정이 이미 대상과 같으면 아무것도 안 한다 —
        /// 설정창을 열 때마다 LoadAll이 불려도 오디오가 끊기지 않는다. 판단은 OutputDeviceModel.NeedsRoute(순수·테스트).
        /// 저장 장치가 목록에 없으면(분리·열거 실패) 지정은 **저장 장치로 유지**한다 — 그동안 OS가 시스템 기본으로 재생하고
        /// 다시 연결되면 그쪽으로 돌려보내며, 미리보기로 다른 장치를 고른 뒤 취소해도 원래 지정으로 복원된다(코드 리뷰 2026-09-14).
        /// <paramref name="devices"/>는 탭이 이미 열거한 목록(없으면 여기서 열거). 적용·확인 결과는 CoreAudio.ProcessRenderRouted에 반영한다.
        /// 에디터에서는 no-op — Unity.exe의 앱별 장치를 Windows에 남기지 않는다.
        /// </summary>
        public static void ApplyDevice(string savedId, IReadOnlyList<OutputDeviceModel.Device> devices = null)
        {
#if UNITY_EDITOR
            LastError = null;
            LastErrorUnsupported = false;
#else
            devices ??= ListDevices();
            if (!AppAudioEndpoint.TryGetForCurrentProcess(out string multimedia, out string console, out string error)) { Fail(error); return; }
            if (!OutputDeviceModel.NeedsRoute(devices, savedId, multimedia, console, out string target, out bool missing))
            {
                LastError = null;
                LastErrorUnsupported = false;
                CoreAudio.ProcessRenderRouted = target.Length > 0;
                return;
            }
            if (missing)
                DebugLog.Verbose($"[Sound] 저장된 출력 장치 '{savedId}' 없음 — 지정은 저장 장치로 유지, 그동안 시스템 기본으로 재생");

            string applied = target;
            // 지정 실패 때는 한 역할만 바뀐 부분 지정일 수 있으니, 대상이나 읽어 둔 역할 중 하나라도 장치면 지정된 것으로 본다 —
            // 자비스 출력 장치 도구가 가상화된 기본 장치를 시스템 기본으로 믿지 않게(리뷰 반영). Get 실패(역할 미확인)면 플래그는 그대로 둔다.
            bool maybeRouted = target.Length > 0 || !string.IsNullOrEmpty(multimedia) || !string.IsNullOrEmpty(console);
            if (!AppAudioEndpoint.TrySetForCurrentProcess(target, out error))
            {
                if (!missing) { CoreAudio.ProcessRenderRouted = maybeRouted; Fail(error); return; }
                // 빠진 장치로의 지정이 거부되면(일부 빌드는 없는 인터페이스 경로를 받지 않을 수 있다) 지정을 풀어 시스템 기본으로라도 확실히 나가게 한다.
                DebugLog.Verbose($"[Sound] 빠진 장치로 지정 실패({error}) — 지정 해제로 폴백");
                if (!AppAudioEndpoint.TrySetForCurrentProcess("", out _)) { CoreAudio.ProcessRenderRouted = maybeRouted; Fail(error); return; }
                applied = "";
            }
            LastError = null;
            LastErrorUnsupported = false;
            CoreAudio.ProcessRenderRouted = applied.Length > 0;
            // AudioSettings.Reset은 부르지 않는다 — Windows가 열린 스트림을 즉시 옮긴다(스파이크 A1, 스펙 §7 결과). 재생 중 TTS가 끊기지 않는다.
            Debug.Log($"[Sound] 출력 장치 적용: {(applied.Length == 0 ? "시스템 기본" : applied)}");
#endif
        }

        static void Fail(string error)
        {
            error ??= "unknown";
            if (LastError != error) Debug.LogWarning("[Sound] 출력 장치 적용 실패 — " + error);
            LastError = error;
            // AppAudioEndpoint가 E_NOINTERFACE/REGDB_E_CLASSNOTREG일 때만 붙이는 접미사 — 이 Windows에서 아예 지원하지 않는 경우와
            // 이번만 실패한 경우를 구분해 탭 안내 문구를 고른다.
            LastErrorUnsupported = error.Contains("지원하지 않습니다");
        }
    }
}
