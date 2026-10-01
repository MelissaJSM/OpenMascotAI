// ──────────────────────────────────────────────────────────────────────────────
// Server/ServerClient.Media.cs
// ServerClient의 HTTP 미디어 조각 — POST /asr(발화 WAV 판정)·GET /asr/status(마이크 게이트)·POST /asr/speaker/enroll·
// POST /asr/speaker/calibrate·DELETE /asr/speaker(화자 등록), 그리고 레거시(비스트리밍) 답변의 오디오 재생
// (GET {httpAudioBase}{audio_filename} → AudioSource) 또는 텍스트 읽기 시간 대기. StreamingSampleMic·음성 탭·
// OnObserveResult/OnChatResult가 부른다. 전부 코루틴이라 메인 스레드에서 시작하고 콜백도 메인 스레드에서 정확히 한 번.
// EN: HTTP media partial: /asr, /asr/status and the /asr/speaker enroll/calibrate/delete endpoints, plus legacy
//     (non-streaming) reply playback — download the WAV and play it, or wait a reading time when there is none.
//     Coroutine-based; start on the main thread, callbacks fire once on the main thread.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.GUI;

namespace OpenMascotAI.Server
{
    /// <summary>ServerClient의 미디어(ASR 업로드/상태 조회, 응답 완료 후 오디오 재생·텍스트 읽기 대기) 부분(partial).</summary>
    public partial class ServerClient
    {
        #region ASR (음성 인식 업로드/상태 조회)

        /// <summary>발화 WAV를 서버 /asr로 보내고 판정 결과를 콜백한다. 실패 시 null.
        /// speakerThreshold가 있으면 폼 필드로 실어 보낸다(서버는 등록이 있을 때만 판정).</summary>
        public void RequestAsr(byte[] wavBytes, float? speakerThreshold, Action<AsrResponse> onDone)
        {
            StartCoroutine(CoRequestAsr(wavBytes, speakerThreshold, onDone));
        }

