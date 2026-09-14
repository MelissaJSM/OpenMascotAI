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
    /// 볼륨은 AudioListener(립싱크 입력 무손실), 출력 장치는 앱별 기본 장치 지정 + Unity 오디오 재시작.
    /// </summary>
    public static class SoundOutputApplier
    {
        public const string UnsupportedMessage =
            "이 Windows에서는 출력 장치를 바꿀 수 없어요 — Windows 설정 > 소리 > 볼륨 믹서에서 바꿔 주세요";

        /// <summary>마지막 출력 장치 적용 실패 사유(null = 정상). 탭 안내 문구가 읽는다.</summary>
        public static string LastError { get; private set; }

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
        /// 저장 장치를 이 프로세스의 재생 장치로 지정한다. Windows에 이미 같은 지정이 있으면 아무것도 안 한다 —
        /// 설정창을 열 때마다 LoadAll이 불려도 오디오가 끊기지 않는다. 저장 장치가 목록에 없으면(분리·열거 실패) 지정을 건드리지 않는다.
        /// 에디터에서는 no-op — Unity.exe의 앱별 장치를 Windows에 남기지 않는다.
        /// </summary>
        public static void ApplyDevice(string savedId)
        {
#if UNITY_EDITOR
            LastError = null;
#else
            string target = OutputDeviceModel.Resolve(ListDevices(), savedId, out bool missing);
            if (missing)
            {
                // 장치가 잠깐 빠졌거나(블루투스 연결 전 부팅) 열거가 실패한 경우 — Windows의 앱별 지정을 지우지 않는다.
                // 지정된 장치가 없으면 OS가 기본 장치로 재생하고, 다시 연결되면 그쪽으로 돌려보낸다(코드 리뷰 2026-09-14).
                DebugLog.Verbose($"[Sound] 저장된 출력 장치 '{savedId}' 없음 — 앱별 지정은 그대로 두고 시스템 기본 장치로 재생");
                LastError = null;
                return;
            }
            if (!AppAudioEndpoint.TryGetForCurrentProcess(out string current, out string error)) { Fail(error); return; }
            if (string.Equals(current, target, StringComparison.OrdinalIgnoreCase)) { LastError = null; return; }
            if (!AppAudioEndpoint.TrySetForCurrentProcess(target, out error)) { Fail(error); return; }
            LastError = null;
            // AudioSettings.Reset은 부르지 않는다 — Windows가 열린 스트림을 즉시 옮긴다(스파이크 A1, 스펙 §7 결과). 재생 중 TTS가 끊기지 않는다.
            Debug.Log($"[Sound] 출력 장치 적용: {(target.Length == 0 ? "시스템 기본" : target)}");
#endif
        }

        static void Fail(string error)
        {
            if (LastError != error) Debug.LogWarning("[Sound] 출력 장치 적용 실패 — " + error);
            LastError = error ?? "unknown";
        }
    }
}
