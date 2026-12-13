using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Ssalddel.WindowsGame
{
    // 배달쇼츠 첫머리 녹화(2026-12-01 21:21 사용자: 「유니티 시뮬레이션 상에서 … 구 단위 지도에서 깃발이 꽂히는 … 어느 구에 어느 동에,
    //  그 동 안에서도 육각형으로 칸을 나눠 놨으니까 … 그 칸으로 더 들어가면 동 단위 디오라마까지 볼 수도 있는 … 적극적으로 활용」).
    //  골라 찍기 열쇠 `intro`(proof-focus.txt). 빌드 폴더의 shorts-intro-request.json을 읽어 날짜마다
    //   1) 구 지도: 배달 순서대로 칸마다 깃발이 꽂힌다(칸 = 도착 동 안에서 도로명(OSM)으로 짐작한 육각 칸, 주소 아님)
    //   2) 가장 많이 간 동으로 다가가면 육각 칸이 보인다
    //   3) 그 동에서 깃발이 가장 많은 칸으로 들어가 하얗게
    //   4) 그 동 공개판 디오라마 · 쇼츠 촬영 모드(배달 기사님 따라가기)
    //  프레임은 빌드 폴더의 shorts-intro\<날짜>\f-0000.jpg. 게임 시간은 Time.captureFramerate로 고정(30fps)해 끊김 없이 이어진다.
    //  글씨(날짜 · 건수 · 배달료)는 편집에서 얹으므로 여기서는 그리지 않는다. 기존 파일은 고치지 않고 이 파일만 더했다(골라 찍기 한 줄 제외).
    public sealed partial class SagajeongDispatchView
    {
        [Serializable]
        private sealed class SiFlag
        {
            public string t;
            public string dong;
            public string code;
            public float[] px;      // 도로명 후보 점(구 지도 미터)
            public float[] py;
            public bool hasStore;   // 픽업지(가게) 자리가 있는가
            public float sx;        // 픽업지 점(구 지도 미터, 도로명주소로 짐작 — 칸으로만 쓴다)
            public float sy;
            public string kind;     // 가게 업종(치킨집 · 마라탕집 …) — 실제 상호는 쓰지 않는다
        }

        [Serializable]
        private sealed class SiDay
        {
            public string day;
            public string focusCode;
            public string focusName;
            public string focusGu;
            public SiFlag[] flags;
            public SiRoadName[] roads;      // 큰길 이름 점(OSM, 300m마다, 구 지도 미터)
            public SiFlight[] flights;      // 동 사이 비행: 배달 from의 도착 칸 → 배달 to의 가게 칸
            public SiTourStop[] tour;       // 첫머리 순회: 그날 배달한 행정동들을 이어 붙여 위에서 내려다본 뒤 차례로 돈다
            public float tourOverview = 2.6f;
            public float tourStop = 1.5f;
            public float plantGuSeconds = 2.6f;      // 깃발 꽂기 앞: 구 지도에서 배달한 행정동이 밝아지며 경계 · 이름이 드러난다(12-02 12:34)
            public float plantSeconds;
            public bool plantByDong;        // 가게 자리를 확정 못 한 날: 동마다 깃발 하나에 「n건」(정확한 가게 자리라고 하지 않는다)      // >0: 이어 붙인 동 디오라마 위, 그날 픽업한 가게 자리에 깃발이 위에서 한 번에 꽂힌다
            public float flagSeconds = 3.2f;
            public float zoomSeconds = 2.2f;
            public float diveSeconds = 0.8f;
            public float dioramaSeconds = 4f;
            public float dioFromHour = -1f;     // 디오라마를 도는 동안 아침 → 밤으로 시간이 흐른다(12-02 02:04 「아침, 점심, 저녁 … 시간의 변화성」)
            public float dioToHour = -1f;
            public string date;                 // 주간 묶음처럼 day가 날짜가 아닐 때 해 · 계절에 쓸 날짜
        }

        [Serializable]
        private sealed class SiTourStop
        {
            public string code;
            public string name;
            public string clock;      // 그 동 첫 배달 시각 "HH:MM"
            public int count;         // 그 동에 도착한 배달 수
        }

        [Serializable]
        private sealed class SiFlight
        {
            public int from;
            public int to;
            public float seconds = 4f;
            public string toKind;
            public string clock;      // 다음 픽업 시각 "HH:MM" — 그 시각의 해 · 밤으로 그린다
            public bool fromStore;    // true: 배달 from의 픽업 가게 건물 → 배달 to의 픽업 가게 건물(주소로 찾은 건물 자리, 12-02 12:44)
            public string fromKind;
        }

        [Serializable]
        private sealed class SiRoadName
        {
            public string text;
            public float x;
            public float y;
        }

        [Serializable]
        private sealed class SiRequest
        {
            public string schema;
            public int fps = 30;
            public int width = 1080;
            public int height = 1920;
            public SiDay[] days;
        }

        [Serializable]
        private sealed class SiDayReceipt
        {
            public string day;
            public int flags;
            public int placedByRoad;
            public int placedByDong;
            public int unplaced;
            public int cells;
            public int frames;
            public int focusCell = -1;
            public string focusDong = string.Empty;
            public bool dioramaOpened;
            public bool riderFollowed;
            public int labels;
            public int mapFrame = -1;          // 구 지도에 깃발이 다 꽂힌 마지막 그림 — 하루 기록 편집의 작은 지도로 쓴다
            public float mapCx, mapCy, mapScale, guiScale;      // 그 그림의 가운데(구 미터) · 배율(논리 점/미터) · 논리→화면 배율
            public float[] storeX, storeY, dropX, dropY;      // 배달마다 가게 칸 · 도착 칸 가운데(구 미터, 없으면 -1e9)
            public float labelSpread;
            public int seenStores;
            public int seenDrops;
            public int seenNames;
            public bool dongShape;
            public string labelDump;      // 가게 · 도착 이름표 자리(동 원점 미터)와 카메라 가운데
            public List<string> flights = new List<string>();      // 동 사이 비행: 폴더 · 실은 동 · 길이
            public string tour;      // 순회: 실은 동 · 들른 곳 · 프레임
            public string plant;     // 깃발 꽂기: 실은 동 · 깃발 수 · 프레임
            public string note = string.Empty;
        }

        [Serializable]
        private sealed class SiReceipt
        {
            public string schema = "hongdal-shorts-intro-receipt.v1";
            public int screenWidth;
            public int screenHeight;
            public float guiScale;
            public string started = string.Empty;
            public string finished = string.Empty;
            public List<SiDayReceipt> days = new List<SiDayReceipt>();
            public string failure = string.Empty;
        }

        private sealed class ShortsIntroOverlay : MonoBehaviour
        {
            public SagajeongDispatchView View;

            private void OnGUI()
            {
                GUI.depth = -1000;      // 게임 화면 위에 덮는다(낮을수록 위)
                if (View != null) View.DrawShortsIntroOverlay();
            }
        }

        private bool siOn;
        private SiDay siDay;
        private int[] siCells;              // 배달마다 도착 칸(-1 = 못 놓음)
        private int[] siStores;             // 배달마다 픽업지 칸(-1 = 모름)
        private float[] siDropAt;           // 배달마다 꽂히는 시각(초)
        private float siTime;               // 장면 시각(초)
        private float siWhite;              // 흰 덮개 0~1
        private float siFocusPulse;         // 들어갈 칸의 테 0~1
        private Vector2 siCentre;           // 카메라 가운데(구 지도 미터)
        private float siScale = 0.05f;      // 화면(논리) 점 / 미터
        private int siFocusCell = -1;
        private ShortsIntroOverlay siOverlay;

        private static Color SiRed => new Color32(0xE8, 0x38, 0x2F, 0xFF);

        // 덮개: 세로 화면 논리 폭(PortraitWidth)으로 구 지도를 화면 가득 다시 그리고 깃발을 얹는다.
        private void DrawShortsIntroOverlay()
        {
            if (!siOn) return;
            if (Event.current.type != EventType.Repaint) return;
            if (PublicDongOpen)
            {
                DrawShortsIntroDioramaLabels();
                if (siWhite > 0.003f) Paint(new Rect(0f, 0f, Screen.width, Screen.height), new Color(1f, 1f, 1f, siWhite));
                return;
            }
            if (guSpace == null) return;
            var keepMatrix = GUI.matrix;
            var keepField = Field;
            var keepStance = stanceKey;
            var keepTerritory = territory;
            var keepScale = guScale;
            var keepOrigin = guOrigin;
            var keepManual = guManual;
            var keepShift = mapGroupShift;
            try
            {
                var scale = Screen.width / PortraitWidth;
                GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
                Field = new Rect(0f, 0f, PortraitWidth, Mathf.Ceil(Screen.height / scale));
                Paint(new Rect(0f, 0f, Field.width, Field.height), Ink(0x15191C));
                stanceKey = "resident";      // 경영 게임 표식 · 주행영상 선분 끄기(동네 자료 목적)
                territory = null;            // 가상 운영 영역 빛 끄기 — 이 그림은 실제 배달 기록이다
                guScale = siScale;
                guOrigin = new Vector2(Field.width * 0.5f - siCentre.x * siScale, Field.height * 0.5f - (guSpace.height - siCentre.y) * siScale);
                guManual = true;
                guCameraSet = true;
                chSelected = -1;
                guNotice = null;
                mapGroupShift = Vector2.zero;
                ReadSubwayOptions();
                bool l0 = subwayLinesOn, t0 = subwayTownOn, r0 = subwayLoreOn, c0 = subwayClashOn;
                subwayLinesOn = subwayTownOn = subwayLoreOn = subwayClashOn = false;      // 지하철은 이 그림에서 끈다(12-01 22:14 「지하철 노선도가 강조된 느낌 … 지양」)
                GUI.BeginGroup(Field);
                try
                {
                    DrawGuMap();
                    DrawShortsIntroFlags();
                }
                finally
                {
                    subwayLinesOn = l0; subwayTownOn = t0; subwayLoreOn = r0; subwayClashOn = c0;
                }
                GUI.EndGroup();
                if (siWhite > 0.003f) Paint(new Rect(0f, 0f, Field.width, Field.height), new Color(1f, 1f, 1f, siWhite));
            }
            finally
            {
                GUI.matrix = keepMatrix;
                Field = keepField;
                stanceKey = keepStance;
                territory = keepTerritory;
                guScale = keepScale;
                guOrigin = keepOrigin;
                guManual = keepManual;
                mapGroupShift = keepShift;
            }
        }

        // 배달한 칸이 밝아진다(12-01 22:14 「깃발이 꽂히면 그 부분이 밝게 변하는 식으로 … 굳이 빨간 깃발은 안 꽂아도」).
        //   지도 전체를 조금 어둡게 덮고, 배달한 칸은 따뜻한 빛으로 — 여러 번 간 칸일수록 더 밝다. 켜지는 순간 한 번 번쩍인다.
        private void DrawShortsIntroFlags()
        {
            if (siCells == null || siStores == null || !EnsureCapitalHex()) return;
            EnsureHexSprites();
            var counts = new Dictionary<int, int>();
            var order = new Dictionary<int, int>();      // 그 칸에 마지막으로 도착한 배달 번호(1부터)
            var first = new Dictionary<int, float>();
            var last = new Dictionary<int, float>();
            for (var i = 0; i < siCells.Length; i++)
            {
                var cell = siCells[i];
                if (cell < 0 || siTime < siDropAt[i]) continue;
                counts[cell] = counts.TryGetValue(cell, out var c) ? c + 1 : 1;
                order[cell] = i + 1;
                if (!first.ContainsKey(cell)) first[cell] = siDropAt[i];
                last[cell] = siDropAt[i];
            }
            Paint(new Rect(0f, 0f, Field.width, Field.height), new Color(0.02f, 0.03f, 0.05f, 0.38f));      // 나머지는 한 겹 어둡게
            SiDrawRegions();      // 그날 배달한 구는 옅게 밝히고, 배달한 행정동은 첫 도착 때 밝아지며 경계가 드러난다
            if (siNoFlags) { SiDrawRegionNames(); return; }
            var warm = Ink(0xFFE2A0);
            var white = Ink(0xFFFBF0);
            var radius = chRadius * guScale;
            var size = Mathf.Max(0.5f, radius - HexGap) / HexSpriteRadius;
            foreach (var pair in counts)
            {
                var at = GuPoint(chX[pair.Key], chY[pair.Key]);
                var a = Mathf.Clamp01((siTime - first[pair.Key]) / 0.18f);
                var flash = Mathf.Clamp01(1f - (siTime - last[pair.Key]) / 0.45f);       // 켜지는(또 가는) 순간 번쩍
                var level = Mathf.Min(4, pair.Value);
                // 번짐(바깥 빛)
                var gw = hexFill.width * size * (1.9f + 0.25f * level);
                var gh = hexFill.height * size * (1.9f + 0.25f * level);
                GUI.DrawTexture(new Rect(at.x - gw / 2f, at.y - gh / 2f, gw, gh), hexFill, ScaleMode.StretchToFill, true, 0,
                    Fade(warm, (0.10f + 0.04f * level + 0.25f * flash) * a), 0, 0);
                // 칸 빛
                var w = hexFill.width * size;
                var h = hexFill.height * size;
                GUI.DrawTexture(new Rect(at.x - w / 2f, at.y - h / 2f, w, h), hexFill, ScaleMode.StretchToFill, true, 0,
                    Fade(Color.Lerp(warm, white, 0.3f * flash + 0.12f * level), (0.42f + 0.12f * level + 0.3f * flash) * a), 0, 0);
                DrawCapitalHexRing(pair.Key, Fade(white, (0.55f + 0.1f * level) * a), 0f);
                if (radius >= 14f) SiCellBadge(at, radius, pair.Value, a);      // 칸 안: 봉투 아이콘 + 배달 도착 수
                else SiOrderBubble(at, radius, order[pair.Key], Mathf.Clamp01((siTime - last[pair.Key]) / 0.25f), a);      // 멀리서: 배달 순서 번호
            }
            if (siFocusCell >= 0 && siFocusPulse > 0.01f)
            {
                DrawCapitalHexRing(siFocusCell, Fade(white, siFocusPulse), 3.5f);
                DrawCapitalHexRing(siFocusCell, Fade(warm, siFocusPulse), 1.5f);
            }
            // 배달 순서대로 기사(△)가 가게 → 도착 → 다음 가게로 움직인다(12-02 11:21 「배달 순서에 따라서 깃발이 꽂히고 이동을 하는 느낌」)
            var gold = Ink(0xF2C14E);
            var goldDark = Ink(0x9A6B12);
            var ink = Ink(0x0E1726);
            // 황금색 깃발 = 픽업한 가게 칸(12-01 23:14 「의미 없이 깃발을 꽂기보다는 픽업지 관련한 위치에」).
            //   밝은 칸 = 배달 도착 칸. 가게 칸은 그 칸의 첫 픽업 때(도착 칸이 밝아지기 조금 앞) 꽂힌다.
            var storeFirst = new Dictionary<int, float>();
            for (var i = 0; i < siStores.Length; i++)
            {
                var cell = siStores[i];
                var at0 = SiPickAt(i);
                if (cell < 0 || siTime < at0) continue;
                if (!storeFirst.ContainsKey(cell)) storeFirst[cell] = at0;
            }
            var flagOrder = new List<int>(storeFirst.Keys);
            flagOrder.Sort((p, q) => chY[q].CompareTo(chY[p]));      // 남쪽 칸이 앞에
            var pole = Mathf.Clamp(radius * 1.15f, 12f, 26f);
            foreach (var cell in flagOrder)
            {
                var age = siTime - storeFirst[cell];
                var drop = Mathf.Clamp01(age / 0.3f);
                var fall = 1f - (1f - drop) * (1f - drop) * (1f - drop);
                var alpha = Mathf.Clamp01(age / 0.1f);
                var at = GuPoint(chX[cell], chY[cell]);
                var top = at.y - pole - (1f - fall) * pole * 1.5f;
                Disc(new Vector2(at.x, at.y), Mathf.Max(1.4f, pole * 0.08f) * fall, Fade(ink, 0.5f * alpha));
                Paint(new Rect(at.x - 0.8f, top, 1.6f, at.y - top), Fade(white, alpha));                       // 깃대
                var fw = pole * 0.62f;
                var fh = pole * 0.4f;
                Paint(new Rect(at.x + 0.8f, top, fw + 0.8f, fh + 0.8f), Fade(goldDark, alpha), 1.2f);
                Paint(new Rect(at.x + 0.8f, top, fw, fh), Fade(gold, alpha), 1.2f);                              // 황금색 깃발
                var picks = 0;
                for (var i = 0; i < siStores.Length; i++) if (siStores[i] == cell && siTime >= SiPickAt(i)) picks++;
                if (fh >= 5.5f)      // 깃발 안: 그 가게 칸에서 픽업한 수
                    Text(new Rect(at.x + 0.8f, top - 0.5f, fw, fh + 1f), picks.ToString(), Mathf.Clamp(Mathf.RoundToInt(fh * 0.95f), 6, 16), Fade(ink, alpha), true, TextAnchor.MiddleCenter);
            }
        }


        // ── 그날 배달한 구 · 행정동 밝히기(12-02 11:55 「배달했던 구는 밝은 빛을 띄게 … 행정동 간의 경계 같은 게 잘 드러나고 그 행정동은 밝게 …
        //    거기에 깃발이 꽂히는 … 왔다 갔다 하는 거는 정신 사나우니까 안 해줘도」) ──
        private struct SiEdge { public Vector2 A, B; public int Kind; public float T0; }      // Kind 0 구 안 동 경계 · 1 구 바깥 경계 · 2 배달한 동 경계
        private readonly List<SiEdge> siEdges = new List<SiEdge>();
        private readonly List<int> siGuCells = new List<int>();
        private readonly List<(int cell, float t0)> siLitCells = new List<(int, float)>();

        private void SiBuildRegions(SiDay day)
        {
            siEdges.Clear(); siGuCells.Clear(); siLitCells.Clear();
            if (chTable?.dongs == null) return;
            // 배달한 행정동(도착 칸의 동)과 첫 도착 시각
            var first = new Dictionary<int, float>();      // 동 번호 → 첫 도착
            for (var i = 0; i < siCells.Length; i++)
            {
                if (siCells[i] < 0) continue;
                var d = chDong[siCells[i]];
                if (!first.ContainsKey(d) || siDropAt[i] < first[d]) first[d] = siDropAt[i];
            }
            var guSet = new HashSet<string>();
            foreach (var d in first.Keys) if (d < chTable.dongs.Length && chTable.dongs[d] != null) guSet.Add(chTable.dongs[d].sgg ?? string.Empty);
            string Gu(int cell) { var d = chDong[cell]; return d < chTable.dongs.Length && chTable.dongs[d] != null ? chTable.dongs[d].sgg ?? string.Empty : string.Empty; }
            for (var i = 0; i < capitalHexCount; i++)
            {
                if (!guSet.Contains(Gu(i))) continue;
                siGuCells.Add(i);
                if (first.TryGetValue(chDong[i], out var t0)) siLitCells.Add((i, t0));
            }
            // 이웃 방향: 오른쪽 이웃이 정확히 가로 2×내접 반지름에 있으면 뾰족 위(0°), 아니면 평평 위(30°)
            var apothem = chRadius * Mathf.Sqrt(3f) / 2f;
            var start = 30f;
            if (siGuCells.Count > 0)
            {
                var c0 = siGuCells[siGuCells.Count / 2];
                var right = CapitalHexAt(new Vector2(chX[c0] + 2f * apothem, chY[c0]));
                if (right >= 0 && Mathf.Abs(chY[right] - chY[c0]) < 1f && Mathf.Abs(chX[right] - chX[c0] - 2f * apothem) < 2f) start = 0f;
            }
            var seen = new HashSet<long>();
            foreach (var cell in siGuCells)
            {
                var c = new Vector2(chX[cell], chY[cell]);
                for (var k = 0; k < 6; k++)
                {
                    var ang = (start + 60f * k) * Mathf.Deg2Rad;
                    var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                    var mid = c + dir * apothem;
                    var key = ((long)Mathf.RoundToInt(mid.x / 5f) << 32) ^ (uint)Mathf.RoundToInt(mid.y / 5f);
                    var other = CapitalHexAt(c + dir * 2f * apothem);
                    var sameDong = other >= 0 && chDong[other] == chDong[cell];
                    if (sameDong) continue;
                    var perp = new Vector2(-dir.y, dir.x) * (chRadius / 2f);
                    var outer = other < 0 || Gu(other) != Gu(cell);
                    var lit = first.TryGetValue(chDong[cell], out var tc);
                    var litOther = other >= 0 && first.TryGetValue(chDong[other], out var to) ? to : float.MaxValue;
                    if (seen.Add(key))
                        siEdges.Add(new SiEdge { A = mid - perp, B = mid + perp, Kind = outer ? 1 : 0, T0 = 0f });
                    if (lit) siEdges.Add(new SiEdge { A = mid - perp, B = mid + perp, Kind = 2, T0 = tc });
                }
            }
        }

        private bool siNoFlags;
        private Vector2 siOverCentre;
        private float siOverScale;

        // 밝아진 행정동 이름(칸 무게중심)
        private void SiDrawRegionNames()
        {
            var sum = new Dictionary<string, Vector3>();
            foreach (var (cell, t0) in siLitCells)
            {
                if (siTime < t0) continue;
                var dong = CapitalHexDongOf(cell);
                if (dong == null || string.IsNullOrEmpty(dong.name)) continue;
                var at = GuPoint(chX[cell], chY[cell]);
                sum[dong.name] = sum.TryGetValue(dong.name, out var v) ? v + new Vector3(at.x, at.y, 1f) : new Vector3(at.x, at.y, 1f);
            }
            var navy = Ink(0x0E1726); var paper = Ink(0xFFFBF0);
            foreach (var pair in sum)
            {
                var c = new Vector2(pair.Value.x / pair.Value.z, pair.Value.y / pair.Value.z);
                var w = PortraitTextWidth(pair.Key, 9) * 1.15f + 10f;
                var r = new Rect(c.x - w / 2f, c.y - 7f, w, 14f);
                Paint(r, Fade(navy, 0.72f), 7f);
                Text(r, pair.Key, 9, paper, true, TextAnchor.MiddleCenter);
            }
        }

        private void SiDrawRegions()
        {
            if (siGuCells.Count == 0 || hexFill == null) return;
            var radius = chRadius * guScale;
            var size = Mathf.Max(0.5f, radius) / HexSpriteRadius;
            var w = hexFill.width * size; var h = hexFill.height * size;
            var guFade = Mathf.Clamp01(siTime / 0.4f);
            var sky = Ink(0xC9D6E8);
            var warm = Ink(0xFFE2A0);
            var white = Ink(0xFFFBF0);
            foreach (var cell in siGuCells)      // 배달한 구: 옅은 빛
            {
                var at = GuPoint(chX[cell], chY[cell]);
                if (at.x < -w || at.y < -h || at.x > Field.width + w || at.y > Field.height + h) continue;
                GUI.DrawTexture(new Rect(at.x - w / 2f, at.y - h / 2f, w, h), hexFill, ScaleMode.StretchToFill, true, 0, Fade(sky, 0.10f * guFade), 0, 0);
            }
            foreach (var (cell, t0) in siLitCells)      // 배달한 행정동: 첫 도착 때 밝아진다
            {
                if (siTime < t0) continue;
                var a = Mathf.Clamp01((siTime - t0) / 0.25f);
                var flash = Mathf.Clamp01(1f - (siTime - t0) / 0.5f);
                var at = GuPoint(chX[cell], chY[cell]);
                if (at.x < -w || at.y < -h || at.x > Field.width + w || at.y > Field.height + h) continue;
                GUI.DrawTexture(new Rect(at.x - w / 2f, at.y - h / 2f, w, h), hexFill, ScaleMode.StretchToFill, true, 0, Fade(Color.Lerp(warm, white, 0.4f * flash), (0.20f + 0.18f * flash) * a), 0, 0);
            }
            foreach (var e in siEdges)      // 경계: 구 바깥은 굵게, 구 안 동 경계는 옅게, 배달한 동은 밝게
            {
                if (e.Kind == 2 && siTime < e.T0) continue;
                var a = GuPoint(e.A.x, e.A.y); var b = GuPoint(e.B.x, e.B.y);
                if ((a.x < 0 && b.x < 0) || (a.y < 0 && b.y < 0) || (a.x > Field.width && b.x > Field.width) || (a.y > Field.height && b.y > Field.height)) continue;
                var colour = e.Kind == 1 ? Fade(sky, 0.75f * guFade) : e.Kind == 2 ? Fade(white, 0.95f * Mathf.Clamp01((siTime - e.T0) / 0.25f)) : Fade(sky, 0.28f * guFade);
                var dot = e.Kind == 1 ? 1.1f : e.Kind == 2 ? 0.95f : 0.55f;
                var len = (b - a).magnitude;
                var steps = Mathf.Clamp(Mathf.CeilToInt(len / (dot * 1.6f)), 1, 60);
                for (var k = 0; k <= steps; k++) Disc(Vector2.Lerp(a, b, k / (float)steps), dot, colour);
            }
        }

        // 배달 i의 픽업 시각: 앞 배달 도착과 이번 도착 사이의 가운데쯤(첫 배달은 0.35초)
        private float SiPickAt(int i)
        {
            if (siDropAt == null || i < 0 || i >= siDropAt.Length) return 0f;
            var prev = i > 0 ? siDropAt[i - 1] : 0.35f;
            return i > 0 ? prev + (siDropAt[i] - prev) * 0.45f : 0.35f;
        }

        private Vector2? SiCellPoint(int cell) => cell >= 0 ? GuPoint(chX[cell], chY[cell]) : (Vector2?)null;

        // t 시각의 기사 자리(논리 점): 앞 도착 → 가게 → 도착
        private bool SiRiderAt(float t, out Vector2 at, out int leg)
        {
            at = default; leg = -1;
            if (siCells == null || siDropAt == null || siCells.Length == 0) return false;
            if (t < 0.2f) return false;
            for (var i = 0; i < siCells.Length; i++)
            {
                if (t > siDropAt[i] && i < siCells.Length - 1) continue;
                leg = i;
                var drop = SiCellPoint(siCells[i]);
                var store = SiCellPoint(siStores[i]) ?? drop;
                var from = i > 0 ? (SiCellPoint(siCells[i - 1]) ?? store) : store;
                if (drop == null || store == null || from == null) return false;
                var start = i > 0 ? siDropAt[i - 1] : 0.2f;
                var pick = SiPickAt(i);
                if (t <= pick) at = Vector2.Lerp(from.Value, store.Value, SiEase(Mathf.Clamp01((t - start) / Mathf.Max(0.01f, pick - start))));
                else at = Vector2.Lerp(store.Value, drop.Value, SiEase(Mathf.Clamp01((t - pick) / Mathf.Max(0.01f, siDropAt[i] - pick))));
                return true;
            }
            return false;
        }

        private void DrawShortsIntroRider(float radius)
        {
            if (siTime > siDropAt[siDropAt.Length - 1] + 0.6f) return;      // 마지막 배달 뒤에는 사라진다(확대 장면)
            var gold = Ink(0xF2C14E);
            var red = Ink(0xE5484D);
            var paper = Ink(0xFFFBF0);
            // 지나온 길: 0.9초 동안의 자리를 금빛 점으로(옅어지며)
            for (var k = 24; k >= 1; k--)
            {
                var tt = siTime - k * 0.04f;
                if (!SiRiderAt(tt, out var p, out _)) continue;
                Disc(p, Mathf.Max(1.2f, radius * 0.16f) * (1f - k / 30f), Fade(gold, 0.85f * (1f - k / 25f)));
            }
            if (!SiRiderAt(siTime, out var at, out var leg)) return;
            SiRiderAt(siTime - 0.05f, out var back, out _);
            var dir = at - back;
            var ang = dir.sqrMagnitude > 0.0001f ? Mathf.Atan2(dir.y, dir.x) : -Mathf.PI / 2f;
            var r = Mathf.Clamp(radius * 0.9f, 8f, 16f);
            Disc(at, r * 2.1f, Fade(gold, 0.22f));
            // 세모(△) = 기사: 가는 쪽을 향한다
            var tip = at + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r * 1.25f;
            var l = at + new Vector2(Mathf.Cos(ang + 2.45f), Mathf.Sin(ang + 2.45f)) * r;
            var rr = at + new Vector2(Mathf.Cos(ang - 2.45f), Mathf.Sin(ang - 2.45f)) * r;
            SiTriangle(tip, l, rr, red);
            Disc(at, r * 0.32f, Fade(paper, 0.95f));
            var done = 0;
            for (var i = 0; i < siDropAt.Length; i++) if (siTime >= siDropAt[i]) done++;
            var label = $"{Mathf.Min(done + 1, siDropAt.Length)}번째 배달";
            var lw = PortraitTextWidth(label, 9) + 10f;
            var lr = new Rect(at.x + r * 1.4f, at.y - 7f, lw, 14f);
            Paint(lr, Fade(Ink(0xE5484D), 0.92f), 7f);
            Text(lr, label, 9, paper, true, TextAnchor.MiddleCenter);
        }

        // 세모를 가로줄로 채워 그린다(IMGUI에는 다각형이 없다)
        private static void SiTriangle(Vector2 a, Vector2 b, Vector2 c, Color colour)
        {
            var minY = Mathf.Min(a.y, Mathf.Min(b.y, c.y)); var maxY = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
            var step = 0.6f;
            for (var y = minY; y <= maxY; y += step)
            {
                float x0 = float.MaxValue, x1 = float.MinValue;
                void Edge(Vector2 p, Vector2 q)
                {
                    if ((y < p.y) == (y < q.y)) return;
                    var x = p.x + (y - p.y) / (q.y - p.y) * (q.x - p.x);
                    x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x);
                }
                Edge(a, b); Edge(b, c); Edge(c, a);
                if (x1 > x0) GUI.DrawTexture(new Rect(x0, y, x1 - x0, step + 0.1f), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, colour, 0, 0);
            }
        }




        // 멀리서 본 구 지도: 도착 칸 위에 배달 순서 번호(12-02 11:43 「확대를 하기 전에도 … 숫자가 나올 수 있도록」). 막 도착하면 톡 커진다.
        private void SiOrderBubble(Vector2 at, float radius, int number, float settle, float alpha)
        {
            if (alpha <= 0.02f) return;
            var text = number.ToString();
            var size = 11;
            var pop = 1f + 0.5f * (1f - settle);
            var w = (PortraitTextWidth(text, size) + 8f) * pop; var h = 15f * pop;
            var rect = new Rect(at.x - w / 2f, at.y - h - Mathf.Max(2f, radius * 0.6f), w, h);
            Paint(rect, Fade(Ink(0x0E1726), 0.88f * alpha), h / 2f);
            Paint(new Rect(rect.x, rect.y, rect.width, rect.height), Fade(Ink(0xF2C14E), 0.25f * (1f - settle) * alpha), h / 2f);
            Text(rect, text, Mathf.RoundToInt(size * pop), Fade(Ink(0xFFE2A0), alpha), true, TextAnchor.MiddleCenter);
        }

        // 육각 칸 안의 뜻(12-02 02:04 「육각형 안에 … 아이콘과 함께 관련한 숫자가 적히는 게」): 배달 봉투 아이콘 + 그 칸에 도착한 배달 수.
        private void SiCellBadge(Vector2 at, float radius, int count, float alpha)
        {
            if (radius < 4f || alpha <= 0.02f) return;
            var ink = Ink(0x0E1726);
            var num = count.ToString();
            if (radius < 8f)
            {
                Text(new Rect(at.x - radius, at.y - radius * 0.6f, radius * 2f, radius * 1.2f), num, Mathf.Clamp(Mathf.RoundToInt(radius * 1.1f), 5, 12), Fade(ink, alpha), true, TextAnchor.MiddleCenter);
                return;
            }
            // 봉투(손잡이 둘) — 칸 위쪽
            var iw = radius * 0.62f; var ih = iw * 0.72f;
            var ic = new Vector2(at.x, at.y - radius * 0.3f);
            var body = new Rect(ic.x - iw / 2f, ic.y - ih * 0.25f, iw, ih * 0.75f);
            Paint(body, Fade(ink, 0.88f * alpha), Mathf.Max(1f, iw * 0.12f));
            var hw = Mathf.Max(1f, iw * 0.09f); var hh = ih * 0.32f;
            Paint(new Rect(ic.x - iw * 0.26f, body.y - hh, hw, hh), Fade(ink, 0.88f * alpha));
            Paint(new Rect(ic.x + iw * 0.26f - hw, body.y - hh, hw, hh), Fade(ink, 0.88f * alpha));
            Paint(new Rect(ic.x - iw * 0.26f, body.y - hh, iw * 0.52f, hw), Fade(ink, 0.88f * alpha));
            // 숫자 — 칸 아래쪽
            Text(new Rect(at.x - radius, at.y + radius * 0.02f, radius * 2f, radius * 0.8f), num, Mathf.Clamp(Mathf.RoundToInt(radius * 0.78f), 7, 26), Fade(ink, alpha), true, TextAnchor.MiddleCenter);
        }

        // ── 디오라마 이름표(12-01 23:28 「동 디오라마라고 하더라도 어디에 어떠한 건물인지 바로 한 눈에 파악이 될 수 있도록」) ──
        //   큰길 · 역 · 산 · 하천 이름, 그날 픽업한 가게(업종만, 상호 없음)에 금빛 깃대, 배달 도착 칸에 따뜻한 빛.
        //   위치: 디오라마 파일 머리의 원점(위도 · 경도) — 게임 x = (경도 − 원점)·111200·cos(원점 위도), z = (위도 − 원점)·111200(make_public_dong.py).
        private struct SiLabel
        {
            public Vector3 At;
            public string Text;
            public int Kind;        // 0 길 · 1 역 · 2 산 · 물 · 3 가게 · 4 도착
            public int Count;
        }

        private readonly List<SiLabel> siLabels = new List<SiLabel>();
        private double siLat0, siLon0, siWest, siSouth, siEast, siNorth;
        private int siSeenStores, siSeenDrops, siSeenNames;      // 마지막 그림에서 보인 이름표 수(영수증)

        private GuDong siDongShape;

        // 동 경계 안이거나 경계에서 buffer 미터 안 — 디오라마 밖 빈 바닥(어두운 곳)에 이름표가 뜨지 않게
        private string siFocusCode;

        // 구 지도 경계(guSpace.dongs)는 법정동 코드라 행정동과 맞지 않는다(12-02 확인: 중곡동 1121510100). 그래서 전국 육각 칸의 행정동으로 가른다.
        private bool SiInDong(float x, float y, float buffer)
        {
            if (siDongShape?.rings == null)
            {
                if (string.IsNullOrEmpty(siFocusCode)) return true;
                bool Here(float px, float py) { var cell = CapitalHexAt(new Vector2(px, py)); return cell >= 0 && CapitalHexDongOf(cell)?.code == siFocusCode; }
                if (Here(x, y)) return true;
                if (buffer <= 0f) return false;
                for (var k = 0; k < 6; k++)
                {
                    var a = k * Mathf.PI / 3f;
                    if (Here(x + Mathf.Cos(a) * buffer, y + Mathf.Sin(a) * buffer)) return true;
                }
                return false;
            }
            var inside = false;
            var best = float.MaxValue;
            foreach (var ring in siDongShape.rings)
            {
                var p = ring?.p;
                if (p == null || p.Length < 6) continue;
                for (int i = 0, j = p.Length - 2; i < p.Length; j = i, i += 2)
                {
                    float xi = p[i], yi = p[i + 1], xj = p[j], yj = p[j + 1];
                    if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) inside = !inside;
                    var dx = xj - xi; var dy = yj - yi;
                    var t = Mathf.Clamp01(((x - xi) * dx + (y - yi) * dy) / Mathf.Max(0.0001f, dx * dx + dy * dy));
                    var ex = xi + t * dx - x; var ey = yi + t * dy - y;
                    best = Mathf.Min(best, ex * ex + ey * ey);
                }
            }
            return inside || best <= buffer * buffer;
        }

        private bool SiLabelCentre(out Vector3 centre, out float spread)
        {
            centre = Vector3.zero; spread = 0f;
            var n = 0;
            foreach (var label in siLabels)
                if (label.Kind >= 3)
                {
                    var weight = label.Kind == 4 ? 2 * label.Count : 1;      // 도착을 더 무겁게 — 배달이 끝난 자리가 화면 가운데로
                    centre += label.At * weight; n += weight;
                }
            if (n == 0) return false;
            centre /= n;
            var distances = new List<float>();
            foreach (var label in siLabels) if (label.Kind >= 3) distances.Add(Vector3.Distance(label.At, centre));
            distances.Sort();
            spread = distances[Mathf.Clamp(Mathf.CeilToInt(distances.Count * 0.9f) - 1, 0, distances.Count - 1)];      // 멀리 떨어진 하나 때문에 너무 멀어지지 않게(90%)
            return true;
        }

        private bool SiReadOrigin(string code)
        {
            var bytes = FindPublicDongBytes(code, out _);
            if (bytes == null) return false;
            if (bytes.Length >= 12 && bytes[0] == 'H' && bytes[1] == 'D' && bytes[2] == 'I' && bytes[3] == 'Z')
                bytes = 행정동모듈Policy.UnpackModule(bytes, BitConverter.ToInt32(bytes, 8), null);
            using var reader = new BinaryReader(new MemoryStream(bytes));
            reader.ReadBytes(4); reader.ReadInt32();
            siLat0 = reader.ReadDouble(); siLon0 = reader.ReadDouble();
            siWest = reader.ReadDouble(); siSouth = reader.ReadDouble(); siEast = reader.ReadDouble(); siNorth = reader.ReadDouble();
            return true;
        }

        private Vector3 SiLocal(double lon, double lat) =>
            new Vector3((float)((lon - siLon0) * 111200.0 * Math.Cos(siLat0 * Math.PI / 180.0)), 0f, (float)((lat - siLat0) * 111200.0));

        private bool SiInside(double lon, double lat, double margin = 0.0015) =>
            lon >= siWest - margin && lon <= siEast + margin && lat >= siSouth - margin && lat <= siNorth + margin;

        private double SiGuLon(float x) => 이어지는지도Policy.구경위도(new Vector2(x, 0f), guSpace.west, guSpace.south).Longitude;
        private double SiGuLat(float y) => 이어지는지도Policy.구경위도(new Vector2(0f, y), guSpace.west, guSpace.south).Latitude;

        private void SiBuildLabels(SiDay day)
        {
            siLabels.Clear();
            if (guSpace == null || !SiReadOrigin(day.focusCode)) return;
            siDongShape = null;      // 법정동 경계는 쓰지 않는다(위 SiInDong)
            siFocusCode = day.focusCode;
            // 가게(같은 자리는 하나로 묶어 ×n)
            var stores = new Dictionary<string, SiLabel>();
            foreach (var flag in day.flags)
            {
                if (!flag.hasStore) continue;
                double lon = SiGuLon(flag.sx), lat = SiGuLat(flag.sy);
                if (!SiInside(lon, lat, 0.0004) || !SiInDong(flag.sx, flag.sy, 40f)) continue;
                var key = $"{Mathf.RoundToInt(flag.sx / 25f)}:{Mathf.RoundToInt(flag.sy / 25f)}:{flag.kind}";
                if (stores.TryGetValue(key, out var have)) { have.Count++; stores[key] = have; }
                else stores[key] = new SiLabel { At = SiLocal(lon, lat), Text = string.IsNullOrEmpty(flag.kind) ? "가게" : flag.kind, Kind = 3, Count = 1 };
            }
            siLabels.AddRange(stores.Values);
            // 도착 칸(이 동 안)
            var drops = new Dictionary<int, int>();
            for (var i = 0; i < siCells.Length; i++)
                if (siCells[i] >= 0 && day.flags[i].code == day.focusCode) drops[siCells[i]] = drops.TryGetValue(siCells[i], out var c) ? c + 1 : 1;
            foreach (var pair in drops)
                siLabels.Add(new SiLabel { At = SiLocal(SiGuLon(chX[pair.Key]), SiGuLat(chY[pair.Key])), Text = "도착", Kind = 4, Count = pair.Value });
            // 큰길 이름(요청 자료, OSM) · 산 · 하천(구 지도 자료)
            if (day.roads != null)
                foreach (var road in day.roads)
                {
                    if (road == null || string.IsNullOrEmpty(road.text)) continue;
                    double lon = SiGuLon(road.x), lat = SiGuLat(road.y);
                    if (SiInside(lon, lat, 0.0002) && SiInDong(road.x, road.y, 20f)) siLabels.Add(new SiLabel { At = SiLocal(lon, lat), Text = road.text, Kind = 0, Count = 1 });
                }
            if (guSpace?.roads != null)
                foreach (var road in guSpace.roads)
                {
                    if (road == null || string.IsNullOrEmpty(road.text)) continue;
                    double lon = SiGuLon(road.x), lat = SiGuLat(road.y);
                    if (SiInside(lon, lat, 0.0003) && SiInDong(road.x, road.y, 20f)) siLabels.Add(new SiLabel { At = SiLocal(lon, lat), Text = road.text, Kind = 0, Count = 1 });
                }
            if (guSpace?.names != null)
                foreach (var name in guSpace.names)
                {
                    if (name == null || string.IsNullOrEmpty(name.text)) continue;
                    double lon = SiGuLon(name.x), lat = SiGuLat(name.y);
                    if (SiInside(lon, lat) && SiInDong(name.x, name.y, 60f)) siLabels.Add(new SiLabel { At = SiLocal(lon, lat), Text = name.text, Kind = 2, Count = 1 });
                }
            // 역
            var subway = EnsureSubwayGu();
            if (subway?.stations != null)
                foreach (var station in subway.stations)
                {
                    if (station == null || string.IsNullOrEmpty(station.name)) continue;
                    if (!SiInside(station.longitude, station.latitude, 0.0006)) continue;
                    var stationAt = 이어지는지도Policy.구미터(station.longitude, station.latitude, guSpace.west, guSpace.south);
                    if (!SiInDong(stationAt.x, stationAt.y, 120f)) continue;
                    var text = station.name.EndsWith("역") ? station.name : station.name + "역";
                    siLabels.Add(new SiLabel { At = SiLocal(station.longitude, station.latitude), Text = text, Kind = 1, Count = 1 });
                }
        }

        private void DrawShortsIntroDioramaLabels()
        {
            if (siLabels.Count == 0 && siRider == null && string.IsNullOrEmpty(siClockText) && siPlantAt.Count == 0 && sdBorderAlpha <= 0.01f) return;
            var camera = dioramaCamera != null ? dioramaCamera : Camera.main;
            if (camera == null) return;
            var show = 1f - siWhite;
            if (show <= 0.02f) return;
            var keep = GUI.matrix;
            var scale = Screen.width / PortraitWidth;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            var taken = new List<Rect>();
            var gold = Ink(0xF2C14E);
            var warm = Ink(0xFFE2A0);
            var paper = Ink(0xF6F8FB);
            var navy = Ink(0x0E1726);
            Vector2 Screenish(Vector3 world, out bool front)
            {
                var p = camera.WorldToScreenPoint(world);
                front = p.z > 0f;
                return new Vector2(p.x / scale, (Screen.height - p.y) / scale);
            }
            SdDrawBorder(camera, scale, show);      // 12-13 18:28 사용자: 올라갔을 때 법정동 경계가 보이게
            var shown = new HashSet<string>();
            Rect SiKeepIn(Rect r)
            {
                if (r.xMax > PortraitWidth - 4f) r.x = PortraitWidth - 4f - r.width;
                if (r.x < 4f) r.x = 4f;
                return r;
            }
            bool Free(Rect r)
            {
                foreach (var t in taken) if (t.Overlaps(r)) return false;
                taken.Add(r);
                return true;
            }
            var screen = new Rect(4f, 70f, PortraitWidth - 8f, Screen.height / scale - 150f);
            siSeenStores = siSeenDrops = siSeenNames = 0;
            // 시계: 해(낮) · 달(밤)과 시각 — 디오라마 시간 흐름(아침 → 밤)
            if (!string.IsNullOrEmpty(siClockText))
            {
                var cr = new Rect(PortraitWidth - 118f, 98f, 104f, 30f);
                Paint(cr, Fade(navy, 0.82f * show), 15f);
                var sun = new Vector2(cr.x + 17f, cr.y + 15f);
                if (siClockNight > 0.5f)
                {
                    Disc(sun, 8f, Fade(Ink(0xE8ECF4), show));
                    Disc(sun + new Vector2(3.5f, -2.5f), 7f, Fade(navy, show));      // 달
                }
                else Disc(sun, 7f + 1.5f * (1f - siClockNight), Fade(gold, show));    // 해
                Text(new Rect(cr.x + 30f, cr.y, cr.width - 34f, cr.height), siClockText, 17, Fade(paper, show), true, TextAnchor.MiddleLeft);
                taken.Add(cr);
            }
            if (!string.IsNullOrEmpty(siTourCaption))
            {
                var tw = PortraitTextWidth(siTourCaption, 15) * 1.12f + 40f;
                var tr = new Rect(14f, 98f, Mathf.Min(string.IsNullOrEmpty(siClockText) ? PortraitWidth - 28f : PortraitWidth - 150f, tw), 30f);
                Paint(tr, Fade(navy, 0.85f * show), 15f);
                Paint(new Rect(tr.x + 8f, tr.y + 9f, 12f, 12f), Fade(gold, show), 2f);      // 방(□)
                Text(new Rect(tr.x + 26f, tr.y, tr.width - 28f, tr.height), siTourCaption, 15, Fade(paper, show), true, TextAnchor.MiddleLeft);
                taken.Add(tr);
            }
            if (!string.IsNullOrEmpty(siPlantLegend))
            {
                var plLw = PortraitTextWidth(siPlantLegend, 12) * 1.1f + 34f;
                var plLr = new Rect(14f, 132f, plLw, 24f);
                Paint(plLr, Fade(navy, 0.7f * show), 12f);
                Paint(new Rect(plLr.x + 9f, plLr.y + 7f, 9f, 7f), Fade(gold, show), 1f);
                Text(new Rect(plLr.x + 24f, plLr.y, plLr.width - 26f, plLr.height), siPlantLegend, 12, Fade(paper, show), false, TextAnchor.MiddleLeft);
                taken.Add(plLr);
            }
            // 깃발이 위에서 한 번에 떨어져 꽂힌다(뒤쪽부터 그려 앞 깃발이 덮는다)
            if (siPlantAge >= 0f && siPlantAt.Count > 0)
            {
                var plOrder = new List<int>();
                var plSpots = new Vector2[siPlantAt.Count];
                var plFronts = new bool[siPlantAt.Count];
                for (var plI = 0; plI < siPlantAt.Count; plI++) { plSpots[plI] = Screenish(siPlantAt[plI], out plFronts[plI]); if (plFronts[plI]) plOrder.Add(plI); }
                plOrder.Sort((a, b) => plSpots[a].y.CompareTo(plSpots[b].y));
                var plGoldDark = Ink(0x9A6B12);
                foreach (var plI in plOrder)
                {
                    var plAt = plSpots[plI];
                    var plAge = siPlantAge - (plI * 7 % 5) * 0.02f;      // 거의 한 번에(아주 작은 엇박)
                    if (plAge < 0f) continue;
                    const float plFallTime = 0.3f;
                    var plBig = siPlantCount[plI] >= 2;
                    var plPole = plBig ? 44f : 36f;
                    float plGround;
                    if (plAge < plFallTime) { var plQ = plAge / plFallTime; plGround = Mathf.Lerp(-plPole - 40f, plAt.y, plQ * plQ); }      // 중력처럼 빨라지며
                    else plGround = plAt.y + 3f * Mathf.Sin(Mathf.Min(1f, (plAge - plFallTime) / 0.18f) * Mathf.PI) * Mathf.Exp(-(plAge - plFallTime) * 8f);   // 꽂힐 때 살짝 박힘
                    var plLanded = plAge >= plFallTime;
                    if (plLanded)
                    {
                        var plRing = Mathf.Clamp01((plAge - plFallTime) / 0.4f);
                        if (plRing < 1f) Disc(plAt, 4f + 14f * plRing, Fade(warm, 0.45f * (1f - plRing) * show));      // 꽂힌 자리 먼지 고리
                        Disc(plAt, 3.2f, Fade(navy, 0.55f * show));
                    }
                    var plTop = plGround - plPole;
                    Paint(new Rect(plAt.x - 1f, plTop, 2f, plGround - plTop), Fade(paper, show));      // 깃대
                    var plLabel = plI < siPlantText.Count ? siPlantText[plI] : siPlantCount[plI].ToString();
                    var plFw = Mathf.Max(24f, PortraitTextWidth(plLabel, 13) * 1.18f + 12f);
                    var plFh = 17f;
                    Paint(new Rect(plAt.x + 1f, plTop + 1f, plFw + 1.2f, plFh + 1.2f), Fade(plGoldDark, show), 2f);
                    Paint(new Rect(plAt.x + 1f, plTop, plFw, plFh), Fade(gold, show), 2f);      // 황금색 깃발
                    Text(new Rect(plAt.x + 1f, plTop - 0.5f, plFw, plFh + 1f), plLabel, 13, Fade(navy, show), true, TextAnchor.MiddleCenter);
                    taken.Add(new Rect(plAt.x - 2f, plTop, plFw + 4f, plGround - plTop));
                }
            }
            // 비행 중 기사 빛 + 지나온 금빛 자취
            if (siRider != null)
            {
                foreach (var point in siTrail)
                {
                    var tp = Screenish(point, out var tf);
                    if (tf) Disc(tp, 3.2f, Fade(gold, 0.75f * show));
                }
                var rp = Screenish(siRider.Value, out var rf);
                if (rf)
                {
                    var pulse = 1f + 0.15f * Mathf.Sin(Time.frameCount * 0.35f);
                    Disc(rp, 22f * pulse, Fade(gold, 0.22f * show));
                    Disc(rp, 11f, Fade(gold, 0.85f * show));
                    Disc(rp, 5f, Fade(paper, show));
                    taken.Add(new Rect(rp.x - 14f, rp.y - 14f, 28f, 28f));
                }
            }
            // 1) 도착: 땅 위 따뜻한 빛
            foreach (var label in siLabels)
            {
                if (label.Kind != 4) continue;
                var at = Screenish(label.At, out var front);
                if (!front || !screen.Contains(at)) continue;
                var r = 9f + 2f * Mathf.Min(3, label.Count);
                Disc(at, r * 1.8f, Fade(warm, 0.22f * show));
                Disc(at, r, Fade(warm, 0.55f * show));
                var text = label.Count > 1 ? $"도착 ×{label.Count}" : "도착";
                var w = PortraitTextWidth(text, 10) + 12f;
                var rect = SiKeepIn(new Rect(at.x - w / 2f, at.y + r + 2f, w, 15f));
                if (!Free(rect)) continue;
                Paint(rect, Fade(navy, 0.78f * show), 5f);
                Text(rect, text, 10, Fade(warm, show), true, TextAnchor.MiddleCenter);
                siSeenDrops++;
            }
            // 2) 가게: 금빛 깃대 + 업종
            foreach (var label in siLabels)
            {
                if (label.Kind != 3) continue;
                var foot = Screenish(label.At, out var front);
                var head = Screenish(label.At + Vector3.up * 34f, out var front2);
                if (!front || !front2 || !screen.Contains(foot)) continue;
                Paint(new Rect(foot.x - 0.8f, Mathf.Min(head.y, foot.y), 1.6f, Mathf.Abs(foot.y - head.y)), Fade(paper, 0.9f * show));
                Disc(foot, 2.6f, Fade(gold, show));
                var text = label.Count > 1 ? $"{label.Text} ×{label.Count}" : label.Text;
                var w = PortraitTextWidth(text, 11) + 20f;
                var rect = SiKeepIn(new Rect(head.x - 4f, head.y - 9f, w, 18f));
                if (!Free(rect)) continue;
                Paint(new Rect(rect.x - 1f, rect.y - 1f, rect.width + 2f, rect.height + 2f), Fade(gold, show), 7f);
                Paint(rect, Fade(navy, 0.92f * show), 6f);
                Paint(new Rect(rect.x + 5f, rect.y + 5f, 6f, 8f), Fade(gold, show), 1f);      // 작은 깃발
                Text(new Rect(rect.x + 14f, rect.y, rect.width - 16f, rect.height), text, 11, Fade(gold, show), true);
                siSeenStores++;
            }
            // 3) 자리 이름: 역 · 큰길 · 산 · 하천(겹치면 건너뛴다)
            foreach (var kind in new[] { 1, 2, 0 })
                foreach (var label in siLabels)
                {
                    if (label.Kind != kind) continue;
                    var at = Screenish(label.At + Vector3.up * 6f, out var front);
                    if (!front || !screen.Contains(at)) continue;
                    var size = kind == 1 ? 12 : 11;
                    var text = kind == 1 ? "● " + label.Text : label.Text;
                    var w = PortraitTextWidth(text, size) + 14f;
                    var rect = SiKeepIn(new Rect(at.x - w / 2f, at.y - 10f, w, 19f));
                    if (shown.Contains(label.Text) || !Free(rect)) continue;
                    shown.Add(label.Text);
                    Paint(rect, Fade(navy, (kind == 0 ? 0.55f : 0.72f) * show), 6f);
                    var colour = kind == 1 ? Ink(0x6FD3B0) : kind == 2 ? Ink(0xB8D8B0) : paper;
                    Text(rect, text, size, Fade(colour, show), kind != 0, TextAnchor.MiddleCenter);
                    siSeenNames++;
                }
            GUI.matrix = keep;
        }




        // ── 깃발 꽂기(12-02 12:19 「중랑 · 동대문 · 광진 · 노원 이렇게 연결되어 있는 디오라마에서 그날 배달했던 매장 픽업 지역에
        //    깃발이 위에서 아래로 한 번에 딱 꽂히고 그 깃발에 숫자들」) — 깃발 숫자 = 그 가게 칸에서 픽업한 수 ──
        private readonly List<Vector3> siPlantAt = new List<Vector3>();
        private readonly List<int> siPlantCount = new List<int>();
        private readonly List<string> siPlantText = new List<string>();      // 깃발 글자 = 배달 순서(12-02 12:28 「배달한 순서에 따라서 그냥 숫자가 깃발에 새겨져」)
        private float siPlantAge = -1f;
        private string siPlantLegend;

        private IEnumerator SiPlant(SiDay day, string folder, int fps, List<string> summary)
        {
            if (siStores == null || !EnsureCapitalHex()) { summary.Add("no stores"); yield break; }
            // 0) 구 지도: 깃발 없이 배달한 행정동이 차례로 밝아지고 경계 · 이름이 드러난 뒤 하얗게 넘어간다
            var guFrames = 0;
            if (day.plantGuSeconds > 0f && siOverScale > 0f)
            {
                Directory.CreateDirectory(folder);
                siNoFlags = true; siOn = true; siFocusPulse = 0f;
                var n = Mathf.RoundToInt(day.plantGuSeconds * fps);
                for (var f = 0; f < n; f++)
                {
                    var k = f / (float)Mathf.Max(1, n - 1);
                    siTime = Mathf.Min(1f, k / 0.6f) * (day.flagSeconds + 0.5f);      // 앞 60% 동안 다 밝아진다
                    var push = SiEase(Mathf.Clamp01((k - 0.72f) / 0.28f));
                    siCentre = siOverCentre; siScale = siOverScale * (1f + 0.04f * k + 0.5f * push);
                    siWhite = Mathf.Clamp01((k - 0.86f) / 0.14f);
                    yield return SiShoot(folder, guFrames++);
                }
                siNoFlags = false; siWhite = 1f;
            }
            // 실을 동: 도착한 동(많은 순) + 픽업 가게가 있는 동
            var weight = new Dictionary<string, int>();
            foreach (var flag in day.flags) if (!string.IsNullOrEmpty(flag.code)) weight[flag.code] = weight.TryGetValue(flag.code, out var w) ? w + 1 : 1;
            var picks = new Dictionary<int, int>();
            foreach (var cell in siStores) if (cell >= 0) picks[cell] = picks.TryGetValue(cell, out var c) ? c + 1 : 1;
            foreach (var cell in picks.Keys)
            {
                var dong = CapitalHexDongOf(cell);
                if (dong != null && !string.IsNullOrEmpty(dong.code) && !weight.ContainsKey(dong.code)) weight[dong.code] = 0;
            }
            var codes = new List<string>(weight.Keys);
            codes.Sort((a, b) => weight[b].CompareTo(weight[a]));
            var firstCode = codes.Find(code => FindPublicDongBytes(code, out _) != null);
            if (firstCode == null || !OpenPublicDong(firstCode, string.Empty, string.Empty)) { summary.Add("no diorama"); yield break; }
            Directory.CreateDirectory(folder);
            SetPublicDongShorts(true);
            pdFollow = -1;
            SiReadOrigin(firstCode);
            siLabels.Clear();
            var all = new Bounds(Vector3.zero, Vector3.zero); var first = true;
            foreach (Transform child in pdongRoot.transform)
            {
                var filter = child.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;
                if (first) { all = filter.sharedMesh.bounds; first = false; } else all.Encapsulate(filter.sharedMesh.bounds);
            }
            var centres = new Dictionary<string, Vector3> { [firstCode] = new Vector3(all.center.x, 0f, all.center.z) };
            var loaded = 1;
            foreach (var code in codes)
            {
                if (code == firstCode || loaded >= 28) continue;
                bool ok; Bounds placed;
                try { ok = SiAttachDong(code, out placed); }
                catch (Exception exception) when (exception is IOException || exception is ArgumentException || exception is InvalidDataException) { ok = false; placed = default; }
                if (!ok) continue;
                loaded++;
                all.Encapsulate(placed);
                centres[code] = new Vector3(placed.center.x, 0f, placed.center.z);
                yield return null;
            }
            pdongExtent = Mathf.Max(pdongExtent, Mathf.Max(all.extents.x + Mathf.Abs(all.center.x), all.extents.z + Mathf.Abs(all.center.z)));
            // 동 이름만(가게 · 도착 이름표 없이 — 깃발이 주인공)
            foreach (var pair in centres)
            {
                string name = null;
                foreach (var flag in day.flags) if (flag.code == pair.Key) { name = flag.dong; break; }
                if (name == null) foreach (var d in chTable.dongs) if (d != null && d.code == pair.Key) { name = d.name; break; }
                if (!string.IsNullOrEmpty(name)) siLabels.Add(new SiLabel { At = pair.Value, Text = name, Kind = 2, Count = 1 });
            }
            // 깃발: 배달 하나에 순서 하나 — 픽업 가게 칸(모르면 도착 칸)에 꽂는다. 같은 칸이면 한 깃발에 「3·7」
            siPlantAt.Clear(); siPlantCount.Clear(); siPlantText.Clear();
            var total = 0;
            var byCell = new Dictionary<int, List<int>>();
            var cellOrder = new List<int>();
            for (var i = 0; i < siStores.Length; i++)
            {
                var cell = siStores[i] >= 0 ? siStores[i] : (siCells != null && i < siCells.Length ? siCells[i] : -1);
                if (cell < 0) continue;
                var dong = CapitalHexDongOf(cell);
                if (dong == null || !centres.ContainsKey(dong.code)) continue;
                if (!byCell.TryGetValue(cell, out var list)) { list = new List<int>(); byCell[cell] = list; cellOrder.Add(cell); }
                list.Add(i + 1);
                total++;
            }
            if (day.plantByDong)
            {
                cellOrder.Clear(); total = 0;
                var perDong = new Dictionary<string, int>();
                foreach (var flag in day.flags) if (!string.IsNullOrEmpty(flag.code) && centres.ContainsKey(flag.code)) perDong[flag.code] = perDong.TryGetValue(flag.code, out var c) ? c + 1 : 1;
                foreach (var pair in perDong)
                {
                    var at = centres[pair.Key];
                    siPlantAt.Add(new Vector3(at.x, 0f, at.z - 160f));      // 동 이름표 바로 아래
                    siPlantCount.Add(pair.Value); siPlantText.Add($"{pair.Value}건"); total += pair.Value;
                }
            }
            foreach (var cell in cellOrder)
            {
                var list = byCell[cell];
                siPlantAt.Add(SiLocal(SiGuLon(chX[cell]), SiGuLat(chY[cell])));
                siPlantCount.Add(list.Count);
                siPlantText.Add(list.Count <= 4 ? string.Join("·", list) : $"{list[0]}·{list[1]}·{list[2]}·…");
            }

            var cam = dioramaCamera != null ? dioramaCamera : Camera.main;
            var vHalf = (cam != null ? cam.fieldOfView : 32f) * 0.5f * Mathf.Deg2Rad;
            var hHalf = Mathf.Atan(Mathf.Tan(vHalf) * Screen.width / (float)Mathf.Max(1, Screen.height));
            var centre = new Vector3(all.center.x, 0f, all.center.z + all.extents.z * 0.07f);      // 지도를 조금 내려 위 자막과 안 겹치게
            var distance = Mathf.Max(all.extents.x / Mathf.Tan(hHalf), all.extents.z / Mathf.Tan(vHalf)) * 0.98f;
            Time.captureFramerate = fps;
            var date = SiDate(day);
            SiSetClock(date, 13.5f);      // 밝은 낮빛, 시계 알약은 끈다
            siClockText = null;
            pdTarget = centre; pdDistance = distance * 1.06f; pdPitch = 78f; pdYaw = -4f;
            siPlantAge = -1f;
            siWhite = 1f;
            for (var warm = 0; warm < fps; warm++) { pdFollow = -1; pdTarget = centre; siClockText = null; yield return null; }
            var frames = Mathf.RoundToInt(day.plantSeconds * fps);
            siTourCaption = $"{date.Month}월 {date.Day}일 · 배달 {day.flags.Length}건";
            siPlantLegend = day.plantByDong ? "깃발 = 그 동에서 픽업한 건수" : "깃발 숫자 = 배달한 순서";
            const float dropAt = 0.7f;
            for (var f = 0; f < frames; f++)
            {
                var t = f / (float)fps;
                var k = f / (float)Mathf.Max(1, frames - 1);
                pdFollow = -1; pdTarget = centre;
                pdDistance = distance * Mathf.Lerp(1.06f, 0.94f, SiEase(k)); pdPitch = Mathf.Lerp(78f, 70f, SiEase(k)); pdYaw = Mathf.Lerp(-4f, 5f, k);
                siWhite = Mathf.Clamp01(1f - t / 0.35f);
                siPlantAge = t - dropAt;
                siClockText = null;
                yield return SiShoot(folder, guFrames + f);
            }
            frames += guFrames;
            // 깃발 자리(1080×1920 화면 픽셀) — 편집에서 픽업 장면 미니맵에 「이 픽업」 동그라미를 친다
            try
            {
                var sb = new System.Text.StringBuilder("[");
                for (var i = 0; i < siPlantAt.Count; i++)
                {
                    var p = cam != null ? cam.WorldToScreenPoint(siPlantAt[i]) : Vector3.zero;
                    if (i > 0) sb.Append(',');
                    sb.Append($"{{\"t\":\"{(i < siPlantText.Count ? siPlantText[i] : string.Empty)}\",\"x\":{p.x * 1080f / Screen.width:0},\"y\":{(Screen.height - p.y) * 1920f / Screen.height:0},\"z\":{p.z:0}}}");
                }
                File.WriteAllText(Path.Combine(folder, "plant-spots.json"), sb.Append(']').ToString());
            }
            catch (IOException) { }
            summary.Add($"{Path.GetFileName(folder)} gu {guFrames} dongs {loaded}/{codes.Count} flags {siPlantAt.Count} picks {total} frames {frames}");
            siTourCaption = null; siPlantLegend = null; siPlantAge = -1f;
            siPlantAt.Clear(); siPlantCount.Clear(); siPlantText.Clear();
            SiClearClock();
            Time.captureFramerate = 0;
            SetPublicDongShorts(false);
            ClosePublicDong();
            siLabels.Clear();
            for (var f = 0; f < 4; f++) yield return null;
        }

        // ── 첫머리 순회(12-02 12:05 「그날 배달했던 행정동들을 … 동 단위 디오라마들끼리 붙여 … 처음에는 위에서 내려다보다가 … 순회하는 인트로」) ──
        private string siTourCaption;
        private static float SiClockHour(string clock) =>
            !string.IsNullOrEmpty(clock) && clock.Length >= 5 && int.TryParse(clock.Substring(0, 2), out var h) && int.TryParse(clock.Substring(3, 2), out var m) ? h + m / 60f : 12f;

        private IEnumerator SiTour(SiDay day, string folder, int fps, List<string> summary)
        {
            var stops = new List<SiTourStop>();
            foreach (var stop in day.tour) if (stop != null && !string.IsNullOrEmpty(stop.code) && FindPublicDongBytes(stop.code, out _) != null) stops.Add(stop);
            if (stops.Count == 0 || !OpenPublicDong(stops[0].code, stops[0].name ?? string.Empty, string.Empty)) { summary.Add("no diorama"); yield break; }
            Directory.CreateDirectory(folder);
            SetPublicDongShorts(true);
            pdFollow = -1;
            SiReadOrigin(stops[0].code);
            siLabels.Clear();
            var centres = new Dictionary<string, Vector3>();
            var all = new Bounds(Vector3.zero, Vector3.zero); var first = true;
            foreach (Transform child in pdongRoot.transform)
            {
                var filter = child.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;
                if (first) { all = filter.sharedMesh.bounds; first = false; } else all.Encapsulate(filter.sharedMesh.bounds);
            }
            centres[stops[0].code] = new Vector3(all.center.x, 0f, all.center.z);
            // 그날 배달한 동은 모두 싣는다(최대 16) — 순회는 그중 고른 곳만 들른다
            var codes = new List<string>();
            foreach (var stop in stops) if (!codes.Contains(stop.code)) codes.Add(stop.code);
            foreach (var flag in day.flags) if (!string.IsNullOrEmpty(flag.code) && !codes.Contains(flag.code)) codes.Add(flag.code);
            var loaded = 1;
            foreach (var code in codes)
            {
                if (code == stops[0].code || loaded >= 18) continue;
                bool ok; Bounds placed;
                try { ok = SiAttachDong(code, out placed); }
                catch (Exception exception) when (exception is IOException || exception is ArgumentException || exception is InvalidDataException) { ok = false; placed = default; }
                if (!ok) continue;
                loaded++;
                all.Encapsulate(placed);
                centres[code] = new Vector3(placed.center.x, 0f, placed.center.z);
                yield return null;
            }
            pdongExtent = Mathf.Max(pdongExtent, Mathf.Max(all.extents.x + Mathf.Abs(all.center.x), all.extents.z + Mathf.Abs(all.center.z)));
            // 이름표: 동 이름 · 가게(업종) · 도착(건수) — 그날 기록 전부
            foreach (var pair in centres)
            {
                var stop = stops.Find(x => x.code == pair.Key);
                var name = stop != null ? stop.name : null;
                if (name == null) foreach (var flag in day.flags) if (flag.code == pair.Key) { name = flag.dong; break; }
                if (!string.IsNullOrEmpty(name)) siLabels.Add(new SiLabel { At = pair.Value, Text = name, Kind = 2, Count = 1 });
            }
            var overLabels = new List<SiLabel>();
            foreach (var label in siLabels)
            {
                var copy = label;
                for (var k = 0; k < stops.Count; k++)
                    if (stops[k].name == label.Text) { copy.Text = $"{k + 1}. {label.Text}"; copy.Kind = 3; copy.Count = stops[k].count; break; }
                overLabels.Add(copy);
            }
            var storeAt = new Dictionary<string, SiLabel>();
            for (var i = 0; i < day.flags.Length; i++)
            {
                var flag = day.flags[i];
                if (flag.hasStore)
                {
                    var key = $"{Mathf.RoundToInt(flag.sx / 25f)}:{Mathf.RoundToInt(flag.sy / 25f)}";
                    if (storeAt.TryGetValue(key, out var have)) { have.Count++; storeAt[key] = have; }
                    else storeAt[key] = new SiLabel { At = SiLocal(SiGuLon(flag.sx), SiGuLat(flag.sy)), Text = string.IsNullOrEmpty(flag.kind) ? "가게" : flag.kind, Kind = 3, Count = 1 };
                }
            }
            siLabels.AddRange(storeAt.Values);
            var drops = new Dictionary<int, int>();
            foreach (var cell in siCells) if (cell >= 0) drops[cell] = drops.TryGetValue(cell, out var c) ? c + 1 : 1;
            foreach (var pair in drops) siLabels.Add(new SiLabel { At = SiLocal(SiGuLon(chX[pair.Key]), SiGuLat(chY[pair.Key])), Text = "도착", Kind = 4, Count = pair.Value });
            var fullLabels = new List<SiLabel>(siLabels);
            siLabels.Clear(); siLabels.AddRange(overLabels);

            var cam = dioramaCamera != null ? dioramaCamera : Camera.main;
            var vHalf = (cam != null ? cam.fieldOfView : 32f) * 0.5f * Mathf.Deg2Rad;
            var hHalf = Mathf.Atan(Mathf.Tan(vHalf) * Screen.width / (float)Mathf.Max(1, Screen.height));
            var overview = new Vector3(all.center.x, 0f, all.center.z);
            var overDistance = Mathf.Max(all.extents.x / Mathf.Tan(hHalf), all.extents.z / Mathf.Tan(vHalf)) * 0.92f;
            Time.captureFramerate = fps;
            siWhite = 0f;
            var date = SiDate(day);
            pdTarget = overview; pdDistance = overDistance; pdPitch = 82f; pdYaw = 0f;
            SiSetClock(date, SiClockHour(stops[0].clock) - 0.5f);
            for (var warm = 0; warm < fps; warm++) { pdFollow = -1; pdTarget = overview; yield return null; }
            var frame = 0;
            // 1) 위에서 내려다보기
            var overFrames = Mathf.RoundToInt(day.tourOverview * fps);
            siTourCaption = $"이날 배달한 동 {centres.Count}곳 · {day.flags.Length}건";
            for (var f = 0; f < overFrames; f++, frame++)
            {
                var k = f / (float)Mathf.Max(1, overFrames - 1);
                pdFollow = -1; pdTarget = overview;
                pdDistance = overDistance * Mathf.Lerp(1.08f, 1f, SiEase(k)); pdPitch = 82f; pdYaw = Mathf.Lerp(-6f, 6f, k);
                siWhite = Mathf.Clamp01(1f - f / (0.4f * fps));
                yield return SiShoot(folder, frame);
            }
            // 2) 동마다 내려가 돌기(배달 시각 순서, 그 시각의 해 · 밤)
            var prevTarget = overview; var prevDistance = overDistance; var prevPitch = 82f; var prevYaw = 6f;
            var stopFrames = Mathf.RoundToInt(day.tourStop * fps);
            var moveFrames = Mathf.RoundToInt(Mathf.Min(0.8f, day.tourStop * 0.5f) * fps);
            var prevHour = SiClockHour(stops[0].clock) - 0.5f;
            for (var si = 0; si < stops.Count; si++)
            {
                if (!centres.TryGetValue(stops[si].code, out var target)) continue;
                var hour = SiClockHour(stops[si].clock);
                var near = 1150f; var pitch = 54f; var yaw0 = prevYaw;
                siTourCaption = $"{si + 1}. {stops[si].name} · {stops[si].clock} · {stops[si].count}건";
                if (si == 0) { siLabels.Clear(); siLabels.AddRange(fullLabels); }
                var hop = Vector3.Distance(prevTarget, target);
                var lift = si == 0 ? 0f : Mathf.Max(0f, Mathf.Min(overDistance * 0.75f, hop * 1.6f) - near);
                for (var f = 0; f < stopFrames; f++, frame++)
                {
                    pdFollow = -1;
                    if (f < moveFrames)
                    {
                        var k = SiEase(f / (float)Mathf.Max(1, moveFrames - 1));
                        pdTarget = Vector3.Lerp(prevTarget, target, k);
                        pdDistance = Mathf.Lerp(prevDistance, near, k) + lift * Mathf.Sin(k * Mathf.PI);      // 동 사이를 넘을 때 높이 떠서 붙인 동들이 함께 보이게
                        pdPitch = Mathf.Lerp(prevPitch, pitch, k) + (82f - pitch) * 0.6f * Mathf.Sin(k * Mathf.PI) * (lift > 0f ? 1f : 0f);
                        pdYaw = Mathf.Lerp(yaw0, yaw0 + 12f, k);
                        SiSetClock(date, Mathf.Lerp(prevHour, hour, k));
                    }
                    else
                    {
                        var k = (f - moveFrames) / (float)Mathf.Max(1, stopFrames - moveFrames);
                        pdTarget = target; pdDistance = near * Mathf.Lerp(1f, 0.9f, k); pdPitch = pitch; pdYaw = yaw0 + 12f + 14f * k;
                    }
                    yield return SiShoot(folder, frame);
                }
                prevTarget = target; prevDistance = pdDistance; prevPitch = pdPitch; prevYaw = pdYaw; prevHour = hour;
            }
            summary.Add($"{Path.GetFileName(folder)} dongs {loaded}/{codes.Count} stops {stops.Count} frames {frame}");
            siTourCaption = null;
            SiClearClock();
            Time.captureFramerate = 0;
            SetPublicDongShorts(false);
            ClosePublicDong();
            siLabels.Clear();
            for (var f = 0; f < 4; f++) yield return null;
        }

        // ── 동 사이 비행(12-02 01:46 「동 단위 디오라마인데 카메라는 좀 높게 … 동과 동 사이를 이동하는 … 그런 걸로 주행을 표현」) ──
        //   배달을 마친 칸에서 다음 가게 칸까지, 그 길 위 · 양옆의 행정동 디오라마를 원점 차이만큼 옮겨 붙여 싣고 높은 카메라로 따라간다.
        private bool siSkyWas;
        private string siClockText;
        private float siClockNight;
        private static readonly int SiNightId = Shader.PropertyToID("_HongdalNight");

        private static DateTime SiDate(SiDay day)
        {
            if (DateTime.TryParse(day.day, out var d)) return d.Date;
            if (!string.IsNullOrEmpty(day.date) && DateTime.TryParse(day.date, out d)) return d.Date;
            return DateTime.Today;
        }

        private static string SiPickText(int index, string kind) =>
            string.IsNullOrEmpty(kind) || kind == "픽업" ? $"{index + 1}번 픽업" : $"{index + 1}번 픽업 · {kind}";      // 업종을 모르면 「픽업 · 픽업」이 되지 않게
        private static readonly int SiPickId = Shader.PropertyToID("_HongdalPick");
        private static readonly int SiLitId = Shader.PropertyToID("_Lit");
        private static readonly int SiSignId = Shader.PropertyToID("_HongdalSign");
        private float siLitWas = -1f;

        private void SiSetClock(DateTime date, float hour)
        {
            var seconds = Mathf.Clamp(Mathf.RoundToInt(hour * 3600f), 0, 86399);
            proofDate = date; proofSeconds = seconds; skyOn = true;
            SyncEnvironment();
            siClockNight = NightFactor();
            Shader.SetGlobalFloat(SiNightId, siClockNight);
            // 저녁: 건물 창에 불이 켜지고 가게(근린생활시설) 1층 간판 띠가 밝아진다(12-02 12:44 「건물들이 불이 켜져 있고 간판들도 불이」)
            if (pdongMaterial != null)
            {
                if (siLitWas < 0f) siLitWas = pdongMaterial.GetFloat(SiLitId);
                pdongMaterial.SetFloat(SiLitId, Mathf.Lerp(siLitWas, Mathf.Max(siLitWas, 0.62f), siClockNight));
            }
            Shader.SetGlobalFloat(SiSignId, siClockNight);
            siClockText = $"{seconds / 3600:00}:{seconds / 60 % 60:00}";
        }

        private void SiClearClock()
        {
            proofDate = null; proofSeconds = -1; skyOn = siSkyWas; siClockText = null;
            SyncEnvironment();
            Shader.SetGlobalFloat(SiNightId, 0f);
            Shader.SetGlobalFloat(SiSignId, 0f);
            if (pdongMaterial != null && siLitWas >= 0f) pdongMaterial.SetFloat(SiLitId, siLitWas);
            siLitWas = -1f;
        }

        private Vector3? siRider;
        private readonly List<Vector3> siTrail = new List<Vector3>();

        private bool SiAttachDong(string code, out Bounds placed)
        {
            placed = default;
            var bytes = FindPublicDongBytes(code, out _);
            if (bytes == null || pdongRoot == null || pdongMaterial == null) return false;
            if (bytes.Length >= 12 && bytes[0] == 'H' && bytes[1] == 'D' && bytes[2] == 'I' && bytes[3] == 'Z')
                bytes = 행정동모듈Policy.UnpackModule(bytes, BitConverter.ToInt32(bytes, 8), null);
            using var reader = new BinaryReader(new MemoryStream(bytes));
            reader.ReadBytes(4); reader.ReadInt32();
            var lat0 = reader.ReadDouble(); var lon0 = reader.ReadDouble();
            for (var k = 0; k < 4; k++) reader.ReadDouble();
            reader.ReadInt32(); reader.ReadInt32();
            var mesh = ReadPublicDongMesh(reader, "Shorts flight dong " + code, true);
            var shadows = ReadPublicDongMesh(reader, "Shorts flight shadows " + code, false);
            var offset = SiLocal(lon0, lat0);
            void Place(string partName, Mesh part, Material material)
            {
                AddPublicDongPart(partName, part, material);
                pdongRoot.transform.GetChild(pdongRoot.transform.childCount - 1).localPosition = offset;
            }
            Place("Flight " + code, mesh, pdongMaterial);
            if (pdongShadowMaterial != null && shadows.vertexCount > 0) Place("Flight shadows " + code, shadows, pdongShadowMaterial);
            try
            {
                if (EnsureTreeMaterial() != null)
                {
                    var before = dioramaTrees;
                    var trees = BuildDongTrees(mesh, code, out var drifting);
                    if (trees != null) { pdongMeshes.Add(trees); Place("Flight trees " + code, trees, treeMaterial); }
                    if (drifting != null) Destroy(drifting);
                    dioramaTrees = before;
                }
            }
            catch (Exception exception) when (exception is ArgumentException || exception is IndexOutOfRangeException || exception is NullReferenceException) { }
            placed = mesh.bounds;
            placed.center += offset;
            return true;
        }

        private IEnumerator SiFly(SiDay day, SiFlight flight, string folder, int fps, List<string> summary)
        {
            if (flight == null || siCells == null || siStores == null || flight.from < 0 || flight.to < 0 ||
                flight.from >= siCells.Length || flight.to >= siStores.Length) { summary.Add("bad"); yield break; }
            var a = flight.fromStore ? siStores[flight.from] : siCells[flight.from]; var b = siStores[flight.to];
            if (a < 0 || b < 0) { summary.Add("no cell"); yield break; }
            var pa = new Vector2(chX[a], chY[a]); var pb = new Vector2(chX[b], chY[b]);
            if (flight.fromStore && day.flags[flight.from].hasStore) pa = new Vector2(day.flags[flight.from].sx, day.flags[flight.from].sy);
            if (flight.fromStore && day.flags[flight.to].hasStore) pb = new Vector2(day.flags[flight.to].sx, day.flags[flight.to].sy);
            var span = pb - pa; var length = span.magnitude;
            var dir = length > 1f ? span / length : Vector2.right; var side = new Vector2(-dir.y, dir.x);
            var codes = new List<string>(); var names = new Dictionary<string, string>();
            foreach (var off in new[] { 0f, 500f, -500f })
                for (var t = -0.12f; t <= 1.12f; t += 0.04f)
                {
                    var cell = CapitalHexAt(pa + span * t + side * off);
                    var dong = cell >= 0 ? CapitalHexDongOf(cell) : null;
                    if (dong == null || string.IsNullOrEmpty(dong.code) || codes.Contains(dong.code)) continue;
                    codes.Add(dong.code); names[dong.code] = dong.name;
                }
            if (codes.Count == 0) { summary.Add("no dong"); yield break; }
            string baseCode = null;
            foreach (var code in codes) if (FindPublicDongBytes(code, out _) != null) { baseCode = code; break; }
            if (baseCode == null || !OpenPublicDong(baseCode, names[baseCode], string.Empty)) { summary.Add("no diorama"); yield break; }
            Directory.CreateDirectory(folder);
            SetPublicDongShorts(true);
            pdFollow = -1;
            SiReadOrigin(baseCode);
            siLabels.Clear();
            var all = new Bounds(Vector3.zero, Vector3.zero);
            var first = true;
            foreach (Transform child in pdongRoot.transform)
            {
                var filter = child.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;
                if (first) { all = filter.sharedMesh.bounds; first = false; } else all.Encapsulate(filter.sharedMesh.bounds);
            }
            siLabels.Add(new SiLabel { At = all.center, Text = names[baseCode], Kind = 2, Count = 1 });
            var loaded = 1;
            foreach (var code in codes)
            {
                if (code == baseCode || loaded >= 9) continue;
                bool ok;
                Bounds placed;
                try { ok = SiAttachDong(code, out placed); }
                catch (Exception exception) when (exception is IOException || exception is ArgumentException || exception is InvalidDataException) { ok = false; placed = default; }
                if (!ok) continue;
                loaded++;
                all.Encapsulate(placed);
                siLabels.Add(new SiLabel { At = new Vector3(placed.center.x, 0f, placed.center.z), Text = names[code], Kind = 2, Count = 1 });
                yield return null;
            }
            pdongExtent = Mathf.Max(pdongExtent, Mathf.Max(all.extents.x + Mathf.Abs(all.center.x), all.extents.z + Mathf.Abs(all.center.z)));
            var A = SiLocal(SiGuLon(pa.x), SiGuLat(pa.y));
            var B = SiLocal(SiGuLon(pb.x), SiGuLat(pb.y));
            if (flight.fromStore) siLabels.Add(new SiLabel { At = A, Text = SiPickText(flight.from, flight.fromKind), Kind = 3, Count = 1 });
            else siLabels.Add(new SiLabel { At = A, Text = "배달 완료", Kind = 4, Count = 1 });
            siLabels.Add(new SiLabel { At = B, Text = flight.fromStore ? SiPickText(flight.to, flight.toKind) : string.IsNullOrEmpty(flight.toKind) ? "다음 픽업" : "다음 픽업 · " + flight.toKind, Kind = 3, Count = 1 });
            var heading = Mathf.Atan2(B.x - A.x, B.z - A.z) * Mathf.Rad2Deg;
            var height = Mathf.Clamp(Vector3.Distance(A, B) * 0.9f, 900f, 2400f);
            Time.captureFramerate = fps;
            siWhite = 0f;
            var flightClock = -1f;
            if (!string.IsNullOrEmpty(flight.clock) && flight.clock.Length >= 5 && int.TryParse(flight.clock.Substring(0, 2), out var fh) && int.TryParse(flight.clock.Substring(3, 2), out var fm))
                flightClock = fh + fm / 60f;
            siTrail.Clear();
            pdYaw = heading; pdPitch = 58f; pdDistance = height; pdTarget = A;
            for (var warm = 0; warm < fps; warm++) { pdFollow = -1; pdTarget = A; yield return null; }
            var frames = Mathf.RoundToInt(Mathf.Max(2f, flight.seconds) * fps);
            for (var f = 0; f < frames; f++)
            {
                var k = SiEase(f / (float)Mathf.Max(1, frames - 1));
                var at = Vector3.Lerp(A, B, k);
                pdFollow = -1;
                pdTarget = at + (B - A).normalized * Vector3.Distance(A, B) * 0.12f;      // 가는 쪽을 조금 더 보이게
                pdYaw = heading + Mathf.Sin(f / (float)frames * Mathf.PI) * 6f;
                pdPitch = Mathf.Lerp(60f, 54f, k);
                pdDistance = height * Mathf.Lerp(1.05f, 0.92f, k);
                if (flight.fromStore)      // 위에서 내려다보며 시작 → 다음 픽업 가게 건물로 내려앉는다
                {
                    var raw = f / (float)Mathf.Max(1, frames - 1);
                    var down = SiEase(Mathf.Clamp01((raw - 0.45f) / 0.55f));
                    pdTarget = Vector3.Lerp(at, B, down * 0.9f);
                    pdPitch = Mathf.Lerp(80f, 50f, down);
                    pdDistance = Mathf.Lerp(height * 1.1f, 420f, down);
                    pdYaw = heading + 18f * down;
                    Shader.SetGlobalVector(SiPickId, new Vector4(B.x, B.z, 34f, down));
                }
                siRider = at;
                if (flightClock >= 0f) SiSetClock(SiDate(day), flightClock - 0.25f * (1f - k));      // 15분 전 → 그 시각
                if (f % 3 == 0) siTrail.Add(at);
                yield return SiShoot(folder, f);
            }
            summary.Add($"{Path.GetFileName(folder)} base {baseCode} dongs {loaded}/{codes.Count} len {Vector3.Distance(A, B):0} frames {frames}");
            siRider = null; siTrail.Clear();
            Shader.SetGlobalVector(SiPickId, Vector4.zero);
            if (flightClock >= 0f) SiClearClock();
            Time.captureFramerate = 0;
            SetPublicDongShorts(false);
            ClosePublicDong();
            siLabels.Clear();
            for (var frame = 0; frame < 4; frame++) yield return null;
        }

        // 배달 하나를 칸에 놓는다: 도로명 후보 점 가운데 도착 동에 드는 칸들의 한가운데 칸. 없으면 그 동의 칸 하나(정해진 차례로).
        private int SiPlace(SiFlag flag, int seed, Dictionary<string, List<int>> dongCells, out int how)
        {
            how = 0;
            var hits = new List<int>();
            var sum = Vector2.zero;
            if (flag.px != null && flag.py != null)
                for (var k = 0; k < Mathf.Min(flag.px.Length, flag.py.Length); k++)
                {
                    var cell = CapitalHexAt(new Vector2(flag.px[k], flag.py[k]));
                    if (cell < 0) continue;
                    if (!string.IsNullOrEmpty(flag.code) && CapitalHexDongOf(cell)?.code != flag.code) continue;
                    hits.Add(cell);
                    sum += new Vector2(chX[cell], chY[cell]);
                }
            if (hits.Count > 0)
            {
                var mean = sum / hits.Count;
                var best = hits[0];
                var bestDistance = float.MaxValue;
                foreach (var cell in hits)
                {
                    var d = (new Vector2(chX[cell], chY[cell]) - mean).sqrMagnitude;
                    if (d < bestDistance) { bestDistance = d; best = cell; }
                }
                how = 1;
                return best;
            }
            if (!string.IsNullOrEmpty(flag.code) && dongCells.TryGetValue(flag.code, out var cells) && cells.Count > 0)
            {
                how = 2;
                return cells[(int)((uint)(seed * 2654435761u) % (uint)cells.Count)];
            }
            return -1;
        }

        private Dictionary<string, List<int>> SiDongCells(SiDay day)
        {
            var wanted = new HashSet<string>();
            if (!string.IsNullOrEmpty(day.focusCode)) wanted.Add(day.focusCode);
            foreach (var flag in day.flags) if (!string.IsNullOrEmpty(flag.code)) wanted.Add(flag.code);
            var byIndex = new Dictionary<int, string>();
            for (var d = 0; d < chTable.dongs.Length; d++)
                if (chTable.dongs[d] != null && wanted.Contains(chTable.dongs[d].code)) byIndex[d] = chTable.dongs[d].code;
            var result = new Dictionary<string, List<int>>();
            for (var i = 0; i < capitalHexCount; i++)
            {
                if (!byIndex.TryGetValue(chDong[i], out var code)) continue;
                if (!result.TryGetValue(code, out var list)) result[code] = list = new List<int>();
                list.Add(i);
            }
            return result;
        }

        private static Rect SiBounds(IEnumerable<Vector2> points)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (var p in points)
            {
                x0 = Mathf.Min(x0, p.x); y0 = Mathf.Min(y0, p.y);
                x1 = Mathf.Max(x1, p.x); y1 = Mathf.Max(y1, p.y);
            }
            return x0 > x1 ? new Rect(0, 0, 0, 0) : Rect.MinMaxRect(x0, y0, x1, y1);
        }

        // 화면(논리) 크기 w × h 안에 범위 b가 band 몫의 높이로 들어오는 배율
        private static float SiFit(Rect b, float w, float h, float band, float minMetres)
        {
            var bw = Mathf.Max(minMetres, b.width);
            var bh = Mathf.Max(minMetres * 0.6f, b.height);
            return Mathf.Min(w * 0.86f / bw, h * band / bh);
        }

        private IEnumerator SiShoot(string folder, int index)
        {
            yield return new WaitForEndOfFrame();
            var frame = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                File.WriteAllBytes(Path.Combine(folder, $"f-{index:0000}.jpg"), frame.EncodeToJPG(92));
            }
            finally
            {
                Destroy(frame);
            }
        }

        private IEnumerator CaptureShortsIntro(string directory, BaseProofReceipt baseReceipt)
        {
            var build = Path.GetDirectoryName(Path.GetFullPath(directory.TrimEnd('\\', '/')));
            var root = Path.Combine(build ?? directory, "shorts-intro");
            Directory.CreateDirectory(root);
            var receipt = new SiReceipt { started = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") };
            var requestPath = Path.Combine(build ?? directory, "shorts-intro-request.json");
            SiRequest request = null;
            try
            {
                if (File.Exists(requestPath)) request = JsonUtility.FromJson<SiRequest>(File.ReadAllText(requestPath));
            }
            catch (Exception exception)
            {
                receipt.failure = "request: " + exception.Message;
            }
            if (request?.days == null || request.days.Length == 0 || !EnsureCapitalHex() || guSpace == null)
            {
                if (receipt.failure.Length == 0) receipt.failure = request == null ? "no request" : !EnsureCapitalHex() ? "no capital hex" : "no days";
                File.WriteAllText(Path.Combine(root, "shorts-intro-receipt.json"), JsonUtility.ToJson(receipt, true));
                yield break;
            }

            int width = Screen.width, height = Screen.height;
            var mode = Screen.fullScreenMode;
            expansionPanelOpen = false;
            Screen.SetResolution(Mathf.Max(360, request.width), Mathf.Max(640, request.height), FullScreenMode.Windowed);
            yield return Until(() => Screen.height > Screen.width * 1.2f, Time.realtimeSinceStartupAsDouble + 8);
            for (var frame = 0; frame < 10; frame++) yield return null;
            receipt.screenWidth = Screen.width;
            receipt.screenHeight = Screen.height;
            receipt.guiScale = Screen.width / PortraitWidth;

            if (siOverlay == null) siOverlay = gameObject.AddComponent<ShortsIntroOverlay>();
            siOverlay.View = this;
            var fps = Mathf.Clamp(request.fps, 12, 60);
            siSkyWas = skyOn;
            var step = 1f / fps;
            var logicalW = PortraitWidth;
            var logicalH = Screen.height / (Screen.width / PortraitWidth);

            foreach (var day in request.days)
            {
                if (day?.flags == null || day.flags.Length == 0) continue;
                var dr = new SiDayReceipt { day = day.day, flags = day.flags.Length, focusDong = day.focusName ?? string.Empty };
                receipt.days.Add(dr);
                var folder = Path.Combine(root, day.day);
                Directory.CreateDirectory(folder);

                // 칸 놓기
                var dongCells = SiDongCells(day);
                siCells = new int[day.flags.Length];
                siDropAt = new float[day.flags.Length];
                siStores = new int[day.flags.Length];
                var span = Mathf.Max(0.6f, day.flagSeconds - 1.4f);
                for (var i = 0; i < day.flags.Length; i++)
                {
                    siCells[i] = SiPlace(day.flags[i], i + 1, dongCells, out var how);
                    if (how == 1) dr.placedByRoad++; else if (how == 2) dr.placedByDong++; else dr.unplaced++;
                    siDropAt[i] = 0.8f + span * i / Mathf.Max(1, day.flags.Length - 1);
                    siStores[i] = day.flags[i].hasStore ? CapitalHexAt(new Vector2(day.flags[i].sx, day.flags[i].sy)) : -1;
                }
                dr.storeX = new float[siCells.Length]; dr.storeY = new float[siCells.Length];
                dr.dropX = new float[siCells.Length]; dr.dropY = new float[siCells.Length];
                for (var i = 0; i < siCells.Length; i++)
                {
                    dr.storeX[i] = siStores[i] >= 0 ? chX[siStores[i]] : -1e9f; dr.storeY[i] = siStores[i] >= 0 ? chY[siStores[i]] : -1e9f;
                    dr.dropX[i] = siCells[i] >= 0 ? chX[siCells[i]] : -1e9f; dr.dropY[i] = siCells[i] >= 0 ? chY[siCells[i]] : -1e9f;
                }
                SiBuildRegions(day);
                var used = new HashSet<int>();
                foreach (var cell in siCells) if (cell >= 0) used.Add(cell);
                foreach (var cell in siStores) if (cell >= 0) used.Add(cell);
                dr.cells = used.Count;

                // 카메라 자리: 전체(깃발이 다 든 범위) → 가장 많이 간 동 → 그 동에서 깃발이 가장 많은 칸
                var all = new List<Vector2>();
                foreach (var cell in used) all.Add(new Vector2(chX[cell], chY[cell]));
                var allBounds = SiBounds(all);
                var overCentre = allBounds.center;
                var overScale = SiFit(allBounds, logicalW, logicalH, 0.5f, 5200f);
                siOverCentre = overCentre; siOverScale = overScale;
                var focusCells = dongCells.TryGetValue(day.focusCode ?? string.Empty, out var fcells) ? fcells : new List<int>();
                var focusPoints = new List<Vector2>();
                foreach (var cell in focusCells) focusPoints.Add(new Vector2(chX[cell], chY[cell]));
                var focusBounds = focusPoints.Count > 0 ? SiBounds(focusPoints) : allBounds;
                var focusCentre = focusBounds.center;
                var focusScale = Mathf.Min(GuMaxScale * 0.7f, SiFit(focusBounds, logicalW, logicalH, 0.55f, 1500f));
                var perCell = new Dictionary<int, int>();
                foreach (var cell in siCells)
                    if (cell >= 0 && CapitalHexDongOf(cell)?.code == day.focusCode) perCell[cell] = perCell.TryGetValue(cell, out var c) ? c + 1 : 1;
                siFocusCell = -1;
                var most = 0;
                foreach (var pair in perCell) if (pair.Value > most) { most = pair.Value; siFocusCell = pair.Key; }
                if (siFocusCell < 0 && focusCells.Count > 0) siFocusCell = focusCells[focusCells.Count / 2];
                dr.focusCell = siFocusCell;
                var diveCentre = siFocusCell >= 0 ? new Vector2(chX[siFocusCell], chY[siFocusCell]) : focusCentre;
                var diveScale = GuMaxScale;

                // 1 · 2 · 3) 구 지도: 게임 시간과 상관없는 장면 시각으로 프레임마다 그린다
                siOn = true;
                siWhite = 0f;
                siFocusPulse = 0f;
                var total = day.flagSeconds + day.zoomSeconds + day.diveSeconds;
                var frames = 0;
                for (var f = 0; f * step < total; f++)
                {
                    var t = f * step;
                    siTime = t;
                    if (t < day.flagSeconds)
                    {
                        var k = t / day.flagSeconds;
                        siCentre = overCentre;
                        siScale = overScale * (1f + 0.05f * k);
                        dr.mapFrame = f; dr.mapCx = siCentre.x; dr.mapCy = siCentre.y; dr.mapScale = siScale; dr.guiScale = Screen.width / PortraitWidth;
                    }
                    else if (t < day.flagSeconds + day.zoomSeconds)
                    {
                        var k = SiEase((t - day.flagSeconds) / day.zoomSeconds);
                        var from = overScale * 1.05f;
                        siScale = Mathf.Exp(Mathf.Lerp(Mathf.Log(from), Mathf.Log(focusScale), k));
                        siCentre = Vector2.Lerp(overCentre, focusCentre, k);
                        siFocusPulse = Mathf.Clamp01((k - 0.6f) / 0.4f) * (0.75f + 0.25f * Mathf.Sin(t * 9f));
                    }
                    else
                    {
                        var k = SiEase((t - day.flagSeconds - day.zoomSeconds) / day.diveSeconds);
                        siScale = Mathf.Exp(Mathf.Lerp(Mathf.Log(focusScale), Mathf.Log(diveScale), k));
                        siCentre = Vector2.Lerp(focusCentre, diveCentre, k);
                        siFocusPulse = 1f;
                        siWhite = Mathf.Clamp01((k - 0.55f) / 0.45f);
                    }
                    yield return SiShoot(folder, frames++);
                }

                // 4) 동 디오라마 · 쇼츠 촬영 모드
                siWhite = 1f;
                if (!string.IsNullOrEmpty(day.focusCode) && OpenPublicDong(day.focusCode, day.focusName ?? string.Empty, day.focusGu ?? string.Empty))
                {
                    try { SiBuildLabels(day); } catch (Exception exception) { dr.note = "labels: " + exception.Message; siLabels.Clear(); }
                    dr.labels = siLabels.Count;
                    dr.dioramaOpened = true;
                    baseReceipt.pdongOpened = true;
                    var centre = pdTarget;
                    var home = PublicDongHomeDistance;
                    SetPublicDongShorts(true);      // 글씨 · 띠를 숨긴다
                    dr.riderFollowed = pdFollow >= 0;
                    // 동 전체가 보이는 높이에서 천천히 돌며 내려간다(건물 · 길 · 차가 함께 보이게). 기사님 따라가기는 쓰지 않는다.
                    //   가운데는 동 범위의 가운데가 아니라 고른 배달 기사님 자리(산 · 빈 땅이 가운데인 동이 있다 — 신내1동 12-01).
                    var rider = pdFollow;
                    pdFollow = -1;
                    pdTarget = centre;
                    pdYaw = 20f; pdPitch = 52f; pdDistance = home * 0.42f;
                    Time.captureFramerate = fps;
                    for (var warm = 0; warm < fps * 2; warm++) yield return null;      // 차 · 사람이 움직이기 시작하도록 2초(게임 시간)
                    if (rider >= 0 && pdTrafficAgents != null && rider < pdTrafficAgents.Length)
                        centre = new Vector3(pdTrafficAgents[rider].Pos.x, 0f, pdTrafficAgents[rider].Pos.y);
                    // 그날 가게 · 도착이 이 동에 있으면 그 무게중심을 가운데로(12-01 23:28 「어디에 어떠한 건물인지 바로 한 눈에」)
                    var near = home * 0.2f;
                    var far = home * 0.42f;
                    if (SiLabelCentre(out var labelCentre, out var spread))
                    {
                        centre = labelCentre;
                        // 세로 화면은 가로 시야가 좁다 — 가로 시야 반각으로 가게 · 도착 90%가 들어오는 거리를 잰다
                        var cam = dioramaCamera != null ? dioramaCamera : Camera.main;
                        var vHalf = (cam != null ? cam.fieldOfView : 50f) * 0.5f * Mathf.Deg2Rad;
                        var hHalf = Mathf.Atan(Mathf.Tan(vHalf) * Screen.width / (float)Mathf.Max(1, Screen.height));
                        near = Mathf.Clamp(spread / Mathf.Tan(hHalf) * 1.1f, home * 0.18f, home * 0.7f);
                        far = Mathf.Max(far, near * 1.2f);
                    }
                    dr.labelSpread = near;
                    dr.dongShape = siDongShape != null;
                    var dump = new System.Text.StringBuilder($"shape {(siDongShape != null ? siDongShape.code + " " + siDongShape.name : "none")} guDong0 {(guSpace?.dongs != null && guSpace.dongs.Length > 0 ? guSpace.dongs[0].code + " " + guSpace.dongs[0].name : "-")} centre {centre.x:0},{centre.z:0} far {far:0} near {near:0} |");
                    foreach (var label in siLabels) if (label.Kind >= 3) dump.Append($" {label.Text}x{label.Count}@{label.At.x:0},{label.At.z:0}");
                    dr.labelDump = dump.ToString();
                    var dioFrames = Mathf.RoundToInt(day.dioramaSeconds * fps);
                    for (var f = 0; f < dioFrames; f++)
                    {
                        var k = SiEase(f / (float)Mathf.Max(1, dioFrames - 1));
                        pdFollow = -1;
                        pdTarget = centre;
                        pdDistance = Mathf.Lerp(far, near, k);
                        pdPitch = Mathf.Lerp(52f, 38f, k);
                        pdYaw = Mathf.Lerp(20f, 58f, k);
                        if (day.dioFromHour >= 0f && day.dioToHour >= 0f)
                            SiSetClock(SiDate(day), Mathf.Lerp(day.dioFromHour, day.dioToHour, f / (float)Mathf.Max(1, dioFrames - 1)));
                        siWhite = Mathf.Clamp01(1f - f * step / 0.45f);
                        yield return SiShoot(folder, frames++);
                    }
                    if (day.dioFromHour >= 0f) SiClearClock();
                    dr.seenStores = siSeenStores;
                    dr.seenDrops = siSeenDrops;
                    dr.seenNames = siSeenNames;
                    Time.captureFramerate = 0;
                    SetPublicDongShorts(false);
                    ClosePublicDong();
                    siLabels.Clear();
                    for (var frame = 0; frame < 4; frame++) yield return null;
                }
                else dr.note = "diorama not opened";
                if (day.flights != null)
                    for (var fi = 0; fi < day.flights.Length; fi++)
                    {
                        var summary = new List<string>();
                        yield return SiFly(day, day.flights[fi], Path.Combine(root, $"{day.day}-f{fi + 1}"), fps, summary);
                        dr.flights.Add(string.Join(" ", summary));
                    }
                if (day.plantSeconds > 0f)
                {
                    var summary = new List<string>();
                    yield return SiPlant(day, Path.Combine(root, $"{day.day}-plant"), fps, summary);
                    dr.plant = string.Join(" ", summary);
                }
                {      // 12-13 Claude: 하루 주행(SagajeongDispatchShortsDrive.cs) — shorts-drive-request.json이 있을 때만
                    var summary = new List<string>();
                    yield return SdDrive(day, root, fps, summary);
                    if (summary.Count > 0) dr.flights.Add(string.Join(" ", summary));
                }
                if (day.tour != null && day.tour.Length > 0)
                {
                    var summary = new List<string>();
                    yield return SiTour(day, Path.Combine(root, $"{day.day}-tour"), fps, summary);
                    dr.tour = string.Join(" ", summary);
                }
                siOn = false;
                siWhite = 0f;
                dr.frames = frames;
                File.WriteAllText(Path.Combine(root, "shorts-intro-receipt.json"), JsonUtility.ToJson(receipt, true));
            }

            siOn = false;
            siCells = null;
            Time.captureFramerate = 0;
            receipt.finished = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            File.WriteAllText(Path.Combine(root, "shorts-intro-receipt.json"), JsonUtility.ToJson(receipt, true));
            Screen.SetResolution(width, height, mode);
            yield return Until(() => Screen.width > Screen.height, Time.realtimeSinceStartupAsDouble + 8);
        }

        private static float SiEase(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
