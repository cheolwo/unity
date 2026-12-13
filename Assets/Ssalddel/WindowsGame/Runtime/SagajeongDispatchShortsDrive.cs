using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Ssalddel.WindowsGame
{
    // 홍달 배달 기록 쇼츠 — 「하루 주행」 녹화 (Claude · 2026-12-13)
    //  사용자(12-13 17:32): 디오라마를 보다가 실제 영상으로 넘어가면 어지럽다 → 가게 주소에 디오라마 건물을 정해 두고,
    //  그 건물을 촬영한 가게처럼(매장 영상에서 뽑은 앞모습 사진을 앞면에) 바꿔, 디오라마 안에서 카메라가 가게에서 가게로 주행하듯 오간다.
    //  쇼츠 첫머리 녹화(SagajeongDispatchShortsIntro.cs) 뒤에 붙는다. 요청이 없으면(shorts-drive-request.json 없음) 아무것도 하지 않는다.
    //  프레임: shorts-intro\<날짜>-drive\f-0000.jpg … 와 가게마다 닿는 프레임 번호 drive-marks.json(편집에서 배달료를 올리는 때).
    //  이 파일의 이름은 sd/Sd 앞머리(다른 partial과 겹치지 않게).
    public sealed partial class SagajeongDispatchView
    {
        [Serializable]
        private sealed class SdStop
        {
            public int[] idx;          // 이 가게에서 받은 배달 번호(0부터)
            public float x;            // 가게 자리(구 지도 미터)
            public float y;
            public string name;        // 가게 이름(이름표)
            public string kind;
            public string clock;       // "HH:MM"
            public string facade;      // 가게 앞모습 사진(jpg, Windows 경로) — 없으면 빈 문자열
        }

        [Serializable]
        private sealed class SdDay
        {
            public string day;
            public float legMin = 1.4f;     // 가게 사이 주행 길이(초)
            public float legMax = 2.8f;
            public float hold = 1.4f;       // 가게 앞에서 머무는 길이(초)
            public float rise = 1.2f;       // 가게에서 위로 올라와 넓게 보는 길이(초)
            public float down = 1.8f;       // 넓게 본 데서 가게로 내려가는 길이(초)
            public float show = 0.9f;       // 법정동 경계를 넓게 보여 주며 머무는 길이(초)
            public float facadeWidth = 44f; // 사진 판 크기(디오라마 미터)
            public float facadeHeight = 19f;
            public float facadeLift = 34f;  // 가게 건물 위로 띄우는 높이(디오라마 미터)
            public SdStop[] stops;
        }

        [Serializable]
        private sealed class SdRequest
        {
            public string schema;
            public SdDay[] days;
        }

        [Serializable]
        private sealed class SdMark
        {
            public int stop;
            public int legStart;
            public int arrive;
            public int holdEnd;
        }

        [Serializable]
        private sealed class SdMarks
        {
            public string day;
            public int frames;
            public string note = string.Empty;
            public List<SdMark> marks = new List<SdMark>();
        }

        private readonly List<GameObject> sdFacades = new List<GameObject>();
        private readonly List<Vector3[]> sdBorder = new List<Vector3[]>();      // 지금 보여 줄 법정동 경계(디오라마 미터)
        private float sdBorderAlpha;

        // 법정동 경계: 화면에 점선처럼 찍는다(DrawShortsIntroDioramaLabels에서 부름)
        private void SdDrawBorder(Camera camera, float scale, float show)
        {
            if (sdBorderAlpha <= 0.01f || sdBorder.Count == 0 || camera == null) return;
            var gold = new Color(0.95f, 0.76f, 0.31f, Mathf.Clamp01(0.95f * sdBorderAlpha * show));
            var shade = new Color(0.05f, 0.09f, 0.15f, Mathf.Clamp01(0.55f * sdBorderAlpha * show));
            foreach (var ring in sdBorder)
            {
                Vector2 prevP = default; var prevOk = false;
                for (var k = 0; k < ring.Length; k++)
                {
                    var p = camera.WorldToScreenPoint(ring[k]);
                    var ok = p.z > 0f; var q = new Vector2(p.x / scale, (Screen.height - p.y) / scale);
                    if (ok && prevOk)
                    {
                        var len = (q - prevP).magnitude; var steps = Mathf.Clamp(Mathf.CeilToInt(len / 1.6f), 1, 600);
                        for (var j = 0; j <= steps; j++) Disc(Vector2.Lerp(prevP, q, j / (float)steps) + new Vector2(0.6f, 0.6f), 2.0f, shade);
                        for (var j = 0; j <= steps; j++) Disc(Vector2.Lerp(prevP, q, j / (float)steps), 1.5f, gold);
                    }
                    prevP = q; prevOk = ok;
                }
            }
        }

        // 사진 판이 늘 카메라 쪽을 보게(앞면 = 로컬 -z 쪽)
        private void SdFaceCamera(int index)
        {
            if (index < 0 || index >= sdFacades.Count || sdFacades[index] == null) return;
            var cam = dioramaCamera != null ? dioramaCamera : Camera.main;
            if (cam == null) return;
            var go = sdFacades[index];
            var away = go.transform.position + Vector3.up * 8f - cam.transform.position;
            away.y = Mathf.Clamp(away.y, -away.magnitude * 0.35f, away.magnitude * 0.35f);      // 판이 너무 눕지 않게
            if (away.sqrMagnitude > 1f) go.transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
        }

        private IEnumerator SdDrive(SiDay day, string root, int fps, List<string> summary)
        {
            var requestPath = Path.Combine(Path.GetDirectoryName(root.TrimEnd('\\', '/')) ?? root, "shorts-drive-request.json");
            if (!File.Exists(requestPath)) yield break;
            SdDay sd = null;
            try
            {
                var request = JsonUtility.FromJson<SdRequest>(File.ReadAllText(requestPath));
                if (request?.days != null) foreach (var d in request.days) if (d != null && d.day == day.day) sd = d;
            }
            catch (Exception exception) { summary.Add("drive request: " + exception.Message); }
            if (sd?.stops == null || sd.stops.Length == 0 || !EnsureCapitalHex()) yield break;
            var folder = Path.Combine(root, day.day + "-drive");
            var marks = new SdMarks { day = day.day };

            // 1) 실을 동: 가게가 있는 동 + 가게 사이 직선이 지나는 동(300m마다)
            var codes = new List<string>(); var names = new Dictionary<string, string>();
            void AddDong(Vector2 p)
            {
                var cell = CapitalHexAt(p);
                var dong = cell >= 0 ? CapitalHexDongOf(cell) : null;
                if (dong == null || string.IsNullOrEmpty(dong.code) || codes.Contains(dong.code)) return;
                codes.Add(dong.code); names[dong.code] = dong.name ?? string.Empty;
            }
            foreach (var s in sd.stops) AddDong(new Vector2(s.x, s.y));
            for (var i = 1; i < sd.stops.Length; i++)
            {
                var a = new Vector2(sd.stops[i - 1].x, sd.stops[i - 1].y); var b = new Vector2(sd.stops[i].x, sd.stops[i].y);
                var steps = Mathf.Clamp(Mathf.CeilToInt((b - a).magnitude / 300f), 1, 40);
                for (var k = 1; k < steps; k++) AddDong(Vector2.Lerp(a, b, k / (float)steps));
            }
            string baseCode = null;
            foreach (var code in codes) if (FindPublicDongBytes(code, out _) != null) { baseCode = code; break; }
            if (baseCode == null || !OpenPublicDong(baseCode, names[baseCode], string.Empty)) { summary.Add("drive: no diorama"); yield break; }
            Directory.CreateDirectory(folder);
            SetPublicDongShorts(true);
            pdFollow = -1;
            SiReadOrigin(baseCode);
            siLabels.Clear();
            var all = new Bounds(Vector3.zero, Vector3.zero); var first = true;
            foreach (Transform child in pdongRoot.transform)
            {
                var filter = child.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;
                if (first) { all = filter.sharedMesh.bounds; first = false; } else all.Encapsulate(filter.sharedMesh.bounds);
            }
            var loaded = 1;
            foreach (var code in codes)
            {
                if (code == baseCode || loaded >= 40) continue;
                bool ok; Bounds placed;
                try { ok = SiAttachDong(code, out placed); }
                catch (Exception exception) when (exception is IOException || exception is ArgumentException || exception is InvalidDataException) { ok = false; placed = default; }
                if (!ok) continue;
                loaded++;
                all.Encapsulate(placed);
                yield return null;
            }
            pdongExtent = Mathf.Max(pdongExtent, Mathf.Max(all.extents.x + Mathf.Abs(all.center.x), all.extents.z + Mathf.Abs(all.center.z)));

            // 2) 가게 자리(디오라마 미터)와 앞모습 판
            var at = new Vector3[sd.stops.Length];
            for (var i = 0; i < sd.stops.Length; i++) at[i] = SiLocal(SiGuLon(sd.stops[i].x), SiGuLat(sd.stops[i].y));
            var shader = Resources.Load<Shader>("HongdalSynty");
            for (var i = 0; i < sd.stops.Length; i++)
            {
                var s = sd.stops[i];
                if (shader == null || string.IsNullOrEmpty(s.facade) || !File.Exists(s.facade)) { sdFacades.Add(null); continue; }
                var into = i > 0 ? (at[i] - at[i - 1]) : (i + 1 < at.Length ? (at[i + 1] - at[i]) * -1f : Vector3.forward);
                into.y = 0f; if (into.sqrMagnitude < 1f) into = Vector3.forward;
                into.Normalize();
                var texture = new Texture2D(2, 2, TextureFormat.RGB24, true);
                if (!texture.LoadImage(File.ReadAllBytes(s.facade), false)) { Destroy(texture); sdFacades.Add(null); continue; }
                texture.wrapMode = TextureWrapMode.Clamp;
                var w = sd.facadeWidth; var h = w * texture.height / Mathf.Max(1f, texture.width);
                if (h > sd.facadeHeight * 1.4f) { h = sd.facadeHeight * 1.4f; w = h * texture.width / Mathf.Max(1f, texture.height); }
                var mesh = new Mesh { name = "Shorts facade " + i };
                mesh.vertices = new[] { new Vector3(-w / 2f, 0f, 0f), new Vector3(w / 2f, 0f, 0f), new Vector3(-w / 2f, h, 0f), new Vector3(w / 2f, h, 0f) };
                mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
                mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
                mesh.triangles = new[] { 0, 2, 1, 2, 3, 1, 0, 1, 2, 2, 1, 3 };      // 앞뒤 모두 보이게
                mesh.RecalculateBounds();
                var go = new GameObject("Shorts facade " + i);
                // 12-13 1차 녹화: 건물 앞에 세운 판은 다른 건물에 가리고 어둡게 보였다 → 가게 건물 바로 위에 띄운 사진 판(늘 카메라를 본다)
                go.transform.position = at[i] + Vector3.up * sd.facadeLift;
                go.SetActive(false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = new Material(shader) { name = "Shorts facade " + i, mainTexture = texture };
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                sdFacades.Add(go);
            }

            // 3) 주행(12-13 18:03 · 18:28 사용자): 가게에서 위로 올라가 그 가게가 든 법정동 경계가 다 보일 만큼 넓게 → 경계와 동 이름을 보여 주고
            //    → 그 가게로 내려가 확대 → 머묾. 가게마다 되풀이한다. 천천히. 한 카메라로 끊지 않고 이어 간다.
            Time.captureFramerate = fps;
            siWhite = 0f;
            var frame = 0;
            float Clock(string c, float fallback)
            {
                if (!string.IsNullOrEmpty(c) && c.Length >= 5 && int.TryParse(c.Substring(0, 2), out var hh) && int.TryParse(c.Substring(3, 2), out var mm)) return hh + mm / 60f;
                return fallback;
            }
            // 가게마다 법정동(구 지도 경계 자료) → 디오라마 미터의 경계선 · 범위 · 이름
            var bRings = new List<Vector3[]>[sd.stops.Length]; var bBox = new Bounds[sd.stops.Length]; var bName = new string[sd.stops.Length]; var bCode = new string[sd.stops.Length];
            var ringCache = new Dictionary<string, (List<Vector3[]> rings, Bounds box)>();
            for (var i = 0; i < sd.stops.Length; i++)
            {
                var dong = guSpace != null ? GuDongAt(new Vector2(sd.stops[i].x, sd.stops[i].y)) : null;
                if (dong == null || dong.rings == null) { bRings[i] = new List<Vector3[]>(); bBox[i] = new Bounds(at[i], new Vector3(800f, 0f, 800f)); continue; }
                if (!ringCache.TryGetValue(dong.code, out var got))
                {
                    var rings = new List<Vector3[]>(); var box = new Bounds(); var firstPt = true;
                    foreach (var ring in dong.rings)
                    {
                        if (ring.p == null || ring.p.Length < 6) continue;
                        var pts = new Vector3[ring.p.Length / 2 + 1];
                        for (var k = 0; k + 1 < ring.p.Length; k += 2)
                        {
                            var v = SiLocal(SiGuLon(ring.p[k]), SiGuLat(ring.p[k + 1])); v.y = 3f; pts[k / 2] = v;
                            if (firstPt) { box = new Bounds(v, Vector3.zero); firstPt = false; } else box.Encapsulate(v);
                        }
                        pts[pts.Length - 1] = pts[0];
                        rings.Add(pts);
                    }
                    got = (rings, box); ringCache[dong.code] = got;
                }
                bRings[i] = got.rings; bBox[i] = got.box; bName[i] = dong.name; bCode[i] = dong.code;
            }
            var cam0 = dioramaCamera != null ? dioramaCamera : Camera.main;
            var tanV = Mathf.Tan(16f * Mathf.Deg2Rad); var tanH = tanV * (cam0 != null && cam0.pixelHeight > 0 ? cam0.pixelWidth / (float)cam0.pixelHeight : 0.5625f);
            const float nearDist = 190f, nearPitch = 27f, widePitch = 70f;
            float Fit(Bounds bx, float yawDeg)      // 이 범위가 화면 안에 다 들어오는 카메라 거리
            {
                var rv = new Vector2(Mathf.Cos(yawDeg * Mathf.Deg2Rad), -Mathf.Sin(yawDeg * Mathf.Deg2Rad)); var fv = new Vector2(-rv.y, rv.x);
                float hw = 0f, hd = 0f;
                for (var cx = -1; cx <= 1; cx += 2) for (var cz = -1; cz <= 1; cz += 2)
                {
                    var cc = new Vector2(bx.extents.x * cx, bx.extents.z * cz);
                    hw = Mathf.Max(hw, Mathf.Abs(Vector2.Dot(cc, rv))); hd = Mathf.Max(hd, Mathf.Abs(Vector2.Dot(cc, fv)));
                }
                var sinP = Mathf.Sin(widePitch * Mathf.Deg2Rad);
                return Mathf.Clamp(Mathf.Max(hw / tanH, hd * sinP / tanV) * 1.3f, 900f, 9000f);
            }
            var yaw = 20f;
            var lastClock = Clock(sd.stops[0].clock, 12f) - 0.15f;
            var prev = at[0]; var prevIsStore = false;
            pdTarget = new Vector3(bBox[0].center.x, 0f, bBox[0].center.z); pdYaw = yaw; pdPitch = widePitch; pdDistance = Fit(bBox[0], yaw);
            for (var warm = 0; warm < fps; warm++) { pdFollow = -1; yield return null; }
            for (var i = 0; i < sd.stops.Length; i++)
            {
                var s = sd.stops[i];
                var mark = new SdMark { stop = i, legStart = frame };
                var target = at[i];
                var length = Vector3.Distance(prev, target);
                var heading = length > 1f ? Mathf.Atan2(target.x - prev.x, target.z - prev.z) * Mathf.Rad2Deg : yaw;
                var box = bBox[i]; var sameDong = i > 0 && bCode[i] != null && bCode[i] == bCode[i - 1];
                box.Encapsulate(target);      // 넓게 볼 땐 이번 가게의 법정동 하나만 화면에 꽉 차게(앞 동까지 넣으면 너무 멀어진다 — 18:40 촬영)
                var yaw0 = pdYaw; var turn = Mathf.DeltaAngle(yaw0, heading); var yawW = yaw0 + turn * 0.5f;
                var high = Fit(box, yawW);
                var wideAt = new Vector3(box.center.x, 0f, box.center.z);
                var nUp = prevIsStore ? Mathf.RoundToInt(sd.rise * fps) : 0;
                var nShow = Mathf.RoundToInt((sd.show + Mathf.Clamp(length / 3000f, 0f, 0.6f)) * fps);
                var nDown = Mathf.RoundToInt(sd.down * fps);
                var clockTo = Clock(s.clock, lastClock + 0.2f);
                var total = nUp + nShow + nDown;
                var from0 = pdTarget; var dist0 = pdDistance; var pitch0 = pdPitch;
                for (var f = 0; f < total; f++)
                {
                    var g = f / (float)Mathf.Max(1, total - 1);
                    Vector3 tgt; float dist, pitch, yawNow, border;
                    if (f < nUp)      // 위로 올라가 법정동 전체가 보이게
                    {
                        var k = SiEase(f / (float)Mathf.Max(1, nUp - 1));
                        tgt = Vector3.Lerp(from0, wideAt, k); dist = Mathf.Lerp(dist0, high, k); pitch = Mathf.Lerp(pitch0, widePitch, k);
                        yawNow = Mathf.LerpAngle(yaw0, yawW, k); border = Mathf.Clamp01((k - 0.35f) / 0.5f);
                    }
                    else if (f < nUp + nShow)      // 경계 · 동 이름을 보여 준다(살짝 돈다)
                    {
                        var k = (f - nUp) / (float)Mathf.Max(1, nShow - 1);
                        tgt = prevIsStore ? wideAt : Vector3.Lerp(from0, wideAt, SiEase(k)); dist = prevIsStore ? high : Mathf.Lerp(dist0, high, SiEase(k)); pitch = widePitch;
                        yawNow = yawW + 4f * k; border = prevIsStore ? 1f : Mathf.Clamp01(k / 0.4f);
                    }
                    else      // 그 가게로 내려가며 확대
                    {
                        var k = SiEase((f - nUp - nShow) / (float)Mathf.Max(1, nDown - 1));
                        tgt = Vector3.Lerp(wideAt, target + Vector3.up * 24f, k); dist = Mathf.Lerp(high, nearDist, k); pitch = Mathf.Lerp(widePitch, nearPitch, k);
                        yawNow = Mathf.LerpAngle(yawW + 4f, heading, k); border = 1f - Mathf.Clamp01(k / 0.55f);
                    }
                    pdFollow = -1;
                    pdTarget = tgt; pdDistance = dist; pdPitch = pitch; pdYaw = yawNow;
                    sdBorder.Clear(); sdBorder.AddRange(bRings[i]); if (i > 0 && !sameDong && f < nUp) sdBorder.AddRange(bRings[i - 1]);
                    sdBorderAlpha = border;
                    var showNext = f >= nUp;
                    siLabels.Clear();
                    if (border > 0.05f && !string.IsNullOrEmpty(bName[i])) siLabels.Add(new SiLabel { At = new Vector3(bBox[i].center.x, 0f, bBox[i].center.z), Text = bName[i], Kind = 2, Count = 1 });
                    if (showNext) siLabels.Add(new SiLabel { At = target, Text = $"{s.idx[0] + 1}번 픽업 · {s.name}", Kind = 3, Count = 1 });
                    else if (i > 0) siLabels.Add(new SiLabel { At = prev, Text = $"{sd.stops[i - 1].idx[0] + 1}번 픽업 · {sd.stops[i - 1].name}", Kind = 3, Count = 1 });
                    var cur = f >= nUp + nShow ? i : (f < nUp ? i - 1 : -1);
                    for (var j = 0; j < sdFacades.Count; j++) if (sdFacades[j] != null) sdFacades[j].SetActive(j == cur);
                    var near = f >= nUp + nShow ? SiEase((f - nUp - nShow) / (float)Mathf.Max(1, nDown - 1)) : 0f;
                    Shader.SetGlobalVector(SiPickId, new Vector4(target.x, target.z, 34f, Mathf.Max(0.35f, near)));
                    siRider = null;
                    SiSetClock(SiDate(day), Mathf.Lerp(lastClock, clockTo, g));
                    SdFaceCamera(cur);
                    yield return SiShoot(folder, frame++);
                }
                sdBorderAlpha = 0f;
                mark.arrive = frame;
                var hold = Mathf.RoundToInt(sd.hold * fps);
                for (var f = 0; f < hold; f++)
                {
                    var raw = f / (float)Mathf.Max(1, hold - 1);
                    pdFollow = -1;
                    pdTarget = target + Vector3.up * 24f;
                    pdYaw = heading + 12f * SiEase(raw);       // 가게 둘레로 천천히 돈다(정지 화면이 되지 않게)
                    pdDistance = Mathf.Lerp(nearDist, nearDist * 0.9f, raw);
                    pdPitch = nearPitch;
                    Shader.SetGlobalVector(SiPickId, new Vector4(target.x, target.z, 34f, 1f));
                    SdFaceCamera(i);
                    yield return SiShoot(folder, frame++);
                }
                mark.holdEnd = frame;
                marks.marks.Add(mark);
                yaw = pdYaw; lastClock = clockTo; prev = target; prevIsStore = true;
            }
            sdBorder.Clear(); sdBorderAlpha = 0f;
            marks.frames = frame;
            File.WriteAllText(Path.Combine(folder, "drive-marks.json"), JsonUtility.ToJson(marks, true));
            summary.Add($"{Path.GetFileName(folder)} dongs {loaded}/{codes.Count} stops {sd.stops.Length} frames {frame}");
            foreach (var go in sdFacades)
            {
                if (go == null) continue;
                var r = go.GetComponent<MeshRenderer>();
                if (r != null && r.sharedMaterial != null) { if (r.sharedMaterial.mainTexture != null) Destroy(r.sharedMaterial.mainTexture); Destroy(r.sharedMaterial); }
                var f2 = go.GetComponent<MeshFilter>();
                if (f2 != null && f2.sharedMesh != null) Destroy(f2.sharedMesh);
                Destroy(go);
            }
            sdFacades.Clear();
            siRider = null; siTrail.Clear();
            Shader.SetGlobalVector(SiPickId, Vector4.zero);
            SiClearClock();
            Time.captureFramerate = 0;
            SetPublicDongShorts(false);
            ClosePublicDong();
            siLabels.Clear();
            for (var w = 0; w < 4; w++) yield return null;
        }
    }
}
