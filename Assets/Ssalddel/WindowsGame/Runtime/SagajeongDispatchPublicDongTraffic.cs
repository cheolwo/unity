using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ssalddel.WindowsGame
{
    // 공개판 동 디오라마 위를 다니는 차 · 오토바이 · 버스 · 사람 (2026-12-01, 사용자 19:28: 「동단위 디오라마에서 차들이 이동 · 사람들이 이동 … 배달 영상 쇼츠로 활용」).
    // 길 가운데선은 곁파일 hongdal-ppath-<동코드>.bytes(HDPP v1, make_public_paths.py — OSM 길, ODbL)에서 읽는다. 없으면 아무것도 세우지 않는다.
    // 표현이다: 대수 · 속도 · 차종 · 걷는 자리는 실제 교통량이 아니다. 길이에 견줘 세우고, 끝에서는 이어진 길로 넘어가거나 되돌아선다.
    // 신호(12-01 19:44 「신호에 따라 오토바이 기사님들이 대기 · 교통 단속 경찰관」): 큰길이 낀 세 갈래 이상 교차점에 신호를 세운다. 44초 주기(두 방향 번갈아 18초 + 모두 빨강 4초).
    //   빨간불이면 차는 정지선 뒤에 줄 서고 오토바이는 그 앞으로 나와 선다. 신호 자리 · 주기 · 경찰관 자리는 표현이다(실제 신호 자료 아님).
    // 횡단보도(12-01 20:55 「사람이 지나가면 차가 멈추고 … 도로교통 관련 법이 작용하도록」): 곁파일 v2의 횡단보도 자리로
    //   ① 건너는 사람 · 건너려는 사람이 있으면 차는 횡단보도 앞에서 멈춘다(보행자 보호) ② 신호 있는 횡단보도에서 사람은 차 신호가 빨강일 때만 건넌다
    //   ③ 빨간불 정지선은 횡단보도 앞으로 맞춘다.
    // 차로 규칙(12-01 21:19 「역주행이 안 나오게 · 차간 거리 유지」): 곁파일 v3 — 길을 교차점에서 끊고 일방통행을 싣는다.
    //   ① 일방통행은 그 방향으로만 들어가고 달린다 ② 끝에서는 이어진 길로(곧장 가는 쪽을 더 자주), 되돌아서지 않는다 — 막다른 곳이면 다른 길 어귀에서 다시 나온다
    //   ③ 앞차와의 틈에 맞춰 속도를 줄이고, 틈이 1.2 m 아래면 선다(길이 바뀌어도 자리로 본다).
    // 신호 없는 교차점(12-01 21:34): ① 먼저 들어선 차가 지나갈 때까지 가로지르는 차는 5 ~ 11 m 앞에서 기다린다 ② 골목에서 큰길로 나올 때는 큰길 차(20 m 안)에 양보
    //   ③ 둘이 함께 다가오면 더 가까운 차가 먼저.
    // 차로 자리(12-01 21:48, 곁파일 v4): 서울시 차선 사이의 가운데를 길마다 재어 두고, 차는 그 자리로 달린다(없는 길은 폭을 등분).
    //   골목 가장자리로 걷는 사람은 큰길 어귀 앞에서 되돌아선다(찻길 가운데로 걸어 들어가지 않게).
    // 움직임 다듬기(12-01 22:13): 차는 멈췄다가 천천히 속도를 올리고(2.8 m/s²), 빨간불 정지선 22 m 앞부터 속도를 줄인다.
    //   배달 기사님은 가끔 골목 가장자리에 5 ~ 8초 섰다가(배달) 다시 간다.
    // 그리기: 상자들을 한 메시에 모아 프레임마다 꼭짓점만 옮긴다(디오라마와 같은 재질 · 꼭짓점 색).
    public sealed partial class SagajeongDispatchView
    {
        private sealed class PdTrafficPath
        {
            public int Kind;                 // 0 큰길 · 1 작은 찻길 · 2 걷는 길
            public float Half, Length;
            public Vector2[] Points;
            public float[] At;               // 점까지 누적 거리
            public int NodeA, NodeB;
            public int OneWay;               // 0 양쪽 · 1 점 순서대로만 · 2 거꾸로만
            public float ParkS = -1f, ParkSide; public bool ParkForward;      // 길가에 선 순찰차 자리(지나는 차가 옆 차로로 비켜 간다)
            public float Divide = float.NaN;      // 잰 가운데선(노란 선) 자리, A→B의 오른쪽 +
            public float Mid;                     // 두 방향을 가르는 자리(잰 값 → 찻길 면의 가운데 → 0)
            public float Low(bool forward) => OneWay != 0 ? -Edge(!forward) : forward ? Mid : -Mid;      // 가는 쪽에서 본 내 차로들의 왼쪽 끝
            public float[] Lanes;            // 차로 가운데 자리(A→B의 오른쪽 +). 없으면 null
            public List<(float S, bool Forward)> BusStops;      // 실제 버스정류장(12-03, 국토교통부 전국 버스정류장): 길 위 거리 · 그 쪽으로 가는 버스
            public float EdgeR = -1f, EdgeL = -1f;      // 실제 찻길 가장자리까지(A→B의 오른쪽 · 왼쪽, 곁파일 v5). 없으면 반폭
            public bool NoWalkR, NoWalkL;      // 그 쪽 보도가 동 밖이라 사람을 두지 않는다
            public float Kerb(bool towardB) { var e = towardB ? EdgeR : EdgeL; return e > 0f ? e : Half; }      // 잰 찻길 가장자리 그대로(보도 위 사람 자리용)
            public float Edge(bool towardB) { var e = towardB ? EdgeR : EdgeL; return e > 0f ? Mathf.Min(e, Half + 14f) : Half; }
            public float TrimA, TrimB;       // 걷는 사람이 되돌아설 자리(큰길 어귀 앞)
            public List<(float s, int cross)> Crosses;      // 이 길이 지나는 횡단보도(길 위 거리)
            public int SignalA = -1, SignalB = -1, GroupA, GroupB;      // 끝점의 신호와 그 신호에서 이 길이 속한 방향 묶음
            public float StopA = 9f, StopB = 9f;                         // 끝점에서 정지선까지(가로지르는 길 반폭 + 횡단보도)
        }

        private struct PdTrafficAgent
        {
            public int Path, Type;           // Type: 0 승용 · 1 오토바이 · 2 버스 · 3 트럭 · 4 사람
            public float S, Speed, Side;     // S 길 위 거리, Side 가운데선에서 오른쪽으로 비킨 거리
            public bool Forward;
            public int First;                // 메시 안 첫 꼭짓점
            public bool Hold;                // 신호 대기 중
            public Vector2 Carry; public int LastPath;      // 길을 갈아탈 때 남은 자리 차이 · 앞서 달리던 길(0이면 아직 없음 → -1로 본다)
            public float Stuck;     // 가로지르는 선 차에 막혀 선 시간
            public bool Pace;       // 큰길 보도를 오가는 사람
            public float Lane;      // 달릴 때의 제 차로 자리(신호 대기 · 배달로 옆으로 비켰다가 돌아올 곳)
            public float Lat; public bool LatSet;      // 그리는 옆자리(차로를 바꿀 때 Side로 천천히 옮긴다)
            public float V;                  // 지금 속도
            public float StopAt, StopUntil;  // 배달 기사님: 다음에 설 때 · 서 있을 때까지
            public float Wait;               // 교차점에서 기다린 시간
            public bool Low;                 // 사람: 찻길 높이(건너는 중). 아니면 보도 높이
            public bool Delivery;            // 오토바이: 배달통을 단 기사님
            public Vector2 Pos, Head;        // 지금 자리와 가는 쪽(카메라 따라가기)
            public int StopKey;              // 버스: 마지막으로 선 정류장(같은 곳에 두 번 서지 않게)
        }

        private PdTrafficPath[] pdTrafficPaths;
        private Dictionary<int, List<int>> pdTrafficNodeDrive, pdTrafficNodeWalk;
        private PdTrafficAgent[] pdTrafficAgents;
        private Mesh pdTrafficMesh;
        private Vector3[] pdTrafficVertices;
        private System.Random pdTrafficRandom;
        private int pdTrafficCars, pdTrafficPeople;
        private bool pdTrafficOn = true;
        private struct PdCross { public Vector2 At, Dir; public float Half; public int Signal, Group, People; }
        private PdCross[] pdCrosses = Array.Empty<PdCross>();
        private int pdYielding;      // 지금 사람 때문에 멈춘 차
        private List<int> pdDriveList;
        private readonly Dictionary<int, int> pdNodeBusy = new(), pdNodeClaim = new();
        private readonly Dictionary<int, float> pdNodeClaimAt = new();
        private readonly HashSet<int> pdNodeBigNear = new();
        private int pdJunctionYield, pdDeliveryStops;
        private int pdRespawns, pdOneWayPaths;
        private int pdUnmarkedCrossings, pdFollowing;      // 표시 없는 건널목 수 · 앞차 때문에 선 차
        private Color32[] pdTrafficColours;
        private float[] pdSignalOffset;                                   // 신호마다 주기 어긋남
        private readonly List<int[]> pdSignalLamps = new();               // { 첫 꼭짓점, 신호, 묶음, 지금 색 }
        private readonly List<int> pdPoliceBars = new();                  // 순찰차 경광등 상자의 첫 꼭짓점
        private readonly Dictionary<int, float[]> pdSignalQueue = new();  // 길 · 방향 · 차로 · 차종 → { 주기 번호, 다음 설 거리, 선 대수 }
        private int pdTrafficSignals, pdTrafficPolice, pdTrafficWaiting, pdPoliceBlink = -1;
        private Vector2? pdPoliceFocus;                                   // 첫 경찰관 자리(촬영 · 「경찰관 보기」용)
        private const float PdSignalCycle = 44f, PdSignalGreen = 18f;

        private static readonly float[][] PdTrafficSize =       // 길이 · 너비 · 높이(m, 조금 크게 그려 멀리서도 보이게)
        {
            new[] { 5.0f, 2.0f, 1.5f }, new[] { 2.1f, 0.8f, 1.5f }, new[] { 11.6f, 2.5f, 3.1f }, new[] { 7.0f, 2.2f, 2.6f }, new[] { 0.55f, 0.55f, 1.7f },
        };
        private static readonly uint[] PdTrafficCarColours = { 0xE8EAED, 0xC9CED4, 0x2B2F36, 0x8E959E, 0x3B5B8C, 0xB5403A, 0xD9D2C3, 0x4E5A63 };
        private static readonly uint[] PdDeliveryBoxColours = { 0x7CDB72, 0x7CDB72, 0xF4F6F8, 0xE5484D, 0x3BC9DB, 0xF2C35B };      // 홍달 민트를 조금 더 자주
        private static readonly uint[] PdRiderJackets = { 0x2B2F36, 0x3B5B8C, 0x8E959E, 0xB5403A, 0x30343B, 0x4E7A5B };
        private static readonly uint[] PdTrafficPeopleColours = { 0xE9C46A, 0xE76F51, 0x8AB6D6, 0xF2F2F2, 0x6D8B74, 0xB388EB, 0x30343B, 0xD98880 };

        private static byte[] FindPublicDongPathBytes(string code)
        {
            var file = $"hongdal-ppath-{code}.bytes";
            try
            {
                var downloaded = Path.Combine(Application.persistentDataPath, "pdong", file);
                if (File.Exists(downloaded)) return File.ReadAllBytes(downloaded);
                var directory = PublicDongDirectory();
                if (!string.IsNullOrEmpty(directory) && File.Exists(Path.Combine(directory, file))) return File.ReadAllBytes(Path.Combine(directory, file));
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning("Hongdal public dong traffic: file read failed. " + exception.Message);
            }
            var asset = Resources.Load<TextAsset>(PublicDongResourceFolder + $"hongdal-ppath-{code}");
            if (asset == null) return null;
            var bytes = asset.bytes;
            Resources.UnloadAsset(asset);
            return bytes;
        }

        private void ClearPublicDongTraffic()
        {
            pdHeights = null;
            pdTrafficPaths = null;
            pdTrafficAgents = null;
            pdTrafficVertices = null;
            pdTrafficNodeDrive = pdTrafficNodeWalk = null;
            pdTrafficMesh = null;              // 메시는 pdongMeshes에 넣어 두어 ClosePublicDong이 지운다
            pdTrafficCars = pdTrafficPeople = 0;
            pdTrafficColours = null;
            pdSignalOffset = null;
            pdSignalLamps.Clear();
            pdPoliceBars.Clear();
            pdBusStopList.Clear();
            pdCrossMid = null;
            pdSignalsDropped = pdMidSignals = 0;
            pdSignalQueue.Clear();
            pdPoliceFocus = null;
            pdPoliceSpots.Clear();
            pdPoliceCarSpots.Clear();
            pdFollow = -1;
            pdTrafficSignals = pdTrafficPolice = pdTrafficWaiting = 0;
        }

        private static int PdTrafficNode(Vector2 point) => Mathf.RoundToInt(point.x / 3f) * 73856093 ^ Mathf.RoundToInt(point.y / 3f) * 19349663;

        private void BuildPublicDongTraffic(string code)
        {
            ClearPublicDongTraffic();
            if (pdongRoot == null || pdongMaterial == null) return;
            EnsurePdSynty();
            EnsurePdBikes();
            var bytes = FindPublicDongPathBytes(code);
            if (bytes == null || bytes.Length < 12) return;
            try
            {
                using var reader = new BinaryReader(new MemoryStream(bytes));
                var magic = reader.ReadBytes(4);
                if (magic[0] != 'H' || magic[1] != 'D' || magic[2] != 'P' || magic[3] != 'P' || magic.Length < 4) return;
                var version = reader.ReadInt32();
                if (version < 1 || version > 6) return;
                var count = reader.ReadInt32();
                if (count <= 0 || count > 200000) return;
                var paths = new List<PdTrafficPath>(count);
                for (var index = 0; index < count; index++)
                {
                    var path = new PdTrafficPath { Kind = reader.ReadByte() };
                    if (version >= 3) path.OneWay = reader.ReadByte();
                    path.Half = reader.ReadSingle();
                    var points = reader.ReadInt32();
                    if (points < 2 || points > 100000) return;
                    path.Points = new Vector2[points];
                    path.At = new float[points];
                    for (var k = 0; k < points; k++)
                    {
                        path.Points[k] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                        if (k > 0) path.At[k] = path.At[k - 1] + Vector2.Distance(path.Points[k - 1], path.Points[k]);
                    }
                    if (version >= 4)
                    {
                        var lanes = reader.ReadByte();
                        if (lanes > 0)
                        {
                            path.Lanes = new float[lanes]; for (var k = 0; k < lanes; k++) path.Lanes[k] = reader.ReadSingle();
                            Array.Sort(path.Lanes);      // 차 너비(2 m)보다 촘촘한 차로는 솎는다 — 나란히 달리는 차가 겹치던 것(12-02 02:50)
                            var spaced = new List<float>(lanes);
                            foreach (var lane in path.Lanes) if (spaced.Count == 0 || lane - spaced[spaced.Count - 1] >= 2.6f) spaced.Add(lane);
                            if (spaced.Count < lanes) path.Lanes = spaced.ToArray();
                        }
                    }
                    if (version >= 5)
                    {
                        path.EdgeR = reader.ReadSingle(); path.EdgeL = reader.ReadSingle();
                        if (path.EdgeR < 0f) { path.NoWalkR = true; path.EdgeR = -path.EdgeR; }      // 음수 = 그 쪽 보도가 동 밖(v6f)
                        if (path.EdgeL < 0f) { path.NoWalkL = true; path.EdgeL = -path.EdgeL; }
                    }
                    if (version >= 6) path.Divide = reader.ReadSingle();      // 노란 가운데선 자리(없으면 nan)
                    if (path.OneWay != 0 && path.Lanes != null && path.Lanes.Length > 1)      // 일방통행(갈라진 큰길의 한쪽): 가운데 띠 건너 맞은편 차로까지 재어진 것은 뺀다(12-02 00:45) — 4.5 m 넘게 벌어진 곳에서 끊어 길 가운데선에 가까운 묶음만
                    {
                        var sorted = (float[])path.Lanes.Clone(); Array.Sort(sorted);
                        int bestFrom = 0, bestTo = 0; var bestAbs = float.MaxValue; var from = 0;
                        for (var k = 0; k <= sorted.Length; k++)
                        {
                            if (k < sorted.Length && (k == from || sorted[k] - sorted[k - 1] <= 4.5f)) continue;
                            var near = float.MaxValue;
                            for (var q = from; q < k; q++) near = Mathf.Min(near, Mathf.Abs(sorted[q]));
                            if (near < bestAbs) { bestAbs = near; bestFrom = from; bestTo = k; }
                            from = k;
                        }
                        if (bestTo - bestFrom < sorted.Length) { var kept = new float[bestTo - bestFrom]; Array.Copy(sorted, bestFrom, kept, 0, kept.Length); path.Lanes = kept; }
                    }
                    path.Length = path.At[points - 1];
                    if (path.Length < 1.2f) continue;
                    path.NodeA = PdTrafficNode(path.Points[0]);
                    path.NodeB = PdTrafficNode(path.Points[points - 1]);
                    paths.Add(path);
                }
                pdTrafficPaths = paths.ToArray();
                pdCrosses = Array.Empty<PdCross>();
                if (version >= 2)
                {
                    var crosses = reader.ReadInt32();
                    if (crosses < 0 || crosses > 20000) return;
                    pdCrosses = new PdCross[crosses];
                    for (var k = 0; k < crosses; k++)
                        pdCrosses[k] = new PdCross { At = new Vector2(reader.ReadSingle(), reader.ReadSingle()), Dir = new Vector2(reader.ReadSingle(), reader.ReadSingle()).normalized, Half = reader.ReadSingle(), Signal = -1 };
                }
            }
            catch (Exception exception) when (exception is EndOfStreamException || exception is IOException || exception is IndexOutOfRangeException)
            {
                Debug.LogWarning("Hongdal public dong traffic: bad path file. " + exception.Message);
                pdTrafficPaths = null;
                return;
            }

            pdTrafficNodeDrive = new Dictionary<int, List<int>>();
            pdTrafficNodeWalk = new Dictionary<int, List<int>>();
            float big = 0f, small = 0f, walk = 0f;
            var drive = new List<int>();
            var bigOnly = new List<int>();
            var foot = new List<int>();
            for (var index = 0; index < pdTrafficPaths.Length; index++)
            {
                var path = pdTrafficPaths[index];
                if (path.Kind <= 1)
                {
                    PdTrafficLink(pdTrafficNodeDrive, path.NodeA, index);
                    PdTrafficLink(pdTrafficNodeDrive, path.NodeB, index);
                    drive.Add(index);
                    if (path.Kind == 0) { big += path.Length; bigOnly.Add(index); } else small += path.Length;
                }
                if (path.Kind >= 1)       // 사람은 걷는 길과 작은 찻길 가장자리로
                {
                    PdTrafficLink(pdTrafficNodeWalk, path.NodeA, index);
                    PdTrafficLink(pdTrafficNodeWalk, path.NodeB, index);
                    foot.Add(index);
                    if (path.Kind == 2) walk += path.Length;
                }
            }
            if (drive.Count == 0 && foot.Count == 0) { ClearPublicDongTraffic(); return; }
            pdDriveList = drive;
            pdEntryList.Clear();      // 동 가장자리에서 끊긴 큰길 끝: 차가 다시 나올 때는 여기서 들어온다(12-01 23:45: 길 한가운데서 튀어나오던 것)
            foreach (var index in drive)
            {
                var path = pdTrafficPaths[index];
                if (path.Kind != 0 && path.Half < 2.6f) continue;
                if (path.OneWay != 2 && pdTrafficNodeDrive.TryGetValue(path.NodeA, out var armsA) && armsA.Count == 1) pdEntryList.Add(index * 2 + 1);
                if (path.OneWay != 1 && pdTrafficNodeDrive.TryGetValue(path.NodeB, out var armsB) && armsB.Count == 1) pdEntryList.Add(index * 2);
            }
            pdLaneInherited = 0;
            for (var pass = 0; pass < 6; pass++)      // 차선을 못 잰 짧은 토막은 곧게 이어지는 옆 토막의 차로 자리를 물려받는다(12-01 22:58: 선 위로 달리던 원인)
            {
                var changed = false;
                foreach (var index in drive)
                {
                    var path = pdTrafficPaths[index];
                    if (path.Lanes != null || path.Points.Length < 2) continue;
                    for (var end = 0; end < 2 && path.Lanes == null; end++)
                    {
                        var node = end == 0 ? path.NodeA : path.NodeB;
                        var mine = end == 0 ? path.Points[1] - path.Points[0] : path.Points[path.Points.Length - 2] - path.Points[path.Points.Length - 1];
                        if (!pdTrafficNodeDrive.TryGetValue(node, out var arms)) continue;
                        foreach (var other in arms)
                        {
                            if (other == index) continue;
                            var next = pdTrafficPaths[other];
                            if (next.Lanes == null || next.Kind != path.Kind || next.Points.Length < 2 || Mathf.Abs(next.Half - path.Half) > 1.5f) continue;
                            var atA = next.NodeA == node;
                            var theirs = atA ? next.Points[1] - next.Points[0] : next.Points[next.Points.Length - 2] - next.Points[next.Points.Length - 1];
                            if (Vector2.Dot(mine.normalized, theirs.normalized) > -0.94f) continue;
                            var same = (end == 0) != atA;      // 끝과 처음이 맞닿으면 같은 방향
                            if ((path.OneWay != 0) != (next.OneWay != 0)) continue;
                            var lanes = new float[next.Lanes.Length];
                            for (var k = 0; k < lanes.Length; k++) lanes[k] = same ? next.Lanes[k] : -next.Lanes[k];
                            if (float.IsNaN(path.Divide) && !float.IsNaN(next.Divide)) path.Divide = same ? next.Divide : -next.Divide;
                            path.Lanes = lanes;
                            pdLaneInherited++;
                            changed = true;
                            break;
                        }
                    }
                }
                if (!changed) break;
            }
            foreach (var index in drive)      // 두 방향을 가르는 자리(12-02 00:05): OSM 가운데선이 그어진 중앙선과 몇 m씩 어긋난 큰길이 많다
            {
                var path = pdTrafficPaths[index];
                if (path.OneWay != 0) { path.Mid = 0f; continue; }
                var skew = (path.Edge(true) - path.Edge(false)) * 0.5f;
                path.Mid = !float.IsNaN(path.Divide) ? Mathf.Clamp(path.Divide, -path.Half, path.Half) : path.Half < 2.2f ? 0f : Mathf.Abs(skew) > 0.75f && (path.Lanes != null || path.Kind == 0) ? Mathf.Clamp(skew, -path.Half, path.Half) : 0f;      // 좁은 길은 가운데선 그대로
            }
            foreach (var pair in pdTrafficNodeDrive)      // 골목이 더 넓은 길과 만나는 끝: 걷는 사람이 되돌아설 자리
            {
                var widestArm = 0f;
                foreach (var index in pair.Value) widestArm = Mathf.Max(widestArm, pdTrafficPaths[index].Half);
                foreach (var index in pair.Value)
                {
                    var arm = pdTrafficPaths[index];
                    if (arm.Kind != 1 || widestArm < arm.Half + 1f) continue;
                    var trim = Mathf.Min(widestArm + 1.6f, arm.Length * 0.45f);
                    if (arm.NodeA == pair.Key) arm.TrimA = trim;
                    if (arm.NodeB == pair.Key) arm.TrimB = trim;
                }
            }
            pdRespawns = 0; pdBusStops = 0;
            pdDeliveryStops = 0;
            pdOneWayPaths = 0;
            foreach (var index in drive) if (pdTrafficPaths[index].OneWay != 0) pdOneWayPaths++;

            // 신호: 큰길이 낀 세 갈래 이상 교차점. 첫 길의 방향과 나란한 길이 묶음 0, 가로지르는 길이 묶음 1.
            pdTrafficRandom = new System.Random(code.GetHashCode() ^ 20261201);
            var signalAt = new Dictionary<int, int>();
            var offsets = new List<float>();
            var signalPoints = new List<Vector2>();
            var realSignals = PdPoints(ref pdSignalPointCache, "hongdal-signal-points.tsv", code);      // 실제 보행 신호 자리(12-03)
            var seoulSignals = realSignals != null && code.StartsWith("11", StringComparison.Ordinal);      // 서울은 보행등 전수 자료 → 보행등 없는 교차점엔 신호를 세우지 않는다
            pdSignalsDropped = pdMidSignals = 0;
            foreach (var pair in trafficNodeDriveOrEmpty())
            {
                var list = pair.Value;
                if (list.Count < 3) continue;
                // 신호는 큰길끼리 만나는 곳(큰길 갈래 셋 이상)과, 큰길에 폭 있는 길이 붙는 곳(110 m 넘게 떨어져 있을 때)에만. 골목 어귀마다 세우지 않는다.
                var bigArms = 0; var sideHalf = 0f;
                foreach (var index in list) { if (pdTrafficPaths[index].Kind == 0) bigArms++; else sideHalf = Mathf.Max(sideHalf, pdTrafficPaths[index].Half); }
                if (bigArms < 2 || (bigArms == 2 && sideHalf < 2.25f)) continue;
                var spacing = bigArms >= 3 ? 55f : 110f;
                var here = pdTrafficPaths[list[0]].NodeA == pair.Key ? pdTrafficPaths[list[0]].Points[0] : pdTrafficPaths[list[0]].Points[^1];
                var near = false;
                foreach (var other in signalPoints) near |= (other - here).sqrMagnitude < spacing * spacing;      // 신호가 다닥다닥 붙지 않게
                if (near) continue;
                if (seoulSignals)
                {
                    var lit = false;
                    foreach (var (at, _) in realSignals) if ((at - here).sqrMagnitude < 40f * 40f) { lit = true; break; }
                    if (!lit) { pdSignalsDropped++; continue; }
                }
                var widest = 0f;
                foreach (var index in list) widest = Mathf.Max(widest, pdTrafficPaths[index].Half);
                var stop = Mathf.Clamp(widest + 5.5f, 8f, 26f);
                Vector2 axis = default;
                for (var k = 0; k < list.Count; k++)
                {
                    var path = pdTrafficPaths[list[k]];
                    var atA = path.NodeA == pair.Key;
                    var away = atA ? (path.Points[1] - path.Points[0]).normalized : (path.Points[^2] - path.Points[^1]).normalized;
                    if (k == 0 || (path.Kind == 0 && axis == default)) { if (axis == default) axis = away; }
                    var group = Mathf.Abs(Vector2.Dot(away, axis)) >= 0.7f ? 0 : 1;
                    if (atA) { path.SignalA = offsets.Count; path.GroupA = group; path.StopA = Mathf.Min(stop, path.Length * 0.45f); }
                    if (path.NodeB == pair.Key) { path.SignalB = offsets.Count; path.GroupB = group; path.StopB = Mathf.Min(stop, path.Length * 0.45f); }
                }
                signalAt[pair.Key] = offsets.Count;
                signalPoints.Add(here);
                offsets.Add((float)pdTrafficRandom.NextDouble() * PdSignalCycle);
            }
            pdSignalOffset = offsets.ToArray();
            pdTrafficSignals = offsets.Count;
            // 표시 없는 건널목(21:10): 걷는 길이 찻길을 가로지르는데 9 m 안에 횡단보도가 없으면 그 자리도 건널목으로 본다(차가 사람에게 양보).
            {
                var all = new List<PdCross>(pdCrosses);
                var painted = all.Count;
                foreach (var w in foot)
                {
                    var walkPath = pdTrafficPaths[w];
                    if (walkPath.Kind != 2 || all.Count - painted >= 500) continue;
                    for (var i = 0; i + 1 < walkPath.Points.Length; i++)
                    {
                        Vector2 p = walkPath.Points[i], r = walkPath.Points[i + 1] - p;
                        foreach (var d in drive)
                        {
                            var road = pdTrafficPaths[d];
                            for (var k = 0; k + 1 < road.Points.Length; k++)
                            {
                                Vector2 q = road.Points[k], t = road.Points[k + 1] - q;
                                var cross = r.x * t.y - r.y * t.x;
                                if (Mathf.Abs(cross) < 0.0001f) continue;
                                var u = ((q.x - p.x) * t.y - (q.y - p.y) * t.x) / cross;
                                var v = ((q.x - p.x) * r.y - (q.y - p.y) * r.x) / cross;
                                if (u < 0f || u > 1f || v < 0f || v > 1f) continue;
                                var at = p + r * u;
                                var near = false;
                                foreach (var other in all) if ((other.At - at).sqrMagnitude < 81f) { near = true; break; }
                                if (!near) all.Add(new PdCross { At = at, Dir = t.normalized, Half = road.Half + 0.3f, Signal = -1 });
                            }
                        }
                    }
                }
                pdUnmarkedCrossings = all.Count - painted;
                pdCrosses = all.ToArray();
            }
            // 횡단보도 ↔ 찻길: 길이 그 횡단보도를 (거의 수직으로) 지나면 길 위 거리를 적는다. 신호 곁이면 그 신호를 따르고 정지선을 횡단보도 앞으로.
            for (var c = 0; c < pdCrosses.Length; c++)
            {
                var cross = pdCrosses[c];
                foreach (var index in drive)
                {
                    var path = pdTrafficPaths[index];
                    var best = float.MaxValue; var bestS = 0f; var bestDir = Vector2.zero;
                    for (var k = 0; k + 1 < path.Points.Length; k++)
                    {
                        var a = path.Points[k]; var d = path.Points[k + 1] - a; var len = d.magnitude;
                        if (len < 0.01f) continue;
                        var t = Mathf.Clamp01(Vector2.Dot(cross.At - a, d) / (len * len));
                        var dist = (a + d * t - cross.At).sqrMagnitude;
                        if (dist < best) { best = dist; bestS = path.At[k] + len * t; bestDir = d / len; }
                    }
                    if (best > (cross.Half + 1f) * (cross.Half + 1f) || Mathf.Abs(Vector2.Dot(bestDir, cross.Dir)) < 0.7f) continue;
                    if (bestS < 0.5f || bestS > path.Length - 0.5f) continue;
                    (path.Crosses ??= new List<(float, int)>(2)).Add((bestS, c));
                    if (path.SignalB >= 0 && path.Length - bestS < 45f)
                    {
                        path.StopB = Mathf.Min(path.Length * 0.9f, path.Length - bestS + 3.6f);
                        if (cross.Signal < 0) { cross.Signal = path.SignalB; cross.Group = path.GroupB; }
                    }
                    if (path.SignalA >= 0 && bestS < 45f)
                    {
                        path.StopA = Mathf.Min(path.Length * 0.9f, bestS + 3.6f);
                        if (cross.Signal < 0) { cross.Signal = path.SignalA; cross.Group = path.GroupA; }
                    }
                }
                pdCrosses[c] = cross;
            }
            // 건널목 신호(12-03): 교차점 신호가 닿지 않은 횡단보도 곁(반폭 + 8 m)에 실제 보행등이 있으면 그 건널목만의 신호. 차는 빨간불에 횡단보도 앞에 선다.
            pdCrossMid = new bool[pdCrosses.Length];
            if (realSignals != null)
                for (var c = 0; c < pdCrosses.Length; c++)
                {
                    var cross = pdCrosses[c];
                    if (cross.Signal >= 0) continue;
                    var lit = false;
                    foreach (var (at, _) in realSignals) if ((at - cross.At).sqrMagnitude < (cross.Half + 8f) * (cross.Half + 8f)) { lit = true; break; }
                    if (!lit) continue;
                    cross.Signal = offsets.Count; cross.Group = 0; pdCrosses[c] = cross; pdCrossMid[c] = true; pdMidSignals++;
                    offsets.Add((float)pdTrafficRandom.NextDouble() * PdSignalCycle);
                }
            pdSignalOffset = offsets.ToArray();
            pdTrafficSignals = offsets.Count;
            // 버스정류장(12-03): 가장 가까운 큰길(반폭 + 14 m 안)의 길 위 거리와, 정류장이 놓인 쪽으로 가는 방향. 교차점 12 m 안 · 미정차 · 가상 정류장은 뺀다.
            pdBusStopList.Clear();
            var busStops = PdPoints(ref pdBusStopCache, "hongdal-busstops.tsv", code);
            if (busStops != null)
                foreach (var (at, name) in busStops)
                {
                    if (name.Contains("미정차") || name.Contains("가상")) continue;
                    var bestIndex = -1; var best = float.MaxValue; var bestS = 0f; var bestDir = Vector2.zero; var bestFoot = Vector2.zero;
                    foreach (var index in drive)
                    {
                        var path = pdTrafficPaths[index];
                        if (path.Kind != 0) continue;
                        for (var k = 0; k + 1 < path.Points.Length; k++)
                        {
                            var a = path.Points[k]; var d = path.Points[k + 1] - a; var len = d.magnitude;
                            if (len < 0.01f) continue;
                            var t = Mathf.Clamp01(Vector2.Dot(at - a, d) / (len * len));
                            var footPoint = a + d * t; var dist = (footPoint - at).sqrMagnitude;
                            if (dist < best) { best = dist; bestIndex = index; bestS = path.At[k] + len * t; bestDir = d / len; bestFoot = footPoint; }
                        }
                    }
                    if (bestIndex < 0) continue;
                    var stopPath = pdTrafficPaths[bestIndex];
                    if (Mathf.Sqrt(best) > stopPath.Half + 14f || bestS < 12f || bestS > stopPath.Length - 12f) continue;
                    var forward = Vector2.Dot(at - bestFoot, new Vector2(bestDir.y, -bestDir.x)) >= 0f;
                    if (stopPath.OneWay == 1) forward = true; else if (stopPath.OneWay == 2) forward = false;
                    var dup = false;
                    if (stopPath.BusStops != null) foreach (var (s0, f0) in stopPath.BusStops) dup |= f0 == forward && Mathf.Abs(s0 - bestS) < 25f;
                    if (dup) continue;
                    (stopPath.BusStops ??= new List<(float S, bool Forward)>(2)).Add((bestS, forward));
                    pdBusStopList.Add((bestIndex, bestS, forward));
                }

            var phone = Application.isMobilePlatform;
            pdTrafficCars = drive.Count == 0 ? 0 : Mathf.Clamp(Mathf.RoundToInt(big / 36f + small / 130f), 12, phone ? 200 : 420);      // 12-02 02:50: 큰 교차점에서 엉켜 겹치던 것 — 조금 덜 붐비게
            pdTrafficPeople = foot.Count == 0 ? 0 : Mathf.Clamp(Mathf.RoundToInt(walk / 45f + small / 60f), 12, phone ? 260 : 640);
            var strollList = bigOnly.FindAll(index => pdTrafficPaths[index].Length >= 24f && !(pdTrafficPaths[index].NoWalkR && pdTrafficPaths[index].NoWalkL));      // 큰길 보도를 따라 걷는 사람(12-02 01:00): 그 길 한쪽 보도만 오간다 — 찻길을 건너지 않는다
            var strollers = strollList.Count == 0 ? 0 : Mathf.Clamp(Mathf.RoundToInt(big / 24f), 0, phone ? 100 : 300);
            pdTrafficPeople += strollers;
            pdTrafficAgents = new PdTrafficAgent[pdTrafficCars + pdTrafficPeople];
            var vertexCount = 0;
            for (var index = 0; index < pdTrafficAgents.Length; index++)
            {
                var agent = new PdTrafficAgent { Forward = pdTrafficRandom.Next(2) == 0, First = vertexCount };
                if (index < pdTrafficCars)
                {
                    var onBig = bigOnly.Count > 0 && pdTrafficRandom.NextDouble() < Mathf.Clamp01(big / 28f / Mathf.Max(1f, big / 28f + small / 110f));
                    agent.Path = onBig ? PdTrafficPick(bigOnly, true) : PdTrafficPick(drive, true);
                    var roll = pdTrafficRandom.NextDouble();
                    agent.Type = roll < 0.18 ? 1 : roll < 0.24 && pdTrafficPaths[agent.Path].Kind == 0 ? 2 : roll < 0.33 ? 3 : 0;
                    if (agent.Type >= 2 && pdTrafficPaths[agent.Path].Half < 2f) agent.Type = 0;
                    if (agent.Type == 1) agent.Delivery = pdTrafficRandom.NextDouble() < 0.7;
                    vertexCount += agent.Type == 1 ? 80 : 40;      // 차는 몸통 + 윗칸, 오토바이는 차체 · 기사 · 헬멧 · 배달통
                }
                else
                {
                    agent.Pace = index >= pdTrafficAgents.Length - strollers;
                    agent.Path = agent.Pace ? PdTrafficPick(strollList, true) : PdTrafficPick(foot, false);
                    agent.Type = 4;
                    vertexCount += 20;
                }
                agent.S = (float)pdTrafficRandom.NextDouble() * pdTrafficPaths[agent.Path].Length;
                if (agent.Type != 4 && pdTrafficPaths[agent.Path].OneWay != 0) agent.Forward = pdTrafficPaths[agent.Path].OneWay == 1;
                if (agent.Pace) { if (pdTrafficPaths[agent.Path].NoWalkR) agent.Forward = false; else if (pdTrafficPaths[agent.Path].NoWalkL) agent.Forward = true; }      // 보도가 있는 쪽으로
                PdTrafficSettle(ref agent);
                pdTrafficAgents[index] = agent;
            }

            var agentVertices = vertexCount;
            var lampSites = new List<(int path, bool atB)>();
            for (var index = 0; index < pdTrafficPaths.Length; index++)
            {
                var path = pdTrafficPaths[index];
                if (path.Kind > 1 || path.Length < 16f) continue;
                if (path.SignalA >= 0) lampSites.Add((index, false));
                if (path.SignalB >= 0) lampSites.Add((index, true));
            }
            var policeSites = new List<(int path, bool atB)>();
            var policed = new HashSet<int>();
            foreach (var site in lampSites)
            {
                var path = pdTrafficPaths[site.path];
                var signal = site.atB ? path.SignalB : path.SignalA;
                if (path.Kind != 0 || path.Length < 40f || policed.Contains(signal) || signal % 5 != 2 || policeSites.Count >= 5) continue;
                policed.Add(signal);
                policeSites.Add(site);
            }
            if (policeSites.Count == 0)      // 적어도 한 곳은 세운다
                foreach (var site in lampSites)
                    if (pdTrafficPaths[site.path].Kind == 0 && pdTrafficPaths[site.path].Length >= 40f) { policeSites.Add(site); break; }
            pdTrafficPolice = policeSites.Count;
            var midLamps = new List<(int Path, float S, bool Forward, int Cross)>();      // 건널목 신호등(12-03): 횡단보도 앞 정지선 곁, 오는 쪽마다
            if (pdCrossMid != null)
                foreach (var index in drive)
                {
                    var path = pdTrafficPaths[index];
                    if (path.Crosses == null || path.Kind > 1) continue;
                    foreach (var (s, c) in path.Crosses)
                    {
                        if (c >= pdCrossMid.Length || !pdCrossMid[c]) continue;
                        if (path.OneWay != 2 && s > 6f) midLamps.Add((index, s, true, c));
                        if (path.OneWay != 1 && s < path.Length - 6f) midLamps.Add((index, s, false, c));
                    }
                }
            vertexCount += lampSites.Count * 120 + policeSites.Count * (60 + 60) + midLamps.Count * 120 + pdBusStopList.Count * 60;
            pdTrafficVertices = new Vector3[vertexCount];
            var colours = new Color32[vertexCount];
            var triangles = new int[vertexCount / 4 * 6];
            for (var quad = 0; quad < vertexCount / 4; quad++)
            {
                var v = quad * 4; var t = quad * 6;
                triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2; triangles[t + 3] = v; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
            }
            for (var index = 0; index < pdTrafficAgents.Length; index++)
            {
                var agent = pdTrafficAgents[index];
                uint colour = agent.Type == 4 ? PdTrafficPeopleColours[pdTrafficRandom.Next(PdTrafficPeopleColours.Length)]
                    : agent.Type == 2 ? (pdTrafficRandom.Next(2) == 0 ? 0x3F7FC4u : 0x4FA36Bu)
                    : agent.Type == 1 ? PdDeliveryBoxColours[pdTrafficRandom.Next(PdDeliveryBoxColours.Length)]
                    : agent.Type == 3 ? (pdTrafficRandom.Next(2) == 0 ? 0xF1F3F5u : 0x4D79B8u)
                    : PdTrafficCarColours[pdTrafficRandom.Next(PdTrafficCarColours.Length)];
                PdTrafficPaint(colours, agent.First, colour);
                if (agent.Type != 1 && agent.Type != 4) PdTrafficPaint(colours, agent.First + 20, agent.Type == 0 ? 0x1E2A36u : colour);      // 승용차 윗칸은 유리빛
                if (agent.Type == 1)
                {
                    PdTrafficPaint(colours, agent.First, 0x3A3F47u);
                    PdTrafficPaint(colours, agent.First + 20, PdRiderJackets[pdTrafficRandom.Next(PdRiderJackets.Length)]);
                    PdTrafficPaint(colours, agent.First + 40, pdTrafficRandom.Next(3) == 0 ? 0x22262Cu : 0xF4F6F8u);
                    PdTrafficPaint(colours, agent.First + 60, colour);
                }
            }
            // 신호등: 정지선 오른쪽 길가에 기둥과 등
            var cursor = agentVertices;
            foreach (var site in lampSites)
            {
                var path = pdTrafficPaths[site.path];
                var stopAt = site.atB ? path.StopB : path.StopA;
                var at = PdTrafficPoint(path, site.atB ? path.Length - stopAt + 1f : stopAt - 1f, site.atB, path.Edge(site.atB) + 0.6f, out var heading);
                // 신호등(21:48 다듬기): 기둥 + 찻길 위로 뻗은 팔 + 가로 등갑 + 세 등(운전자가 볼 때 왼쪽부터 빨강 · 노랑 · 초록)
                var rightward = new Vector2(heading.y, -heading.x);
                var reach = Mathf.Clamp(path.Edge(site.atB) * 0.6f, 1.6f, 6f);
                var head = at - rightward * (reach + 0.9f);
                PdTrafficBox(cursor, at, heading, 0.24f, 0.24f, 0.05f, 5.75f); PdTrafficPaint(colours, cursor, 0x5A626C);
                PdTrafficBox(cursor + 20, at - rightward * ((reach + 0.9f) * 0.5f), heading, 0.16f, reach + 0.9f, 5.5f, 5.66f); PdTrafficPaint(colours, cursor + 20, 0x5A626C);
                PdTrafficBox(cursor + 40, head, heading, 0.34f, 2.2f, 5.2f, 5.95f); PdTrafficPaint(colours, cursor + 40, 0x1B1E22);
                for (var lampIndex = 0; lampIndex < 3; lampIndex++)
                {
                    PdTrafficBox(cursor + 60 + lampIndex * 20, head - heading * 0.2f + rightward * ((lampIndex - 1) * 0.68f), heading, 0.12f, 0.5f, 5.33f, 5.83f);
                    PdTrafficPaint(colours, cursor + 60 + lampIndex * 20, 0x30343B);
                }
                pdSignalLamps.Add(new[] { cursor + 60, site.atB ? path.SignalB : path.SignalA, site.atB ? path.GroupB : path.GroupA, -1 });
                cursor += 120;
            }
            foreach (var lamp in midLamps)      // 건널목 신호등: 기둥 + 짧은 팔 + 등갑 + 세 등
            {
                var path = pdTrafficPaths[lamp.Path];
                var at = PdTrafficPoint(path, lamp.Forward ? lamp.S - 4.6f : lamp.S + 4.6f, lamp.Forward, path.Edge(lamp.Forward) + 0.6f, out var heading);
                var rightward = new Vector2(heading.y, -heading.x);
                var reach = Mathf.Clamp(path.Edge(lamp.Forward) * 0.4f, 1.2f, 3.5f);
                var head = at - rightward * (reach + 0.9f);
                PdTrafficBox(cursor, at, heading, 0.2f, 0.2f, 0.05f, 5.2f); PdTrafficPaint(colours, cursor, 0x5A626C);
                PdTrafficBox(cursor + 20, at - rightward * ((reach + 0.9f) * 0.5f), heading, 0.14f, reach + 0.9f, 4.95f, 5.1f); PdTrafficPaint(colours, cursor + 20, 0x5A626C);
                PdTrafficBox(cursor + 40, head, heading, 0.3f, 1.9f, 4.7f, 5.4f); PdTrafficPaint(colours, cursor + 40, 0x1B1E22);
                for (var lampIndex = 0; lampIndex < 3; lampIndex++)
                {
                    PdTrafficBox(cursor + 60 + lampIndex * 20, head - heading * 0.18f + rightward * ((lampIndex - 1) * 0.58f), heading, 0.11f, 0.44f, 4.83f, 5.27f);
                    PdTrafficPaint(colours, cursor + 60 + lampIndex * 20, 0x30343B);
                }
                pdSignalLamps.Add(new[] { cursor + 60, pdCrosses[lamp.Cross].Signal, pdCrosses[lamp.Cross].Group, -1 });
                cursor += 120;
            }
            foreach (var stop in pdBusStopList)      // 버스정류장(12-03): 보도 위 기둥 + 파란 표지 + 지붕(표현 — 쉘터 유무 · 모양은 자료에 없다)
            {
                var path = pdTrafficPaths[stop.Path];
                var at = PdTrafficPoint(path, stop.S, stop.Forward, path.Kerb(stop.Forward) + 1.1f, out var heading);
                var rightward = new Vector2(heading.y, -heading.x);
                PdTrafficBox(cursor, at + heading * 2.4f, heading, 0.1f, 0.1f, 0.05f, 2.7f); PdTrafficPaint(colours, cursor, 0x8E959E);
                PdTrafficBox(cursor + 20, at + heading * 2.4f, heading, 0.06f, 0.62f, 2.15f, 2.75f); PdTrafficPaint(colours, cursor + 20, 0x2F6FD6);
                PdTrafficBox(cursor + 40, at + rightward * 1.1f, heading, 3.6f, 1.5f, 2.35f, 2.5f); PdTrafficPaint(colours, cursor + 40, 0x9AA6B2);
                cursor += 60;
            }
            // 경찰관(남색 몸 · 형광 조끼 · 흰 모자)과 순찰차(흰 몸 · 파란 윗칸 · 경광등): 정지선 조금 앞 길가
            foreach (var site in policeSites)
            {
                var path = pdTrafficPaths[site.path];
                var stopAt = site.atB ? path.StopB : path.StopA;
                var at = PdTrafficPoint(path, site.atB ? path.Length - stopAt - 5f : stopAt + 5f, site.atB, path.Kerb(site.atB) + 1.3f, out var heading);
                if (pdPoliceFocus == null) pdPoliceFocus = at;
                pdPoliceSpots.Add((at, heading));
                if (pdSyntyPoliceOfficer == null) {
                PdTrafficBox(cursor, at, heading, 0.6f, 0.7f, 0.05f, 1.0f); PdTrafficPaint(colours, cursor, 0x1F2D4A);
                PdTrafficBox(cursor + 20, at, heading, 0.66f, 0.76f, 1.0f, 1.6f); PdTrafficPaint(colours, cursor + 20, 0xD7F53A);
                PdTrafficBox(cursor + 40, at, heading, 0.5f, 0.5f, 1.6f, 2.0f); PdTrafficPaint(colours, cursor + 40, 0xF4F6F8);
                }
                cursor += 60;
                var carS = site.atB ? path.Length - stopAt - 14f : stopAt + 14f;
                var carRoom = false;      // 12-02 02:35: 순찰차는 늘 보도 쪽에 올려 세운다 — 길가 차로에 세우면 버스 · 뒤차가 그 자리에서 겹쳐 뭉쳤다(65동 가까이 장면: 하계1동 · 능동 · 공릉2동 · 월계3동)      // 차로가 둘은 돼야 길가에 세운다. 좁으면 보도 위로 올려 세운다(12-01 23:40: 기사님 차로를 막던 것)
                var carSide = carRoom ? path.Kerb(site.atB) - 1.15f : path.Kerb(site.atB) + 1.5f;      // 잰 가장자리 그대로(넓은 길에서 길 가운데 서던 것, 12-02 02:12)
                if (carRoom) { path.ParkS = carS; path.ParkSide = carSide; path.ParkForward = site.atB; }
                var car = PdTrafficPoint(path, carS, site.atB, carSide, out heading);
                pdPoliceCarSpots.Add((car, heading));
                var syntyCar = pdSyntyPoliceCar != null;
                if (!syntyCar) {
                PdTrafficBox(cursor, car, heading, 4.6f, 1.9f, 0.3f, 0.95f); PdTrafficPaint(colours, cursor, 0xF4F6F8);
                PdTrafficBox(cursor + 20, car - heading * 0.25f, heading, 2.4f, 1.7f, 0.95f, 1.55f); PdTrafficPaint(colours, cursor + 20, 0x2F5FB3);
                }
                if (syntyCar) PdTrafficBox(cursor + 40, car - heading * 0.2f, heading, 0.4f, 1.2f, 1.62f, 1.82f); else PdTrafficBox(cursor + 40, car - heading * 0.25f, heading, 0.35f, 1.3f, 1.55f, 1.8f); PdTrafficPaint(colours, cursor + 40, 0xE5484D);
                pdPoliceBars.Add(cursor + 40);
                cursor += 60;
            }
            pdTrafficColours = colours;
            StepPublicDongTraffic(0f);
            pdTrafficMesh = new Mesh { name = "Public dong traffic " + code, indexFormat = IndexFormat.UInt32 };
            pdTrafficMesh.MarkDynamic();
            pdTrafficMesh.vertices = pdTrafficVertices;
            pdTrafficMesh.colors32 = colours;
            pdTrafficMesh.uv = new Vector2[vertexCount];
            pdTrafficMesh.uv2 = new Vector2[vertexCount];
            pdTrafficMesh.triangles = triangles;
            pdTrafficMesh.bounds = new Bounds(Vector3.zero, new Vector3(pdongExtent * 4f, 400f, pdongExtent * 4f));
            pdongMeshes.Add(pdTrafficMesh);
            AddPublicDongPart("Traffic", pdTrafficMesh, pdongMaterial);
        }

        // 쇼츠 촬영(12-01 20:16): 배달통 단 오토바이 한 대를 뒤에서 따라간다. 끌면 멈춘다.
        private int pdFollow = -1;
        private bool pdShortsAuto;      // 쇼츠 카메라 높이를 길 폭에 맞춰 스스로 고른다
        private readonly List<int> pdEntryList = new List<int>();      // 다시 나올 어귀(길 * 2 + B쪽으로 가면 1)
        private int pdBusStops;      // 버스가 선 횟수
        // 12-03(사용자 12-02 23:51 「Codex가 구해 놓은 횡단보도 같은 자료를 참고해 더 정밀하게」): 동 폴더의 점 목록 — 동코드 \t x \t z \t 꼬리(게임 좌표, m)
        //   hongdal-busstops.tsv: 국토교통부 전국 버스정류장(2026-11-09) · hongdal-signal-points.tsv: 서울 보행등(OA-22354, S) + 경기 횡단보도 표준데이터의 보행자신호등 Y(G)
        private static Dictionary<string, List<(Vector2 At, string Tag)>> pdBusStopCache, pdSignalPointCache;
        private readonly List<(int Path, float S, bool Forward)> pdBusStopList = new();
        private bool[] pdCrossMid;          // 교차점 신호가 아닌, 실제 보행등이 선 건널목 신호
        private int pdSignalsDropped, pdMidSignals;

        private static List<(Vector2 At, string Tag)> PdPoints(ref Dictionary<string, List<(Vector2 At, string Tag)>> cache, string file, string code)
        {
            if (cache == null)
            {
                cache = new Dictionary<string, List<(Vector2 At, string Tag)>>();
                try
                {
                    var folder = PublicDongDirectory();
                    var listFile = string.IsNullOrEmpty(folder) ? null : Path.Combine(folder, file);
                    if (listFile != null && File.Exists(listFile))
                        foreach (var line in File.ReadLines(listFile))
                        {
                            var cell = line.Split('\t');
                            if (cell.Length < 3) continue;
                            if (!float.TryParse(cell[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var x)) continue;
                            if (!float.TryParse(cell[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var z)) continue;
                            if (!cache.TryGetValue(cell[0], out var list)) cache[cell[0]] = list = new List<(Vector2 At, string Tag)>();
                            list.Add((new Vector2(x, z), cell.Length > 3 ? cell[3] : ""));
                        }
                }
                catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
                {
                    Debug.LogWarning("Hongdal public dong traffic: point list read failed. " + exception.Message);
                }
            }
            return cache.TryGetValue(code, out var found) ? found : null;
        }
        private int pdLaneInherited;      // 옆 토막에서 차로 자리를 물려받은 길 수
        private Vector2 pdFollowHead = Vector2.up;

        private static string[] PdPreciseList(string fileName = "hongdal-precise-dongs.txt")      // 서울 정밀판 목록(12-02 13:38 「나머지 구 · 동도 고도화」): 동 폴더의 hongdal-precise-dongs.txt — 한 줄에 코드,이름,구[,rep]
        {
            try
            {
                var folder = PublicDongDirectory();
                if (string.IsNullOrEmpty(folder)) return System.Array.Empty<string>();
                var listFile = System.IO.Path.Combine(folder, fileName);
                return System.IO.File.Exists(listFile) ? System.IO.File.ReadAllLines(listFile) : System.Array.Empty<string>();
            }
            catch (System.Exception) { return System.Array.Empty<string>(); }
        }

        private const string PdAuditDongs = "1121571000,화양동,광진구;1121573000,군자동,광진구;1121574000,중곡1동,광진구;1121575000,중곡2동,광진구;1121576000,중곡3동,광진구;1121577000,중곡4동,광진구;1121578000,능동,광진구;1121581000,광장동,광진구;1121582000,자양1동,광진구;1121583000,자양2동,광진구;1121584000,자양3동,광진구;1121584700,자양4동,광진구;1121585000,구의1동,광진구;1121586000,구의2동,광진구;1121587000,구의3동,광진구;1123051500,신설동,동대문구;1123053300,용두동,동대문구;1123054500,제기동,동대문구;1123056000,전농1동,동대문구;1123057000,전농2동,동대문구;1123060000,답십리1동,동대문구;1123061000,답십리2동,동대문구;1123065000,장안1동,동대문구;1123066000,장안2동,동대문구;1123070500,청량리동,동대문구;1123071000,회기동,동대문구;1123072000,휘경1동,동대문구;1123073000,휘경2동,동대문구;1123074000,이문1동,동대문구;1123075000,이문2동,동대문구;1126052000,면목2동,중랑구;1126054000,면목4동,중랑구;1126055000,면목5동,중랑구;1126056500,면목본동,중랑구;1126057000,면목7동,중랑구;1126057500,면목3·8동,중랑구;1126058000,상봉1동,중랑구;1126059000,상봉2동,중랑구;1126060000,중화1동,중랑구;1126061000,중화2동,중랑구;1126062000,묵1동,중랑구;1126063000,묵2동,중랑구;1126065500,망우본동,중랑구;1126066000,망우3동,중랑구;1126068000,신내1동,중랑구;1126069000,신내2동,중랑구;1135056000,월계1동,노원구;1135057000,월계2동,노원구;1135058000,월계3동,노원구;1135059500,공릉1동,노원구;1135060000,공릉2동,노원구;1135061100,하계1동,노원구;1135061200,하계2동,노원구;1135061900,중계본동,노원구;1135062100,중계1동,노원구;1135062400,중계4동,노원구;1135062500,중계2·3동,노원구;1135063000,상계1동,노원구;1135064000,상계2동,노원구;1135066500,상계3·4동,노원구;1135067000,상계5동,노원구;1135069500,상계6·7동,노원구;1135070000,상계8동,노원구;1135071000,상계9동,노원구;1135072000,상계10동,노원구";      // 네 구 65개 동(점검용)

        private string PdAuditNote()      // 점검용: 길 · 차로 자료가 어느 만큼 갖춰졌나
        {
            if (pdTrafficPaths == null) return "paths 0";
            int drive = 0, laned = 0, oneway = 0, walk = 0; float driveLength = 0f, lanedLength = 0f, skew = 0f;
            foreach (var path in pdTrafficPaths)
            {
                if (path.Kind == 2) { walk++; continue; }
                drive++; driveLength += path.Length;
                if (path.OneWay != 0) oneway++;
                if (path.Lanes != null) { laned++; lanedLength += path.Length; }
                else if (path.Kind == 0) skew = Mathf.Max(skew, Mathf.Abs(path.EdgeR - path.EdgeL));
            }
            return $"drive\t{drive}\tlaned\t{laned}\tlanedShare\t{(driveLength > 0f ? lanedLength / driveLength : 0f):0.00}\tinherited\t{pdLaneInherited}\tentries\t{pdEntryList.Count}\tbusStops\t{pdBusStops}\toneway\t{oneway}\twalk\t{walk}\tworstSkew\t{skew:0.0}\tcars\t{pdTrafficCars}\tpeople\t{pdTrafficPeople}\tsignals\t{pdTrafficSignals}\tpolice\t{pdTrafficPolice}\tcross\t{pdCrosses.Length}\tunmarked\t{pdUnmarkedCrossings}\twrongWay\t{CountWrongWay()}\trespawns\t{pdRespawns}\twaiting\t{pdTrafficWaiting}\tfollowing\t{pdFollowing}\tstopSites\t{pdBusStopList.Count}\tmidSignals\t{pdMidSignals}\tdroppedSignals\t{pdSignalsDropped}\trealTrees\t{pdRealStreetTrees}";
        }

        private string PdWrongNote()      // 확인용: 역주행으로 세어진 차의 길 · 자리
        {
            if (pdTrafficAgents == null) return string.Empty;
            var note = new System.Text.StringBuilder();
            for (var index = 0; index < pdTrafficCars && note.Length < 900; index++)
            {
                var agent = pdTrafficAgents[index]; var path = pdTrafficPaths[agent.Path];
                if (!(path.OneWay != 0 ? agent.Forward != (path.OneWay == 1) : agent.Side < path.Low(agent.Forward) - 0.05f)) continue;
                note.Append($"[type {agent.Type} path {agent.Path} kind {path.Kind} oneway {path.OneWay} half {path.Half:0.0} len {path.Length:0} mid {path.Mid:0.00} divide {path.Divide:0.00} edgeR {path.EdgeR:0.0} edgeL {path.EdgeL:0.0} lanes {(path.Lanes == null ? "none" : string.Join(" ", System.Array.ConvertAll(path.Lanes, value => value.ToString("0.0"))))} forward {agent.Forward} side {agent.Side:0.00} lane {agent.Lane:0.00} hold {agent.Hold} delivery {agent.Delivery} s {agent.S:0}] ");
            }
            return note.ToString();
        }

        private string PdFollowNote()      // 확인용: 따라가는 기사님이 달리는 길 · 차로 자리
        {
            if (pdFollow < 0 || pdFollow >= pdTrafficAgents.Length) return "follow none";
            var agent = pdTrafficAgents[pdFollow]; var path = pdTrafficPaths[agent.Path];
            return $"inherited {pdLaneInherited} path {agent.Path} kind {path.Kind} oneway {path.OneWay} half {path.Half:0.00} len {path.Length:0} mid {path.Mid:0.00} divide {path.Divide:0.00} lanes [{(path.Lanes == null ? "none" : string.Join(" ", System.Array.ConvertAll(path.Lanes, value => value.ToString("0.00"))))}] edgeR {path.EdgeR:0.00} edgeL {path.EdgeL:0.00} forward {agent.Forward} side {agent.Side:0.00} lane {agent.Lane:0.00} lat {agent.Lat:0.00} hold {agent.Hold} v {agent.V:0.0}";
        }

        private bool PickFollowRider()
        {
            if (pdTrafficAgents == null) return false;
            var start = pdTrafficRandom != null ? pdTrafficRandom.Next(pdTrafficAgents.Length) : 0;
            for (var pass = 0; pass < 2; pass++)
                for (var k = 0; k < pdTrafficAgents.Length; k++)
                {
                    var index = (start + k) % pdTrafficAgents.Length;
                    var agent = pdTrafficAgents[index];
                    if (agent.Type != 1 || !agent.Delivery || index == pdFollow) continue;
                    if (pass == 0 && (pdTrafficPaths[agent.Path].Kind != 0 || agent.Pos.magnitude > pdongExtent * 0.55f)) continue;      // 먼저 동 가운데 쪽 큰길 위의 기사님
                    pdFollow = index;
                    pdFollowHead = agent.Head.sqrMagnitude > 0.01f ? agent.Head : Vector2.up;
                    return true;
                }
            pdFollow = -1;
            return false;
        }

        private void FollowPublicDongCamera(float delta)
        {
            if (pdFollow < 0 || pdTrafficAgents == null || pdFollow >= pdTrafficAgents.Length) return;
            if (pdPanning) { pdFollow = -1; return; }
            var agent = pdTrafficAgents[pdFollow];
            var k = 1f - Mathf.Exp(-delta * 2.2f);
            pdFollowHead = Vector2.Lerp(pdFollowHead, agent.Head, 1f - Mathf.Exp(-delta * 1.4f));
            var target = new Vector3(agent.Pos.x, 0f, agent.Pos.y);
            pdTarget = Vector3.Lerp(pdTarget, target, k);
            if (!pdTurning && pdFollowHead.sqrMagnitude > 0.0001f)
                pdYaw = Mathf.LerpAngle(pdYaw, Mathf.Atan2(pdFollowHead.x, pdFollowHead.y) * Mathf.Rad2Deg, k);
            if (pdTurning) pdShortsAuto = false;      // 손으로 돌리면 그 각도를 지킨다
            if (pdShorts && pdShortsAuto)      // 쇼츠: 골목에서는 건물에 가리지 않게 위에서, 큰길에서는 낮게(12-02 00:30: 상계5동 골목 영상이 건물에 가려짐)
            {
                var road = pdTrafficPaths[agent.Path];
                var width = road.Edge(true) + road.Edge(false);
                var pitch = width >= 16f ? 27f : width >= 8f ? 42f : 62f;
                var ease = 1f - Mathf.Exp(-delta * 0.8f);
                pdDistance = Mathf.Lerp(pdDistance, width >= 8f ? 34f : 27f, ease);
                if (pdHeights == null) BuildPublicDongHeights();
                var eye = new Vector3(agent.Pos.x, 1.6f, agent.Pos.y);
                bool Blocked(float tryPitch) => PdSightBlocked(eye, pdTarget - Quaternion.Euler(tryPitch, pdYaw, 0f) * Vector3.forward * pdDistance);
                if (Blocked(pdPitch)) pdPitch = Mathf.Min(84f, pdPitch + 55f * delta);      // 건물에 가리면 얼른 위로
                else if (pdPitch > pitch && !Blocked(Mathf.Max(pitch, pdPitch - 8f))) pdPitch = Mathf.Max(pitch, pdPitch - 9f * delta);      // 트이면 천천히 내려온다
                else if (pdPitch < pitch) pdPitch = Mathf.Lerp(pdPitch, pitch, ease);
            }
        }

        // 확인용: 일방통행을 거슬러 가는 차 + 양방향 길에서 가운데선 왼쪽(반대 차로)에 있는 차
        private int CountWrongWay()
        {
            if (pdTrafficAgents == null) return -1;
            var wrong = 0;
            for (var index = 0; index < pdTrafficCars; index++)
            {
                var agent = pdTrafficAgents[index];
                var path = pdTrafficPaths[agent.Path];
                if (path.OneWay != 0 ? agent.Forward != (path.OneWay == 1) : agent.Side < path.Low(agent.Forward) - 0.05f) wrong++;
            }
            return wrong;
        }

        private Dictionary<int, List<int>> trafficNodeDriveOrEmpty() => pdTrafficNodeDrive ?? new Dictionary<int, List<int>>();

        // 길 위 거리 s의 자리. towardB = B 끝을 향해 가는 쪽 기준으로 오른쪽 side만큼 비킨다.
        private static Vector2 PdTrafficPoint(PdTrafficPath path, float s, bool towardB, float side, out Vector2 heading)
        {
            s = Mathf.Clamp(s, 0f, path.Length);
            int lo = 0, hi = path.At.Length - 1;
            while (hi - lo > 1) { var mid = (lo + hi) >> 1; if (path.At[mid] <= s) lo = mid; else hi = mid; }
            var along = (path.Points[hi] - path.Points[lo]) / Mathf.Max(0.001f, path.At[hi] - path.At[lo]);
            heading = towardB ? along : -along;
            return path.Points[lo] + along * (s - path.At[lo]) + new Vector2(heading.y, -heading.x) * side;
        }

        // 신호 묶음의 지금 상태: 0 빨강 · 1 초록 · 2 노랑(초록 끝 3초). cycle = 그 묶음의 주기 번호.
        private int PdSignalState(int signal, int group, out int cycle)
        {
            var t = Time.time + pdSignalOffset[signal] - (group == 0 ? 0f : PdSignalCycle * 0.5f);
            cycle = Mathf.FloorToInt(t / PdSignalCycle);
            var phase = t - cycle * PdSignalCycle;
            return phase < PdSignalGreen - 3f ? 1 : phase < PdSignalGreen ? 2 : 0;
        }

        private static void PdTrafficLink(Dictionary<int, List<int>> nodes, int node, int path)
        {
            if (!nodes.TryGetValue(node, out var list)) nodes[node] = list = new List<int>(4);
            list.Add(path);
        }

        private int PdTrafficPick(List<int> candidates, bool byLength)
        {
            if (!byLength) return candidates[pdTrafficRandom.Next(candidates.Count)];
            // 긴 길에 더 많이: 두 번 뽑아 긴 쪽
            var a = candidates[pdTrafficRandom.Next(candidates.Count)];
            var b = candidates[pdTrafficRandom.Next(candidates.Count)];
            return pdTrafficPaths[a].Length >= pdTrafficPaths[b].Length ? a : b;
        }

        // 길에 올라설 때 속도 · 비킨 거리를 그 길에 맞춘다
        private void PdTrafficSettle(ref PdTrafficAgent agent)
        {
            var path = pdTrafficPaths[agent.Path];
            if (agent.Type == 4)
            {
                agent.Speed = 1.0f + (float)pdTrafficRandom.NextDouble() * 0.7f;
                agent.Side = path.Kind == 2 ? ((float)pdTrafficRandom.NextDouble() - 0.5f) * path.Half : path.Kerb(agent.Forward) + 1.2f;      // 찻길 가장자리 밖 보도 위
            }
            else
            {
                var basis = path.Kind == 0 ? 10.5f : path.Half >= 2f ? 5.5f : 3.6f;
                agent.Speed = basis * (0.75f + (float)pdTrafficRandom.NextDouble() * 0.5f) * (agent.Type == 2 ? 0.8f : agent.Type == 1 ? 1.1f : 1f);
                agent.Wait = 0f;
                var marked = float.NaN; var markedCount = 0;
                if (path.Lanes != null)      // 그어진 차선 사이로
                    foreach (var offset in path.Lanes)
                    {
                        float side;
                        if (path.OneWay != 0) side = agent.Forward ? offset : -offset;
                        else if (agent.Forward && offset > path.Mid + 0.9f) side = offset;
                        else if (!agent.Forward && offset < path.Mid - 0.9f) side = -offset;
                        else continue;
                        markedCount++;
                        if (agent.Type == 2 ? (float.IsNaN(marked) || side > marked) : pdTrafficRandom.Next(markedCount) == 0) marked = side;      // 버스는 맨 오른쪽 차로
                    }
                if (!float.IsNaN(marked)) agent.Side = marked;
                else if (path.OneWay != 0)      // 일방통행: 길 폭 전체가 한 방향 차로
                {
                    var all = Mathf.Max(1, Mathf.FloorToInt(path.Half * 2f / 3.1f));
                    agent.Side = -path.Half + path.Half * 2f / all * (pdTrafficRandom.Next(all) + 0.5f);
                }
                else
                {
                    var low = path.Low(agent.Forward);
                    var width = Mathf.Clamp(path.Edge(agent.Forward) - low, 1.6f, path.Half * 2f + 1f);      // 가르는 자리에서 내 쪽 찻길 가장자리까지
                    var lanes = Mathf.Max(1, Mathf.FloorToInt(width / 3.1f));
                    var kerb = path.Kerb(agent.Forward);
                    agent.Side = path.Half < 2f ? Mathf.Min(Mathf.Max(low + 0.9f, low + (kerb - low) * 0.5f), Mathf.Max(low + 0.55f, kerb - 0.6f))      // 좁은 길: 가운데선(있으면 잰 자리)과 가장자리 사이(12-02 03:10: 중앙선 위로 달리던 것)
                        : low + width / lanes * (pdTrafficRandom.Next(lanes) + 0.5f);      // 좁은 길도 가운데가 아니라 오른쪽으로
                }
                if (agent.Type == 1)      // 오토바이는 제 차로 안 오른쪽으로. 일방통행 길은 가운데선 왼쪽 차로도 있으니 0.5로 끌어오지 않는다(12-01 22:41: 선 위로 달리던 원인)
                {
                    agent.Side += ((float)pdTrafficRandom.NextDouble() - 0.5f) * 0.3f;      // 차로 가운데로 달린다(12-01 22:52 「중앙에서 달리도록」). 나란히 겹치지 않을 만큼만 흩는다
                    if (path.OneWay == 0) agent.Side = Mathf.Max(path.Low(agent.Forward) + 0.5f, agent.Side);
                }
                agent.Lane = agent.Side;      // 오토바이는 차로 오른쪽 가장자리로(차선 위로 달리지 않게)
            }
        }

        private static void PdTrafficPaint(Color32[] colours, int first, uint rgb)
        {
            float r = (rgb >> 16) & 255, g = (rgb >> 8) & 255, b = rgb & 255;
            for (var face = 0; face < 5; face++)       // 위 · 앞 · 뒤 · 왼 · 오른: 면마다 밝기를 달리해 덩어리가 보이게
            {
                var shade = face == 0 ? 1f : face == 1 ? 0.86f : face == 2 ? 0.62f : face == 3 ? 0.74f : 0.68f;
                var colour = new Color32((byte)(r * shade), (byte)(g * shade), (byte)(b * shade), 255);
                for (var k = 0; k < 4; k++) colours[first + face * 4 + k] = colour;
            }
        }

        private void PdTrafficBox(int first, Vector2 centre, Vector2 forward, float length, float width, float bottom, float top)
        {
            var f = forward * (length * 0.5f);
            var s = new Vector2(forward.y, -forward.x) * (width * 0.5f);
            Vector3 P(Vector2 p, float y) => new(p.x, y, p.y);
            Vector2 fl = centre + f - s, fr = centre + f + s, bl = centre - f - s, br = centre - f + s;
            var v = pdTrafficVertices;
            v[first] = P(bl, top); v[first + 1] = P(fl, top); v[first + 2] = P(fr, top); v[first + 3] = P(br, top);
            v[first + 4] = P(fr, bottom); v[first + 5] = P(fr, top); v[first + 6] = P(fl, top); v[first + 7] = P(fl, bottom);
            v[first + 8] = P(bl, bottom); v[first + 9] = P(bl, top); v[first + 10] = P(br, top); v[first + 11] = P(br, bottom);
            v[first + 12] = P(fl, bottom); v[first + 13] = P(fl, top); v[first + 14] = P(bl, top); v[first + 15] = P(bl, bottom);
            v[first + 16] = P(br, bottom); v[first + 17] = P(br, top); v[first + 18] = P(fr, top); v[first + 19] = P(fr, bottom);
        }

        // SyncPublicDong이 프레임마다 부른다
        private void StepPublicDongTraffic(float delta)
        {
            if (pdTrafficAgents == null || pdTrafficPaths == null || pdTrafficVertices == null) return;
            delta = Mathf.Min(delta, 0.1f);
            var waiting = 0;
            var yielding = 0;
            var following = 0;
            var junctionYield = 0;
            // 교차점마다: 안에 있는 차 · 가장 먼저 다가오는 차 · 큰길 차가 가까운지
            pdNodeBusy.Clear(); pdNodeClaim.Clear(); pdNodeClaimAt.Clear(); pdNodeBigNear.Clear();
            for (var index = 0; index < pdTrafficCars && index < pdTrafficAgents.Length; index++)
            {
                var car = pdTrafficAgents[index];
                var road = pdTrafficPaths[car.Path];
                var toEnd = car.Forward ? road.Length - car.S : car.S;
                var endNode = car.Forward ? road.NodeB : road.NodeA;
                if (toEnd < 5f) pdNodeBusy[endNode] = index;
                else if (toEnd <= 11f && (!pdNodeClaimAt.TryGetValue(endNode, out var best) || toEnd < best)) { pdNodeClaimAt[endNode] = toEnd; pdNodeClaim[endNode] = index; }
                if (road.Length - toEnd < 5f) pdNodeBusy[car.Forward ? road.NodeA : road.NodeB] = index;      // 막 지나온 교차점도 아직 비우지 않았다
                if (road.Kind == 0 && toEnd < 20f) pdNodeBigNear.Add(endNode);
            }
            // 횡단보도마다: 건너는 사람 · 건너려는 사람을 세고, 신호 있는 곳에서 차 신호가 초록 · 노랑이면 사람을 세운다
            for (var c = 0; c < pdCrosses.Length; c++) pdCrosses[c].People = 0;
            if (pdCrosses.Length > 0 && pdSignalOffset != null)
                for (var index = pdTrafficCars; index < pdTrafficAgents.Length; index++)
                {
                    var walker = pdTrafficAgents[index];
                    walker.Hold = false;
                    walker.Low = false;
                    for (var c = 0; c < pdCrosses.Length; c++)
                    {
                        var cross = pdCrosses[c];
                        var rel = walker.Pos - cross.At;
                        if (Mathf.Abs(rel.x) > cross.Half + 4f || Mathf.Abs(rel.y) > cross.Half + 4f) continue;
                        var along = Vector2.Dot(rel, cross.Dir);
                        if (Mathf.Abs(along) > 2.6f) continue;
                        var perp = new Vector2(-cross.Dir.y, cross.Dir.x);
                        var across = Vector2.Dot(rel, perp);
                        var heading = Vector2.Dot(walker.Head, perp);
                        if (Mathf.Abs(heading) < 0.5f) continue;                       // 길을 따라 걷는 사람은 건너는 게 아니다
                        if (Mathf.Abs(across) < cross.Half) { pdCrosses[c].People++; walker.Low = true; break; }      // 건너는 중
                        if (Mathf.Abs(across) < cross.Half + 1.8f && heading * across < 0f)        // 막 건너려는 사람
                        {
                            if (cross.Signal >= 0 && PdSignalState(cross.Signal, cross.Group, out _) != 0) walker.Hold = true;      // 보행 신호 빨강: 기다린다
                            else pdCrosses[c].People++;
                            break;
                        }
                    }
                    pdTrafficAgents[index] = walker;
                }
            for (var index = 0; index < pdTrafficAgents.Length; index++)
            {
                var agent = pdTrafficAgents[index];
                var path = pdTrafficPaths[agent.Path];
                var moving = true;
                var slow = 1f;
                if (agent.Type <= 3 && pdSignalOffset != null)
                {
                    var signal = agent.Forward ? path.SignalB : path.SignalA;
                    if (signal >= 0)
                    {
                        var state = PdSignalState(signal, agent.Forward ? path.GroupB : path.GroupA, out var cycle);
                        if (state == 1) agent.Hold = false;
                        else if (agent.Hold) moving = state != 0 ? !(agent.Hold = false) : false;
                        else if (state == 0)
                        {
                            var remaining = agent.Forward ? path.Length - agent.S : agent.S;
                            var toLine = remaining - (agent.Forward ? path.StopB : path.StopA);
                            if (toLine > 0f && toLine < 22f) slow = Mathf.Clamp(toLine / 16f, 0.25f, 1f);      // 빨간불: 미리 줄인다
                            var bike = agent.Type == 1;
                            var key = ((agent.Path * 2 + (agent.Forward ? 1 : 0)) * 8 + (bike ? 7 : Mathf.Clamp((int)((agent.Side - path.Low(agent.Forward)) / 3.1f), 0, 6)));
                            if (!pdSignalQueue.TryGetValue(key, out var queue) || (int)queue[0] != cycle)
                                pdSignalQueue[key] = queue = new[] { cycle, (agent.Forward ? path.StopB : path.StopA) + (bike ? 1.2f : 4.8f), 0f };
                            if (remaining <= queue[1] + 0.6f && remaining >= queue[1] - 4f)
                            {
                                agent.Hold = true;
                                moving = false;
                                if (bike)
                                {
                                    agent.Side = path.Low(agent.Forward) + 0.7f + ((int)queue[2] % 3) * 1.05f;      // 오토바이는 정지선 앞에 옆으로 나란히
                                    queue[2] += 1f;
                                    if ((int)queue[2] % 3 == 0) queue[1] += 2.3f;
                                }
                                else queue[1] += PdTrafficSize[agent.Type][0] + 1.9f;
                            }
                        }
                    }
                    else agent.Hold = false;
                }
                if (agent.Type == 4 && agent.Hold) moving = false;
                if (moving && agent.Type <= 3 && path.Crosses != null)      // 횡단보도 앞: 사람이 있으면 멈춘다
                    foreach (var (s, c) in path.Crosses)
                    {
                        var red = pdCrossMid != null && c < pdCrossMid.Length && pdCrossMid[c] && PdSignalState(pdCrosses[c].Signal, pdCrosses[c].Group, out _) == 0;      // 건널목 신호 빨강(12-03)
                        if (pdCrosses[c].People == 0 && !red) continue;
                        var gap = (agent.Forward ? s - agent.S : agent.S - s) - 2.3f - PdTrafficSize[agent.Type][0] * 0.5f;
                        if (gap > -0.8f && gap < (red ? 10f : 5f)) { moving = false; yielding++; break; }
                    }
                if (moving && agent.Type <= 3)      // 신호 없는 교차점 양보
                {
                    var endNode = agent.Forward ? path.NodeB : path.NodeA;
                    var left = agent.Forward ? path.Length - agent.S : agent.S;
                    if ((agent.Forward ? path.SignalB : path.SignalA) < 0 && left > 5f && left <= 11f && pdTrafficNodeDrive.TryGetValue(endNode, out var arms) && arms.Count >= 3)
                    {
                        var wait = pdNodeBusy.TryGetValue(endNode, out var inside) && inside != index && Vector2.Dot(pdTrafficAgents[inside].Head, agent.Head) < 0.5f;
                        if (!wait && path.Kind == 1 && pdNodeBigNear.Contains(endNode)) wait = true;
                        if (!wait && pdNodeClaim.TryGetValue(endNode, out var first) && first != index && Vector2.Dot(pdTrafficAgents[first].Head, agent.Head) < 0.5f) wait = true;
                        if (wait)
                        {
                            agent.Wait += delta;
                            var crossing = pdNodeBusy.TryGetValue(endNode, out var blocker) && blocker != index && Vector2.Dot(pdTrafficAgents[blocker].Head, agent.Head) < 0.5f;
                            if (agent.Wait > 7f && !crossing) wait = false;      // 오래 기다렸으면 틈을 봐서 나간다
                        }
                        if (wait) { moving = false; junctionYield++; }
                    }
                }
                var pace = 1f;
                if (moving && agent.Type <= 3 && agent.Head.sqrMagnitude > 0.0001f)      // 안전거리: 가는 쪽 앞 14 m 안, 같은 차로 폭 안, 같은 쪽으로 가는 차와의 틈
                {
                    var bike = agent.Type == 1;
                    for (var j = 0; j < pdTrafficCars; j++)
                    {
                        if (j == index) continue;
                        var other = pdTrafficAgents[j];
                        var rel = other.Pos - agent.Pos;
                        var ahead = Vector2.Dot(rel, agent.Head);
                        if (other.Head.sqrMagnitude > 0.0001f && Vector2.Dot(other.Head, agent.Head) < 0.3f && Vector2.Dot(other.Head, agent.Head) > -0.8f)      // 가로지르는 차(12-01 22:35): 내 앞을 막으면 선다. 작은 길 차가 큰길 차에게 양보
                        {
                            var otherLength = PdTrafficSize[other.Type][0];
                            var gapCross = ahead - PdTrafficSize[agent.Type][0] * 0.5f - 1.1f;
                            if (gapCross > -1.5f && gapCross < 7f && Mathf.Abs(rel.x * agent.Head.y - rel.y * agent.Head.x) < 1.1f + otherLength * 0.5f)
                            {
                                var back = -rel;
                                var mine = Vector2.Dot(back, other.Head);
                                var inTheirs = mine > 0f && mine < 8f && Mathf.Abs(back.x * other.Head.y - back.y * other.Head.x) < 1.1f + PdTrafficSize[agent.Type][0] * 0.5f;
                                var otherKind = pdTrafficPaths[other.Path].Kind;
                                var lower = path.Kind > otherKind || (path.Kind == otherKind && index > j);
                                if (!inTheirs || lower) pace = Mathf.Min(pace, Mathf.Clamp01((gapCross - 0.6f) / 4f));
                                else if (other.V < 0.5f && gapCross < 1.2f)      // 먼저 갈 차라도, 바로 앞에 서 있는 차를 뚫고 가지는 않는다. 6초 넘게 막히면 풀어 준다(엉킴 방지)
                                {
                                    agent.Stuck += delta;
                                    if (agent.Stuck < 6f) pace = 0f;
                                }
                            }
                            continue;
                        }
                        if (ahead <= 0f || ahead > 14f) { if (!(ahead == 0f && j < index && rel.sqrMagnitude < 1f)) continue; }
                        if (Mathf.Abs(rel.x * agent.Head.y - rel.y * agent.Head.x) > (bike ? (other.Type == 1 ? 0.5f : 1.0f) : 1.25f)) continue;      // 오토바이도 같은 차로 앞차 뒤에 선다(12-02 00:30: 차로 가운데로 달리면서 차와 겹치던 것)
                        if (Vector2.Dot(other.Head, agent.Head) < 0.3f) continue;
                        var gap = ahead - (PdTrafficSize[agent.Type][0] + PdTrafficSize[other.Type][0]) * 0.5f;
                        pace = Mathf.Min(pace, Mathf.Clamp01((gap - 1.2f) / 5f));
                    }
                    if (pace <= 0.001f) { moving = false; following++; }
                    else if (pace > 0.9f && agent.Stuck > 0f) agent.Stuck = Mathf.Max(0f, agent.Stuck - delta * 3f);
                }
                if (agent.Hold && agent.Type <= 3) waiting++;
                if (agent.Type == 2)      // 버스: 실제 정류장 앞에서 7초쯤 선다(12-03). 정류장 자료가 없는 동은 앞처럼 30 ~ 50초마다(표현)
                {
                    var now = Time.time;
                    if (pdBusStopList.Count > 0)
                    {
                        if (path.BusStops != null && now >= agent.StopUntil && !agent.Hold)
                            for (var stopIndex = 0; stopIndex < path.BusStops.Count; stopIndex++)
                            {
                                var (stopS, stopForward) = path.BusStops[stopIndex];
                                if (stopForward != agent.Forward) continue;
                                var stopAhead = agent.Forward ? stopS - agent.S : agent.S - stopS;
                                var stopKey = agent.Path * 64 + stopIndex + 1;
                                if (stopAhead < 0f || stopAhead > 1.5f || agent.StopKey == stopKey) continue;
                                agent.StopUntil = now + 6f + (index % 3); agent.StopKey = stopKey; pdBusStops++;
                                break;
                            }
                    }
                    else
                    {
                    if (agent.StopAt <= 0f) agent.StopAt = now + 8f + (index % 13) * 3f;
                    var room = agent.Forward ? path.Length - agent.S : agent.S;
                    if (now > agent.StopAt && path.Kind == 0 && room > 28f && path.Length - room > 12f && !agent.Hold)
                    {
                        agent.StopUntil = now + 6f + (index % 3);
                        agent.StopAt = agent.StopUntil + 30f + (index % 7) * 3f;
                        pdBusStops++;
                    }
                    }
                    if (now < agent.StopUntil) moving = false;
                }
                if (agent.Type == 1 && agent.Delivery)      // 배달: 골목 가장자리에 잠깐 선다
                {
                    var now = Time.time;
                    if (agent.StopAt <= 0f) agent.StopAt = now + 6f + (index % 17) * 3.5f;
                    var room = agent.Forward ? path.Length - agent.S : agent.S;
                    if (now > agent.StopAt && path.Kind == 1 && room > 9f && path.Length - room > 6f && !agent.Hold)
                    {
                        agent.StopUntil = now + 5f + (index % 4);
                        agent.StopAt = agent.StopUntil + 35f + (index % 11) * 6f;
                        agent.Side = Mathf.Max(0.5f, path.Edge(agent.Forward) - 0.55f);
                        pdDeliveryStops++;
                    }
                    if (now < agent.StopUntil) moving = false;
                }
                if (agent.Type == 1 && !agent.Hold && Time.time >= agent.StopUntil && agent.Lane != 0f && agent.Side != agent.Lane) agent.Side = agent.Lane;      // 대기 · 배달이 끝나면 제 차로로 돌아간다(12-01 22:40: 중앙선 위로 달리던 것)
                if (agent.Type <= 3 && path.ParkS >= 0f && agent.Forward == path.ParkForward && agent.Lane != 0f)      // 길가 순찰차: 그 차로로 오던 차는 22 m 앞에서 안쪽으로 비켜 지나간다
                {
                    var toPark = agent.Forward ? path.ParkS - agent.S : agent.S - path.ParkS;
                    var clear = agent.Type == 1 ? 1.5f : 2.3f;
                    if (toPark > -7f && toPark < 22f && path.ParkSide - agent.Lane < clear) agent.Side = Mathf.Max(path.Low(agent.Forward) + 0.4f, path.ParkSide - clear);
                    else if (!agent.Hold && agent.Type != 1 && agent.Side != agent.Lane && toPark <= -7f && toPark > -12f) agent.Side = agent.Lane;
                }
                if (agent.Type == 4) agent.V = moving ? agent.Speed : 0f;
                else
                {
                    var want = moving ? agent.Speed * pace * slow : 0f;
                    agent.V = want > agent.V ? Mathf.MoveTowards(agent.V, want, 2.8f * delta) : want;      // 출발은 서서히, 멈춤은 바로(정지선 · 앞차를 넘지 않게)
                }
                agent.S += (agent.Forward ? 1f : -1f) * agent.V * delta;
                if (agent.Type == 4 && agent.Pace)      // 큰길 보도: 길 끝 가까이에서 같은 쪽 보도로 되돌아선다
                {
                    var margin = Mathf.Min(7f, path.Length * 0.25f);
                    if (agent.Forward && agent.S > path.Length - margin) { agent.Forward = false; agent.Side = -agent.Side; }
                    else if (!agent.Forward && agent.S < margin) { agent.Forward = true; agent.Side = -agent.Side; }
                }
                if (agent.Type == 4 && path.Kind == 1)      // 골목 가장자리로 걷는 사람: 큰길 어귀 앞에서 되돌아선다(같은 쪽 보도로)
                {
                    if (agent.Forward && path.TrimB > 0f && agent.S > path.Length - path.TrimB) { agent.Forward = false; agent.Side = -agent.Side; }
                    else if (!agent.Forward && path.TrimA > 0f && agent.S < path.TrimA) { agent.Forward = true; agent.Side = -agent.Side; }
                }
                if (agent.S > path.Length || agent.S < 0f)
                {
                    var node = agent.S < 0f ? path.NodeA : path.NodeB;
                    var nodes = agent.Type == 4 ? pdTrafficNodeWalk : pdTrafficNodeDrive;
                    var moved = false;
                    nodes.TryGetValue(node, out var list);
                    if (agent.Type == 4)
                    {
                        for (var attempt = 0; list != null && list.Count > 1 && attempt < 4 && !moved; attempt++)
                        {
                            var next = list[pdTrafficRandom.Next(list.Count)];
                            if (next == agent.Path) continue;
                            agent.Path = next;
                            agent.Forward = pdTrafficPaths[next].NodeA == node;
                            agent.S = agent.Forward ? 0f : pdTrafficPaths[next].Length;
                            PdTrafficSettle(ref agent);
                            path = pdTrafficPaths[next];
                            moved = true;
                        }
                        if (!moved) { agent.Forward = !agent.Forward; agent.S = Mathf.Clamp(agent.S, 0f, path.Length); }
                    }
                    else
                    {
                        // 차: 들어갈 수 있는 길만(일방통행 · 좁은 길), 곧장 가는 쪽을 더 자주. 되돌아서지 않는다.
                        var last = path.Points.Length - 1;
                        var going = agent.S < 0f ? (path.Points[0] - path.Points[1]).normalized : (path.Points[last] - path.Points[last - 1]).normalized;
                        int best = -1, any = -1, count = 0; var bestDot = -2f;
                        for (var k = 0; list != null && k < list.Count; k++)
                        {
                            var next = list[k];
                            if (next == agent.Path) continue;
                            var target = pdTrafficPaths[next];
                            var entersA = target.NodeA == node;
                            if ((target.OneWay == 1 && !entersA) || (target.OneWay == 2 && entersA)) continue;
                            if (agent.Type >= 2 && target.Half < 2f) continue;      // 버스 · 트럭은 좁은 길로 안 든다
                            var n = target.Points.Length - 1;
                            var into = entersA ? (target.Points[1] - target.Points[0]).normalized : (target.Points[n - 1] - target.Points[n]).normalized;
                            var dot = Vector2.Dot(going, into);
                            if (dot < -0.75f) continue;      // 유턴 금지
                            count++;
                            if (pdTrafficRandom.Next(count) == 0) any = next;
                            if (dot > bestDot) { bestDot = dot; best = next; }
                        }
                        var pick = best >= 0 && (bestDot > 0.6f ? pdTrafficRandom.NextDouble() < 0.7 : pdTrafficRandom.NextDouble() < 0.4) ? best : any;
                        if (pick < 0 && pdDriveList != null && pdDriveList.Count > 0)
                        {
                            // 막다른 곳 · 동 가장자리: 다른 길 어귀에서 다시 나온다(되돌아 달리지 않는다)
                            for (var attempt = 0; attempt < 6 && pick < 0; attempt++)
                            {
                                var candidate = pdDriveList[pdTrafficRandom.Next(pdDriveList.Count)];
                                if (agent.Type >= 2 && pdTrafficPaths[candidate].Half < 2f) continue;
                                pick = candidate;
                            }
                            if (pick < 0) pick = agent.Path;
                            var entry = -1;
                            for (var attempt = 0; attempt < 8 && entry < 0 && pdEntryList.Count > 0; attempt++)
                            {
                                var candidate = pdEntryList[pdTrafficRandom.Next(pdEntryList.Count)];
                                if (agent.Type >= 2 && pdTrafficPaths[candidate / 2].Half < 2f) continue;
                                var busy = false;      // 그 어귀 14 m 안에 이미 차가 있으면 다른 어귀로(같은 자리에 겹쳐 나오던 것, 12-02 03:10)
                                var entryPath = pdTrafficPaths[candidate / 2];
                                for (var q = 0; q < pdTrafficCars && !busy; q++)
                                {
                                    if (q == index || pdTrafficAgents[q].Path != candidate / 2) continue;
                                    var fromEntry = candidate % 2 == 1 ? pdTrafficAgents[q].S : entryPath.Length - pdTrafficAgents[q].S;
                                    busy = fromEntry < 14f;
                                }
                                if (busy) continue;
                                entry = candidate;
                            }
                            if (entry >= 0) pick = entry / 2;
                            var fresh = pdTrafficPaths[pick];
                            agent.Path = pick;
                            agent.Forward = entry >= 0 ? entry % 2 == 1 : fresh.OneWay == 0 ? pdTrafficRandom.Next(2) == 0 : fresh.OneWay == 1;
                            agent.S = agent.Forward ? 0f : fresh.Length;
                            pdRespawns++;
                            agent.LatSet = false; agent.Head = Vector2.zero;
                        }
                        else if (pick >= 0)
                        {
                            var target = pdTrafficPaths[pick];
                            agent.Path = pick;
                            agent.Forward = target.NodeA == node;
                            agent.S = agent.Forward ? 0f : target.Length;
                        }
                        agent.Hold = false;
                        PdTrafficSettle(ref agent);
                        path = pdTrafficPaths[agent.Path];
                    }
                }
                // 길 위 자리와 방향
                int lo = 0, hi = path.At.Length - 1;
                while (hi - lo > 1) { var mid = (lo + hi) >> 1; if (path.At[mid] <= agent.S) lo = mid; else hi = mid; }
                var span = Mathf.Max(0.001f, path.At[hi] - path.At[lo]);
                var along = (path.Points[hi] - path.Points[lo]) / span;
                var heading = agent.Forward ? along : -along;
                var fresh2 = !agent.LatSet;
                if (!agent.LatSet || agent.Type == 4) { agent.Lat = agent.Side; agent.LatSet = true; }
                else agent.Lat = Mathf.MoveTowards(agent.Lat, agent.Side, 1.8f * delta);      // 차로 바꾸기는 미끄러지듯
                var centre = path.Points[lo] + along * (agent.S - path.At[lo]) + new Vector2(heading.y, -heading.x) * agent.Lat;      // 가는 쪽의 오른쪽
                if (agent.Type <= 3)      // 교차점에서 다른 길로 넘어갈 때 자리가 툭 옮겨지지 않게, 앞 자리와의 차이를 달리면서 줄인다(12-02 00:00: 꺾을 때 곡선으로)
                {
                    if (fresh2 || agent.LastPath < 0) agent.Carry = Vector2.zero;
                    else if (agent.LastPath != agent.Path) { agent.Carry = agent.Pos - centre; if (agent.Carry.sqrMagnitude > 100f) agent.Carry = Vector2.zero; }
                    agent.LastPath = agent.Path;
                    if (agent.Carry.sqrMagnitude > 0f)
                    {
                        agent.Carry = Vector2.MoveTowards(agent.Carry, Vector2.zero, Mathf.Max(agent.V, 1.5f) * delta * 0.55f);
                        centre += agent.Carry;
                    }
                }
                agent.Pos = centre;
                agent.Head = agent.Type == 4 || agent.Head.sqrMagnitude < 0.01f ? heading : Vector2.Lerp(agent.Head, heading, 1f - Mathf.Exp(-delta * 7f)).normalized;      // 모퉁이에서 휙 돌지 않게
                if (agent.Head.sqrMagnitude < 0.01f) agent.Head = heading;
                var size = PdTrafficSize[agent.Type];
                if (pdTrafficOn)
                {
                    var y = agent.Type == 4 ? (agent.Low ? 0.07f : 0.2f) : 0.09f;
                    if (PdSyntyDraws(agent.Type) || (agent.Type == 1 && pdBikeMeshes != null)) { }      // Synty 모델로 그린다(SagajeongDispatchPublicDongSynty.cs) — 상자 꼭짓점은 0에 둔다
                    else if (agent.Type == 4) PdTrafficBox(agent.First, centre, heading, size[0], size[1], y, y + size[2]);
                    else if (agent.Type == 1)
                    {
                        PdTrafficBox(agent.First, centre, heading, 2.0f, 0.62f, y + 0.25f, y + 0.95f);                       // 차체
                        PdTrafficBox(agent.First + 20, centre - heading * 0.12f, heading, 0.5f, 0.58f, y + 0.95f, y + 1.72f);  // 기사님
                        PdTrafficBox(agent.First + 40, centre - heading * 0.06f, heading, 0.4f, 0.4f, y + 1.72f, y + 2.05f);   // 헬멧
                        if (agent.Delivery) PdTrafficBox(agent.First + 60, centre - heading * 0.78f, heading, 0.62f, 0.66f, y + 0.95f, y + 1.62f);
                        else PdTrafficBox(agent.First + 60, centre, heading, 0.01f, 0.01f, y, y + 0.01f);
                    }
                    else
                    {
                        var body = agent.Type == 0 ? 0.55f : agent.Type == 2 ? 0.8f : 0.5f;
                        PdTrafficBox(agent.First, centre, heading, size[0], size[1], y + 0.25f, y + size[2] * body);
                        var cabin = agent.Type == 0 ? centre - heading * (size[0] * 0.06f) : agent.Type == 3 ? centre - heading * (size[0] * 0.14f) : centre;
                        var cabinLength = agent.Type == 0 ? size[0] * 0.52f : agent.Type == 3 ? size[0] * 0.68f : size[0] * 0.96f;
                        PdTrafficBox(agent.First + 20, cabin, heading, cabinLength, size[1] * 0.9f, y + size[2] * body, y + size[2]);
                    }
                }
                pdTrafficAgents[index] = agent;
            }
            pdTrafficWaiting = waiting;
            pdYielding = yielding;
            pdFollowing = following;
            pdJunctionYield = junctionYield;
            // 신호등 색 · 경광등 깜박임
            var repaint = false;
            if (pdTrafficColours != null && pdSignalOffset != null)
            {
                foreach (var lamp in pdSignalLamps)
                {
                    var state = PdSignalState(lamp[1], lamp[2], out _);
                    if (state == lamp[3]) continue;
                    lamp[3] = state;
                    PdTrafficPaint(pdTrafficColours, lamp[0], state == 0 ? 0xFF4A4Fu : 0x4A2326u);
                    PdTrafficPaint(pdTrafficColours, lamp[0] + 20, state == 2 ? 0xFFD24Au : 0x4A3F22u);
                    PdTrafficPaint(pdTrafficColours, lamp[0] + 40, state == 1 ? 0x35E08Au : 0x1F4030u);
                    repaint = true;
                }
                var blink = (int)(Time.time * 3f) % 2;
                if (pdPoliceBars.Count > 0 && blink != pdPoliceBlink)
                {
                    pdPoliceBlink = blink;
                    foreach (var bar in pdPoliceBars) PdTrafficPaint(pdTrafficColours, bar, blink == 0 ? 0xE5484Du : 0x3D7BFFu);
                    repaint = true;
                }
            }
            if (pdTrafficMesh != null)
            {
                pdTrafficMesh.vertices = pdTrafficVertices;
                if (repaint) pdTrafficMesh.colors32 = pdTrafficColours;
            }
        }
    }
}
