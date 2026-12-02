using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace Ssalddel.WindowsGame
{
    // 디오라마의 차 · 사람 · 경찰관을 Synty 모델로 그린다(2026-12-01 20:28 사용자: 「경찰차나 사람 표현할 때 Synty 에셋 … 사 둔 게 있으니까」).
    //  - 모델은 Resources/HongdalSynty/(빌드할 때만 synty-stage에서 복사 · 모듈과 git에는 없음). 없으면 상자로 그린다(폰 빌드 등).
    //  - 차: PolygonCity 승용 · 택시 · 승합 · 경찰차, PolygonTown 버스 · 트럭. 사람: PolygonCity Characters(9명)에 Animation Base Locomotion 걷기를
    //    16장으로 구워(BakeMesh) 걷는 모습을 넘긴다. 경찰관은 서 있는 동작. 오토바이는 Synty에 없어 상자 그대로.
    //  - 그리기: DrawMeshInstanced(모델 · 장면마다 한 묶음). 재질은 Hongdal/Synty(아틀라스 + 디오라마 해 방향).
    public sealed partial class SagajeongDispatchView
    {
        private sealed class PdSyntyModel
        {
            public Mesh[] Frames;                // 사람: 걷기 장면들 · 차: 한 장(부품은 Parts)
            public Mesh[] Parts;                 // 차 부품(몸 · 바퀴 · 유리) — 원본 메시는 읽기가 막혀 합치지 않고 따로 그린다
            public Matrix4x4[] PartLocal;
            public Material Material;
            public float Length;                 // 걷기 한 바퀴(초)
            public List<Matrix4x4>[] Buckets;
        }

        private const int PdSyntyWalkFrames = 16;
        private bool pdSyntyTried, pdSyntyReady;
        private PdSyntyModel[] pdSyntyCars;       // 승용(여럿)
        private PdSyntyModel pdSyntyTaxi, pdSyntyVan, pdSyntyBus, pdSyntyTruck, pdSyntyPoliceCar, pdSyntyPoliceOfficer;
        private PdSyntyModel[] pdSyntyPeople;
        private readonly List<PdSyntyModel> pdSyntyAll = new();
        private readonly List<(Vector2 at, Vector2 head)> pdPoliceSpots = new(), pdPoliceCarSpots = new();
        private readonly Matrix4x4[] pdSyntyBatch = new Matrix4x4[1023];
        private int pdSyntyDrawn;
        private string pdSyntyHuman = "-";
        private string pdSyntyNote = string.Empty;      // 확인 촬영용: 모델 크기 · 셰이더

        private bool PdSyntyDraws(int type) => pdSyntyReady && type switch
        {
            0 => pdSyntyCars.Length > 0, 2 => pdSyntyBus != null, 3 => pdSyntyTruck != null || pdSyntyVan != null, 4 => pdSyntyPeople.Length > 0, _ => false,
        };

        private void EnsurePdSynty()
        {
            if (pdSyntyTried) return;
            pdSyntyTried = true;
            try
            {
                var shader = Resources.Load<Shader>("HongdalSynty");
                var city = Resources.Load<Texture2D>("HongdalSynty/PolygonCity_01_A");
                var town = Resources.Load<Texture2D>("HongdalSynty/PolygonTown_01_A");
                if (shader == null || city == null) return;
                var cityMaterial = new Material(shader) { name = "Hongdal Synty city", mainTexture = city, enableInstancing = true };
                var townMaterial = town != null ? new Material(shader) { name = "Hongdal Synty town", mainTexture = town, enableInstancing = true } : cityMaterial;
                var cars = new List<PdSyntyModel>();
                foreach (var name in new[] { "SM_Veh_Car_Sedan_01", "SM_Veh_Car_Small_01", "SM_Veh_Car_Medium_01", "SM_Veh_Car_Sedan_01" })
                {
                    var model = PdSyntyStatic(name, cityMaterial);
                    if (model != null) cars.Add(model);
                }
                pdSyntyCars = cars.ToArray();
                pdSyntyTaxi = PdSyntyStatic("SM_Veh_Car_Taxi_01", cityMaterial);
                pdSyntyVan = PdSyntyStatic("SM_Veh_Car_Van_01", cityMaterial);
                pdSyntyPoliceCar = PdSyntyStatic("SM_Veh_Car_Police_01", cityMaterial);
                pdSyntyBus = PdSyntyStatic("SM_Veh_Bus_01", townMaterial);
                pdSyntyTruck = PdSyntyStatic("SM_Veh_Truck_01", townMaterial);
                PdSyntyBakePeople(cityMaterial);
                pdSyntyReady = pdSyntyCars.Length > 0 || pdSyntyPeople.Length > 0;
                pdSyntyNote = $"shader {shader.isSupported} · car {(pdSyntyCars.Length > 0 ? pdSyntyCars[0].Parts.Length + " parts " + pdSyntyCars[0].Parts[0].bounds.size.ToString("F2") + " × " + pdSyntyCars[0].PartLocal[0].lossyScale.ToString("F2") : "-")} · person {(pdSyntyPeople.Length > 0 ? pdSyntyPeople[0].Frames[0].bounds.size.ToString("F2") + " @" + pdSyntyPeople[0].Frames[0].bounds.center.ToString("F2") + " / " + pdSyntyPeople[0].Frames[PdSyntyWalkFrames / 2].bounds.size.ToString("F2") : "-")} · human {pdSyntyHuman} · person verts {(pdSyntyPeople.Length > 0 ? pdSyntyPeople[0].Frames[0].vertexCount : 0)} · instancing {SystemInfo.supportsInstancing}";
                Debug.Log($"Hongdal Synty: cars {pdSyntyCars.Length} · people {pdSyntyPeople.Length} · police {(pdSyntyPoliceOfficer != null ? 1 : 0)}");
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Hongdal Synty: skipped. " + exception.Message);
                pdSyntyCars ??= Array.Empty<PdSyntyModel>();
                pdSyntyPeople ??= Array.Empty<PdSyntyModel>();
                pdSyntyReady = false;
            }
        }

        private PdSyntyModel PdSyntyAdd(Mesh[] frames, Material material, float length = 1f)
        {
            var model = new PdSyntyModel { Frames = frames, Material = material, Length = Mathf.Max(0.2f, length), Buckets = new List<Matrix4x4>[frames.Length] };
            for (var k = 0; k < frames.Length; k++) model.Buckets[k] = new List<Matrix4x4>(64);
            pdSyntyAll.Add(model);
            return model;
        }

        // 차 한 대: FBX 안의 메시를 부품째로(모델 뿌리 기준 자리 · 돌림 · 크기).
        private PdSyntyModel PdSyntyStatic(string name, Material material)
        {
            var asset = Resources.Load<GameObject>("HongdalSynty/" + name);
            if (asset == null) return null;
            var parts = new List<Mesh>();
            var locals = new List<Matrix4x4>();
            foreach (var filter in asset.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                parts.Add(filter.sharedMesh);
                locals.Add(filter.transform.localToWorldMatrix);
            }
            if (parts.Count == 0) return null;
            var model = PdSyntyAdd(new[] { parts[0] }, material);
            model.Parts = parts.ToArray();
            model.PartLocal = locals.ToArray();
            return model;
        }

        // 사람: 캐릭터 묶음을 한 번 꺼내 걷기 동작을 16장으로 굽는다. 경찰관은 서 있는 동작 한 장.
        private void PdSyntyBakePeople(Material material)
        {
            pdSyntyPeople = Array.Empty<PdSyntyModel>();
            var asset = Resources.Load<GameObject>("HongdalSynty/Characters");
            if (asset == null) return;
            var walk = PdSyntyClip("HongdalSynty/A_Walk_F_Masc");
            var idle = PdSyntyClip("HongdalSynty/A_Idle_Standing_Masc");
            var instance = Instantiate(asset, Vector3.zero, Quaternion.identity);
            instance.name = "Hongdal Synty bake";
            try
            {
                var animator = instance.GetComponentInChildren<Animator>();
                var human = animator != null && animator.avatar != null && animator.avatar.isHuman;
                if (animator != null) { animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; animator.applyRootMotion = false; }      // 화면 밖이어도 뼈를 움직이게
                foreach (var skinned in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skinned.updateWhenOffscreen = true;
                pdSyntyHuman = human + "/" + (walk != null ? walk.name + " " + walk.length.ToString("F2") + " " + walk.isHumanMotion : "no clip");
                var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var people = new List<PdSyntyModel>();
                foreach (var renderer in renderers)
                {
                    var police = renderer.name.Contains("Police");
                    var clip = police ? idle : walk;
                    var count = police ? 1 : PdSyntyWalkFrames;
                    var frames = new Mesh[count];
                    PlayableGraph graph = default;
                    AnimationClipPlayable playable = default;
                    if (human && clip != null)
                    {
                        graph = PlayableGraph.Create("Hongdal Synty bake");
                        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                        var output = AnimationPlayableOutput.Create(graph, "pose", animator);
                        playable = AnimationClipPlayable.Create(graph, clip);
                        playable.SetApplyFootIK(false);
                        output.SetSourcePlayable(playable);
                        graph.Play();
                    }
                    var relative = instance.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                    for (var k = 0; k < count; k++)
                    {
                        if (graph.IsValid())
                        {
                            playable.SetTime(clip.length * k / count);
                            playable.SetTime(clip.length * k / count);      // 두 번: 앞 시각을 지워 뛰어넘기를 막는다
                            graph.Evaluate(0f);
                            animator.Update(0f);
                        }
                        var baked = new Mesh { name = $"Hongdal Synty {renderer.name} {k}" };
                        renderer.BakeMesh(baked);
                        // 굽힌 메시는 렌더러 자리 기준: 뿌리 기준으로 옮겨 둔다
                        var vertices = baked.vertices;
                        var normals = baked.normals;
                        for (var v = 0; v < vertices.Length; v++)
                        {
                            vertices[v] = relative.MultiplyPoint3x4(vertices[v]);
                            if (v < normals.Length) normals[v] = relative.MultiplyVector(normals[v]).normalized;
                        }
                        baked.vertices = vertices;
                        baked.normals = normals;
                        baked.RecalculateBounds();
                        frames[k] = baked;
                    }
                    if (graph.IsValid()) graph.Destroy();
                    var model = PdSyntyAdd(frames, material, clip != null ? clip.length : 1f);
                    if (police) { if (pdSyntyPoliceOfficer == null || renderer.name.Contains("Male_Police")) pdSyntyPoliceOfficer = model; }
                    else people.Add(model);
                }
                pdSyntyPeople = people.ToArray();
            }
            finally
            {
                Destroy(instance);
            }
        }

        private static AnimationClip PdSyntyClip(string path)
        {
            foreach (var clip in Resources.LoadAll<AnimationClip>(path))
                if (clip != null && !clip.name.StartsWith("__preview__", StringComparison.Ordinal)) return clip;
            return null;
        }

        // StepPublicDongTraffic 뒤에 부른다: 이번 프레임에 그릴 자리를 모아 묶음으로 그린다.
        private void DrawPublicDongSynty()
        {
            if (!pdSyntyReady || pdTrafficAgents == null || !PublicDongOpen) return;
            foreach (var model in pdSyntyAll) foreach (var bucket in model.Buckets) bucket.Clear();
            var now = Time.time;
            for (var index = 0; index < pdTrafficAgents.Length; index++)
            {
                var agent = pdTrafficAgents[index];
                if (!PdSyntyDraws(agent.Type) || agent.Head.sqrMagnitude < 0.0001f) continue;
                var path = pdTrafficPaths[agent.Path];
                var y = agent.Type == 4 ? (agent.Low ? 0.06f : 0.2f) : 0.07f;
                var matrix = Matrix4x4.TRS(new Vector3(agent.Pos.x, y, agent.Pos.y), Quaternion.LookRotation(new Vector3(agent.Head.x, 0f, agent.Head.y)), Vector3.one);
                PdSyntyModel model;
                var frame = 0;
                switch (agent.Type)
                {
                    case 0: model = index % 9 == 4 && pdSyntyTaxi != null ? pdSyntyTaxi : pdSyntyCars[index % pdSyntyCars.Length]; break;
                    case 2: model = pdSyntyBus; break;
                    case 3: model = index % 2 == 0 && pdSyntyVan != null ? pdSyntyVan : pdSyntyTruck ?? pdSyntyVan; break;
                    default:
                        model = pdSyntyPeople[index % pdSyntyPeople.Length];
                        if (!agent.Hold) frame = (int)(((now * agent.Speed / 1.25f / model.Length) + (index % 97) / 97f) * model.Frames.Length) % model.Frames.Length;
                        break;
                }
                model?.Buckets[frame].Add(matrix);
            }
            if (pdSyntyPoliceOfficer != null)
                foreach (var spot in pdPoliceSpots)
                    pdSyntyPoliceOfficer.Buckets[0].Add(Matrix4x4.TRS(new Vector3(spot.at.x, 0.2f, spot.at.y), Quaternion.LookRotation(new Vector3(-spot.head.y, 0f, spot.head.x)), Vector3.one));
            if (pdSyntyPoliceCar != null)
                foreach (var spot in pdPoliceCarSpots)
                    pdSyntyPoliceCar.Buckets[0].Add(Matrix4x4.TRS(new Vector3(spot.at.x, 0.07f, spot.at.y), Quaternion.LookRotation(new Vector3(spot.head.x, 0f, spot.head.y)), Vector3.one));
            pdSyntyDrawn = 0;
            foreach (var model in pdSyntyAll)
                for (var k = 0; k < model.Frames.Length; k++)
                    foreach (var matrix in model.Buckets[k])
                    {
                        pdSyntyDrawn++;
                        if (model.Parts != null)
                        {
                            for (var part = 0; part < model.Parts.Length; part++)
                                for (var sub = 0; sub < model.Parts[part].subMeshCount; sub++)
                                    Graphics.DrawMesh(model.Parts[part], matrix * model.PartLocal[part], model.Material, 0, null, sub, null, false, false, false);
                        }
                        else
                        {
                            var mesh = model.Frames[k];
                            for (var sub = 0; sub < mesh.subMeshCount; sub++)
                                Graphics.DrawMesh(mesh, matrix, model.Material, 0, null, sub, null, false, false, false);
                        }
                    }
        }
    }
}
