using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ssalddel.WindowsGame
{
    // 배달 오토바이(스쿠터)와 기사님 모델(2026-12-01 21:10). Synty 팩에 오토바이가 없어 코드로 빚는다: 바퀴 · 발판 · 앞가리개 · 손잡이 · 안장 · 배달통 · 기사님(다리 · 몸 · 팔 · 헬멧).
    // 디오라마 재질(꼭짓점 색)로 그린다. 앞 = +z, 길이 약 1.9 m. 색 묶음 여덟 가지(배달통 있는 것 여섯 · 없는 것 둘).
    public sealed partial class SagajeongDispatchView
    {
        private Mesh[] pdBikeMeshes;
        private const int PdBikeDeliveryKinds = 6;

        private sealed class PdMeshBuilder
        {
            public readonly List<Vector3> V = new();
            public readonly List<Color32> C = new();
            public readonly List<int> T = new();

            private static Color32 Shade(uint rgb, Vector3 n)
            {
                var k = 0.66f + 0.3f * n.y + 0.06f * n.z;      // 돌려도 어색하지 않게 위쪽 빛 위주
                return new Color32((byte)Mathf.Clamp(((rgb >> 16) & 255) * k, 0, 255), (byte)Mathf.Clamp(((rgb >> 8) & 255) * k, 0, 255), (byte)Mathf.Clamp((rgb & 255) * k, 0, 255), 255);
            }

            private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, uint rgb)
            {
                var n = Vector3.Cross(b - a, c - a).normalized;
                var colour = Shade(rgb, n);
                var first = V.Count;
                V.Add(a); V.Add(b); V.Add(c); V.Add(d);
                for (var k = 0; k < 4; k++) C.Add(colour);
                T.Add(first); T.Add(first + 1); T.Add(first + 2); T.Add(first); T.Add(first + 2); T.Add(first + 3);
            }

            // tilt: x축 둘레로 기울임(도) — 앞가리개 · 몸통을 살짝 눕힌다
            public void Box(Vector3 centre, Vector3 size, uint rgb, float tilt = 0f)
            {
                var q = Quaternion.Euler(tilt, 0f, 0f);
                var h = size * 0.5f;
                Vector3 P(float x, float y, float z) => centre + q * new Vector3(x * h.x, y * h.y, z * h.z);
                Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), rgb);      // 위
                Quad(P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), rgb);  // 아래
                Quad(P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1), rgb);      // 앞
                Quad(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), rgb);  // 뒤
                Quad(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), rgb);  // 왼
                Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), rgb);      // 오른
            }

            // 바퀴: x축으로 누운 여덟 모 기둥
            public void Wheel(Vector3 centre, float radius, float width, uint rgb, uint hub)
            {
                const int sides = 10;
                for (var k = 0; k < sides; k++)
                {
                    float a0 = k * Mathf.PI * 2f / sides, a1 = (k + 1) * Mathf.PI * 2f / sides;
                    Vector3 r0 = new(0f, Mathf.Sin(a0) * radius, Mathf.Cos(a0) * radius), r1 = new(0f, Mathf.Sin(a1) * radius, Mathf.Cos(a1) * radius);
                    var l = Vector3.left * (width * 0.5f); var r = Vector3.right * (width * 0.5f);
                    Quad(centre + l + r0, centre + r + r0, centre + r + r1, centre + l + r1, rgb);
                    Quad(centre + l, centre + l + r0, centre + l + r1, centre + l, hub);
                    Quad(centre + r, centre + r + r1, centre + r + r0, centre + r, hub);
                }
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt16 };
                mesh.SetVertices(V);
                mesh.SetColors(C);
                mesh.uv = new Vector2[V.Count];
                mesh.uv2 = new Vector2[V.Count];
                mesh.SetTriangles(T, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        private void EnsurePdBikes()
        {
            if (pdBikeMeshes != null) return;
            uint[] bodies = { 0x2B2F36, 0xE9ECEF, 0xB5403A, 0x2F4E7A, 0x2B2F36, 0xE9ECEF, 0x3A3F47, 0x8E959E };
            uint[] boxes = { 0x7CDB72, 0x7CDB72, 0xF4F6F8, 0xE5484D, 0x3BC9DB, 0xF2C35B };
            uint[] jackets = { 0x30343B, 0x3B5B8C, 0x8E959E, 0x4E7A5B, 0xB5403A, 0x30343B, 0x6B5B4A, 0x2F4E7A };
            uint[] helmets = { 0xF4F6F8, 0x22262C, 0xF4F6F8, 0xE5484D, 0x22262C, 0xF2C35B, 0x22262C, 0xF4F6F8 };
            var meshes = new Mesh[8];
            for (var kind = 0; kind < meshes.Length; kind++)
            {
                var b = new PdMeshBuilder();
                var body = bodies[kind];
                b.Wheel(new Vector3(0f, 0.27f, 0.64f), 0.27f, 0.13f, 0x1B1E22, 0x8A9098);
                b.Wheel(new Vector3(0f, 0.27f, -0.6f), 0.27f, 0.14f, 0x1B1E22, 0x8A9098);
                b.Box(new Vector3(0f, 0.36f, 0.06f), new Vector3(0.36f, 0.09f, 0.74f), body);                 // 발판
                b.Box(new Vector3(0f, 0.72f, 0.5f), new Vector3(0.38f, 0.78f, 0.1f), body, -14f);             // 앞가리개
                b.Box(new Vector3(0f, 0.6f, 0.68f), new Vector3(0.2f, 0.16f, 0.3f), body);                    // 앞 흙받기
                b.Box(new Vector3(0f, 1.1f, 0.42f), new Vector3(0.64f, 0.06f, 0.07f), 0x23272D);              // 손잡이
                b.Box(new Vector3(0f, 0.97f, 0.5f), new Vector3(0.18f, 0.13f, 0.08f), 0xFFF2B8);              // 앞등
                b.Box(new Vector3(0f, 0.54f, -0.42f), new Vector3(0.38f, 0.36f, 0.86f), body);                // 뒤 몸통
                b.Box(new Vector3(0f, 0.76f, -0.28f), new Vector3(0.33f, 0.1f, 0.66f), 0x17191C);             // 안장
                b.Box(new Vector3(0f, 0.6f, -0.87f), new Vector3(0.2f, 0.1f, 0.05f), 0xE5484D);               // 뒷등
                if (kind < PdBikeDeliveryKinds)
                {
                    b.Box(new Vector3(0f, 1.1f, -0.74f), new Vector3(0.52f, 0.52f, 0.5f), boxes[kind]);       // 배달통
                    b.Box(new Vector3(0f, 1.375f, -0.74f), new Vector3(0.54f, 0.04f, 0.52f), 0x23272D);       // 뚜껑 테
                }
                b.Box(new Vector3(-0.13f, 0.72f, 0.0f), new Vector3(0.13f, 0.16f, 0.5f), 0x23272D);           // 다리
                b.Box(new Vector3(0.13f, 0.72f, 0.0f), new Vector3(0.13f, 0.16f, 0.5f), 0x23272D);
                b.Box(new Vector3(-0.13f, 0.55f, 0.2f), new Vector3(0.12f, 0.36f, 0.13f), 0x23272D);
                b.Box(new Vector3(0.13f, 0.55f, 0.2f), new Vector3(0.12f, 0.36f, 0.13f), 0x23272D);
                b.Box(new Vector3(0f, 1.14f, -0.2f), new Vector3(0.4f, 0.62f, 0.25f), jackets[kind], 9f);    // 몸
                b.Box(new Vector3(-0.25f, 1.22f, 0.12f), new Vector3(0.1f, 0.1f, 0.6f), jackets[kind], 14f); // 팔
                b.Box(new Vector3(0.25f, 1.22f, 0.12f), new Vector3(0.1f, 0.1f, 0.6f), jackets[kind], 14f);
                b.Box(new Vector3(0f, 1.61f, -0.12f), new Vector3(0.27f, 0.27f, 0.3f), helmets[kind]);        // 헬멧
                b.Box(new Vector3(0f, 1.61f, 0.035f), new Vector3(0.23f, 0.1f, 0.03f), 0x16181B);             // 얼굴 가리개
                meshes[kind] = b.Build("Hongdal delivery bike " + kind);
            }
            pdBikeMeshes = meshes;
        }

        private void DrawPublicDongBikes()
        {
            if (pdBikeMeshes == null || pdTrafficAgents == null || pdongMaterial == null || !PublicDongOpen) return;
            for (var index = 0; index < pdTrafficCars && index < pdTrafficAgents.Length; index++)
            {
                var agent = pdTrafficAgents[index];
                if (agent.Type != 1 || agent.Head.sqrMagnitude < 0.0001f) continue;
                var mesh = pdBikeMeshes[agent.Delivery ? index % PdBikeDeliveryKinds : PdBikeDeliveryKinds + index % 2];
                var matrix = Matrix4x4.TRS(new Vector3(agent.Pos.x, 0.07f, agent.Pos.y), Quaternion.LookRotation(new Vector3(agent.Head.x, 0f, agent.Head.y)), Vector3.one);
                Graphics.DrawMesh(mesh, matrix, pdongMaterial, 0, null, 0, null, false, false, false);
            }
        }
    }
}