        /// <summary>RequestAsr의 코루틴 본체 — multipart(file[, speaker_threshold])로 POST /asr, 20초 타임아웃. 응답 해석 실패도 null 콜백.</summary>
        private IEnumerator CoRequestAsr(byte[] wavBytes, float? speakerThreshold, Action<AsrResponse> onDone)
        {
            WWWForm form = new WWWForm();
            form.AddBinaryData("file", wavBytes, "utterance.wav", "audio/wav");
            if (speakerThreshold.HasValue)
                form.AddField("speaker_threshold",
                    speakerThreshold.Value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
            using UnityWebRequest www = UnityWebRequest.Post(asrUrl, form);
            Authorize(www);     // 접속 토큰(보안 S2 2단계)
            www.timeout = 20;   // 서버 내부 15초 타임아웃 + 여유
            yield return www.SendWebRequest();

            if (www.result != UnityWebRequest.Result.Success)
            {
                DebugLog.Verbose($"[ASR] 요청 실패: {www.error}");
                onDone?.Invoke(null);
                yield break;
            }
            AsrResponse res = null;
            try { res = JsonUtility.FromJson<AsrResponse>(www.downloadHandler.text); }
            catch (Exception e) { DebugLog.Verbose(e.ToString()); }
            onDone?.Invoke(res);
        }

        /// <summary>마이크 시작 게이트용 — 서버 ASR 설정/준비 상태 조회. 실패 시 null.</summary>
        public void RequestAsrStatus(Action<AsrStatusResponse> onDone)
        {
            StartCoroutine(CoRequestAsrStatus(onDone));
        }

        /// <summary>RequestAsrStatus의 코루틴 본체 — GET /asr/status, 5초 타임아웃.</summary>
        private IEnumerator CoRequestAsrStatus(Action<AsrStatusResponse> onDone)
        {
            using UnityWebRequest www = UnityWebRequest.Get(asrStatusUrl);
            Authorize(www);     // 접속 토큰(보안 S2 2단계)
            www.timeout = 5;
            yield return www.SendWebRequest();

            if (www.result != UnityWebRequest.Result.Success)
            {
                DebugLog.Verbose($"[ASR] 상태 조회 실패: {www.error}");
                onDone?.Invoke(null);
                yield break;
            }
            AsrStatusResponse res = null;
            try { res = JsonUtility.FromJson<AsrStatusResponse>(www.downloadHandler.text); }
            catch (Exception e) { DebugLog.Verbose(e.ToString()); }
            onDone?.Invoke(res);
        }

        #endregion

        #region Speaker (화자 등록/보정/삭제)

        /// <summary>등록 샘플 WAV 5개 업로드. 실패 시 null.</summary>
        public void RequestSpeakerEnroll(IList<byte[]> wavs, Action<SpeakerEnrollResponse> onDone)
            => StartCoroutine(CoRequestSpeakerEnroll(wavs, onDone));

        /// <summary>RequestSpeakerEnroll의 코루틴 본체 — 샘플들을 "files" 필드로 POST /asr/speaker/enroll(30초). 빈 목록이면 요청 없이 null 콜백.</summary>
        private IEnumerator CoRequestSpeakerEnroll(IList<byte[]> wavs, Action<SpeakerEnrollResponse> onDone)
        {
            if (wavs == null || wavs.Count == 0)
            {
                DebugLog.Verbose("[Speaker] 등록 생략: 업로드할 샘플이 없음");
                Finish(onDone, null);
                yield break;
            }

            SpeakerEnrollResponse res = null;
            try
            {
                WWWForm form = new WWWForm();
                for (int i = 0; i < wavs.Count; i++)
                    form.AddBinaryData("files", wavs[i], $"sample{i}.wav", "audio/wav");
                using (UnityWebRequest www = UnityWebRequest.Post(speakerEnrollUrl, form))
                {
                    Authorize(www);     // 접속 토큰(보안 S2 2단계)
                    www.timeout = 30;
                    yield return www.SendWebRequest();

                    if (www.result != UnityWebRequest.Result.Success)
                        DebugLog.Verbose($"[Speaker] 등록 요청 실패: {www.error} {www.downloadHandler?.text}");
                    else
                    {
                        // 응답이 JSON이 아니면 FromJson이 던진다 — 코루틴을 죽이지 않고 실패로 본다.
                        try { res = JsonUtility.FromJson<SpeakerEnrollResponse>(www.downloadHandler.text); }
                        catch (Exception e) { DebugLog.Verbose("[Speaker] 등록 응답 해석 실패: " + e.Message); }
                    }
                }
            }
            finally
            {
                // 중간에 무엇이 터지든(코루틴 중단 포함) 콜백은 정확히 한 번.
                Finish(onDone, res);
            }
        }

        /// <summary>보정 WAV 1개 업로드. 실패 시 null.</summary>
        public void RequestSpeakerCalibrate(byte[] wav, Action<SpeakerCalibrateResponse> onDone)
            => StartCoroutine(CoRequestSpeakerCalibrate(wav, onDone));

        /// <summary>RequestSpeakerCalibrate의 코루틴 본체 — POST /asr/speaker/calibrate(20초).</summary>
        private IEnumerator CoRequestSpeakerCalibrate(byte[] wav, Action<SpeakerCalibrateResponse> onDone)
        {
            SpeakerCalibrateResponse res = null;
            try
            {
                WWWForm form = new WWWForm();
                form.AddBinaryData("file", wav, "calibrate.wav", "audio/wav");
                using (UnityWebRequest www = UnityWebRequest.Post(speakerCalibrateUrl, form))
                {
                    Authorize(www);     // 접속 토큰(보안 S2 2단계)
                    www.timeout = 20;
                    yield return www.SendWebRequest();

                    if (www.result != UnityWebRequest.Result.Success)
                        DebugLog.Verbose($"[Speaker] 보정 요청 실패: {www.error} {www.downloadHandler?.text}");
                    else
                    {
                        try { res = JsonUtility.FromJson<SpeakerCalibrateResponse>(www.downloadHandler.text); }
                        catch (Exception e) { DebugLog.Verbose("[Speaker] 보정 응답 해석 실패: " + e.Message); }
                    }
                }
            }
            finally
            {
                Finish(onDone, res);
            }
        }

        /// <summary>등록 삭제. 콜백 인자 = 성공 여부.</summary>
        public void RequestSpeakerDelete(Action<bool> onDone) => StartCoroutine(CoRequestSpeakerDelete(onDone));

        /// <summary>RequestSpeakerDelete의 코루틴 본체 — DELETE /asr/speaker(10초), 응답 {"ok":…}의 ok를 콜백.</summary>
        private IEnumerator CoRequestSpeakerDelete(Action<bool> onDone)
        {
            bool ok = false;
            try
            {
                using (UnityWebRequest www = UnityWebRequest.Delete(speakerDeleteUrl))
                {
                    www.downloadHandler = new DownloadHandlerBuffer();
                    Authorize(www);     // 접속 토큰(보안 S2 2단계)
                    www.timeout = 10;
                    yield return www.SendWebRequest();

                    if (www.result != UnityWebRequest.Result.Success)
                        DebugLog.Verbose($"[Speaker] 삭제 실패: {www.error} {www.downloadHandler?.text}");
                    else
                    {
                        // 서버는 {"ok":true} / {"ok":false,"code":"error"}만 돌려준다.
                        try
                        {
                            OkResponse res = JsonUtility.FromJson<OkResponse>(www.downloadHandler.text);
                            ok = res != null && res.ok;
                        }
                        catch (Exception e) { DebugLog.Verbose("[Speaker] 삭제 응답 해석 실패: " + e.Message); }
                        if (!ok) DebugLog.Verbose($"[Speaker] 삭제 거부: {www.downloadHandler?.text}");
                    }
                }
            }
            finally
            {
                Finish(onDone, ok);
            }
        }

        /// <summary>화자 요청 콜백을 정확히 한 번 부른다 — 콜백이 던져도 코루틴 정리를 막지 않는다.</summary>
        private static void Finish<T>(Action<T> onDone, T value)
        {
            try { onDone?.Invoke(value); }
            catch (Exception e) { DebugLog.Verbose("[Speaker] 콜백 실패: " + e.Message); }
        }

        #endregion

        #region Media (응답 완료 처리 · 오디오 재생)

        /// <summary>
        /// 응답 처리 완료 핸들러 (오디오 재생 또는 텍스트 읽기 대기)
        /// </summary>
        private void HandleResponseCompletion(string text, string audioFilename)
        {
            // 조용한 모드(F10) — 서버가 목소리를 만들어 보냈더라도(외부 트리거·구 서버) 재생하지 않고 읽기 시간만 기다린다.
            if (QuietNow) audioFilename = null;
            if (!string.IsNullOrEmpty(audioFilename))
            {
                var audioUrl = AudioUrl(audioFilename);   // 접속 토큰이 있으면 token= 쿼리(음성 파일 서버, 보안 S2 2단계)
                // 🔥 추가: 기존 다운로드 코루틴이 있다면 종료 후 시작
                if (_downloadAudioCo != null) StopCoroutine(_downloadAudioCo);
                _downloadAudioCo = StartCoroutine(DownloadAndPlayAudio(audioUrl, text));
            }
            else
            {
                // 오디오 파일이 없으면 텍스트 길이에 맞춰 대기
                float duration = CalculateReadingDuration(text);
                if (_audioWaitCo != null) StopCoroutine(_audioWaitCo);
                _audioWaitCo = StartCoroutine(WaitForTextReadRoutine(duration));
            }
        }

        /// <summary>
        /// 텍스트 길이에 따른 읽기 시간 계산 (평균 읽기 속도 기반)
        /// </summary>
        private float CalculateReadingDuration(string text)
        {
            if (string.IsNullOrEmpty(text)) return 3.0f;
            return Mathf.Max(3.0f, text.Length * 0.3f + 2.0f);
        }

        /// <summary>
        /// 텍스트 읽기 시간만큼 대기 후 말풍선 닫기
        /// </summary>
        private IEnumerator WaitForTextReadRoutine(float duration)
        {
            yield return new WaitForSeconds(duration);
            _panelManager.ResponseTextEndUnlessHovered(true);   // 읽는 중(마우스가 말풍선 위)이면 말풍선만 남긴다(C7)
            SetLive2DIdle();
            _hasActiveAnswer = false;
            _audioWaitCo = null;
        }

        /// <summary>레거시 재생 경로 — WAV를 통째로 받아(15초 타임아웃) AudioSource로 재생하고 WaitForAudioEndRoutine에 마무리를 맡긴다.
        /// 다운로드 실패·클립 없음이면 텍스트 읽기 시간 대기로 폴백. 이전 _legacyClip은 여기서 파괴한다(스트리밍 클립은 손대지 않음).</summary>
        private IEnumerator DownloadAndPlayAudio(string audioUrl, string textContent)
        {
            using var req = new UnityWebRequest(audioUrl, UnityWebRequest.kHttpVerbGET);
            _activeAudioReq = req; // 🔥 통신 추적 시작

            // 🔥 수정: streamAudio를 false로 변경! (파일이 작으므로 한 번에 받는 것이 훨씬 안전함)
            var dh = new DownloadHandlerAudioClip(audioUrl, AudioType.WAV) { streamAudio = false };
            req.downloadHandler = dh;
            
            // 🔥 수정: 오디오 다운로드 타임아웃을 600초(10분)에서 15초로 대폭 단축하여 무한 멈춤 방지
            req.timeout = 15; 

            yield return req.SendWebRequest();

            _activeAudioReq = null; // 🔥 통신 추적 해제

            if (req.result != UnityWebRequest.Result.Success) 
            {
                DebugLog.Verbose($"Audio download failed: {req.error}. Fallback to text wait.");
                float duration = CalculateReadingDuration(textContent);
                if (_audioWaitCo != null) StopCoroutine(_audioWaitCo);
                _audioWaitCo = StartCoroutine(WaitForTextReadRoutine(duration));
                yield break;
            }
            
            var clip = DownloadHandlerAudioClip.GetContent(req);
            if (clip == null) 
            {
                float duration = CalculateReadingDuration(textContent);
                if (_audioWaitCo != null) StopCoroutine(_audioWaitCo);
                _audioWaitCo = StartCoroutine(WaitForTextReadRoutine(duration));
                yield break;
            }

            if (_audioWaitCo != null) { StopCoroutine(_audioWaitCo); _audioSource.Stop(); _audioWaitCo = null; }
            // 레거시 재생 클립 교체 시 이전 클립을 파괴한다 — 안 그러면 네이티브 오디오 버퍼가 누적된다(A7, Streaming.cs와 동일 모양).
            // 자신이 소유한 클립(_legacyClip)만 파괴한다 — 스트리밍 클립은 건드리지 않는다(I2, 리뷰 반영).
            if (_legacyClip != null)
            {
                if (_audioSource.clip == _legacyClip) _audioSource.Stop();
                Destroy(_legacyClip);
            }
            _audioSource.clip = clip;
            _legacyClip = clip;
            // 에코 방어: TTS 재생 직전 마이크 입력을 폐기한다.
            // 채팅 경로는 전송 시점에 이미 Suppress돼 있어 중복 호출이지만(플래그 설정이라 무해),
            // 관찰/알림 선톡(observe_result·notification_result) 경로는 여기가 유일한 방어선이다.
            // 해제는 WaitForAudioEndRoutine → ResponseTextEnd(true) → ResumeListening()으로 보장된다
            // (재생이 멈추지 않아도 maxWaitTime에 강제 종료되고, 인터럽트 시엔 ForceStopResponse가 같은 경로를 탄다).
            GameManager.Instance.StreamingSampleMic?.SuppressListening();
            _audioSource.Play();
            _audioWaitCo = StartCoroutine(WaitForAudioEndRoutine(_audioSource));
            yield return _audioWaitCo;
        }

        /// <summary>레거시 재생이 끝날 때까지(클립 길이+5초 상한) 기다린 뒤 2초 여유를 두고 말풍선을 닫고 표정·_hasActiveAnswer를 되돌린다.
        /// 시작 당시 소유했던 클립만 파괴한다.</summary>
        private IEnumerator WaitForAudioEndRoutine(AudioSource audioSource)
        {
            // 이 루틴이 시작될 때 소유하던 레거시 클립을 붙잡아 둔다 — 대기 중 재생이 교체됐으면(_legacyClip이 바뀌었으면)
            // 그 클립은 이미 다른 경로가 파괴했거나 파괴할 것이므로 아래서 다시 건드리지 않는다(I2, 리뷰 반영).
            var myClip = _legacyClip;
            // ✨ 안전장치: 오디오 길이보다 조금 더 긴 '최대 대기 시간' 계산
            // 만약 사운드 장치 문제로 isPlaying이 안 꺼져도 이 시간이 지나면 강제 종료됩니다.
            float maxWaitTime = audioSource.clip.length + 5.0f;
            float startTime = Time.realtimeSinceStartup;

            while (audioSource.isPlaying)
            {
                // 장치 문제로 무한 루프에 빠지는 것을 방지
                if (Time.realtimeSinceStartup - startTime > maxWaitTime)
                {
                    DebugLog.Verbose("[Client] 오디오 재생이 비정상적으로 길어짐. 강제 종료합니다.");
                    break;
                }
                yield return null;
            }

            yield return _wait2Sec;
            // 재생 종료 — Stop 후 클립 파괴(A7). 시작 당시 소유했던 클립이 여전히 내 것일 때만(ReferenceEquals) 파괴한다.
            if (myClip != null && ReferenceEquals(_legacyClip, myClip))
            {
                audioSource.Stop();
                Destroy(myClip);
                if (audioSource.clip == myClip) audioSource.clip = null;
                _legacyClip = null;
            }
            _panelManager.ResponseTextEndUnlessHovered(true);   // 읽는 중(마우스가 말풍선 위)이면 말풍선만 남긴다(C7)
            SetLive2DIdle();
            _hasActiveAnswer = false;
            _audioWaitCo = null;
        }

        #endregion
    }
}
