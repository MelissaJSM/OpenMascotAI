using System;
using System.Collections.Generic;
using OpenMascotAI.Layout;
using TMPro;
using UnityEngine;

namespace OpenMascotAI.GUI
{
    /// <summary>
    /// 생년월일 입력 — 년·월·일 드롭다운 세 개를 한 값으로 묶는다 (6차 F19).
    ///
    /// 옛 달력 위젯을 대체한다. 달력은 가까운 날짜를 고르는 도구라, 수십 년 전을 고르려면
    /// '이전 달'을 수백 번 눌러야 했다. 세 번의 선택으로 어느 해든 닿는다.
    ///
    /// 값은 "yyyy-MM-dd" 문자열로 주고받는다 — 저장(settings.json profile.birthDate)과 서버 계약이 그 형식이라
    /// 바깥에서 보이는 모양은 예전과 같다. 계산은 전부 BirthDateModel(순수)이 한다.
    /// </summary>
    public sealed class BirthDateField : MonoBehaviour
    {
        TMP_Dropdown _year, _month, _day;
        int[] _years;
        bool _suppress;   // 옵션을 다시 채우는 동안의 콜백을 무시

        /// <summary>현재 값 ("yyyy-MM-dd"). 설정하면 세 드롭다운이 맞춰진다.</summary>
        public string Value
        {
            get => BirthDateModel.Format(Current());
            set => Apply(BirthDateModel.Parse(value));
        }

        /// <summary>
        /// 사용자가 년·월·일을 고쳤을 때만 발화한다 (설정 재구축 Stage 3 — 바인딩 훅).
        /// Value 대입(복원 경로)은 _suppress 구간이라 발화하지 않는다 — 로드가 저장을
        /// 되받아 쓰는 되먹임을 막는 규칙(다른 위젯 어댑터의 SetSilently와 같은 계약).
        /// </summary>
        public event Action<string> Changed;

        /// <summary>드롭다운 3개를 붙이고 옵션을 채운다. currentYear는 고를 수 있는 가장 최근 해.</summary>
        public void Bind(TMP_Dropdown year, TMP_Dropdown month, TMP_Dropdown day, int currentYear)
        {
            _year = year; _month = month; _day = day;
            if (_year == null || _month == null || _day == null)
            {
                Debug.LogError("[BirthDate] 드롭다운 결손 — 생년월일 입력 비활성");
                enabled = false;
                return;
            }

            _years = BirthDateModel.YearOptions(currentYear);
            SetOptions(_year, Map(_years, BirthDateModel.YearLabel));
            SetOptions(_month, Range(1, 12, BirthDateModel.MonthLabel));
            RebuildDays(31);

            _year.onValueChanged.AddListener(_ => OnChanged());
            _month.onValueChanged.AddListener(_ => OnChanged());
            _day.onValueChanged.AddListener(_ => OnChanged());

            Apply(BirthDateModel.Parse(BirthDateModel.DefaultText));
        }

        /// <summary>년·월이 바뀌면 그 달에 없는 날을 지운다 — 2월 31일 같은 값이 남지 않게.</summary>
        void OnChanged()
        {
            if (_suppress) return;
            Apply(Current());
            Changed?.Invoke(Value);
        }

        BirthDate Current()
        {
            if (_year == null || _month == null || _day == null)
                return BirthDateModel.Parse(BirthDateModel.DefaultText);
            int y = _years != null && _year.value < _years.Length ? _years[_year.value] : 2000;
            return BirthDateModel.Clamp(y, _month.value + 1, _day.value + 1);
        }

        void Apply(BirthDate date)
        {
            if (_year == null) return;
            var d = BirthDateModel.Clamp(date.Year, date.Month, date.Day);
            _suppress = true;
            try
            {
                _year.SetValueWithoutNotify(BirthDateModel.YearIndex(_years, d.Year));
                _month.SetValueWithoutNotify(d.Month - 1);
                RebuildDays(BirthDateModel.DaysInMonth(d.Year, d.Month));
                _day.SetValueWithoutNotify(d.Day - 1);
                // 옵션을 갈아 끼우면 닫힌 상태의 표시 글자가 갱신되지 않는다.
                _year.RefreshShownValue();
                _month.RefreshShownValue();
                _day.RefreshShownValue();
            }
            finally { _suppress = false; }
        }

        /// <summary>일 목록을 그 달의 길이에 맞춘다. 개수가 같으면 건드리지 않는다.</summary>
        void RebuildDays(int count)
        {
            if (_day.options.Count == count) return;
            SetOptions(_day, Range(1, count, BirthDateModel.DayLabel));
        }

        static void SetOptions(TMP_Dropdown dd, List<string> labels)
        {
            dd.ClearOptions();
            dd.AddOptions(labels);
        }

        static List<string> Map(int[] values, Func<int, string> label)
        {
            var list = new List<string>(values.Length);
            foreach (var v in values) list.Add(label(v));
            return list;
        }

        static List<string> Range(int from, int to, Func<int, string> label)
        {
            var list = new List<string>(Mathf.Max(0, to - from + 1));
            for (int v = from; v <= to; v++) list.Add(label(v));
            return list;
        }
    }
}
