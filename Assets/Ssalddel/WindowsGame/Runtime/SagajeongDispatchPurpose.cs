using System;
using UnityEngine;

namespace Ssalddel.WindowsGame
{
    // 목적 고르기(2026-12-01 17:48 사용자: 「유니티 상에 너무 많은 기능이 들어가면 복잡할 수도 있으니까 목적에 맞게 분류 …
    //  디오라마 화면으로 넘어가기 전에 내가 선택을 하면 거기에 필요한 화면만 볼 수 있도록」).
    //  - 입장 고르기(SagajeongDispatchStance.cs)의 앞 단계: 먼저 목적 다섯 가지 중 하나 → 그 목적의 입장 카드만 → 불러오기 → 디오라마.
    //  - 입장 카드는 「어떤 자료를 켤까」, 목적은 「어떤 화면(판)을 띄울까」. 게임 판(위험 신호 줄 · 결정 순회 · 다음 할 일 · 매장 표식 · 신호 물결)은
    //    「경영 게임」과 「직접 고르기」에서만, 길 선분 ↔ 주행영상(SagajeongDispatchVideoLinks.cs)은 「배달 · 길」과 「직접 고르기」에서만 띄운다.
    //  - 규칙 · 돈 · 주문 · 시간은 목적과 같이 바뀌지 않는다(판을 숨길 뿐 멈추지 않는다).
    //  - 입장을 아직 고르지 않았으면(검증 촬영 등) 예전처럼 게임 판을 모두 띄운다.
    public sealed partial class SagajeongDispatchView
    {
        private sealed class Purpose
        {
            public string Key, Name, What, Shows, Hides;
            public string[] Stances;
            public Color Tint;
        }

        private static Purpose[] purposes;
        private static Purpose[] Purposes => purposes ??= new[]
        {
            new Purpose
            {
                Key = "road", Name = "배달 · 길", What = "내가 달린 길과 영상, 막히는 시각, 날씨", Tint = Ink(0x7CDB72),
                Stances = new[] { "rider", "branch" },
                Shows = "길 선분 ↔ 주행영상 · 길 속도 · 날씨 · 지사장 판",
                Hides = "게임 판(위험 신호 · 결정 순회 · 매장 표식)",
            },
            new Purpose
            {
                Key = "local", Name = "동네 · 장사 자료", What = "사람 · 가게 · 시장 · 물건 흐름을 입장별로", Tint = Ink(0x6FA8FF),
                Stances = new[] { "store", "resident", "cargo", "wholesale", "farm" },
                Shows = "입장별 공공자료 · 유동인구 · 장터",
                Hides = "게임 판 · 주행영상",
            },
            new Purpose
            {
                Key = "game", Name = "경영 게임", What = "홍달을 키우는 시뮬레이션", Tint = Ink(0xC6ACFF),
                Stances = new[] { "owner", "commander" },
                Shows = "매장 · 기사 · 위험 신호 · 결정 순회 · 다음 할 일",
                Hides = "주행영상",
            },
            new Purpose
            {
                Key = "corp", Name = "기업", What = "상장사의 돈 · 사람 · 자리", Tint = Ink(0xFFD395),
                Stances = new[] { "corp" },
                Shows = "기업 판",
                Hides = "게임 판 · 주행영상",
            },
            new Purpose
            {
                Key = "custom", Name = "직접 고르기", What = "필요한 것만 하나씩", Tint = Ink(0x9AA7B2),
                Stances = new[] { "custom" },
                Shows = "모든 판 · 자료 창에서 하나씩",
                Hides = "없음",
            },
        };

        private string purposePick;      // 고르기 화면의 지금 단계: null = 목적 고르기, 그 밖 = 그 목적의 입장 카드

        private static string PurposeOf(string stance) =>
            string.IsNullOrEmpty(stance) ? null : Array.Find(Purposes, p => Array.IndexOf(p.Stances, stance) >= 0)?.Key;

        // 게임 판: 입장을 아직 고르지 않았으면(촬영 · 예전 저장) 예전처럼 띄운다.
        private bool GameScreensOn => string.IsNullOrEmpty(stanceKey) || PurposeOf(stanceKey) is "game" or "custom" or null;

