using System;
using System.Collections.Generic;

namespace OpenMascotAI.Layout
{
    public enum TrayItemKind { Action, Toggle, Separator }

    public sealed class TrayMenuItem
    {
        public TrayItemKind Kind;
        public int CommandId;         // Win32 메뉴 커맨드 ID (>0, 고유)
        public string Label;
        public Func<bool> IsChecked;  // Toggle 전용
        public Action Execute;        // Action/Toggle
    }

    /// <summary>트레이 메뉴 실행/상태 델리게이트 묶음 — 설치기가 기존 기능 경로로 채운다.</summary>
    public sealed class TrayMenuActions
    {
        public Action OpenSettings, OpenLogs;
        public Action ToggleMic, ToggleRealTalk, ToggleThink, ToggleDockLeft;
        public Action OpenLock, OpenGuide, OpenAbout, OpenPassword, ResetSettings, Restart, Quit;
        public Func<bool> MicOn, RealTalkOn, ThinkOn, DockLeft;
    }

    /// <summary>메뉴 항목 테이블 — Win32 비의존(EditMode 테스트 대상). 순서는 스펙 3-3.</summary>
    public static class TrayMenuModel
    {
        public static List<TrayMenuItem> Build(TrayMenuActions a)
        {
            int id = 0;
            TrayMenuItem Act(string label, Action run) =>
                new() { Kind = TrayItemKind.Action, CommandId = ++id, Label = label, Execute = run };
            TrayMenuItem Tog(string label, Action run, Func<bool> chk) =>
                new() { Kind = TrayItemKind.Toggle, CommandId = ++id, Label = label, Execute = run, IsChecked = chk };
            TrayMenuItem Sep() => new() { Kind = TrayItemKind.Separator };

            var items = new List<TrayMenuItem>
            {
                Act("설정", a.OpenSettings),
                Act("로그", a.OpenLogs),
                Sep(),
                Tog("마이크", a.ToggleMic, a.MicOn),
                Tog("리얼톡", a.ToggleRealTalk, a.RealTalkOn),
                Tog("생각 모드", a.ToggleThink, a.ThinkOn),
                Tog("상태등 왼쪽에 표시", a.ToggleDockLeft, a.DockLeft),
                Sep(),
                // 최종 리뷰: NavFooter(잠금 버튼)가 트레이 폴백 전용이 되면서 잠금
                // 메뉴(LockDimmer: 잠금 실행/부팅 잠금)의 정식 진입점은 트레이 —
                // 보안 액션이라 그룹 첫 항목에 배치.
                Act("잠금", a.OpenLock),
                Act("가이드", a.OpenGuide),
                Act("About me", a.OpenAbout),
                Act("비밀번호 관리", a.OpenPassword),
                // 4차 F3: 전원 메뉴 진입점(NavFooter)이 트레이 폴백 전용이 되면서
                // 트레이가 초기화의 상시 경로 — 델리게이트는 기존 확인 팝업 표시.
                Act("설정 초기화", a.ResetSettings),
                Sep(),
                Act("재시작", a.Restart),
                Act("종료", a.Quit),
            };

            // 불변식 검증 — 트레이가 유일 진입점이 되므로(P6에서 씬 아이콘 퇴역)
            // 배선이 빠진 죽은 항목은 설치 시점에 즉사시켜야 발견된다.
            foreach (var it in items)
            {
                if (it.Kind == TrayItemKind.Separator) continue;
                if (it.Execute == null)
                    throw new InvalidOperationException(
                        $"[TrayMenu] '{it.Label}' 항목의 Execute가 null — 실행 경로 배선 누락");
                if (it.Kind == TrayItemKind.Toggle && it.IsChecked == null)
                    throw new InvalidOperationException(
                        $"[TrayMenu] '{it.Label}' 토글의 IsChecked가 null — 상태 소스 배선 누락");
                if (it.Kind == TrayItemKind.Action && it.IsChecked != null)
                    throw new InvalidOperationException(
                        $"[TrayMenu] '{it.Label}' 액션에 IsChecked가 설정됨 — Toggle 종류여야 함");
            }
            return items;
        }
    }
}
