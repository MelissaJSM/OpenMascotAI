// ──────────────────────────────────────────────────────────────────────────────
// Layout/TextMeasureCache.cs
// 텍스트 실측 결과 1건을 (텍스트·폭·글자 크기·폰트) 키로 기억하는 한 칸 캐시 — 순수 로직(엔진 의존은 Vector2뿐).
// 로그창 행(GUI/Log/ChatRowBuilder의 ChatRow)이 레이아웃 패스마다 TMP GetPreferredValues를 다시 부르지 않게 쓴다(P27:
// 재배치 1회 = 엔트리 수 × TMP 실측이라 행 생성 전체가 O(N²)). EditMode 테스트 대상.
// EN: One-slot cache of a text measurement keyed by (text, width, font size, font asset) so the log rows stop re-measuring
//     TMP text on every layout pass. Any key change (resize, font size) misses and re-measures.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using UnityEngine;

namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 마지막 실측 1건을 기억한다. 키가 하나라도 다르면 미스 — 폭을 키에 넣어 창 크기 변경, 글자 크기·폰트를 넣어 표시 설정 변경이 깨지지 않는다.
    /// 텍스트는 참조가 같거나 내용이 같으면(Ordinal) 같은 키, 폰트는 참조로 비교한다. 폭 +∞(줄바꿈 없는 실측)도 유효한 키다.
    /// </summary>
    public sealed class TextMeasureCache
    {
        string _text;
        float _width;
        float _fontSize;
        object _font;
        Vector2 _size;
        bool _has;

        /// <summary>키가 모두 같으면 기억한 크기를 돌려준다(true). 비었거나 키가 다르면 false.</summary>
        public bool TryGet(string text, float width, float fontSize, object font, out Vector2 size)
        {
            if (_has && text != null && width.Equals(_width) && fontSize.Equals(_fontSize) && ReferenceEquals(font, _font)
                && (ReferenceEquals(text, _text) || string.Equals(text, _text, StringComparison.Ordinal)))
            {
                size = _size;
                return true;
            }
            size = default;
            return false;
        }

        /// <summary>실측 결과를 기억한다(이전 항목을 대체하는 한 칸 캐시).</summary>
        public void Store(string text, float width, float fontSize, object font, Vector2 size)
        {
            _text = text; _width = width; _fontSize = fontSize; _font = font; _size = size;
            _has = text != null;
        }

        /// <summary>기억을 지운다 — 다음 TryGet은 미스.</summary>
        public void Clear()
        {
            _has = false; _text = null; _font = null;
        }
    }
}
