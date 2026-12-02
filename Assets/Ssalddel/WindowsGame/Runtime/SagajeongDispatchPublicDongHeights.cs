using UnityEngine;

namespace Ssalddel.WindowsGame
{
    // 공개 정밀판 동 디오라마: 건물 높이 격자(12-02 01:05). 쇼츠 카메라가 건물에 가려지거나 건물 안을 지나갈 때 위로 올리는 데 쓴다.
    // 물리 모듈 없이, 동 그물의 지붕 삼각형을 3 m 칸에 찍어 둔 것으로 눈길(기사님 → 카메라)이 막히는지 본다.
    public sealed partial class SagajeongDispatchView
    {
        private float[] pdHeights;
        private int pdHeightsSize;
        private float pdHeightsHalf;
        private const float PdHeightsCell = 3f;

        private void BuildPublicDongHeights()
        {
            pdHeights = null;
            if (pdongRoot == null) return;
            pdHeightsHalf = Mathf.Max(60f, pdongExtent * 1.3f);
            pdHeightsSize = Mathf.Clamp(Mathf.CeilToInt(pdHeightsHalf * 2f / PdHeightsCell), 8, 2400);
            var heights = new float[pdHeightsSize * pdHeightsSize];
            foreach (var filter in pdongRoot.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                var vertices = mesh.vertices;
                var triangles = mesh.triangles;
                for (var t = 0; t + 2 < triangles.Length; t += 3)
                {
                    Vector3 a = vertices[triangles[t]], b = vertices[triangles[t + 1]], c = vertices[triangles[t + 2]];
                    if (Mathf.Max(a.y, Mathf.Max(b.y, c.y)) < 3f) continue;      // 높이 3 m 넘는 곳이 있는 삼각형(지붕 · 벽 · 나무)만, 찍는 점마다 제 높이로(12-02 02:50: 나무가 카메라를 가리던 것)
                    var longest = Mathf.Max((b - a).magnitude, Mathf.Max((c - a).magnitude, (c - b).magnitude));
                    var steps = Mathf.Clamp(Mathf.CeilToInt(longest / (PdHeightsCell * 0.6f)), 1, 60);
                    for (var i = 0; i <= steps; i++)
                        for (var j = 0; j <= steps - i; j++)
                        {
                            var p = a + (b - a) * ((float)i / steps) + (c - a) * ((float)j / steps);
                            var x = (int)((p.x + pdHeightsHalf) / PdHeightsCell); var z = (int)((p.z + pdHeightsHalf) / PdHeightsCell);
                            if (x < 0 || z < 0 || x >= pdHeightsSize || z >= pdHeightsSize) continue;
                            var at = z * pdHeightsSize + x;
                            if (p.y >= 3f && p.y > heights[at]) heights[at] = p.y;
                        }
                }
            }
            pdHeights = heights;
        }

        // 눈길이 건물에 막히나: from(기사님 머리쯤)에서 to(카메라)까지 2 m마다 높이 격자와 견준다.
        private bool PdSightBlocked(Vector3 from, Vector3 to)
        {
            if (pdHeights == null) return false;
            var span = to - from; var length = span.magnitude;
            var count = Mathf.Clamp(Mathf.CeilToInt(length / 2f), 2, 80);
            for (var i = 2; i <= count; i++)      // 기사님 바로 곁 두 칸은 건너뛴다(길가 건물 처마)
            {
                var p = from + span * ((float)i / count);
                var x = (int)((p.x + pdHeightsHalf) / PdHeightsCell); var z = (int)((p.z + pdHeightsHalf) / PdHeightsCell);
                if (x < 0 || z < 0 || x >= pdHeightsSize || z >= pdHeightsSize) continue;
                if (pdHeights[z * pdHeightsSize + x] > p.y + 0.5f) return true;
            }
            return false;
        }
    }
}
