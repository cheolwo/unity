using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Ssalddel.WindowsGame
{
    // 길 선분 ↔ 주행영상(2026-12-01 사용자 16:59 「구 단위 지도에서 선분화된 게 보여서 클릭하면 주행영상과 연결」).
    // PC 내부판 전용: 자료 파일은 D: 안(video-links.json)에서만 읽는다. Resources · APK · git에 넣지 않는다(본인 주행 경로 · 영상).
    //   찾는 곳: 실행 인자 --hongdal-video-links=… · 환경 변수 HONGDAL_VIDEO_LINKS · 기본 D:\Hongdal-data\…\video-links-20261201\video-links.json
    // 선분: OpenStreetMap(ODbL) 기반 Codex 분할(중랑 · 동대문 · 광진 군자/중곡 · 노원 공릉).
    // 금색 = 화면으로 확인한 구간(확정), 주황 = 배달 기록 경로를 영상 시각에 맞춘 후보. 누르면 영상 목록과 2초 간격 장면 넘겨 보기.
    // 영상은 10비트 HEVC라 게임 안 재생 대신 미리 뽑은 장면(video-frames-20261201)을 넘겨 보고, 「원본 열기」로 기본 재생기를 연다.
    public sealed partial class SagajeongDispatchView
    {
        private const string VideoLinksDefault = @"D:\Hongdal-data\artifacts-local\hongdal-unity-claude-20261112\video-links-20261201\video-links.json";
        private const float VideoLinksShowScale = 0.05f;
        private const float CandidatePadSeconds = 24f;

        [Serializable] private sealed class VlSegment { public string id; public string code; public string name; public float[] p; }
        [Serializable] private sealed class VlVideo { public string name; public string path; public string start; public float dur; public string frames; }
        [Serializable] private sealed class VlClip { public int s; public int v; public float a; public float b; public int st; public string how; public string trip; public float pri; public string key; }
        [Serializable] private sealed class VlPack { public string note; public string framesRoot; public int frameEvery; public VlSegment[] segments; public VlVideo[] videos; public VlClip[] clips; }

        private VlPack vlPack;
        private bool vlTried;
        private string vlPath;          // 읽은 video-links.json(같은 폴더에 decisions.jsonl을 쓴다)
        private int[] vlBest;            // 선분마다 0 = 후보만 · 1 = 확정 있음
        private int[] vlCount;
        private List<int>[] vlClipsOf;
        private int vlSelected = -1;
        private int vlClip = -1;         // 고른 영상 구간
        private float vlClipAt;
        private int vlListTop;
        private readonly Dictionary<string, Texture2D> vlFrames = new();
        private readonly Queue<string> vlFrameOrder = new();

        private bool VideoLinksReady
        {
            get
            {
                if (vlTried) return vlPack?.segments != null;
                vlTried = true;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                try
                {
                    var path = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--hongdal-video-links=", StringComparison.Ordinal))?.Substring("--hongdal-video-links=".Length).Trim('"');
                    if (string.IsNullOrEmpty(path)) path = Environment.GetEnvironmentVariable("HONGDAL_VIDEO_LINKS");
                    if (string.IsNullOrEmpty(path)) path = VideoLinksDefault;
                    if (!File.Exists(path)) return false;
                    vlPack = JsonUtility.FromJson<VlPack>(File.ReadAllText(path));
                    vlPath = path;
                    var n = vlPack?.segments?.Length ?? 0;
                    // 파일의 p는 경도 · 위도 쌍 → 구 지도 미터(이어지는지도Policy.구미터, 구 바탕과 같은 틀)
                    for (var i = 0; i < n; i++)
                    {
                        var p = vlPack.segments[i].p;
                        if (p == null) continue;
                        for (var k = 0; k + 1 < p.Length; k += 2)
                        {
                            var m = 이어지는지도Policy.구미터(p[k], p[k + 1], guSpace.west, guSpace.south);
                            p[k] = m.x; p[k + 1] = m.y;
                        }
                    }
                    vlBest = new int[n]; vlCount = new int[n]; vlClipsOf = new List<int>[n];
                    for (var i = 0; i < n; i++) vlClipsOf[i] = new List<int>();
                    for (var c = 0; c < (vlPack?.clips?.Length ?? 0); c++)
                    {
                        var clip = vlPack.clips[c];
                        if (clip.s < 0 || clip.s >= n) continue;
                        vlCount[clip.s]++;
                        if (clip.st > vlBest[clip.s]) vlBest[clip.s] = clip.st;
                        vlClipsOf[clip.s].Add(c);
                    }
                    foreach (var list in vlClipsOf)
                        list.Sort((x, y) => vlPack.clips[y].st != vlPack.clips[x].st ? vlPack.clips[y].st - vlPack.clips[x].st
                            : string.CompareOrdinal(vlPack.videos[vlPack.clips[x].v].start, vlPack.videos[vlPack.clips[y].v].start));
                    Debug.Log($"Hongdal video links: 선분 {n} · 구간 {vlPack?.clips?.Length ?? 0} · {path}");
                }
                catch (Exception e) { Debug.LogWarning("Hongdal video links: " + e.Message); vlPack = null; }
#endif
                return vlPack?.segments != null;
            }
        }

        private float VideoLinksAlpha => Mathf.Clamp01((guScale - VideoLinksShowScale * 0.7f) / (VideoLinksShowScale * 0.3f));

        // 구 지도 위 선분: 확정은 금색, 후보는 주황. 고른 선분은 민트로 굵게.
        private void DrawGuVideoSegments()
        {
            if (!RoadScreensOn || !VideoLinksReady || PortraitScreen) return;      // 「배달 · 길」 목적에서만 (SagajeongDispatchPurpose.cs)
            var alpha = VideoLinksAlpha;
            if (alpha <= 0.01f) return;
            var view = new Rect(-30, -30, Field.width + 60, Field.height + 60);
            var orange = Ink(0xFF9F4A);
            for (var i = 0; i < vlPack.segments.Length; i++)
            {
                var p = vlPack.segments[i].p;
                if (p == null || p.Length < 4) continue;
                var selected = i == vlSelected;
                var colour = selected ? Mint : vlBest[i] > 0 ? Fade(Gold, alpha) : Fade(orange, 0.9f * alpha);
                var width = selected ? 6f : vlBest[i] > 0 ? 4.5f : Mathf.Clamp(2.6f + vlCount[i] * 0.4f, 2.6f, 4f);
                var casing = Fade(Ink(0x05080B), 0.7f * alpha);
                var previous = GuPoint(p[0], p[1]);
                for (var k = 2; k + 1 < p.Length; k += 2)
                {
                    var point = GuPoint(p[k], p[k + 1]);
                    if (view.Contains(previous) || view.Contains(point)) { Line(previous, point, casing, width + 2.5f); Line(previous, point, colour, width); }
                    previous = point;
                }
            }
        }

        // 누른 자리에서 9점 안의 가장 가까운 선분을 고른다.
        private bool PickVideoSegment(Vector2 pointer)
        {
            if (!RoadScreensOn || !VideoLinksReady || PortraitScreen || VideoLinksAlpha < 0.5f) return false;
            var best = -1;
            var bestDistance = 9f * 9f;
            for (var i = 0; i < vlPack.segments.Length; i++)
            {
                var p = vlPack.segments[i].p;
                if (p == null || p.Length < 4) continue;
                var previous = GuPoint(p[0], p[1]);
                for (var k = 2; k + 1 < p.Length; k += 2)
                {
                    var point = GuPoint(p[k], p[k + 1]);
                    var d = SegmentDistanceSquared(pointer, previous, point);
                    if (d < bestDistance) { bestDistance = d; best = i; }
                    previous = point;
                }
            }
            if (best < 0) return false;
            vlSelected = best;
            vlListTop = 0;
            vlClip = vlClipsOf[best].Count > 0 ? vlClipsOf[best][0] : -1;
            vlClipAt = Time.unscaledTime;
            return true;
        }

        private static float SegmentDistanceSquared(Vector2 q, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            var t = ab.sqrMagnitude < 1e-4f ? 0f : Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude);
            return (a + ab * t - q).sqrMagnitude;
        }

        // 창은 화면 맨 위 층: 누르기는 지도보다 먼저(input), 그리기는 모든 판 뒤에(SagajeongDispatchView.OnGUI).
        private Rect VideoLinkCardRect => new(Width - 392f, 70f, 380f, 470f);
        private bool VideoLinkCardVisible => vlSelected >= 0 && vlPack?.segments != null && vlSelected < vlPack.segments.Length && !PortraitScreen && !PublicDongOpen && GuMapVisible && RoadScreensOn;
        private bool VideoLinkCardCovers(Vector2 point) => VideoLinkCardVisible && VideoLinkCardRect.Contains(point);

        private bool DrawVideoLinkCard(bool input)
        {
            if (!VideoLinkCardVisible) return false;
            if (input == (Event.current.type == EventType.Repaint)) return false;      // 앞 차례는 누르기만, 뒤 차례는 그리기만
            var card = VideoLinkCardRect;
            var segment = vlPack.segments[vlSelected];
            var clips = vlClipsOf[vlSelected];
            var current = Event.current;
            Paint(card, Fade(Canvas, 0.95f), 10);
            var x = card.x + 12f;
            var wide = card.width - 24f;
            Text(new Rect(x, card.y + 6f, wide - 40f, 24f), string.IsNullOrEmpty(segment.name) ? "이름 없는 길" : segment.name, 16, Paper, true);
            var confirmed = clips.Count(c => vlPack.clips[c].st > 0);
            Text(new Rect(x, card.y + 28f, wide - 40f, 16f), $"{segment.code} · 영상 구간 {clips.Count}(확정 {confirmed} · 후보 {clips.Count - confirmed})", 11, Soft);
            var close = new Rect(card.xMax - 34f, card.y + 6f, 26f, 22f);
            Text(close, "×", 14, Soft, false, TextAnchor.MiddleCenter);

            // 장면 넘겨 보기: 2초마다 뽑은 장면을 0.5초씩(4배 빠르게) 돌린다.
            var screen = new Rect(x, card.y + 50f, wide, wide * 9f / 16f);
            Paint(screen, Ink(0x05080B), 6);
            VlClip clip = vlClip >= 0 && vlClip < vlPack.clips.Length ? vlPack.clips[vlClip] : null;
            var video = clip != null ? vlPack.videos[clip.v] : null;
            if (clip != null && current.type == EventType.Repaint)
            {
                var every = Mathf.Max(1, vlPack.frameEvery);
                var pad = clip.st > 0 ? 0f : CandidatePadSeconds;      // 후보는 시각이 ±1분쯤 어긋날 수 있어 앞뒤를 더 보여 준다(12-01 확정 6건 대조)
                var first = Mathf.FloorToInt(Mathf.Max(0f, clip.a - pad) / every) + 1;
                var last = Mathf.Max(first, Mathf.FloorToInt((clip.b + pad) / every) + 1);
                var index = first + (int)((Time.unscaledTime - vlClipAt) / 0.5f) % (last - first + 1);
                var texture = VideoFrame(video, index);
                if (texture != null) GUI.DrawTexture(screen, texture, ScaleMode.ScaleToFit);
                else Text(screen, "이 영상의 장면이 아직 없습니다\n(장면 뽑기 전이거나 원본이 N:\\개인 밖에 있음)", 12, Soft, false, TextAnchor.MiddleCenter, true);
                var second = (index - 1) * every;
                var inside = second + every > clip.a && second < clip.b;
                Paint(new Rect(screen.x, screen.yMax - 26f, screen.width, 26f), Fade(Ink(0x05080B), 0.72f), 0);      // 밝은 장면에서도 읽히게
                Text(new Rect(screen.x + 6f, screen.yMax - 22f, screen.width - 12f, 18f), $"{ClockOf(video, second)} · 영상 {second / 60}:{second % 60:00}" + (clip.st > 0 ? "" : inside ? " · 추정 시각" : " · 앞뒤"), 11, inside || clip.st > 0 ? Gold : Soft, true);
            }
            var y = screen.yMax + 6f;
            Text(new Rect(x, y, wide, 16f), clip == null ? "" : clip.how, 10, clip != null && clip.st > 0 ? Gold : Soft);
            y += 18f;
            if (clip != null && !string.IsNullOrEmpty(clip.trip)) { Text(new Rect(x, y, wide, 16f), clip.trip, 10, Soft); }
            y += 20f;

            // 영상 구간 목록(6줄씩)
            var rows = 4;
            Rect? more = null;
            var hits = new List<(Rect, int)>();
            for (var r = 0; r < rows && vlListTop + r < clips.Count; r++)
            {
                var c = clips[vlListTop + r];
                var item = vlPack.clips[c];
                var v = vlPack.videos[item.v];
                var row = new Rect(x, y + r * 24f, wide, 22f);
                if (c == vlClip) Paint(row, Fade(Mint, 0.16f), 5);
                Paint(new Rect(row.x + 4f, row.y + 7f, 8f, 8f), item.st > 0 ? Gold : Ink(0xFF9F4A), 4);
                Text(new Rect(row.x + 18f, row.y, row.width - 18f, row.height),
                    $"{DateOf(v)} {ClockOf(v, item.a)} · {Mathf.Max(1, Mathf.RoundToInt(item.b - item.a))}초 · {(item.st > 0 ? "확정" : "후보")}", 11, Paper);
                hits.Add((row, c));
            }
            if (clips.Count > rows)
            {
                more = new Rect(x, y + rows * 24f, wide, 18f);
                Text(more.Value, $"더 보기 · {vlListTop / rows + 1}/{(clips.Count + rows - 1) / rows}쪽", 10, Mint);
            }
            var open = new Rect(card.xMax - 100f, card.yMax - 38f, 88f, 28f);
            if (clip != null) { Paint(open, Tile, 7); Text(open, "원본 열기", 11, Paper, true, TextAnchor.MiddleCenter); }
            // 후보 확인(12-01 「너가 제안해준 대로」): 장면을 보고 이 길이 맞으면 확정, 아니면 뺀다. 결정은 D:의 decisions.jsonl에만 쓴다.
            var yes = new Rect(x, card.yMax - 38f, 74f, 28f);
            var no = new Rect(x + 80f, card.yMax - 38f, 60f, 28f);
            var next = new Rect(x + 146f, card.yMax - 38f, 120f, 28f);
            var undecided = clip != null && clip.st == 0;
            if (undecided)
            {
                Paint(yes, Gold, 7); Text(yes, "이 길 맞음", 11, Canvas, true, TextAnchor.MiddleCenter);
                Paint(no, Ink(0x5A3B3B), 7); Text(no, "아님", 11, Paper, true, TextAnchor.MiddleCenter);
            }
            Paint(next, Mint, 7); Text(next, $"다음 후보 · {VideoCandidatesLeft}", 11, Canvas, true, TextAnchor.MiddleCenter);
            Text(new Rect(x, card.yMax - 58f, wide, 16f), "내부 검토용 · 배포 아님 · 확인 결과는 PC(D:)에만 저장", 9, Fade(Soft, 0.8f));

            if (current.type == EventType.MouseUp && current.button == 0 && card.Contains(current.mousePosition))
            {
                current.Use();
                if (close.Contains(current.mousePosition)) { vlSelected = -1; vlClip = -1; return true; }
                foreach (var (row, c) in hits)
                    if (row.Contains(current.mousePosition)) { vlClip = c; vlClipAt = Time.unscaledTime; return true; }
                if (more.HasValue && more.Value.Contains(current.mousePosition)) { vlListTop = vlListTop + rows >= clips.Count ? 0 : vlListTop + rows; return true; }
                if (clip != null && open.Contains(current.mousePosition)) OpenOriginalVideo(video, clip.a);
                if (undecided && yes.Contains(current.mousePosition)) DecideVideoClip(vlClip, true);
                if (undecided && no.Contains(current.mousePosition)) DecideVideoClip(vlClip, false);
                if (next.Contains(current.mousePosition)) GoNextVideoCandidate();
                return true;
            }
            if ((current.type == EventType.MouseDown || current.type == EventType.MouseDrag || current.type == EventType.ScrollWheel) && card.Contains(current.mousePosition))
            {
                current.Use();
                return true;
            }
            return false;
        }

        private readonly System.Collections.Generic.Dictionary<string, bool> vlFramesExist = new();
        private bool VideoFramesExist(VlVideo video)
        {
            if (video == null || string.IsNullOrEmpty(video.frames) || string.IsNullOrEmpty(vlPack?.framesRoot)) return false;
            if (vlFramesExist.TryGetValue(video.frames, out var known)) return known;
            var ok = false;
            try { ok = File.Exists(Path.Combine(vlPack.framesRoot, video.frames, "done.json")); } catch (Exception) { }
            vlFramesExist[video.frames] = ok;
            return ok;
        }

        private int VideoCandidatesLeft
        {
            get
            {
                var n = 0;
                if (vlPack?.clips != null) foreach (var c in vlPack.clips) if (c.st == 0) n++;
                return n;
            }
        }

        // 맞음 → 확정(금색), 아님 → 목록에서 뺌. 한 줄씩 decisions.jsonl에 덧붙인다(export.py가 다음 갱신 때 읽는다).
        private void DecideVideoClip(int index, bool ok)
        {
            var clip = vlPack.clips[index];
            var segment = vlPack.segments[clip.s];
            var video = vlPack.videos[clip.v];
            var key = string.IsNullOrEmpty(clip.key) ? $"{segment.id}|{video.name}|{clip.a:0.0}" : clip.key;
            try
            {
                var file = Path.Combine(Path.GetDirectoryName(vlPath) ?? ".", "decisions.jsonl");
                var line = "{\"key\":\"" + key.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\",\"ok\":" + (ok ? "true" : "false") +
                           ",\"at\":\"" + DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss") + "\",\"segment\":\"" + segment.code + "\",\"video\":\"" + video.name + "\"}";
                File.AppendAllText(file, line + "\n");
            }
            catch (Exception e)
            {
                guNotice = "확인 결과를 저장하지 못했습니다 · " + e.Message;
                guNoticeUntil = Time.unscaledTime + 5f;
                return;
            }
            if (ok)
            {
                clip.st = 1;
                clip.how = "확정 · 사용자가 장면으로 확인 " + DateTime.Now.ToString("yyyy-MM-dd");
                vlBest[clip.s] = 1;
                GoNextVideoCandidate();
            }
            else
            {
                clip.st = -1;
                vlClipsOf[clip.s].Remove(index);
                vlCount[clip.s] = vlClipsOf[clip.s].Count;
                GoNextVideoCandidate();
            }
        }

        // 아직 확인하지 않은 후보 중 볼 만한 것(큰길 · 길게 · 달림 구간에 맞춤)을 골라 그 선분으로 지도를 옮긴다.
        private void GoNextVideoCandidate()
        {
            var best = -1;
            var bestScore = float.MinValue;
            for (var c = 0; c < vlPack.clips.Length; c++)
            {
                var clip = vlPack.clips[c];
                if (clip.st != 0) continue;
                if (!VideoFramesExist(vlPack.videos[clip.v])) continue;      // 장면이 있는 영상만
                if (clip.pri > bestScore) { bestScore = clip.pri; best = c; }
            }
            if (best < 0)
            {
                guNotice = "확인할 후보가 더 없습니다";
                guNoticeUntil = Time.unscaledTime + 4f;
                return;
            }
            var chosen = vlPack.clips[best];
            vlSelected = chosen.s;
            vlClip = best;
            vlClipAt = Time.unscaledTime;
            var at = vlClipsOf[chosen.s].IndexOf(best);
            vlListTop = at < 0 ? 0 : at / 4 * 4;
            var p = vlPack.segments[chosen.s].p;
            if (p == null || p.Length < 2) return;
            var mid = p.Length / 4 * 2;
            guScale = Mathf.Max(guScale, 0.22f);
            guOrigin = new Vector2((Field.width - 400f) * 0.5f - p[mid] * guScale, Field.height * 0.5f - (guSpace.height - p[mid + 1]) * guScale);
            guManual = true;
            ClampGu();
        }

        private static string DateOf(VlVideo video) =>
            DateTime.TryParse(video.start, out var t) ? $"{t.Month}/{t.Day}" : "";

        private static string ClockOf(VlVideo video, float second) =>
            DateTime.TryParse(video.start, out var t) ? t.AddSeconds(second).ToString("HH:mm:ss") : $"{(int)second / 60}:{(int)second % 60:00}";

        private Texture2D VideoFrame(VlVideo video, int index)
        {
            if (video == null || string.IsNullOrEmpty(video.frames) || string.IsNullOrEmpty(vlPack.framesRoot)) return null;
            var path = Path.Combine(vlPack.framesRoot, video.frames, $"f_{index:00000}.jpg");
            if (vlFrames.TryGetValue(path, out var cached)) return cached;
            Texture2D texture = null;
            try
            {
                if (File.Exists(path))
                {
                    texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
                    if (!texture.LoadImage(File.ReadAllBytes(path))) { UnityEngine.Object.Destroy(texture); texture = null; }
                }
            }
            catch (Exception) { texture = null; }
            vlFrames[path] = texture;
            vlFrameOrder.Enqueue(path);
            while (vlFrameOrder.Count > 96)
            {
                var old = vlFrameOrder.Dequeue();
                if (vlFrames.TryGetValue(old, out var t) && t != null) UnityEngine.Object.Destroy(t);
                vlFrames.Remove(old);
            }
            return texture;
        }

        private void OpenOriginalVideo(VlVideo video, float second)
        {
            guNotice = $"원본 영상을 엽니다 · {(int)second / 60}분 {(int)second % 60}초부터 보세요";
            guNoticeUntil = Time.unscaledTime + 5f;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(video.path) { UseShellExecute = true }); }
            catch (Exception e) { guNotice = "원본을 열지 못했습니다(N: 드라이브 연결 확인) · " + e.Message; }
#endif
        }
    }
}
