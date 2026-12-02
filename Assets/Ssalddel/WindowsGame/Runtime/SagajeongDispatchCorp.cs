using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Ssalddel.WindowsGame
{
    // 기업을 보는 눈 · 첫 조각 (2026-11-30 00:12 사용자: 「사업 보고서들 전사적으로 조사 … 공공 데이터랑 엮을 수 있는 것들은 엮어 …
    //  기업 하나하나를 사용자들이 시뮬레이션 안에서 데이터들을 잘 확인하고 그 기업에 대해서 생각을 해 볼 수 있도록」 · 00:50 「추천해 준 대로 진행」).
    //  - 입장 카드 「기업을 보는 사람」을 골랐을 때만 켠다. 전국 지도에 상장사 사람(국민연금)이 금빛으로 놓인다.
    //  - 빛을 누르면 그 시군구의 회사 목록, 회사를 누르면 카드: 읽기(같은 방향인가 — 물음꼴) · 돈 · 사람 · 자리.
    //  - 자료: Resources/hongdal-data-corp.json(실제 회사 이름 · 내부 검토용 — 공개 저장소 · 공개 APK에 넣지 않는다).
    //  - 판단 · 점수 · 매수 · 매도를 쓰지 않는다. 방향과 물음까지만.
    public sealed partial class SagajeongDispatchView
    {
        [Serializable] private sealed class CorpNext { public string role, text, state; }
        [Serializable] private sealed class CorpGroup { public string id, name, how, watch; public CorpNext[] next; }
        [Serializable] private sealed class CorpFac { public string sgg, product; }
        [Serializable] private sealed class CorpLine { public string mark, title, ask; }
        [Serializable] private sealed class CorpCompany
        {
            public string code, name, market, industry, group, hq;
            public int members, joined, left;
            public int[] people;
            public bool fin;
            public float[] rev, op, ocf;
            public CorpFac[] fac;
            public CorpLine[] lines;
        }
        [Serializable] private sealed class CorpPack { public string schema, asOf, note; public string[] months; public CorpGroup[] groups; public CorpCompany[] companies; }

        private const string CorpKey = "corp";
        private static readonly string[] CorpTabNames = { "읽기", "사는 길", "만드는 것", "돈", "사람", "자리" };
        private CorpPack corpPack;
        private bool corpTried, corpCameraSet;
        private Dictionary<string, Vector2> corpSggAt;
        private Dictionary<string, string> corpSggName;
        private Dictionary<string, List<int>> corpBySgg;
        private Dictionary<string, int> corpSggMembers;
        private Dictionary<string, CorpGroup> corpGroups;
        private List<string> corpSggOrder;
        private List<int> corpTop;
        private string corpSgg;
        private int corpPick = -1, corpTab, corpPage;

        private bool CorpStance => stanceKey == CorpKey;
        private bool CorpSheetOn => CorpStance && EnsureCorp();
        private bool CorpBoardOn => PortraitScreen && CorpStance && !PublicDongOpen && EnsureCorp();
        private float CorpSheetHeight(int level) => level <= 0 ? PortraitHandle + 52f + portraitBottomInset : level == 1 ? 396f + portraitBottomInset : Field.height - PortraitMapTop - 6f;

        private bool EnsureCorp()
        {
            if (corpPack != null) return true;
            if (corpTried || !CapitalReady || capital?.sggs == null) return false;
            corpTried = true;
            var text = Resources.Load<TextAsset>("hongdal-data-corp");
            if (text == null) return false;
            var pack = JsonUtility.FromJson<CorpPack>(text.text);
            if (pack?.companies == null || pack.companies.Length == 0) return false;
            pack.companies = CorpAddIndex(pack.companies);      // 가나다 목록 · 재료 낱말 · 본사 자리 없는 회사 (SagajeongDispatchCorpBoard.cs)
            corpSggAt = new Dictionary<string, Vector2>();
            corpSggName = new Dictionary<string, string>();
            foreach (var name in capital.sggs)
            {
                corpSggAt[name.code] = new Vector2(name.x, name.y);
                corpSggName[name.code] = name.name;
            }
            corpBySgg = new Dictionary<string, List<int>>();
            corpSggMembers = new Dictionary<string, int>();
            for (var i = 0; i < pack.companies.Length; i++)
            {
                var company = pack.companies[i];
                if (company.hq == null || !corpSggAt.ContainsKey(company.hq)) continue;
                if (!corpBySgg.TryGetValue(company.hq, out var list)) corpBySgg[company.hq] = list = new List<int>();
                list.Add(i);
                corpSggMembers[company.hq] = (corpSggMembers.TryGetValue(company.hq, out var sum) ? sum : 0) + company.members;
            }
            foreach (var list in corpBySgg.Values) list.Sort((a, b) => pack.companies[b].members.CompareTo(pack.companies[a].members));
            corpSggOrder = corpSggMembers.Keys.OrderByDescending(code => corpSggMembers[code]).ToList();
            corpTop = Enumerable.Range(0, pack.companies.Length).Where(i => pack.companies[i].hq != null && corpSggAt.ContainsKey(pack.companies[i].hq))
                .OrderByDescending(i => pack.companies[i].members).ToList();
            corpGroups = (pack.groups ?? Array.Empty<CorpGroup>()).ToDictionary(group => group.id, group => group);
            corpPack = pack;
            Debug.Log($"Hongdal corp: {pack.asOf} · 회사 {corpTop.Count} · 시군구 {corpSggOrder.Count}");
            return true;
        }

        private static string CorpEok(float eok) =>
            Mathf.Abs(eok) >= 10000f ? (eok / 10000f).ToString("0.00", BranchInv) + "조" : eok.ToString("#,0", BranchInv) + "억";

        private static string CorpChange(float before, float after)
        {
            if (before <= 0f) return after > before ? "▲" : after < before ? "▼" : "–";
            var change = (after / before - 1f) * 100f;
            return (change >= 0f ? "▲ " : "▼ ") + Mathf.Abs(change).ToString("0.0", BranchInv) + "%";
        }

        private float CorpNationScale =>
            capital == null ? guScale : Mathf.Min(PortraitWidth / (capital.width * 0.56f), (portraitSheetRect.y - PortraitMapTop) / (capital.height * 0.93f));

        private void FocusCorpNation()
        {
            if (capital == null) return;
            FocusBranchAt(new Vector2(capital.x0 + capital.width * 0.43f, capital.y1 - capital.height * 0.50f), CorpNationScale);      // 반도 가운데(경도 127.7 · 위도 35.9)
        }

        private void FocusCorp(CorpCompany company)
        {
            if (company == null || !corpSggAt.TryGetValue(company.hq, out var hq)) return;
            var min = hq;
            var max = hq;
            foreach (var site in company.fac ?? Array.Empty<CorpFac>())
            {
                if (!corpSggAt.TryGetValue(site.sgg, out var at)) continue;
                min = Vector2.Min(min, at);
                max = Vector2.Max(max, at);
            }
            var wide = Mathf.Max(60000f, (max.x - min.x) * 1.7f);
            var tall = Mathf.Max(60000f, (max.y - min.y) * 1.7f);
            var scale = Mathf.Min(PortraitWidth / wide, (portraitSheetRect.y - PortraitMapTop) / tall);
            FocusBranchAt((min + max) * 0.5f, Mathf.Max(CorpNationScale, scale));
        }

        // DrawGuMap이 이름표 자리에서 부른다(Repaint).
        private void DrawCorpMarks()
        {
            if (corpPack == null || Event.current.type != EventType.Repaint) return;
            if (DrawCorpMaterialMarks()) return;      // 재료를 보는 중: 사는 회사 · 파는 상장사만
            var zoom = Mathf.Sqrt(Mathf.Clamp(guScale / Mathf.Max(1e-6f, CorpNationScale), 1f, 9f));
            var pick = corpPick >= 0 ? corpPack.companies[corpPick] : null;
            var top = PortraitMapTop - 30f;
            var bottom = portraitSheetRect.y + 30f;
            for (var k = corpSggOrder.Count - 1; k >= 0; k--)
            {
                var code = corpSggOrder[k];
                var at = GuPoint(corpSggAt[code].x, corpSggAt[code].y);
                if (at.x < -30f || at.x > PortraitWidth + 30f || at.y < top || at.y > bottom) continue;
                var radius = Mathf.Max(2f, Mathf.Sqrt(corpSggMembers[code]) * 0.052f * zoom);
                var chosen = pick == null && code == corpSgg;
                if (chosen) BranchGlow(at, radius + 3f, Fade(Paper, 0.55f));
                BranchGlow(at, radius, Fade(Gold, pick != null ? 0.10f : chosen ? 0.85f : 0.36f));
            }
            if (pick == null)
            {
                if (corpSgg != null && corpSggAt.TryGetValue(corpSgg, out var where))
                {
                    var at = GuPoint(where.x, where.y);
                    Text(new Rect(at.x - 90f, at.y - 34f, 180f, 16f), corpSggName[corpSgg], 12, Paper, true, TextAnchor.MiddleCenter);
                }
                return;
            }
            if (pick.hq == null || !corpSggAt.TryGetValue(pick.hq, out var home)) return;
            var hq = GuPoint(home.x, home.y);
            foreach (var site in pick.fac ?? Array.Empty<CorpFac>())
            {
                if (!corpSggAt.TryGetValue(site.sgg, out var spot)) continue;
                var at = GuPoint(spot.x, spot.y);
                var steps = Mathf.Max(2, Mathf.RoundToInt(Vector2.Distance(hq, at) / 8f));
                for (var s = 1; s < steps; s++)
                {
                    var dot = Vector2.Lerp(hq, at, s / (float)steps);
                    Paint(new Rect(dot.x - 1f, dot.y - 1f, 2.4f, 2.4f), Fade(Mint, 0.75f), 1.2f);
                }
            }
            foreach (var site in pick.fac ?? Array.Empty<CorpFac>())
            {
                if (!corpSggAt.TryGetValue(site.sgg, out var spot)) continue;
                var at = GuPoint(spot.x, spot.y);
                BranchGlow(at, 8f, Fade(Canvas, 0.9f));
                BranchGlow(at, 6f, Mint);
                Text(new Rect(at.x + 10f, at.y - 8f, 120f, 16f), corpSggName.TryGetValue(site.sgg, out var label) ? label : "", 11, Mint, true);
            }
            BranchGlow(hq, 22f, Fade(Gold, 0.18f));
            BranchGlow(hq, 13f, Fade(Gold, 0.38f));
            BranchGlow(hq, 7f, Gold);
            Text(new Rect(hq.x - 150f, hq.y - 38f, 300f, 16f), "본사 · " + (corpSggName.TryGetValue(pick.hq, out var hqName) ? hqName : ""), 12, Gold, true, TextAnchor.MiddleCenter);
        }

        // 지도를 눌렀을 때(끌지 않고 뗌). 가까운 빛을 고른다.
        private void PickCorp(Vector2 pointer)
        {
            if (corpPack == null) return;
            string best = null;
            var bestGap = 30f;
            foreach (var code in corpSggOrder)
            {
                var gap = Vector2.Distance(pointer, GuPoint(corpSggAt[code].x, corpSggAt[code].y));
                if (gap >= bestGap) continue;
                bestGap = gap;
                best = code;
            }
            if (best == null) return;
            corpSgg = best;
            corpPick = -1;
            corpPage = 0;
            if (portraitSheet == 0) SetPortraitSheet(1);
        }

        private void DrawCorpChrome(Stance stance)
        {
            if (!corpCameraSet && GuReady && guCameraSet)
            {
                corpCameraSet = true;
                FocusCorpNation();
            }
            var pick = corpPick >= 0 ? corpPack.companies[corpPick] : null;
            Paint(new Rect(0f, 0f, PortraitWidth, PortraitMapTop), Fade(Canvas, 0.95f));
            var y = portraitTopInset;
            Text(new Rect(14f, y + 4f, 220f, 14f), "홍달 · 기업을 보는 눈", 10, Gold, true);
            Text(new Rect(14f, y + 19f, PortraitWidth - 180f, 26f),
                corpMat != null ? "● " + corpMat.Label : pick != null ? pick.name : corpSgg != null ? corpSggName[corpSgg] + " · 상장사" : "전국 · 상장사 " + corpTop.Count.ToString("#,0", BranchInv) + "곳", 19, Paper, true);
            Text(new Rect(PortraitWidth - 220f, y + 5f, 206f, 15f), "사람 2026-10 · 재무 2025", 10, Soft, false, TextAnchor.MiddleRight);
            var find = new Rect(PortraitWidth - 158f, y + 21f, 76f, 26f);
            Paint(find, Gold, 11f);
            Text(find, "찾기", 12, Canvas, true, TextAnchor.MiddleCenter);
            var all = new Rect(PortraitWidth - 76f, y + 23f, 62f, 22f);
            Paint(all, Tile, 11f);
            Text(all, "입장", 10, Paper, true, TextAnchor.MiddleCenter);
            if (PortraitTapped(new Rect(find.x - 4f, 0f, find.width + 6f, portraitTop.yMax))) CorpOpenFind();
            else if (PortraitTapped(new Rect(all.x - 2f, 0f, PortraitWidth - all.x + 2f, portraitTop.yMax))) stancePickerOpen = true;

            var strip = new Rect(10f, portraitChips.y + 5f, PortraitWidth - 20f, 30f);
            if (corpTrail.Count > 0) DrawCorpTrail(strip);      // 지나온 길 (SagajeongDispatchCorpBoard.cs)
            else
            {
                Paint(strip, Fade(Tile, 0.7f), 15f);
                Text(new Rect(strip.x + 14f, strip.y, strip.width - 28f, strip.height), "빛 = 상장사에서 일하는 사람 · 빛을 누르면 그곳의 회사들 · 「찾기」는 가나다", 11, Soft, false, TextAnchor.MiddleLeft);
            }

            if (PortraitZoomShown && GuMapVisible && guCameraSet)
            {
                PortraitRound(portraitZoomIn, "+", 20);
                PortraitRound(portraitZoomOut, "-", 22);
                PortraitRound(portraitFit, "국", 12);
                var centre = BranchMapCentre;
                var floor = Mathf.Min(GuFullScale, CorpNationScale);
                if (PortraitTapped(portraitZoomIn)) ZoomGu(Mathf.Min(Mathf.Max(GuFullScale, GuMaxScale), guScale * 1.4f), centre);
                else if (PortraitTapped(portraitZoomOut)) ZoomGu(Mathf.Max(floor, guScale / 1.4f), centre);
                else if (PortraitTapped(portraitFit)) { corpPick = -1; corpMat = null; corpTrail.Clear(); corpSgg = null; corpPage = 0; FocusCorpNation(); }
            }
            DrawCorpSheet();
        }

        private void DrawCorpSheet()
        {
            var sheet = portraitSheetRect;
            var pick = corpPick >= 0 ? corpPack.companies[corpPick] : null;
            Paint(new Rect(sheet.x, sheet.y, sheet.width, sheet.height + 20f), Fade(Panel, 0.985f), 18f);
            Paint(new Rect(sheet.center.x - 20f, sheet.y + 7f, 40f, 4f), Rim, 2f);
            if (corpFindOpen) { DrawCorpFind(sheet); return; }      // 찾기 (SagajeongDispatchCorpBoard.cs)
            if (corpMat != null && portraitSheet > 0) { DrawCorpMaterial(sheet); return; }      // ○ 재료 → 이어진 회사
            var rows = corpSgg != null && corpBySgg.TryGetValue(corpSgg, out var here) ? here : corpTop;
            Text(new Rect(16f, sheet.y + 15f, sheet.width - 110f, 18f),
                pick != null ? pick.name + " · " + pick.market + " " + pick.code : corpSgg != null ? $"{corpSggName[corpSgg]} — 회사 {rows.Count}곳" : "사람이 많은 회사부터", 14, Paper, true);
            Text(new Rect(16f, sheet.y + 34f, sheet.width - 32f, 14f),
                pick != null ? pick.industry : "줄을 누르면 회사 카드 · 사람 = 국민연금 가입자(직원 수와 다름)", 10, Soft);
            Text(new Rect(sheet.xMax - 92f, sheet.y + 15f, 78f, 18f), portraitSheet == 0 ? "펼치기 ▲" : "접기 ▼", 11, Mint, true, TextAnchor.MiddleRight);
            if (PortraitTapped(new Rect(sheet.x, sheet.y, sheet.width, PortraitHandle))) SetPortraitSheet(portraitSheet == 0 ? 1 : 0);
            if (portraitSheet == 0) return;
            var top = sheet.y + 56f;
            var bottom = sheet.yMax - portraitBottomInset - 8f;
            if (pick == null) DrawCorpList(rows, top, bottom, sheet);
            else DrawCorpCard(pick, top, bottom, sheet);
        }

        private void DrawCorpList(List<int> rows, float top, float bottom, Rect sheet)
        {
            const float RowTall = 44f;
            var perPage = Mathf.Max(1, Mathf.FloorToInt((bottom - top - 40f) / RowTall));
            var pages = Mathf.Max(1, Mathf.CeilToInt(rows.Count / (float)perPage));
            corpPage = Mathf.Clamp(corpPage, 0, pages - 1);
            for (var k = 0; k < perPage; k++)
            {
                var index = corpPage * perPage + k;
                if (index >= rows.Count) break;
                var company = corpPack.companies[rows[index]];
                var rect = new Rect(14f, top + k * RowTall, sheet.width - 28f, RowTall - 5f);
                Paint(rect, Fade(Tile, 0.55f), 9f);
                Text(new Rect(rect.x + 10f, rect.y + 3f, rect.width - 150f, 18f), company.name, 13, Paper, true);
                Text(new Rect(rect.x + 10f, rect.y + 20f, rect.width - 150f, 14f),
                    (corpGroups.TryGetValue(company.group, out var group) ? group.name : "") + " · " + company.industry, 9, Soft);
                Text(new Rect(rect.xMax - 140f, rect.y + 3f, 130f, 18f), company.members.ToString("#,0", BranchInv) + "명", 13, Gold, true, TextAnchor.MiddleRight);
                var first = company.people != null && company.people.Length > 0 ? company.people[0] : 0;
                if (first > 0)
                {
                    var up = company.members >= first;
                    Text(new Rect(rect.xMax - 140f, rect.y + 20f, 130f, 14f), "13개월 " + CorpChange(first, company.members), 9, up ? Mint : BranchDanger, false, TextAnchor.MiddleRight);
                }
                if (PortraitTapped(rect))
                {
                    corpTab = 0;
                    OpenCorpCompany(company.code);
                }
            }
            var footer = bottom - 32f;
            var prev = new Rect(14f, footer, 86f, 30f);
            var next = new Rect(sheet.width - 100f, footer, 86f, 30f);
            Paint(prev, Tile, 9f);
            Paint(next, Tile, 9f);
            Text(prev, "◂ 앞", 12, corpPage > 0 ? Paper : Fade(Soft, 0.5f), true, TextAnchor.MiddleCenter);
            Text(next, "다음 ▸", 12, corpPage < pages - 1 ? Paper : Fade(Soft, 0.5f), true, TextAnchor.MiddleCenter);
            Text(new Rect(110f, footer, sheet.width - 220f, 30f), corpSgg != null ? $"{corpPage + 1} / {pages} · 전국 목록 ▸" : $"{corpPage + 1} / {pages}", 11, corpSgg != null ? Mint : Soft, false,
                TextAnchor.MiddleCenter);
            if (PortraitTapped(prev)) corpPage = Mathf.Max(0, corpPage - 1);
            else if (PortraitTapped(next)) corpPage = Mathf.Min(pages - 1, corpPage + 1);
            else if (corpSgg != null && PortraitTapped(new Rect(110f, footer, sheet.width - 220f, 30f))) { corpSgg = null; corpPage = 0; }
        }

        private void DrawCorpCard(CorpCompany pick, float top, float bottom, Rect sheet)
        {
            var wide = sheet.width - 28f;
            var tabTop = bottom - 38f;
            var tabWide = (wide - 50f - 25f) / 6f;
            var back = new Rect(14f, tabTop, 46f, 38f);
            Paint(back, Tile, 9f);
            Text(back, "◂", 14, Paper, true, TextAnchor.MiddleCenter);
            if (PortraitTapped(back)) { CorpBackTo(corpTrail.Count - 2); return; }
            for (var k = 0; k < 6; k++)
            {
                var rect = new Rect(14f + 50f + k * (tabWide + 5f), tabTop, tabWide, 38f);
                var on = corpTab == k;
                if (on) Paint(new Rect(rect.x - 1f, rect.y - 1f, rect.width + 2f, rect.height + 2f), Gold, 10f);
                Paint(rect, on ? Ink(0x2A2412) : Tile, 9f);
                Text(rect, CorpTabNames[k], 11, on ? Gold : Paper, on, TextAnchor.MiddleCenter);
                if (PortraitTapped(rect)) { corpTab = k; portraitSheetScroll = 0f; }
            }
            var floor = tabTop - 8f;
            corpGroups.TryGetValue(pick.group, out var group);
            if (corpTab == 0)
            {
                var box = new Rect(14f, top, wide, 44f);
                Paint(box, Ink(0x1E2C22), 9f);
                Text(new Rect(box.x + 10f, box.y + 3f, wide - 20f, 16f), group?.name ?? "", 12, Mint, true);
                Text(new Rect(box.x + 10f, box.y + 19f, wide - 20f, 22f), group?.how ?? "", 9, Paper, false, TextAnchor.UpperLeft, true);
                var y = top + 50f;
                foreach (var line in pick.lines ?? Array.Empty<CorpLine>())
                {
                    if (y + 46f > floor - 14f) break;
                    var rect = new Rect(14f, y, wide, 44f);
                    Paint(rect, Fade(Tile, 0.55f), 9f);
                    var same = line.mark == "=";
                    var ask = line.mark == "?";
                    var tint = same ? Mint : ask ? Sky : Gold;
                    var chip = new Rect(rect.x + 8f, rect.y + 11f, 36f, 22f);
                    Paint(chip, tint, 8f);
                    Text(chip, same ? "같음" : ask ? "물음" : "다름", 10, Canvas, true, TextAnchor.MiddleCenter);
                    Text(new Rect(rect.x + 52f, rect.y + 4f, wide - 60f, 17f), line.title, 12, Paper, true);
                    Text(new Rect(rect.x + 52f, rect.y + 22f, wide - 60f, 16f), line.ask, 10, Soft);
                    y += 49f;
                }
                Text(new Rect(16f, floor - 14f, wide, 13f), "매출은 2024→2025, 사람은 2025-10→2026-10 · 판단이 아니라 물음입니다", 9, Fade(Soft, 0.8f));
            }
            else if (corpTab == 1) DrawCorpBuyTab(pick, top, floor, wide);      // 사는 길 (SagajeongDispatchCorpBoard.cs)
            else if (corpTab == 2) DrawCorpMakeTab(pick, top, floor, wide);     // 만드는 것
            else if (corpTab == 3)
            {
                if (!pick.fin)
                {
                    Text(new Rect(16f, top + 10f, wide, 40f), "재무 자료 준비 전입니다(금융업 · 외화 보고 · 자료 없음 가운데 하나).", 11, Soft, false, TextAnchor.UpperLeft, true);
                    return;
                }
                var names = new[] { "매출", "영업이익", "영업현금" };
                var sets = new[] { pick.rev, pick.op, pick.ocf };
                var column = wide / 3f;
                var chartTall = Mathf.Max(60f, floor - top - 62f);
                for (var c = 0; c < 3; c++)
                {
                    var values = sets[c];
                    var x0 = 14f + c * column;
                    var peak = Mathf.Max(1f, values.Max(value => Mathf.Abs(value)));
                    for (var k = 0; k < 3; k++)
                    {
                        var tall = Mathf.Max(2f, chartTall * Mathf.Abs(values[k]) / peak);
                        var bar = new Rect(x0 + 8f + k * 30f, top + 16f + chartTall - tall, 24f, tall);
                        Paint(bar, values[k] < 0f ? BranchDanger : k == 2 ? Gold : Ink(0x4A6274), 4f);
                        Text(new Rect(bar.x - 6f, top + 18f + chartTall, 36f, 12f), (2023 + k).ToString(BranchInv), 8, Soft, false, TextAnchor.MiddleCenter);
                    }
                    Text(new Rect(x0 + 6f, top, column - 8f, 14f), CorpEok(values[2]), 11, values[2] < 0f ? BranchDanger : Paper, true);
                    Text(new Rect(x0 + 6f, top + 32f + chartTall, column - 8f, 15f), names[c], 12, Paper, true);
                    var change = CorpChange(values[1], values[2]);
                    Text(new Rect(x0 + 6f, top + 47f + chartTall, column - 8f, 14f), change, 11, values[2] >= values[1] ? Mint : BranchDanger, true);
                }
            }
            else if (corpTab == 4)
            {
                var people = pick.people ?? Array.Empty<int>();
                var seen = people.Where(value => value > 0).ToArray();
                if (seen.Length < 2)
                {
                    Text(new Rect(16f, top + 10f, wide, 40f), "국민연금 자료가 한 달치뿐입니다.", 11, Soft, false, TextAnchor.UpperLeft, true);
                    return;
                }
                var low = seen.Min() * 0.985f;
                var high = seen.Max();
                var chartTall = Mathf.Max(50f, floor - top - 74f);
                var step = (wide - 16f) / people.Length;
                for (var k = 0; k < people.Length; k++)
                {
                    if (people[k] <= 0) continue;
                    var tall = Mathf.Max(3f, chartTall * (people[k] - low) / Mathf.Max(1f, high - low));
                    Paint(new Rect(22f + k * step, top + 20f + chartTall - tall, step - 5f, tall), k == people.Length - 1 ? Mint : Fade(Mint, 0.45f), 3f);
                }
                var first = people.First(value => value > 0);
                Text(new Rect(16f, top, wide * 0.5f, 16f), first.ToString("#,0", BranchInv) + "명", 12, Soft, true);
                Text(new Rect(14f + wide * 0.4f, top, wide * 0.6f, 16f), pick.members.ToString("#,0", BranchInv) + "명 " + CorpChange(first, pick.members), 13,
                    pick.members >= first ? Mint : BranchDanger, true, TextAnchor.MiddleRight);
                Text(new Rect(16f, top + 24f + chartTall, wide, 13f), "2025-10", 9, Soft);
                Text(new Rect(16f, top + 24f + chartTall, wide - 4f, 13f), "2026-10", 9, Soft, false, TextAnchor.MiddleRight);
                Text(new Rect(16f, top + 40f + chartTall, wide, 14f), $"10월에 들어온 사람 {pick.joined} · 나간 사람 {pick.left}", 11, Paper);
                Text(new Rect(16f, top + 56f + chartTall, wide, 13f), "가입자 수는 직원 수와 다릅니다(만 60세 이상 · 일용 일부 빠짐). 방향만 읽습니다", 9, Fade(Soft, 0.8f));
            }
            else
            {
                var y = top;
                Text(new Rect(16f, y, wide, 15f), "본사 사업장 · " + (pick.hq != null && corpSggName.TryGetValue(pick.hq, out var hqName) ? hqName : "자리 미확인") + " · " + pick.members.ToString("#,0", BranchInv) + "명", 11, Gold, true);
                y += 18f;
                var sites = pick.fac ?? Array.Empty<CorpFac>();
                if (sites.Length == 0) { Text(new Rect(16f, y, wide, 14f), "이름으로 이어진 등록 공장이 없습니다", 10, Soft); y += 17f; }
                foreach (var site in sites.Take(4))
                {
                    Text(new Rect(16f, y, 92f, 14f), "공장 후보 · " + (corpSggName.TryGetValue(site.sgg, out var where) ? where : ""), 10, Mint, true);
                    Text(new Rect(112f, y, wide - 100f, 14f), site.product, 10, Soft);
                    y += 16f;
                }
                if (sites.Length > 4) { Text(new Rect(16f, y, wide, 14f), $"그 밖 {sites.Length - 4}곳", 9, Soft); y += 15f; }
                y += 4f;
                Text(new Rect(16f, y, wide, 15f), "다음에 볼 곳 — 공공자료 거울", 11, Paper, true);
                y += 18f;
                foreach (var next in group?.next ?? Array.Empty<CorpNext>())
                {
                    if (y + 17f > floor) break;
                    var has = next.state == "있음";
                    var tint = has ? Mint : next.state == "예약" ? Sky : Gold;
                    Text(new Rect(16f, y, 30f, 15f), next.role, 9, Soft);
                    Text(new Rect(48f, y, wide - 84f, 15f), next.text, 10, Paper);
                    var chip = new Rect(14f + wide - 36f, y, 36f, 15f);
                    Paint(chip, tint, 6f);
                    Text(chip, next.state, 9, Canvas, true, TextAnchor.MiddleCenter);
                    y += 17f;
                }
            }
        }
    }
}
