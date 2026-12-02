using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Ssalddel.WindowsGame
{
    // 기업 판 · 찾기 · 만드는 것 · 재료로 건너가기 · 지나온 길 (2026-11-30 10:46 · 10:50 사용자:
    //  「가나다 순으로 … 검색을 해서 … 각각의 기업들을 분석한 거를 볼 수 있게 … 원재료랑 관련한 기업들에 대해서 생각이 나면 … 확인할 수 있도록」 · 「제안해 준 대로 진행」).
    //  - △ 회사 / □ 제품 · 상품 · 서비스 / ○ 원가를 이루는 원재료 · 부품. 같은 품목도 파는 회사에서는 □, 쓰는 제품 안에서는 ○.
    //  - 제품 → 재료는 공시에 용도가 적힌 것만 실선(「이 제품에 쓴다」), 같은 부문에 함께 적힌 것은 「같은 부문」. 배합 비중 · 거래처별 금액은 미확인.
    //  - 이름만 아는 공급처는 줄로만(흐린 △, 카드 없음 · 지도에 그리지 않음). 지나온 길은 이 판 안에서만(나만).
    //  - 자료: Resources/HongdalCorp(corp-index · corp-terms · c-<종목코드>) — Codex 조사 SQLite에서 구움, 실제 회사 이름 · 내부 검토용.
    public sealed partial class SagajeongDispatchView
    {
        [Serializable] private sealed class CorpIndexRow { public string c, n, i, g, gm, w; public int m, s; }
        [Serializable] private sealed class CorpIndexPack { public CorpIndexRow[] companies; }
        [Serializable] private sealed class CorpTerm { public string k, n; public string[] b, s; }
        [Serializable] private sealed class CorpTermPack { public CorpTerm[] terms; }
        [Serializable] private sealed class CorpValue { public float v; public string u, p; }
        [Serializable] private sealed class CorpProduct { public string n; public CorpValue rev, sh; public int[] m; }
        [Serializable] private sealed class CorpMaterial { public string n, t, use, sup; public CorpValue amt, sh, pr; }
        [Serializable] private sealed class CorpSegment { public string n; public CorpProduct[] p; public CorpMaterial[] m; }
        [Serializable] private sealed class CorpLink { public string n, c, i; }
        [Serializable] private sealed class CorpDetail { public string code; public CorpSegment[] segs; public CorpLink[] sup, buy; }
        private sealed class CorpStep { public bool Mat; public string Code, Label, Term; }

        private const string CorpInitials = "ㄱㄴㄷㄹㅁㅂㅅㅇㅈㅊㅋㅌㅍㅎA#";
        private CorpIndexRow[] corpIndex;
        private Dictionary<string, CorpIndexRow> corpIndexBy;
        private Dictionary<string, int> corpAt;
        private Dictionary<string, CorpTerm> corpTerms;
        private readonly Dictionary<string, CorpDetail> corpDetails = new();
        private readonly List<CorpStep> corpTrail = new();
        private readonly List<string> corpRecent = new();
        private bool corpFindOpen, corpMatMap = true;
        private string corpQuery = string.Empty, corpQueryShown;
        private int corpSort, corpProdSeg = -1, corpProdPick = -1;
        private List<int> corpFindRows;
        private CorpStep corpMat;
        private GUIStyle corpFieldStyle;

        private static int CorpInitialOrder(string initial)
        {
            var at = CorpInitials.IndexOf(string.IsNullOrEmpty(initial) ? '#' : initial[0]);
            return at < 0 ? CorpInitials.Length : at;
        }

        // EnsureCorp가 회사 팩을 읽은 뒤 부른다: 가나다 목록 · 재료 낱말을 붙이고, 본사 자리가 없는 회사는 빈 카드로 더한다.
        private CorpCompany[] CorpAddIndex(CorpCompany[] companies)
        {
            var indexText = Resources.Load<TextAsset>("HongdalCorp/corp-index");
            var termText = Resources.Load<TextAsset>("HongdalCorp/corp-terms");
            corpIndex = indexText != null ? JsonUtility.FromJson<CorpIndexPack>(indexText.text)?.companies ?? Array.Empty<CorpIndexRow>() : Array.Empty<CorpIndexRow>();
            corpIndexBy = new Dictionary<string, CorpIndexRow>();
            foreach (var row in corpIndex) corpIndexBy[row.c] = row;
            corpTerms = new Dictionary<string, CorpTerm>();
            if (termText != null)
                foreach (var term in JsonUtility.FromJson<CorpTermPack>(termText.text)?.terms ?? Array.Empty<CorpTerm>())
                    corpTerms[term.k] = term;
            var list = companies.ToList();
            var have = new HashSet<string>(list.Select(item => item.code));
            foreach (var row in corpIndex)
            {
                if (have.Contains(row.c)) continue;
                list.Add(new CorpCompany
                {
                    code = row.c, name = row.n, market = "", industry = row.gm, group = row.g, hq = null, members = row.m, people = Array.Empty<int>(),
                    fin = false, rev = new float[3], op = new float[3], ocf = new float[3], fac = Array.Empty<CorpFac>(),
                    lines = new[] { new CorpLine { mark = "?", title = "돈 · 사람 자료가 아직 붙지 않은 회사", ask = "만드는 것 · 사는 길은 사업보고서에서 볼 수 있다." } },
                });
            }
            corpAt = new Dictionary<string, int>();
            for (var i = 0; i < list.Count; i++) corpAt[list[i].code] = i;
            return list.ToArray();
        }

        private CorpDetail CorpDetailOf(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            if (corpDetails.TryGetValue(code, out var detail)) return detail;
            var text = Resources.Load<TextAsset>("HongdalCorp/c-" + code);
            detail = text != null ? JsonUtility.FromJson<CorpDetail>(text.text) : null;
            if (text != null) Resources.UnloadAsset(text);
            if (corpDetails.Count > 64) corpDetails.Clear();
            corpDetails[code] = detail;
            return detail;
        }

        private string CorpNameOf(string code) =>
            code != null && corpIndexBy != null && corpIndexBy.TryGetValue(code, out var row) ? row.n : code ?? "";

        private void OpenCorpCompany(string code, bool push = true)
        {
            if (corpAt == null || !corpAt.TryGetValue(code, out var at)) return;
            corpPick = at;
            corpMat = null;
            corpFindOpen = false;
            corpProdSeg = corpProdPick = -1;
            portraitSheetScroll = 0f;
            if (push) corpTrail.Add(new CorpStep { Code = code, Label = corpPack.companies[at].name });
            corpRecent.Remove(code);
            corpRecent.Insert(0, code);
            if (corpRecent.Count > 6) corpRecent.RemoveAt(6);
            if (portraitSheet != 1) SetPortraitSheet(1);
            FocusCorp(corpPack.companies[at]);
        }

        private void OpenCorpMaterial(string label, string term)
        {
            corpMat = new CorpStep { Mat = true, Label = label, Term = term, Code = corpPick >= 0 ? corpPack.companies[corpPick].code : null };
            corpTrail.Add(corpMat);
            corpFindOpen = false;
            corpMatMap = true;
            portraitSheetScroll = 0f;
            if (portraitSheet != 1) SetPortraitSheet(1);
            FocusCorpNation();
        }

        private void CorpBackTo(int step)
        {
            if (step < 0) { corpTrail.Clear(); corpPick = -1; corpMat = null; FocusCorpNation(); return; }
            var target = corpTrail[step];
            corpTrail.RemoveRange(step + 1, corpTrail.Count - step - 1);
            portraitSheetScroll = 0f;
            corpFindOpen = false;
            if (target.Mat)
            {
                corpMat = target;
                if (target.Code != null && corpAt.TryGetValue(target.Code, out var owner)) corpPick = owner;
            }
            else
            {
                corpMat = null;
                if (corpAt.TryGetValue(target.Code, out var at)) { corpPick = at; FocusCorp(corpPack.companies[at]); }
            }
        }

        private void CorpOpenFind()
        {
            corpFindOpen = true;
            portraitSheetScroll = 0f;
            SetPortraitSheet(2);
        }

        // 위 띠 아래 칩 줄: 지나온 길(누르면 그 칸으로)
        private void DrawCorpTrail(Rect strip)
        {
            Paint(strip, Fade(Tile, 0.7f), 15f);
            var x = strip.x + 8f;
            var home = new Rect(x, strip.y + 4f, 40f, 22f);
            Paint(home, Panel, 8f);
            Text(home, "찾기", 10, Soft, false, TextAnchor.MiddleCenter);
            if (PortraitTapped(home)) { CorpOpenFind(); return; }
            x += 46f;
            var first = 0;
            float Width(CorpStep step) => Mathf.Min(120f, PortraitTextWidth(step.Label, 10) + 26f);
            var total = corpTrail.Sum(step => Width(step) + 14f);
            while (first < corpTrail.Count - 1 && total > strip.xMax - x - 8f) { total -= Width(corpTrail[first]) + 14f; first++; }
            if (first > 0) { Text(new Rect(x, strip.y, 14f, strip.height), "…", 10, Soft); x += 14f; }
            for (var k = first; k < corpTrail.Count; k++)
            {
                var step = corpTrail[k];
                var last = k == corpTrail.Count - 1;
                var wide = Width(step);
                var rect = new Rect(x, strip.y + 4f, wide, 22f);
                if (last) Paint(new Rect(rect.x - 1f, rect.y - 1f, rect.width + 2f, rect.height + 2f), Gold, 8f);
                Paint(rect, last ? Ink(0x2A2412) : Panel, 7f);
                Text(new Rect(rect.x + 5f, rect.y, 14f, rect.height), step.Mat ? "●" : "▲", 9, step.Mat ? Sky : Gold);
                Text(new Rect(rect.x + 18f, rect.y, rect.width - 20f, rect.height), step.Label, 10, last ? Gold : Paper, last);
                if (!last && PortraitTapped(rect)) { CorpBackTo(k); return; }
                x += wide + 4f;
                if (!last) { Text(new Rect(x, strip.y, 10f, strip.height), "›", 10, Soft); x += 10f; }
            }
        }

        // ---------- 찾기: 검색 · 가나다 · 사람 많은 차례 · 최근 본 것
        private void DrawCorpFind(Rect sheet)
        {
            Text(new Rect(16f, sheet.y + 15f, sheet.width - 110f, 18f), $"기업 찾기 · 상장사 {corpIndex.Length:#,0}곳", 14, Paper, true);
            var close = new Rect(sheet.xMax - 74f, sheet.y + 11f, 60f, 26f);
            Paint(close, Tile, 9f);
            Text(close, "닫기", 11, Paper, true, TextAnchor.MiddleCenter);
            if (PortraitTapped(close)) { corpFindOpen = false; SetPortraitSheet(1); return; }
            var field = new Rect(14f, sheet.y + 44f, sheet.width - 28f, 34f);
            Paint(field, Tile, 10f);
            corpFieldStyle ??= new GUIStyle(GUI.skin.textField) { font = font, fontSize = 14, normal = { textColor = Paper }, focused = { textColor = Paper } };
            corpFieldStyle.normal.background = corpFieldStyle.focused.background = corpFieldStyle.hover.background = null;
            GUI.SetNextControlName("corp-find");
            corpQuery = GUI.TextField(new Rect(field.x + 10f, field.y + 6f, field.width - 20f, field.height - 10f), corpQuery ?? string.Empty, 30, corpFieldStyle);
            if (string.IsNullOrEmpty(corpQuery)) Text(new Rect(field.x + 12f, field.y, field.width - 20f, field.height), "회사 · 제품 · 재료 이름으로 찾기", 12, Fade(Soft, 0.7f));
            var y = field.yMax + 8f;
            var chipX = 14f;
            foreach (var (label, sort) in new[] { ("가나다", 0), ("사람 많은 차례", 1) })
            {
                var chip = new Rect(chipX, y, PortraitTextWidth(label, 11) + 18f, 24f);
                var on = corpSort == sort;
                Paint(chip, on ? Gold : Rim, 8f);
                Paint(new Rect(chip.x + 1f, chip.y + 1f, chip.width - 2f, chip.height - 2f), on ? Ink(0x2A2412) : Panel, 7f);
                Text(chip, label, 11, on ? Gold : Paper, on, TextAnchor.MiddleCenter);
                if (PortraitTapped(chip)) { corpSort = sort; corpQueryShown = null; portraitSheetScroll = 0f; }
                chipX = chip.xMax + 6f;
            }
            if (corpRecent.Count > 0)
            {
                Text(new Rect(chipX + 6f, y, 40f, 24f), "최근", 10, Soft);
                chipX += 40f;
                foreach (var code in corpRecent.ToList())
                {
                    var name = CorpNameOf(code);
                    var chip = new Rect(chipX, y, PortraitTextWidth(name, 10) + 22f, 24f);
                    if (chip.xMax > sheet.width - 14f) break;
                    Paint(chip, Panel, 8f);
                    Text(new Rect(chip.x + 5f, chip.y, 12f, chip.height), "▲", 8, Gold);
                    Text(new Rect(chip.x + 16f, chip.y, chip.width - 18f, chip.height), name, 10, Paper);
                    if (PortraitTapped(chip)) { OpenCorpCompany(code); return; }
                    chipX = chip.xMax + 5f;
                }
            }
            y += 32f;

            // 고른 차례 · 걸러진 목록(바뀔 때만 다시 셈)
            var key = corpSort + "|" + (corpQuery ?? "");
            if (corpQueryShown != key)
            {
                corpQueryShown = key;
                var query = (corpQuery ?? "").Trim();
                IEnumerable<int> rows = Enumerable.Range(0, corpIndex.Length);
                if (query.Length > 0)
                    rows = rows.Where(i => corpIndex[i].n.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 || (corpIndex[i].w ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                        .OrderBy(i => corpIndex[i].n.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ? 0 : 1);
                rows = corpSort == 1 ? rows.OrderByDescending(i => corpIndex[i].m)
                    : query.Length > 0 ? ((IOrderedEnumerable<int>)rows).ThenBy(i => CorpInitialOrder(corpIndex[i].i)).ThenBy(i => corpIndex[i].n, StringComparer.Ordinal)
                    : rows.OrderBy(i => CorpInitialOrder(corpIndex[i].i)).ThenBy(i => corpIndex[i].n, StringComparer.Ordinal);
                corpFindRows = rows.ToList();
                portraitSheetScroll = 0f;
            }
            var rowsShown = corpFindRows;
            var query2 = (corpQuery ?? "").Trim();
            var termHit = query2.Length > 0 ? corpTerms.Values.Where(term => string.Equals(term.n, query2, StringComparison.OrdinalIgnoreCase)
                                                                             || term.n.IndexOf(query2, StringComparison.OrdinalIgnoreCase) >= 0)
                                                  .OrderByDescending(term => term.b?.Length ?? 0).FirstOrDefault() : null;
            if (termHit != null)
            {
                var hit = new Rect(14f, y, sheet.width - 28f, 34f);
                Paint(hit, Ink(0x13202C), 9f);
                Text(new Rect(hit.x + 10f, hit.y, 16f, hit.height), "●", 11, Sky);
                Text(new Rect(hit.x + 26f, hit.y, hit.width - 150f, hit.height), $"재료 「{termHit.n}」로 보기", 12, Paper, true);
                Text(new Rect(hit.xMax - 130f, hit.y, 120f, hit.height), $"사는 회사 {termHit.b?.Length ?? 0}곳 ▸", 11, Sky, false, TextAnchor.MiddleRight);
                if (PortraitTapped(hit)) { corpPick = -1; OpenCorpMaterial(termHit.n, termHit.k); return; }
                y += 40f;
            }

            var list = new Rect(0f, y, sheet.width - (corpSort == 0 ? 26f : 0f), sheet.yMax - portraitBottomInset - y - 4f);
            Text(new Rect(16f, list.y - 2f, 300f, 14f), $"{rowsShown.Count:#,0}곳", 9, Soft);
            list.y += 12f;
            list.height -= 12f;
            const float RowTall = 40f, HeadTall = 22f;
            // 줄마다 위치(가나다면 자음 머리줄을 끼운다)
            var tops = new List<(float Top, int Row, string Head)>();
            var cursor = 0f;
            string lastHead = null;
            foreach (var index in rowsShown)
            {
                var head = corpSort == 0 && query2.Length == 0 ? corpIndex[index].i : null;
                if (head != null && head != lastHead) { tops.Add((cursor, -1, head)); cursor += HeadTall; lastHead = head; }
                tops.Add((cursor, index, null));
                cursor += RowTall;
            }
            portraitSheetMax = Mathf.Max(0f, cursor - list.height + 8f);
            portraitSheetScroll = Mathf.Clamp(portraitSheetScroll, 0f, portraitSheetMax);
            var scroll = portraitSheetScroll;
            string openCode = null;
            GUI.BeginClip(list);
            foreach (var (top, row, head) in tops)
            {
                var at = top - scroll;
                if (at + RowTall < 0f || at > list.height) continue;
                if (row < 0)
                {
                    Text(new Rect(16f, at, 200f, HeadTall), head == "A" ? "A-Z" : head, 12, Gold, true);
                    continue;
                }
                var item = corpIndex[row];
                var rect = new Rect(14f, at + 2f, list.width - 28f, RowTall - 5f);
                Paint(rect, Fade(Tile, 0.55f), 8f);
                Text(new Rect(rect.x + 8f, rect.y, 14f, rect.height), "▲", 10, item.m > 0 ? Paper : Soft);
                Text(new Rect(rect.x + 24f, rect.y + 2f, rect.width - 120f, 17f), item.n, 13, Paper, true);
                Text(new Rect(rect.x + 24f, rect.y + 18f, rect.width - 120f, 14f), string.IsNullOrEmpty(item.gm) ? $"부문 {item.s}" : item.gm, 9, Soft);
                if (item.m > 0) Text(new Rect(rect.xMax - 100f, rect.y, 92f, rect.height), item.m.ToString("#,0", BranchInv) + "명", 11, Soft, false, TextAnchor.MiddleRight);
                var absolute = new Rect(rect.x + list.x, rect.y + list.y, rect.width, rect.height);
                if (portraitTap.HasValue && list.Contains(portraitTap.Value) && absolute.Contains(portraitTap.Value)) openCode = item.c;
            }
            GUI.EndClip();
            if (openCode != null) { portraitTap = null; OpenCorpCompany(openCode); return; }
            if (corpSort == 0 && query2.Length == 0)      // 자음 띠: 누르면 그 머리줄로
            {
                var rail = new Rect(sheet.width - 24f, list.y, 20f, list.height);
                var step = rail.height / CorpInitials.Length;
                for (var k = 0; k < CorpInitials.Length; k++)
                {
                    var letter = CorpInitials[k].ToString();
                    var cell = new Rect(rail.x, rail.y + k * step, rail.width, step);
                    var shown = tops.LastOrDefault(t => t.Head != null && t.Top <= scroll + 1f).Head;
                    if (letter == shown) Paint(new Rect(cell.x + 2f, cell.center.y - 8f, 16f, 16f), Gold, 5f);
                    Text(cell, letter, 9, letter == shown ? Canvas : Soft, letter == shown, TextAnchor.MiddleCenter);
                    if (PortraitTapped(new Rect(cell.x - 8f, cell.y, cell.width + 8f, cell.height)))
                    {
                        var target = tops.FirstOrDefault(t => t.Head == letter);
                        if (target.Head != null) portraitSheetScroll = Mathf.Min(portraitSheetMax, target.Top);
                    }
                }
            }
        }

        // ---------- 회사 카드의 「사는 길」 칸
        private void DrawCorpBuyTab(CorpCompany pick, float top, float floor, float wide)
        {
            var detail = CorpDetailOf(pick.code);
            var rows = new List<(string Section, CorpLink Link, bool Sell)>();
            foreach (var link in detail?.sup ?? Array.Empty<CorpLink>()) rows.Add(("누구에게서 사나 — 공시의 매입처", link, false));
            foreach (var link in detail?.buy ?? Array.Empty<CorpLink>()) rows.Add(("누가 사 가나 — 다른 회사의 공시에서", link, true));
            if (rows.Count == 0)
            {
                Text(new Rect(16f, top + 6f, wide, 40f), "공시에 매입처 · 매출처가 적혀 있지 않습니다(미확인).", 11, Soft, false, TextAnchor.UpperLeft, true);
                return;
            }
            var view = new Rect(0f, top, PortraitWidth, floor - top);
            const float RowTall = 36f, HeadTall = 22f;
            var height = rows.Count * RowTall + rows.Select(r => r.Section).Distinct().Count() * HeadTall + 30f;
            portraitSheetMax = Mathf.Max(0f, height - view.height);
            portraitSheetScroll = Mathf.Clamp(portraitSheetScroll, 0f, portraitSheetMax);
            var y = top - portraitSheetScroll;
            string section = null;
            CorpLink open = null;
            GUI.BeginClip(view);
            foreach (var (head, link, sell) in rows)
            {
                if (head != section)
                {
                    section = head;
                    Text(new Rect(16f, y - top, wide, HeadTall), head, 11, sell ? Gold : Mint, true);
                    y += HeadTall;
                }
                var rect = new Rect(14f, y - top, wide, RowTall - 4f);
                var listed = !string.IsNullOrEmpty(link.c);
                Paint(rect, listed ? Fade(Tile, 0.6f) : Fade(Tile, 0.28f), 8f);
                Text(new Rect(rect.x + 8f, rect.y, 14f, rect.height), "▲", 10, listed ? Paper : Ink(0x6E7F8A));
                Text(new Rect(rect.x + 24f, rect.y, wide * 0.55f, rect.height), (sell ? CorpNameOf(link.c) : link.n) + (listed ? "  ▸" : ""), 12, listed ? Paper : Soft, listed);
                Text(new Rect(rect.x + wide * 0.55f, rect.y, wide * 0.45f - 10f, rect.height), "■ " + link.i, 11, Mint, false, TextAnchor.MiddleRight);
                if (!listed) Text(new Rect(rect.x + 24f, rect.y + 20f, 200f, 12f), "공시 이름만", 8, Fade(Soft, 0.7f));
                var absolute = new Rect(rect.x, rect.y + top, rect.width, rect.height);
                if (listed && absolute.yMax > top && absolute.y < floor && portraitTap.HasValue && absolute.Contains(portraitTap.Value)) open = link;
                y += RowTall;
            }
            Text(new Rect(16f, y - top + 2f, wide, 14f), "거래처별 금액 · 수량은 공시에 없으면 미확인", 9, Fade(Soft, 0.8f));
            GUI.EndClip();
            if (open != null) { portraitTap = null; OpenCorpCompany(open.c); }
        }

        // ---------- 회사 카드의 「만드는 것」 칸: 부문 → □ 제품 → ○ 재료
        private void DrawCorpMakeTab(CorpCompany pick, float top, float floor, float wide)
        {
            var detail = CorpDetailOf(pick.code);
            var segs = detail?.segs ?? Array.Empty<CorpSegment>();
            if (segs.Length == 0)
            {
                Text(new Rect(16f, top + 6f, wide, 40f), "사업보고서에서 제품 · 원재료를 읽지 못했습니다(보고서 없음 · 금융업 · 리츠 가운데 하나).", 11, Soft, false, TextAnchor.UpperLeft, true);
                return;
            }
            if (corpProdSeg < 0)      // 처음: 용도가 확인된 재료가 있는 제품을 먼저 고른다
            {
                corpProdSeg = 0; corpProdPick = 0;
                for (var s = 0; s < segs.Length && corpProdSeg == 0 && corpProdPick == 0; s++)
                    for (var p = 0; p < (segs[s].p?.Length ?? 0); p++)
                        if ((segs[s].p[p].m?.Length ?? 0) > 0) { corpProdSeg = s; corpProdPick = p; break; }
            }
            var view = new Rect(0f, top, PortraitWidth, floor - top);
            var y = -portraitSheetScroll;
            var taps = new List<(Rect Rect, Action Act)>();
            GUI.BeginClip(view);
            Text(new Rect(16f, y, wide, 16f), "▲ " + pick.name + " — 만드는 주체", 11, Gold, true);
            y += 20f;
            for (var s = 0; s < segs.Length; s++)
            {
                var seg = segs[s];
                Text(new Rect(16f, y, wide, 16f), "부문 · " + seg.n, 10, Soft, true);
                y += 18f;
                var products = seg.p ?? Array.Empty<CorpProduct>();
                if (products.Length == 0) { Text(new Rect(24f, y, wide, 14f), "제품 · 상품 기재 없음", 10, Fade(Soft, 0.7f)); y += 18f; }
                for (var p = 0; p < products.Length; p++)
                {
                    var product = products[p];
                    var on = s == corpProdSeg && p == corpProdPick;
                    var rect = new Rect(14f, y, wide, 30f);
                    Paint(rect, on ? Ink(0x1E2C22) : Fade(Tile, 0.5f), 8f);
                    if (on) Paint(new Rect(rect.x, rect.y, 3f, rect.height), Mint, 1f);
                    Text(new Rect(rect.x + 8f, rect.y, 14f, rect.height), "■", 10, Mint);
                    Text(new Rect(rect.x + 24f, rect.y, wide * 0.6f, rect.height), product.n, 12, Paper, on);
                    var used = product.m?.Length ?? 0;
                    Text(new Rect(rect.x + wide * 0.45f, rect.y, wide * 0.55f - 10f, rect.height),
                        (product.rev != null && product.rev.u != null ? CorpValueText(product.rev) : "매출 미확인") + (used > 0 ? $" · ● {used}" : ""), 10, on ? Mint : Soft, false, TextAnchor.MiddleRight);
                    var (ss, pp) = (s, p);
                    taps.Add((new Rect(rect.x, rect.y + top, rect.width, rect.height), () => { corpProdSeg = ss; corpProdPick = pp; }));
                    y += 34f;
                    if (!on) continue;
                    var mats = seg.m ?? Array.Empty<CorpMaterial>();
                    var usedSet = new HashSet<int>(product.m ?? Array.Empty<int>());
                    if (usedSet.Count > 0)
                    {
                        Text(new Rect(26f, y, wide, 14f), "이 제품에 쓴다고 공시된 ○ — 누르면 이어진 회사", 10, Sky, true);
                        y += 17f;
                        y = DrawCorpMaterialChips(mats, usedSet, true, y, wide, top, taps);
                    }
                    var rest = Enumerable.Range(0, mats.Length).Where(k => !usedSet.Contains(k)).ToList();
                    if (rest.Count > 0)
                    {
                        Text(new Rect(26f, y, wide, 14f), usedSet.Count > 0 ? "같은 부문에 함께 적힌 ○ (이 제품에 쓰는지는 미확인)" : "같은 부문의 ○ (어느 제품에 쓰는지 미확인)", 10, Soft);
                        y += 17f;
                        y = DrawCorpMaterialChips(mats, new HashSet<int>(rest), false, y, wide, top, taps);
                    }
                    y += 4f;
                }
                y += 6f;
            }
            Text(new Rect(16f, y, wide, 14f), "금액 · 비중은 그 품목 전체 매입액 기준 · 배합 비중은 미확인", 9, Fade(Soft, 0.8f));
            y += 20f;
            GUI.EndClip();
            portraitSheetMax = Mathf.Max(0f, y + portraitSheetScroll - view.height);
            foreach (var (rect, act) in taps)
                if (rect.yMax > top && rect.y < floor && PortraitTapped(rect)) { act(); break; }
        }

        private float DrawCorpMaterialChips(CorpMaterial[] mats, HashSet<int> keep, bool solid, float y, float wide, float top, List<(Rect, Action)> taps)
        {
            var x = 26f;
            foreach (var k in keep.OrderBy(k => -(mats[k].sh?.v ?? 0f)))
            {
                var mat = mats[k];
                var label = mat.n + (mat.sh != null ? $" {mat.sh.v:0.#}%" : "");
                var chip = new Rect(x, y, Mathf.Min(wide - 20f, PortraitTextWidth(label, 11) + 26f), 24f);
                if (chip.xMax > 14f + wide) { x = 26f; y += 28f; chip.x = x; }
                Paint(chip, solid ? Sky : Rim, 8f);
                Paint(new Rect(chip.x + 1f, chip.y + 1f, chip.width - 2f, chip.height - 2f), Ink(0x13202C), 7f);
                Text(new Rect(chip.x + 6f, chip.y, 12f, chip.height), "●", 9, solid ? Sky : Fade(Sky, 0.6f));
                Text(new Rect(chip.x + 18f, chip.y, chip.width - 20f, chip.height), label, 11, Paper);
                var (name, term) = (mat.n, mat.t);
                taps.Add((new Rect(chip.x, chip.y + top, chip.width, chip.height), () => OpenCorpMaterial(name, term)));
                x = chip.xMax + 5f;
            }
            return y + 30f;
        }

        private static string CorpValueText(CorpValue value)
        {
            var unit = value.u ?? "";
            var v = value.v;
            if (unit == "백만원" && Mathf.Abs(v) >= 100f) { v /= 100f; unit = "억원"; }
            if (unit == "천원" && Mathf.Abs(v) >= 100000f) { v /= 100000f; unit = "억원"; }
            if (unit == "억원" && Mathf.Abs(v) >= 10000f) return (v / 10000f).ToString("0.0", BranchInv) + "조";
            return v.ToString(Mathf.Abs(v) >= 100f ? "#,0" : "0.#", BranchInv) + (unit == "억원" ? "억" : unit);
        }

        // ---------- ○ 재료를 누르면: 이어진 회사들
        private void DrawCorpMaterial(Rect sheet)
        {
            var owner = corpMat.Code;
            var term = corpMat.Term != null && corpTerms.TryGetValue(corpMat.Term, out var found) ? found : null;
            Text(new Rect(16f, sheet.y + 13f, sheet.width - 120f, 20f), "● " + corpMat.Label, 15, Sky, true);
            Text(new Rect(16f, sheet.y + 34f, sheet.width - 32f, 14f), term != null ? $"재료 낱말 「{term.n}」 · 공시에서 이 이름으로 적힌 것" : "이 회사 공시에만 나오는 이름", 10, Soft);
            var map = new Rect(sheet.xMax - 104f, sheet.y + 11f, 90f, 24f);
            Paint(map, corpMatMap ? Sky : Tile, 9f);
            Text(map, corpMatMap ? "지도에 켜짐" : "지도에서 보기", 10, corpMatMap ? Canvas : Paper, true, TextAnchor.MiddleCenter);
            if (PortraitTapped(map)) corpMatMap = !corpMatMap;
            var top = sheet.y + 56f;
            var floor = sheet.yMax - portraitBottomInset - 8f;
            var wide = sheet.width - 28f;
            var rows = new List<(string Head, Color Tint, string Code, string Name, string Note)>();
            var detail = CorpDetailOf(owner);
            if (owner != null)
                foreach (var link in detail?.sup ?? Array.Empty<CorpLink>())
                    if (CorpSameItem(link.i, corpMat.Label)) rows.Add(($"{CorpNameOf(owner)}에 파는 곳", Mint, link.c, link.n, string.IsNullOrEmpty(link.c) ? "공시 이름만" : "상장"));
            if (owner != null && !rows.Any())
            {
                var mat = detail?.segs?.SelectMany(seg => seg.m ?? Array.Empty<CorpMaterial>()).FirstOrDefault(m => m.n == corpMat.Label);
                rows.Add(($"{CorpNameOf(owner)}에 파는 곳", Mint, null, string.IsNullOrEmpty(mat?.sup) ? "공시에 공급처 없음" : mat.sup, "미확인"));
            }
            foreach (var code in term?.s ?? Array.Empty<string>())
                if (code != owner && rows.All(r => r.Code != code)) rows.Add(($"「{corpMat.Label}」을 파는 상장사", Mint, code, CorpNameOf(code), "상장"));
            var buyers = (term?.b ?? (owner != null ? new[] { owner } : Array.Empty<string>()))
                .OrderByDescending(code => corpAt.TryGetValue(code, out var at) ? corpPack.companies[at].members : 0).ToList();
            foreach (var code in buyers.Take(30)) rows.Add(($"「{corpMat.Label}」을 사는 회사 {buyers.Count}곳", Sky, code, CorpNameOf(code),
                corpAt.TryGetValue(code, out var at2) && corpPack.companies[at2].members > 0 ? corpPack.companies[at2].members.ToString("#,0", BranchInv) + "명" : ""));
            const float RowTall = 34f, HeadTall = 22f;
            var view = new Rect(0f, top, PortraitWidth, floor - top - 40f);
            var heads = rows.Select(r => r.Head).Distinct().Count();
            portraitSheetMax = Mathf.Max(0f, rows.Count * RowTall + heads * HeadTall + 10f - view.height);
            portraitSheetScroll = Mathf.Clamp(portraitSheetScroll, 0f, portraitSheetMax);
            var y = -portraitSheetScroll;
            string head = null;
            string open = null;
            GUI.BeginClip(view);
            foreach (var row in rows)
            {
                if (row.Head != head) { head = row.Head; Text(new Rect(16f, y, wide, HeadTall), head, 11, row.Tint, true); y += HeadTall; }
                var rect = new Rect(14f, y, wide, RowTall - 4f);
                var listed = !string.IsNullOrEmpty(row.Code);
                Paint(rect, listed ? Fade(Tile, 0.6f) : Fade(Tile, 0.28f), 8f);
                Text(new Rect(rect.x + 8f, rect.y, 14f, rect.height), "▲", 10, listed ? Paper : Ink(0x6E7F8A));
                Text(new Rect(rect.x + 24f, rect.y, wide - 130f, rect.height), row.Name + (listed ? "  ▸" : ""), 12, listed ? Paper : Soft, listed);
                Text(new Rect(rect.xMax - 110f, rect.y, 100f, rect.height), row.Note, 10, Soft, false, TextAnchor.MiddleRight);
                var absolute = new Rect(rect.x, rect.y + top, rect.width, rect.height);
                if (listed && absolute.yMax > top && absolute.y < view.yMax && portraitTap.HasValue && absolute.Contains(portraitTap.Value)) open = row.Code;
                y += RowTall;
            }
            GUI.EndClip();
            var back = new Rect(14f, floor - 34f, 44f, 30f);
            Paint(back, Tile, 8f);
            Text(back, "◂", 14, Paper, true, TextAnchor.MiddleCenter);
            if (PortraitTapped(back)) { CorpBackTo(corpTrail.Count - 2); return; }
            var mirror = new Rect(64f, floor - 34f, wide - 50f, 30f);
            Paint(mirror, Ink(0x1B2733), 8f);
            Text(new Rect(mirror.x + 10f, mirror.y, wide - 80f, mirror.height), $"「{corpMat.Label}」 값 흐름 · 관세청 수입 단가", 11, Soft);
            Text(new Rect(mirror.xMax - 60f, mirror.y, 50f, mirror.height), "대기", 11, Gold, true, TextAnchor.MiddleRight);
            if (open != null) { portraitTap = null; OpenCorpCompany(open); }
        }

        private static bool CorpSameItem(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            string Key(string s) => new string(s.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
            var x = Key(a);
            var y = Key(b);
            return x.Length > 0 && y.Length > 0 && (x == y || x.Contains(y) || y.Contains(x));
        }

        // 지도: 재료를 보는 중이면 사는 회사(남빛) · 파는 상장사(금빛)만 켠다
        private bool DrawCorpMaterialMarks()
        {
            if (corpMat == null || !corpMatMap) return false;
            var term = corpMat.Term != null && corpTerms.TryGetValue(corpMat.Term, out var found) ? found : null;
            var buyers = term?.b ?? (corpMat.Code != null ? new[] { corpMat.Code } : Array.Empty<string>());
            var sellers = new HashSet<string>(term?.s ?? Array.Empty<string>());
            var detail = CorpDetailOf(corpMat.Code);
            foreach (var link in detail?.sup ?? Array.Empty<CorpLink>())
                if (!string.IsNullOrEmpty(link.c) && CorpSameItem(link.i, corpMat.Label)) sellers.Add(link.c);
            var zoom = Mathf.Sqrt(Mathf.Clamp(guScale / Mathf.Max(1e-6f, CorpNationScale), 1f, 9f));
            foreach (var code in buyers)
            {
                if (!corpAt.TryGetValue(code, out var at)) continue;
                var company = corpPack.companies[at];
                if (company.hq == null || !corpSggAt.TryGetValue(company.hq, out var spot)) continue;
                var point = GuPoint(spot.x, spot.y);
                BranchGlow(point, Mathf.Max(3f, Mathf.Sqrt(Mathf.Max(1, company.members)) * 0.06f * zoom), Fade(Sky, 0.5f));
            }
            foreach (var code in sellers)
            {
                if (!corpAt.TryGetValue(code, out var at)) continue;
                var company = corpPack.companies[at];
                if (company.hq == null || !corpSggAt.TryGetValue(company.hq, out var spot)) continue;
                var point = GuPoint(spot.x, spot.y);
                Text(new Rect(point.x - 10f, point.y - 12f, 20f, 20f), "▲", 15, Gold, true, TextAnchor.MiddleCenter);
                Text(new Rect(point.x + 9f, point.y - 9f, 140f, 16f), company.name, 10, Gold, true);
            }
            return true;
        }
    }
}
