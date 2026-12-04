using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Ssalddel.WindowsGame
{
    // 기본 판(1.0) 시험 촬영 (2026-11-19 22:37).
    //  - 디오라마 자료를 뺀 시험 빌드(auto-build-base.cmd)가 구 지도에서 제대로 켜지는지 본다.
    //  - 실행: HongdalSimulation.exe --hongdal-view-proof=<폴더> --hongdal-base
    //    (--hongdal-view-proof가 함께 있어 저장한 회차를 읽지도 쓰지도 않는다. --hongdal-base가 있으면 긴 방향 촬영 대신 이것을 한다.)
    //  - 동네 지도의 길은 기본 판처럼 닫아 둔다. 디오라마를 기다리지 않는다.
    // 화면을 찍고 적을 뿐이다. 규칙을 바꾸지 않는다.
    public sealed partial class SagajeongDispatchView
    {
        internal const string BaseProofFlag = "--hongdal-base";

        [Serializable]
        private sealed class BaseProofReceipt
        {
            public bool passed;
            public string failure = string.Empty;
            public bool stateArrived;
            public bool startedOnGu;
            public bool guReady;
            public bool staysOnGu;
            public bool dioramaDataFound;      // 뺐다면 false여야 한다
            public int dongDataFound;          // 뺐다면 0이어야 한다
            public bool subwayShown;
            public string error = string.Empty;
            public string level = string.Empty;
            public int panelsShot;             // 디오라마 없이 열어 본 창의 수
            public int logErrors;              // 촬영하는 동안 난 오류 · 예외의 수
            public string[] logErrorLines = Array.Empty<string>();      // 처음 12줄(어느 창에서 났는지 앞에 적는다)
            public int hexTiles;               // 타일 지도(2026-11-22): 읽은 타일 수
            public float hexAlpha;             // 사가정역 둘레로 다가갔을 때 타일이 드러난 정도(1이면 다 보임)
            public bool hexCardShown;          // 타일을 고르면 그릇 창이 뜨는가
            public bool capitalReady;          // 수도권 바탕(2026-11-25, SagajeongDispatchCapital.cs)
            public int capitalHexTiles;        // 수도권 육각 타일(공개판, SagajeongDispatchCapitalHex.cs)
            public bool capitalHexCard;
            public bool pdongOpened;           // 공개판 동 디오라마(SagajeongDispatchPublicDong.cs)
            public string pdongFromTile;
            public int opsEntries, opsPeaks, opsMouths;      // 지휘관 판독 층(11-25)
            public bool commanderInPicker;
            public int pdongBuildings;
            public int pdongTrees;
            public int pdSignals, pdPolice, pdWaiting, pdCars, pdPeople, pdCrosswalks, pdYieldPeak, pdUnmarked, pdFollowingCars, pdOneWay, pdRespawned, pdWrongWay, pdJunctionYieldPeak, pdDeliveries;
            public bool pdSynty; public int pdSyntyPeople, pdSyntyCars, pdSyntyDrawn; public string pdSyntyNote = string.Empty;      // Synty 모델(빌드할 때만 실림)      // 공개판 동의 차 · 사람 · 신호(SagajeongDispatchPublicDongTraffic.cs)
            public string pdongSource;
            public int capitalTilesLoaded;
            public float capitalFullMetresPerPoint;
            public int portraitShots;          // 세로 화면(폰)으로 찍은 장 수 (SagajeongDispatchPortrait.cs)
            public int portraitScreenWidth, portraitScreenHeight;
            public string hexDoubleNotice = string.Empty;
            public string dongNotes = string.Empty;      // 「dongs」 골라 찍기: 동마다 수치
            public string focus = string.Empty;      // 골라 찍기 열쇠(비면 전체 촬영)      // 두 번 누르기에 뜬 안내(기본 판은 「다음 판」 안내만)
        }

        private static bool BaseProofRequested =>
            Environment.GetCommandLineArgs().Any(item => item.StartsWith(BaseProofFlag, StringComparison.Ordinal));

        // 공개판 동 디오라마: 정밀판 r2 · 차 · 사람 · 신호 · 경찰관 촬영(12-01). 전체 촬영과 「pdong」만 찍기가 함께 쓴다.
        private IEnumerator ShootPublicDongTraffic(string directory, BaseProofReceipt receipt)
        {
                // 공개 정밀판 r2(12-01): 작은 길 · 차선 · 횡단보도가 보이는가
                for (var frame = 0; frame < 20; frame++) yield return null;
                yield return SaveFrame(directory, "base-34-pdong-r2.png");
                var homeDistance = pdDistance;
                pdYaw = 20f; pdPitch = 46f; pdDistance = 420f; pdTarget = new Vector3(-200f, 0f, 470f);
                for (var frame = 0; frame < 12; frame++) yield return null;
                yield return SaveFrame(directory, "base-35-pdong-r2-close.png");
                // 차 · 사람이 다니는가(12-01): 2초 흘린 뒤 더 가까이
                pdDistance = 190f; pdPitch = 38f;
                yield return new WaitForSecondsRealtime(2f);
                yield return SaveFrame(directory, "base-36-pdong-traffic.png");
                yield return new WaitForSecondsRealtime(1.5f);
                yield return SaveFrame(directory, "base-37-pdong-traffic-later.png");
                // 신호 대기 · 경찰관(12-01 19:44): 경찰관 자리로 가서 줄이 생길 만큼 기다린 뒤
                if (pdPoliceFocus.HasValue)
                {
                    pdTarget = new Vector3(pdPoliceFocus.Value.x, 0f, pdPoliceFocus.Value.y);
                    pdDistance = 120f; pdPitch = 36f; pdYaw = 35f;
                    yield return new WaitForSecondsRealtime(9f);
                    yield return SaveFrame(directory, "base-38-pdong-signal-police.png");
                    pdDistance = 70f;
                    yield return new WaitForSecondsRealtime(4f);
                    yield return SaveFrame(directory, "base-39-pdong-signal-close.png");
                }
                // 횡단보도 · 보행자 보호(12-01 20:55): 사람이 건너는 횡단보도를 찾아가 찍는다
                {
                    var pick = -1;
                    var until = Time.realtimeSinceStartup + 14f;
                    while (Time.realtimeSinceStartup < until && pick < 0)
                    {
                        yield return new WaitForSecondsRealtime(0.25f);
                        receipt.pdYieldPeak = Mathf.Max(receipt.pdYieldPeak, pdYielding);
        receipt.pdJunctionYieldPeak = Mathf.Max(receipt.pdJunctionYieldPeak, pdJunctionYield);
                        for (var c = 0; c < pdCrosses.Length; c++)
                            if (pdCrosses[c].People > 0 && pdCrosses[c].Half > 4f && pdYielding > 0) { pick = c; break; }
                    }
                    if (pick < 0) for (var c = 0; c < pdCrosses.Length; c++) if (pdCrosses[c].People > 0) { pick = c; break; }
                    if (pick >= 0)
                    {
                        pdTarget = new Vector3(pdCrosses[pick].At.x, 0f, pdCrosses[pick].At.y);
                        pdDistance = 62f; pdPitch = 42f; pdYaw = Mathf.Atan2(pdCrosses[pick].Dir.x, pdCrosses[pick].Dir.y) * Mathf.Rad2Deg + 25f;
                        for (var frame = 0; frame < 3; frame++) yield return null;
                        yield return SaveFrame(directory, "base-43-pdong-crosswalk-yield.png");
                        yield return new WaitForSecondsRealtime(2.5f);
                        yield return SaveFrame(directory, "base-44-pdong-crosswalk-later.png");
                    }
                    receipt.pdCrosswalks = pdCrosses.Length; receipt.pdUnmarked = pdUnmarkedCrossings; receipt.pdFollowingCars = pdFollowing; receipt.pdOneWay = pdOneWayPaths; receipt.pdRespawned = pdRespawns; receipt.pdWrongWay = CountWrongWay(); receipt.pdDeliveries = pdDeliveryStops;
                }
                receipt.pdSignals = pdTrafficSignals; receipt.pdPolice = pdTrafficPolice; receipt.pdWaiting = pdTrafficWaiting;
                receipt.pdCars = pdTrafficCars; receipt.pdPeople = pdTrafficPeople;
        }

        // 지금 작업에 필요한 장면만 찍기(12-01 20:01 사용자: 「지금 시점에서 필요한 것만 검사하면 되는데 처음부터 끝까지 전부 검사하니 비효율적」).
        //   실행 인자 --hongdal-proof-focus=<열쇠,…>. 빌드 폴더의 proof-focus.txt에 적으면 auto-build-base.cmd가 넘긴다. 비어 있으면 전체 촬영.
        //   열쇠: pdong(면목7동 디오라마 · 차 · 사람 · 신호) · video(길 선분 ↔ 주행영상 창) · purpose(목적 · 입장 카드) · portrait(세로 화면) · gu(시작 화면만)
        private static string ProofFocus()
        {
            var argument = Environment.GetCommandLineArgs().FirstOrDefault(item => item.StartsWith("--hongdal-proof-focus=", StringComparison.Ordinal));
            return argument == null ? string.Empty : argument.Substring("--hongdal-proof-focus=".Length).Trim().Trim('"').ToLowerInvariant();
        }

        private IEnumerator CaptureFocusedProof(string directory, BaseProofReceipt receipt, string focus)
        {
            var keys = focus.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);
            bool Want(string key) => Array.IndexOf(keys, key) >= 0;
            if (Want("pdong"))
            {
                expansionPanelOpen = false;
                if (OpenPublicDong("1126057000", "면목7동", "중랑구"))
                {
                    receipt.pdongOpened = true;
                    receipt.pdongFromTile = pdongCode;
                    receipt.pdongBuildings = pdongBuildings;
                    receipt.pdongTrees = pdongTrees;
                    receipt.pdongSource = pdongSource ?? string.Empty;
                    yield return ShootPublicDongTraffic(directory, receipt);
                    ClosePublicDong();
                    for (var frame = 0; frame < 4; frame++) yield return null;
                }
            }
            if (Want("video"))
            {
                var keep = stanceKey;
                stanceKey = "rider";
                if (VideoLinksReady)
                {
                    guScale = 0.26f;
                    GoNextVideoCandidate();
                    for (var frame = 0; frame < 30; frame++) yield return null;
                    vlClipAt = Time.unscaledTime - 1.2f;
                    yield return SaveFrame(directory, "base-33-video-links.png");
                    vlSelected = -1;
                }
                stanceKey = keep;
                guManual = false;
            }
            if (Want("purpose"))
            {
                stancePickerOpen = true;
                for (var frame = 0; frame < 6; frame++) yield return null;
                yield return SaveFrame(directory, "base-31-stance-picker.png");
                purposePick = "road";
                for (var frame = 0; frame < 6; frame++) yield return null;
                yield return SaveFrame(directory, "base-31b-purpose-road.png");
                purposePick = null;
                stancePickerOpen = false;
            }
            if (Want("shorts"))      // 쇼츠 촬영: 글씨 없이 배달 기사님 따라가기 · 세로 화면
            {
                expansionPanelOpen = false;
                if (OpenPublicDong("1126057000", "면목7동", "중랑구"))
                {
                    receipt.pdongOpened = true;
                    SetPublicDongShorts(true);
                    yield return new WaitForSecondsRealtime(5f);
                    yield return SaveFrame(directory, "base-40-shorts-follow.png");
                    yield return new WaitForSecondsRealtime(6f);
                    yield return SaveFrame(directory, "base-41-shorts-follow-later.png");
                    // 신호 대기 중인 배달 기사님을 찾아가 본다(최대 20초)
                    {
                        var held = -1;
                        var until = Time.realtimeSinceStartup + 20f;
                        while (Time.realtimeSinceStartup < until && held < 0)
                        {
                            yield return new WaitForSecondsRealtime(0.3f);
                            for (var k = 0; k < pdTrafficCars; k++)
                                if (pdTrafficAgents[k].Type == 1 && pdTrafficAgents[k].Hold) { held = k; break; }
                        }
                        if (held >= 0)
                        {
                            pdFollow = held;
                            pdDistance = 26f; pdPitch = 28f;
                            yield return new WaitForSecondsRealtime(2.5f);
                            yield return SaveFrame(directory, "base-45-shorts-bike-waiting.png");
                        }
                        if (pdPoliceFocus.HasValue)
                        {
                            pdFollow = -1;
                            pdTarget = new Vector3(pdPoliceFocus.Value.x, 0f, pdPoliceFocus.Value.y);
                            pdDistance = 24f; pdPitch = 24f; pdYaw += 150f;
                            for (var frame = 0; frame < 6; frame++) yield return null;
                            yield return SaveFrame(directory, "base-46-shorts-police.png");
                            PickFollowRider();
                        }
                    }
                    int width = Screen.width, height = Screen.height;
                    Screen.SetResolution(540, 960, FullScreenMode.Windowed);
                    yield return Until(() => Screen.width < Screen.height, Time.realtimeSinceStartupAsDouble + 8);
                    yield return new WaitForSecondsRealtime(3f);
                    yield return SaveFrame(directory, "base-42-shorts-portrait.png");
                    Screen.SetResolution(width, height, FullScreenMode.Windowed);
                    yield return Until(() => Screen.width > Screen.height, Time.realtimeSinceStartupAsDouble + 8);
                    receipt.pdCars = pdTrafficCars; receipt.pdPeople = pdTrafficPeople; receipt.pdWaiting = pdTrafficWaiting;
                    receipt.pdSynty = pdSyntyReady; receipt.pdSyntyPeople = pdSyntyPeople?.Length ?? 0; receipt.pdSyntyCars = pdSyntyCars?.Length ?? 0; receipt.pdSyntyDrawn = pdSyntyDrawn; receipt.pdSyntyNote = pdSyntyNote;
                    ClosePublicDong();
                    for (var frame = 0; frame < 4; frame++) yield return null;
                }
            }
            // 배달쇼츠 첫머리(12-01 21:21): 구 지도 깃발 → 동 칸 → 동 디오라마 녹화 (SagajeongDispatchShortsIntro.cs)
            if (Want("intro")) yield return CaptureShortsIntro(directory, receipt);
            if (Want("dongs"))      // 다른 구의 동도 열어 본다(12-01 21:48): 동대문 · 노원 · 광진 한 동씩 — 전체 · 큰길 가까이
            {
                var others = new[] { ("1123060000", "답십리1동", "동대문구"), ("1135067000", "상계5동", "노원구"), ("1121571000", "화양동", "광진구") };
                var notes = new System.Text.StringBuilder();
                foreach (var (code, name, district) in others)
                {
                    expansionPanelOpen = false;
                    if (!OpenPublicDong(code, name, district)) { notes.Append(name).Append(" 못 엶 · "); continue; }
                    receipt.pdongOpened = true;
                    for (var frame = 0; frame < 20; frame++) yield return null;
                    yield return SaveFrame(directory, $"base-50-{code}-whole.png");
                    yield return new WaitForSecondsRealtime(6f);
                    var spot = pdPoliceFocus ?? Vector2.zero;
                    pdTarget = new Vector3(spot.x, 0f, spot.y);
                    pdDistance = 110f; pdPitch = 40f; pdYaw = 30f;
                    yield return new WaitForSecondsRealtime(3f);
                    yield return SaveFrame(directory, $"base-51-{code}-road.png");
                    notes.Append($"{name} 차 {pdTrafficCars} 사람 {pdTrafficPeople} 신호 {pdTrafficSignals} 횡단 {pdCrosses.Length} 역주행 {CountWrongWay()} · ");
                    ClosePublicDong();
                    for (var frame = 0; frame < 4; frame++) yield return null;
                }
                receipt.dongNotes = notes.ToString();
            }
            if (Want("audit") || Want("auditb") || Want("audit1"))      // 네 구 65개 동 전수 점검(12-01 23:29 「3시간 동안 정밀하게」): 동마다 위에서 한 장 + 수치 한 줄(audit.tsv)
            {
                var table = new System.Text.StringBuilder();
                var errorsBefore = receipt.logErrors;
                var auditRow = 0; var auditSkip = Want("auditb") ? 22 : 0;      // auditb: 23번째 동(장안1동)부터
                foreach (var row in PdAuditDongs.Split(';'))
                {
                    if (auditRow++ < auditSkip) continue;
                    if (Want("audit1") && !row.StartsWith("1126061000")) continue;      // audit1: 중화2동만
                    var cell = row.Split(',');
                    expansionPanelOpen = false;
                    var before = receipt.logErrors;
                    if (!OpenPublicDong(cell[0], cell[1], cell[2])) { table.Append(cell[0]).Append('\t').Append(cell[1]).Append("\tnot-opened\n"); continue; }
                    receipt.pdongOpened = true;
                    for (var frame = 0; frame < 12; frame++) yield return null;
                    yield return SaveFrame(directory, $"audit-{cell[0]}.png");
                    yield return new WaitForSecondsRealtime(5f);
                    table.Append(cell[0]).Append('\t').Append(cell[1]).Append('\t').Append(cell[2]).Append("\tbuildings\t").Append(pdongBuildings).Append('\t').Append(PdAuditNote()).Append("\terrors\t").Append(receipt.logErrors - before).Append("\twrongNote\t").Append(PdWrongNote()).Append('\n');
                    ClosePublicDong();
                    for (var frame = 0; frame < 3; frame++) yield return null;
                    System.IO.File.WriteAllText(System.IO.Path.Combine(directory, "audit.tsv"), table.ToString());
                }
                receipt.dongNotes = $"audit errors {receipt.logErrors - errorsBefore}";
            }
            var seoulPart = 0; for (var part = 1; part <= 9; part++) if (Want("audits" + part)) seoulPart = part;
            var subsetPart = 0; for (var part = 1; part <= 9; part++) if (Want("auditsub" + part)) { seoulPart = part; subsetPart = part; }      // 12-03: 바뀐 동만(hongdal-audit-subset.txt)      // 12-02 경기 · 인천까지: 140동씩 나눠 audits1 ~ audits9
            if (seoulPart > 0)      // 정밀판 전수 점검(12-02 13:38 「나머지 구 · 동도 고도화」): 목록을 140동씩 나눠 한 번에 한 묶음(확인 시간 1,200초 안)
            {
                var seoulList = subsetPart > 0 ? PdPreciseList("hongdal-audit-subset.txt") : PdPreciseList();
                var seoulTable = new System.Text.StringBuilder();
                var seoulErrors = receipt.logErrors;
                int seoulFrom = System.Math.Min(seoulList.Length, (seoulPart - 1) * 140), seoulTo = System.Math.Min(seoulList.Length, seoulPart * 140);
                for (var seoulIndex = seoulFrom; seoulIndex < seoulTo; seoulIndex++)
                {
                    var seoulCell = seoulList[seoulIndex].Split(',');
                    if (seoulCell.Length < 3) continue;
                    expansionPanelOpen = false;
                    var seoulBefore = receipt.logErrors;
                    if (!OpenPublicDong(seoulCell[0], seoulCell[1], seoulCell[2])) { seoulTable.Append(seoulCell[0]).Append('\t').Append(seoulCell[1]).Append("\tnot-opened\n"); continue; }
                    receipt.pdongOpened = true;
                    for (var frame = 0; frame < 12; frame++) yield return null;
                    yield return SaveFrame(directory, $"audit-{seoulCell[0]}.png");
                    yield return new WaitForSecondsRealtime(4f);
                    seoulTable.Append(seoulCell[0]).Append('\t').Append(seoulCell[1]).Append('\t').Append(seoulCell[2]).Append("\tbuildings\t").Append(pdongBuildings).Append('\t').Append(PdAuditNote()).Append("\terrors\t").Append(receipt.logErrors - seoulBefore).Append("\twrongNote\t").Append(PdWrongNote()).Append('\n');
                    ClosePublicDong();
                    for (var frame = 0; frame < 3; frame++) yield return null;
                    System.IO.File.WriteAllText(System.IO.Path.Combine(directory, "audit.tsv"), seoulTable.ToString());
                }
                receipt.dongNotes = $"audit part {seoulPart} rows {seoulTo - seoulFrom} errors {receipt.logErrors - seoulErrors}";
            }
            if (Want("stops4"))      // 12-03 실제 버스정류장 · 건널목 신호 확인: 네 동에서 첫 정류장 곁을 가까이(정류장 · 버스) + 건널목 신호 하나
            {
                var stopNotes = new System.Text.StringBuilder();
                foreach (var (stopCode, stopName, stopGu) in new[] { ("1126057000", "면목7동", "중랑구"), ("1168064000", "역삼1동", "강남구"), ("4111573000", "인계동", "수원시팔달구"), ("4113558000", "서현1동", "성남시분당구") })
                {
                    expansionPanelOpen = false;
                    if (!OpenPublicDong(stopCode, stopName, stopGu)) { stopNotes.Append(stopName).Append(" 못 엶 | "); continue; }
                    receipt.pdongOpened = true;
                    yield return new WaitForSecondsRealtime(4f);
                    stopNotes.Append($"{stopName} {PdAuditNote().Replace('\t', ' ')} | ");
                    if (pdBusStopList.Count > 0)
                    {
                        var first = pdBusStopList[pdBusStopList.Count / 2];
                        var spot = PdTrafficPoint(pdTrafficPaths[first.Path], first.S, first.Forward, 0f, out _);
                        pdTarget = new Vector3(spot.x, 0f, spot.y); pdDistance = 38f; pdPitch = 38f; pdYaw = 25f;
                        yield return new WaitForSecondsRealtime(6f);
                        yield return SaveFrame(directory, $"stop-{stopCode}-a.png");
                    }
                    for (var crossIndex = 0; pdCrossMid != null && crossIndex < pdCrossMid.Length; crossIndex++)
                    {
                        if (!pdCrossMid[crossIndex]) continue;
                        pdTarget = new Vector3(pdCrosses[crossIndex].At.x, 0f, pdCrosses[crossIndex].At.y); pdDistance = 34f; pdPitch = 42f; pdYaw = 60f;
                        yield return new WaitForSecondsRealtime(4f);
                        yield return SaveFrame(directory, $"stop-{stopCode}-b.png");
                        break;
                    }
                    ClosePublicDong();
                    for (var frame = 0; frame < 4; frame++) yield return null;
                }
                receipt.dongNotes = stopNotes.ToString();
            }
            if (Want("clip"))      // 움직임 확인용 짧은 영상(12-01 22:18): 쇼츠 세로 화면을 초당 24장으로 7초 찍는다(clip-000.png …). 합치기는 밖에서.
            {
                expansionPanelOpen = false;
                if (OpenPublicDong("1126057000", "면목7동", "중랑구"))
                {
                    receipt.pdongOpened = true;
                    int width = Screen.width, height = Screen.height;
                    Screen.SetResolution(540, 960, FullScreenMode.Windowed);
                    yield return Until(() => Screen.width < Screen.height, Time.realtimeSinceStartupAsDouble + 8);
                    SetPublicDongShorts(true);
                    yield return new WaitForSecondsRealtime(4f);
                    Time.captureFramerate = 24;
                    receipt.dongNotes = PdFollowNote();
                    for (var shot = 0; shot < 168; shot++) yield return SaveFrame(directory, $"clip-{shot:000}.png");
                    receipt.dongNotes += " | " + PdFollowNote();
                    Time.captureFramerate = 0;
                    Screen.SetResolution(width, height, FullScreenMode.Windowed);
                    yield return Until(() => Screen.width > Screen.height, Time.realtimeSinceStartupAsDouble + 8);
                    ClosePublicDong();
                    for (var frame = 0; frame < 4; frame++) yield return null;
                }
            }
            if (Want("clip4") || Want("close4") || Want("closeb") || Want("clipb") || Want("closeall") || Want("closes"))      // 구마다 대표 동(12-02 00:00): clip4 = 쇼츠 세로 7초씩(clip-<코드>-000.png), close4 = 큰길 가까이 두 장씩
            {
                var four = new[] { ("1126057000", "면목7동", "중랑구"), ("1123060000", "답십리1동", "동대문구"), ("1121571000", "화양동", "광진구"), ("1135067000", "상계5동", "노원구") };
                if (Want("closeb") || Want("clipb"))      // 다른 동 열두 곳(구마다 셋)
                    four = new[] { ("1121587000", "구의3동", "광진구"), ("1121584000", "자양3동", "광진구"), ("1121574000", "중곡1동", "광진구"), ("1123070500", "청량리동", "동대문구"), ("1123065000", "장안1동", "동대문구"), ("1123074000", "이문1동", "동대문구"),
                                   ("1126059000", "상봉2동", "중랑구"), ("1126065500", "망우본동", "중랑구"), ("1126068000", "신내1동", "중랑구"), ("1135059500", "공릉1동", "노원구"), ("1135058000", "월계3동", "노원구"), ("1135070000", "상계8동", "노원구") };
                if (Want("closeall"))      // 65개 동 모두 가까이 두 장씩
                {
                    var rows = PdAuditDongs.Split(';'); four = new (string, string, string)[rows.Length];
                    for (var k = 0; k < rows.Length; k++) { var cell = rows[k].Split(','); four[k] = (cell[0], cell[1], cell[2]); }
                }
                if (Want("closes"))      // 서울 정밀판(12-02): 구마다 대표 동 하나(hongdal-precise-dongs.txt 넷째 칸 rep)
                {
                    var picked = new System.Collections.Generic.List<(string, string, string)>();
                    foreach (var line in PdPreciseList()) { var cell = line.Split(','); if (cell.Length >= 4 && cell[3].Trim() == "rep") picked.Add((cell[0], cell[1], cell[2])); }
                    four = picked.ToArray();
                }
                var notes = new System.Text.StringBuilder();
                foreach (var (code, name, district) in four)
                {
                    expansionPanelOpen = false;
                    if (!OpenPublicDong(code, name, district)) { notes.Append(name).Append(" 못 엶 | "); continue; }
                    receipt.pdongOpened = true;
                    if (Want("close4") || Want("closeb") || Want("closeall") || Want("closes"))
                    {
                        yield return new WaitForSecondsRealtime(5f);
                        var spot = pdPoliceFocus ?? Vector2.zero;
                        pdTarget = new Vector3(spot.x, 0f, spot.y);
                        pdDistance = 70f; pdPitch = 50f; pdYaw = 30f;
                        yield return new WaitForSecondsRealtime(1.5f);
                        yield return SaveFrame(directory, $"close-{code}-a.png");
                        if (!Want("closeall"))
                        {
                            pdDistance = 42f; pdPitch = 33f; pdYaw = 120f;
                            yield return new WaitForSecondsRealtime(2.5f);
                            yield return SaveFrame(directory, $"close-{code}-b.png");
                        }
                        pdDistance = 150f; pdPitch = 62f; pdYaw = 0f;
                        yield return new WaitForSecondsRealtime(2.5f);
                        yield return SaveFrame(directory, $"close-{code}-c.png");
                        notes.Append($"{name} {PdAuditNote().Replace('\t', ' ')} | ");
                    }
                    if (Want("clip4") || Want("clipb"))
                    {
                        int width = Screen.width, height = Screen.height;
                        Screen.SetResolution(540, 960, FullScreenMode.Windowed);
                        yield return Until(() => Screen.width < Screen.height, Time.realtimeSinceStartupAsDouble + 8);
                        SetPublicDongShorts(true);
                        yield return new WaitForSecondsRealtime(4f);
                        Time.captureFramerate = 24;
                        notes.Append(name).Append(' ').Append(PdFollowNote());
                        for (var shot = 0; shot < 240; shot++) yield return SaveFrame(directory, $"clip-{code}-{shot:000}.png");      // 10초
                        notes.Append(" → ").Append(PdFollowNote()).Append(" | ");
                        Time.captureFramerate = 0;
                        SetPublicDongShorts(false);
                        Screen.SetResolution(width, height, FullScreenMode.Windowed);
                        yield return Until(() => Screen.width > Screen.height, Time.realtimeSinceStartupAsDouble + 8);
                    }
                    ClosePublicDong();
                    for (var frame = 0; frame < 4; frame++) yield return null;
                }
                receipt.dongNotes = notes.ToString();
            }
            if (Want("portrait")) yield return CapturePortraitProof(directory, receipt);
        }

        private IEnumerator CaptureBaseProof(string directory)
        {
            Directory.CreateDirectory(directory);
            var receipt = new BaseProofReceipt();
            // 앞 촬영이 끝에 남긴 세로 창(468×1014)을 Unity가 기억해 다음 실행이 세로로 뜨는 일이 있다: 가로로 되돌리고 찍는다.
            if (Screen.width < Screen.height)
            {
                Screen.SetResolution(1600, 900, FullScreenMode.Windowed);
                yield return Until(() => Screen.width > Screen.height, Time.realtimeSinceStartupAsDouble + 8);
            }
            dongMapOpen = 판Policy.동지도;
            yield return Until(() => state != null && pending == null, Time.realtimeSinceStartupAsDouble + 60);
            receipt.stateArrived = state != null;
            yield return Until(() => baseEditionStarted && GuMapVisible, Time.realtimeSinceStartupAsDouble + 30);
            for (var frame = 0; frame < 20; frame++) yield return null;
            receipt.startedOnGu = mapLevel == MapLevel.District;
            receipt.guReady = GuReady;
            receipt.subwayShown = EnsureSubwayGu() != null;
            receipt.dioramaDataFound = Resources.Load<TextAsset>("hongdal-diorama") != null;
            receipt.dongDataFound = Resources.LoadAll<TextAsset>(string.Empty).Count(asset => asset != null && asset.name.StartsWith("hongdal-dong-", StringComparison.Ordinal));
            yield return SaveFrame(directory, "base-01-start.png");

            // 동네 지도로 데려가던 길을 불러도 구 지도에 머무는가
            ReturnToDong();
            for (var frame = 0; frame < 10; frame++) yield return null;
            receipt.staysOnGu = mapLevel == MapLevel.District;
            yield return SaveFrame(directory, "base-02-stays-gu.png");

            // 조금 흐른 뒤(주문 · 기사 빛이 도는 모습)
            yield return new WaitForSecondsRealtime(4f);
            yield return SaveFrame(directory, "base-03-after-4s.png");

            // 남겨 둔 창을 디오라마 없이 하나씩 열어 본다. 오류 · 예외는 세어 적는다(창 이름과 함께).
            var problems = new System.Collections.Generic.List<string>();
            var scene = "시작";
            void Watch(string condition, string stack, LogType type)
            {
                if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
                receipt.logErrors++;
                if (problems.Count < 12) problems.Add("[" + scene + "] " + condition.Split('\n')[0]);
            }
            Application.logMessageReceived += Watch;
            var focus = ProofFocus();
            receipt.focus = focus;
            if (focus.Length > 0)
            {
                scene = "골라 찍기 " + focus;
                yield return CaptureFocusedProof(directory, receipt, focus);
                goto finish;
            }
            var panels = new (string File, string Name, Action Open, Action Close)[]
            {
                ("base-04-riders.png", "기사 운영", () => { SelectExpansion(0); DongDeskShortcut(0); }, () => expansionPanelOpen = false),
                ("base-05-food.png", "음식점", () => { SelectExpansion(1); DongDeskShortcut(1); }, () => expansionPanelOpen = false),
                ("base-06-franchise.png", "가맹점", () => { SelectExpansion(2); DongDeskShortcut(2); }, () => expansionPanelOpen = false),
                ("base-07-store.png", "창고·화물", () => { SelectExpansion(3); DongDeskShortcut(3); }, () => expansionPanelOpen = false),
                ("base-08-desk.png", "배차 보기", ToggleDesk, () => { if (showDesk) ToggleDesk(); }),
                ("base-09-settings.png", "설정", ToggleSettings, () => { if (settingsOpen) ToggleSettings(); }),
                ("base-10-report.png", "오늘 결산", ToggleDailyReport, () => { if (dailyReportOpen) ToggleDailyReport(); }),
                ("base-11-ledger.png", "플랫폼 장부", 플랫폼장부열기, () => 플랫폼장부열림 = false),
                ("base-12-status.png", "운영 현황", () => sidePanelsOpen = true, () => sidePanelsOpen = false),
            };
            foreach (var panel in panels)
            {
                scene = panel.Name;
                try { panel.Open(); }
                catch (Exception exception) { receipt.logErrors++; if (problems.Count < 12) problems.Add("[" + scene + "] 열기: " + exception.Message); }
                for (var frame = 0; frame < 8; frame++) yield return null;
                yield return SaveFrame(directory, panel.File);
                try { panel.Close(); }
                catch (Exception exception) { receipt.logErrors++; if (problems.Count < 12) problems.Add("[" + scene + "] 닫기: " + exception.Message); }
                for (var frame = 0; frame < 4; frame++) yield return null;
                receipt.panelsShot++;
            }

            // 운영을 시작하고, 순회를 눌러 본다(동네 지도로 데려가던 흐름).
            scene = "운영 시작";
            if (state != null && pending == null && !running) BeginRound();
            yield return new WaitForSecondsRealtime(4f);
            yield return SaveFrame(directory, "base-13-running.png");
            scene = "순회";
            try { PressCycle(); }
            catch (Exception exception) { receipt.logErrors++; if (problems.Count < 12) problems.Add("[" + scene + "] " + exception.Message); }
            for (var frame = 0; frame < 10; frame++) yield return null;
            yield return SaveFrame(directory, "base-14-cycle.png");
            receipt.staysOnGu = receipt.staysOnGu && mapLevel == MapLevel.District;
            // 역 거점의 칸(행정동, 2026-11-20): 사가정역을 고르고 그 자리로 다가가 본다.
            scene = "역 칸";
            if (EnsureSubwayGu() != null && GuReady)
            {
                expansionPanelOpen = false;
                var home = 이어지는지도Policy.구미터(127.088502, 37.580912, guSpace.west, guSpace.south);
                ZoomGu(0.16f, GuPoint(home.x, home.y));
                guOrigin += new Vector2(Field.width * 0.5f, Field.height * 0.5f) - GuPoint(home.x, home.y);
                ClampGu();
                guManual = true;
                guStation = "사가정역";
                for (var frame = 0; frame < 10; frame++) yield return null;
                yield return SaveFrame(directory, "base-15-station-cells.png");
                guStation = "회기역";
                var hoegi = 이어지는지도Policy.구미터(127.0577, 37.5897, guSpace.west, guSpace.south);
                guOrigin += new Vector2(Field.width * 0.5f, Field.height * 0.5f) - GuPoint(hoegi.x, hoegi.y);
                ClampGu();
                for (var frame = 0; frame < 10; frame++) yield return null;
                yield return SaveFrame(directory, "base-16-station-cells-hoegi.png");
                guStation = null;
            }
            // 타일 지도(구와 동 사이 겹, 2026-11-22): 사가정역 둘레로 다가가 타일을 보고, 한 칸을 골라 그릇 창을 열고, 두 번 눌러 본다.
            // 기본 판은 동 지도가 닫혀 있어 두 번 누르기는 안내만 하고 구 지도에 머물러야 한다(SagajeongDispatchHexTiles.cs).
            scene = "타일 지도";
            if (GuReady && EnsureHexTiles() != null)
            {
                expansionPanelOpen = false;
                guStation = null;
                receipt.hexTiles = hexPack.tiles.Length;
                var stationTile = HexInfluenceTile(out _);
                if (stationTile >= 0)
                {
                    PlaceGuOnHex(hexPack.tiles[stationTile], 0.24f);
                    for (var frame = 0; frame < 10; frame++) yield return null;
                    receipt.hexAlpha = HexTilesAlpha;
                    yield return SaveFrame(directory, "base-17-tiles.png");
                    var pick = HexNearestOfKind(stationTile, 8, 2);      // 가까운 번화가 칸(없으면 역 칸)
                    hexSelected = pick;
                    for (var frame = 0; frame < 6; frame++) yield return null;
                    receipt.hexCardShown = HexCardVisible;
                    yield return SaveFrame(directory, "base-18-tile-card.png");
                    OpenHexTileDong(pick);
                    for (var frame = 0; frame < 6; frame++) yield return null;
                    receipt.hexDoubleNotice = hexNoticeShown ?? string.Empty;
                    receipt.staysOnGu = receipt.staysOnGu && mapLevel == MapLevel.District;
                    yield return SaveFrame(directory, "base-19-tile-double.png");
                    if (PublicDongOpen)      // 기본 판도 이제 공개판 디오라마로 들어간다 → 닫고 이어서 찍는다
                    {
                        receipt.pdongFromTile = pdongCode;
                        yield return ShootPublicDongTraffic(directory, receipt);
                        ClosePublicDong();
                        for (var frame = 0; frame < 4; frame++) yield return null;
                    }
                    hexSelected = -1;
                    PlaceGuOnHex(hexPack.tiles[stationTile], 0.32f);      // 가장 가까운 쪽: 칸마다 성격 이름
                    for (var frame = 0; frame < 8; frame++) yield return null;
                    yield return SaveFrame(directory, "base-20-tiles-near.png");
                    PlaceGuOnHex(hexPack.tiles[stationTile], 0.19f);      // 떠오르는 중간(구 지도와 겹친 모습)
                    for (var frame = 0; frame < 8; frame++) yield return null;
                    yield return SaveFrame(directory, "base-21-tiles-fade.png");
                }
            }

            // 수도권 바탕(2026-11-25): 가장 넓게 · 수원 둘레 · 인천 둘레 (SagajeongDispatchCapital.cs)
            scene = "수도권";
            receipt.capitalReady = CapitalReady;
            if (receipt.capitalReady && GuReady)
            {
                expansionPanelOpen = false;
                hexSelected = -1;
                guStation = null;
                receipt.capitalFullMetresPerPoint = 1f / Mathf.Max(0.000001f, GuFullScale);
                var spots = new (string File, double Lon, double Lat, float Scale)[]
                {
                    ("base-22-capital-all.png", 127.1, 37.6, GuFullScale),
                    ("base-23-capital-suwon.png", 127.03, 37.27, 0.06f),
                    ("base-24-capital-incheon.png", 126.70, 37.46, 0.03f),
                    ("base-25-capital-edge-gu.png", 127.15, 37.60, 0.09f),
                    ("base-29-nation-busan.png", 129.06, 35.16, 0.035f),      // 전국 바탕(있을 때): 부산 · 제주
                    ("base-30-nation-jeju.png", 126.55, 33.38, 0.012f),
                };
                foreach (var spot in spots)
                {
                    var at = 이어지는지도Policy.구미터(spot.Lon, spot.Lat, guSpace.west, guSpace.south);
                    guScale = Mathf.Max(GuFullScale, spot.Scale);
                    guOrigin = new Vector2(Field.width * 0.5f - at.x * guScale, Field.height * 0.5f - (guSpace.height - at.y) * guScale);
                    guManual = true;
                    ClampGu();
                    for (var frame = 0; frame < 40; frame++) yield return null;      // 조각을 프레임마다 몇 개씩 읽는다
                    yield return SaveFrame(directory, spot.File);
                }
                receipt.capitalTilesLoaded = capitalTiles.Count;
                // 수도권 칸 → 두 번 누르기 → 공개판 동 디오라마 (수원 행궁동 둘레)
                if (EnsureCapitalHex())
                {
                    receipt.capitalHexTiles = capitalHexCount;
                    var at = 이어지는지도Policy.구미터(127.0136, 37.2826, guSpace.west, guSpace.south);
                    guScale = 0.12f;
                    guOrigin = new Vector2(Field.width * 0.5f - at.x * guScale, Field.height * 0.5f - (guSpace.height - at.y) * guScale);
                    ClampGu();
                    for (var frame = 0; frame < 30; frame++) yield return null;
                    chSelected = CapitalHexAt(new Vector2(at.x, at.y));
                    for (var frame = 0; frame < 6; frame++) yield return null;
                    receipt.capitalHexCard = CapitalHexCardVisible;
                    yield return SaveFrame(directory, "base-26-capital-hex.png");
                    if (chSelected >= 0) OpenCapitalHexDong(chSelected);
                    for (var frame = 0; frame < 30; frame++) yield return null;
                    receipt.pdongOpened = PublicDongOpen;
                    receipt.pdongBuildings = pdongBuildings;
                    receipt.pdongTrees = pdongTrees;
                    receipt.pdongSource = pdongSource ?? string.Empty;
                    yield return SaveFrame(directory, "base-27-pdong.png");
                    if (PublicDongOpen)
                    {
                        pdYaw = 140f; pdPitch = 34f; pdDistance *= 0.42f;
                        for (var frame = 0; frame < 10; frame++) yield return null;
                        yield return SaveFrame(directory, "base-28-pdong-close.png");
                        ClosePublicDong();
                        for (var frame = 0; frame < 4; frame++) yield return null;
                    }
                    // 전국 칸 → 부산 중앙동(PC 굽기 폴더가 있을 때, 2026-11-25)
                    var busan = 이어지는지도Policy.구미터(129.0335, 35.1036, guSpace.west, guSpace.south);
                    guScale = 0.12f;
                    guOrigin = new Vector2(Field.width * 0.5f - busan.x * guScale, Field.height * 0.5f - (guSpace.height - busan.y) * guScale);
                    ClampGu();
                    for (var frame = 0; frame < 30; frame++) yield return null;
                    chSelected = CapitalHexAt(new Vector2(busan.x, busan.y));
                    for (var frame = 0; frame < 6; frame++) yield return null;
                    yield return SaveFrame(directory, "base-31-nation-hex-busan.png");
                    if (chSelected >= 0) OpenCapitalHexDong(chSelected);
                    for (var frame = 0; frame < 30; frame++) yield return null;
                    if (PublicDongOpen)
                    {
                        yield return SaveFrame(directory, "base-32-pdong-busan.png");
                        ClosePublicDong();
                        for (var frame = 0; frame < 4; frame++) yield return null;
                    }
                    chSelected = -1;
                }
                // 길 선분 ↔ 주행영상(PC 내부판, 2026-12-01): 확정 구간이 있는 선분을 고르고 영상 창을 연다 (SagajeongDispatchVideoLinks.cs)
                var keepVideoStance = stanceKey;
                stanceKey = "rider";      // 「배달 · 길」 목적: 게임 판은 숨고 길 선분이 보인다
                if (VideoLinksReady)
                {
                    guScale = 0.26f;
                    GoNextVideoCandidate();      // 「다음 후보」와 같은 길: 볼 만한 후보 선분으로 옮기고 창을 연다
                    for (var frame = 0; frame < 30; frame++) yield return null;
                    vlClipAt = Time.unscaledTime - 1.2f;      // 장면 넘겨 보기가 몇 장 지난 모습
                    yield return SaveFrame(directory, "base-33-video-links.png");
                    vlSelected = -1;
                }
                stanceKey = keepVideoStance;
                guManual = false;
            }

            // 지휘관 입장 · 판독 층(2026-11-25, SagajeongDispatchOpsRead.cs): 입장 카드(아홉 장) → 면목3·8동(사가정역) 작전 지도
            scene = "지휘관";
            {
                var keepStance = stanceKey;
                receipt.commanderInPicker = Array.Exists(Stances, item => item.Key == "commander" && item.Info?.package != null);
                stancePickerOpen = true;
                for (var frame = 0; frame < 6; frame++) yield return null;
                yield return SaveFrame(directory, "base-31-stance-picker.png");      // 1단계: 목적 고르기(12-01)
                purposePick = "road";
                for (var frame = 0; frame < 4; frame++) yield return null;
                yield return SaveFrame(directory, "base-31b-purpose-road.png");      // 2단계: 배달 · 길의 입장 카드
                purposePick = null;
                stancePickerOpen = false;
                stanceKey = "commander";
                if (OpenPublicDong("1126057500", "면목3·8동", "중랑구"))
                {
                    for (var frame = 0; frame < 30; frame++) yield return null;
                    receipt.opsEntries = opsEntries.Count;
                    receipt.opsPeaks = opsPeaks.Count;
                    receipt.opsMouths = opsMouths;
                    yield return SaveFrame(directory, "base-32-commander-ops.png");
                    pdPitch = 64f; pdDistance *= 0.62f;
                    for (var frame = 0; frame < 10; frame++) yield return null;
                    yield return SaveFrame(directory, "base-33-commander-near.png");
                    ClosePublicDong();
                    for (var frame = 0; frame < 4; frame++) yield return null;
                }
                stanceKey = keepStance;
            }

            // 세로 화면(폰): 입장으로 자료 보기(2026-11-25, SagajeongDispatchPortrait.cs)
            scene = "세로 화면";
            yield return CapturePortraitProof(directory, receipt);

            finish:
            Application.logMessageReceived -= Watch;
            receipt.logErrorLines = problems.ToArray();

            receipt.level = mapLevel.ToString();
            receipt.error = error ?? string.Empty;
            receipt.passed = receipt.stateArrived && receipt.startedOnGu && receipt.guReady && receipt.staysOnGu && string.IsNullOrEmpty(receipt.error) &&
                receipt.hexTiles > 0 && receipt.hexCardShown && receipt.hexAlpha > 0.9f;
            if (receipt.focus.Length > 0)      // 골라 찍기: 시작 화면이 뜨고, 오류가 없고, 고른 장면이 열렸으면 통과
                receipt.passed = receipt.stateArrived && receipt.guReady && string.IsNullOrEmpty(receipt.error) &&
                    (!(receipt.focus.Contains("pdong") || receipt.focus.Contains("shorts") || receipt.focus.Contains("dongs") || receipt.focus.Contains("clip") || receipt.focus.Contains("audit") || receipt.focus.Contains("close4") || receipt.focus.Contains("closeb") || receipt.focus.Contains("clipb") || receipt.focus.Contains("closeall") || receipt.focus.Contains("closes") || receipt.focus.Contains("stops4")) || receipt.pdongOpened);
            if (!receipt.passed)
                receipt.failure = !receipt.stateArrived ? "게임 상태가 오지 않았습니다." : !receipt.guReady ? "구 지도 자료가 열리지 않았습니다." :
                    !receipt.startedOnGu ? "구 지도에서 시작하지 않았습니다." : !receipt.staysOnGu ? "동네 지도 요청에 구 지도를 떠났습니다." :
                    receipt.hexTiles == 0 ? "타일 지도 팩을 읽지 못했습니다." : !(receipt.hexCardShown && receipt.hexAlpha > 0.9f) ? "타일 지도나 그릇 창이 보이지 않았습니다." :
                    "오류: " + receipt.error;
            File.WriteAllText(Path.Combine(directory, "base-proof.json"), JsonUtility.ToJson(receipt, true));
            Debug.Log("Hongdal base proof: " + (receipt.passed ? "passed" : "failed: " + receipt.failure));
            yield return Until(() => Screen.width > Screen.height, Time.realtimeSinceStartupAsDouble + 5);
            Application.Quit(receipt.passed ? 0 : 2);
        }
    }
}
