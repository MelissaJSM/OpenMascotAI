// ──────────────────────────────────────────────────────────────────────────────
// Windows/Process/ProgramMonitor.cs
// 특정 프로그램(기본 "DNF")의 실행/종료를 1초 주기로 감시해 로그만 남기는 미완성 컴포넌트. 코드에서 부르는 곳이 없고
// 후속 기능도 붙지 않았다(3차 정리에서 수동 삭제 후보). BCL Process.GetProcessesByName을 쓰므로 IL2CPP에서는 32비트 앱을 놓칠 수 있다.
// EN: Unfinished component that polls whether a named program is running and logs transitions. Not referenced
//     from code; slated for manual removal. Uses BCL Process, which may miss 32-bit apps under IL2CPP.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;



namespace OpenMascotAI.Windows.Process
{
    /// <summary>
    /// 미구현
    /// </summary>
    public class ProgramMonitor : MonoBehaviour
    {
        /// <summary>감시할 프로세스 이름(확장자 없음).</summary>
        [SerializeField] private string targetProgram = "DNF"; // 감지할 프로그램 이름 (확장자 제외)

        /// <summary>실행 여부를 다시 확인하는 주기(초).</summary>
        [SerializeField] private float checkInterval = 1.0f; // 프로그램 상태를 확인하는 주기 (초)

        private bool _isProgramRunning; // 프로그램 실행 상태를 추적
        
        private Coroutine _programMonitorCoroutine;

        /// <summary>초기 실행 상태를 잡고 감시 코루틴을 시작한다.</summary>
        void Start()
        {
            // 초기 상태 확인
            _isProgramRunning = IsProgramRunning();

            // 초기 실행 중인 상태에 따라 로그 출력 (선택 사항)
            if (_isProgramRunning)
            {
                DebugLog.Verbose($"{targetProgram}이(가) 이미 실행 중입니다.");
            }

            // 코루틴 시작
            _programMonitorCoroutine = StartCoroutine(CheckProgramStatusCoroutine());
        }

        /// <summary>checkInterval마다 실행 여부를 확인해 켜짐/꺼짐 전이 때만 Verbose 로그를 남긴다(무한 루프, OnDestroy가 정지).</summary>
        // 프로그램 상태를 주기적으로 확인하는 코루틴
        private IEnumerator CheckProgramStatusCoroutine()
        {
            while (true)
            {
                // 현재 프로그램 실행 상태 확인
                bool isRunningNow = IsProgramRunning();

                // 실행 상태가 변경되었을 때만 로그 출력
                if (isRunningNow && !_isProgramRunning)
                {
                    DebugLog.Verbose($"{targetProgram}이(가) 실행되었습니다.");
                }
                else if (!isRunningNow && _isProgramRunning)
                {
                    DebugLog.Verbose($"{targetProgram}이(가) 종료되었습니다.");
                }

                // 현재 상태를 저장
                _isProgramRunning = isRunningNow;

                // 지정된 간격만큼 대기
                yield return new WaitForSeconds(checkInterval);
            }
            // ReSharper disable once IteratorNeverReturns
        }

        /// <summary>targetProgram 이름의 프로세스가 하나라도 있는가(BCL Process 경로).</summary>
        // 프로그램 실행 여부를 확인하는 함수
        private bool IsProgramRunning()
        {
            System.Diagnostics.Process[] processes = System.Diagnostics.Process.GetProcessesByName(targetProgram);
            return processes.Length > 0;
        }
        
        
        /// <summary>감시 코루틴 정지.</summary>
        private void OnDestroy()
        {
            if (_programMonitorCoroutine != null)
            {
                StopCoroutine(_programMonitorCoroutine);
                _programMonitorCoroutine = null;
            }
            // 미사용 에셋 회수는 GameManager.OnDestroy 1회로 통합(Task 17-3)
        }
    }
}