        // 길 선분 ↔ 주행영상: 「배달 · 길」 · 「직접 고르기」에서만.
        private bool RoadScreensOn => PurposeOf(stanceKey) is "road" or "custom";

        private void DrawPurposePicker()
        {
            Text(new Rect(0, 30, Width, 18), "홍달 경영 시뮬레이션 · 목적 고르기", 12, Mint, true, TextAnchor.MiddleCenter);
            Text(new Rect(0, 52, Width, 34), "무엇을 하려고 하나요?", 24, Paper, true, TextAnchor.MiddleCenter);
            Text(new Rect(0, 88, Width, 18), "목적마다 필요한 화면만 띄웁니다. 다음 단계에서 누구의 눈으로 볼지(입장)를 고릅니다.", 12, Soft, align: TextAnchor.MiddleCenter);
            if (!string.IsNullOrEmpty(stanceKey))
            {
                var close = new Rect(Width - 64, 24, 40, 28);
                Text(close, "×", 22, Soft, align: TextAnchor.MiddleCenter);
                if (Hit(close)) stancePickerOpen = false;
            }
            var list = Purposes;
            const float left = 48f, top = 140f, gap = 14f, cardHeight = 316f;
            var width = (Width - left * 2 - gap * (list.Length - 1)) / list.Length;
            var lastPurpose = PurposeOf(stanceKey);
            for (var i = 0; i < list.Length; i++)
            {
                var purpose = list[i];
                var card = new Rect(left + i * (width + gap), top, width, cardHeight);
                var last = purpose.Key == lastPurpose;
                var over = card.Contains(Event.current.mousePosition);
                Paint(card, last || over ? purpose.Tint : Rim, 12);
                Paint(new Rect(card.x + 2, card.y + 2, card.width - 4, card.height - 4), Canvas, 11);
                var px = card.x + 16;
                var pw = card.width - 32;
                Paint(new Rect(px, card.y + 18, 12, 12), purpose.Tint, 6);
                Text(new Rect(px + 18, card.y + 14, pw - 18, 18), $"목적 {i + 1}" + (last ? " · 지난번" : string.Empty), 10, last ? Gold : Soft, true);
                Text(new Rect(px, card.y + 40, pw, 30), purpose.Name, 21, Paper, true);
                Text(new Rect(px, card.y + 74, pw, 36), purpose.What, 12, Soft, false, TextAnchor.UpperLeft, true);
                Text(new Rect(px, card.y + 120, pw, 14), "보이는 화면", 10, purpose.Tint, true);
                Text(new Rect(px, card.y + 137, pw, 52), purpose.Shows, 12, Paper, false, TextAnchor.UpperLeft, true);
                Text(new Rect(px, card.y + 194, pw, 14), "숨기는 화면", 10, Soft, true);
                Text(new Rect(px, card.y + 211, pw, 30), purpose.Hides, 11, Soft, false, TextAnchor.UpperLeft, true);
                var names = string.Join(" · ", Array.ConvertAll(purpose.Stances, key => Array.Find(Stances, s => s.Key == key)?.Name ?? key));
                Text(new Rect(px, card.yMax - 58, pw, 14), "입장", 10, purpose.Tint, true);
                Text(new Rect(px, card.yMax - 42, pw, 36), names, 11, Paper, false, TextAnchor.UpperLeft, true);
                if (Event.current.type == EventType.MouseUp && over && Event.current.button == 0)
                {
                    Event.current.Use();
                    if (purpose.Stances.Length == 1)
                    {
                        var only = Array.Find(Stances, s => s.Key == purpose.Stances[0]);
                        if (only != null) { purposePick = null; BeginStanceLoading(only, true); }
                    }
                    else purposePick = purpose.Key;
                }
            }
            Text(new Rect(0, top + cardHeight + 18, Width, 18),
                "화면을 숨겨도 규칙 · 돈 · 주문 · 시간은 그대로 흐릅니다. ESC → 화면 · 지도 「입장 자료」나 자료 창 「입장」 단추로 다시 고릅니다.", 10, Soft, align: TextAnchor.MiddleCenter);
            if (Event.current.isMouse || Event.current.type == EventType.ScrollWheel) Event.current.Use();
        }
    }
}
