using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Backrooms.EditorTools.World
{
    // 놀이공원 놀이기구 외부 모델(Fab) 점검 · 재질 연결 · 프리팹 준비.
    //   회전목마 "The Carousel" (Hasuzart, Fab 구매) · 해적선 "Pirate Ship Ride Abandoned" (Elvair Lima, Fab 구매)
    //   관람차 "Carnival Ferris Wheel" (Glowbox3D, CC-BY 4.0)
    // GLB 원본은 텍스처가 2048px 수십 장이라 에디터가 메모리 부족으로 꺼져서, 텍스처를 512~1024px로 줄인 GLB를 넣었다.
    public static class RideModels
    {
        public const string Dir = "Assets/Structure/AmusementPark/Models";
        const string PrefabDir = "Assets/Structure/AmusementPark/Prefabs";
        const string FerrisTex = Dir + "/FerrisWheel/Textures";
        const string FerrisMat = Dir + "/FerrisWheel/Materials";

        public const string Carousel = "CarouselRide", Ferris = "FerrisWheelRide", PirateShip = "PirateShipRide";

        // (모델 경로, 프리팹 이름, 맞출 크기 기준, 크기 m)
        static readonly (string path, string prefab, char axis, float size)[] Rides =
        {
            (Dir + "/TheCarousel/TheCarousel.glb", Carousel, 'w', 13f),   // 지름 13m
            (Dir + "/FerrisWheel/FerrisWheel.fbx", Ferris, 'y', 21f),      // 높이 21m
            (Dir + "/PirateShip/PirateShip.glb", PirateShip, 'w', 14f),   // 긴 변 14m
        };

        public static string[] Models => Rides.Select(r => r.path).ToArray();

        // 지난번 임포트가 중간에 꺼져 기본 에셋으로 남은 모델을 다시 불러온다.
        public static void Reimport()
        {
            foreach (var path in Models)
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        }

        public static void BuildAll()
        {
            SetupFerrisMaterials();
            SetupPirateMaterials();
            BuildPrefabs();
        }

        // 놀이기구는 라이트 프로브로만 빛을 받는데, 높이 5m 위 프로브 밝기가 0.01~0.09라 거의 새까맣게 보인다.
        // (실시간 조명은 Quest에서 비싸서) 기본 색 텍스처를 은은하게 스스로 빛나게 해, 달빛 정도의 채움광을 준다.
        static readonly Color FillLight = new Color(0.16f, 0.15f, 0.19f);
        static void Fill(Material mat, Texture tex)
        {
            mat.SetTexture("_EmissionMap", tex);
            mat.SetColor("_EmissionColor", FillLight);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }

        // 해적선 glTF 재질은 금속도 1이라, 반사할 빛이 없는 밤 장면에서 검게만 보인다.
        // 같은 색 텍스처로 금속이 아닌 URP Lit 재질을 만들어 프리팹에서 바꿔 끼운다.
        const string PirateMat = Dir + "/PirateShip/Materials";
        public static void SetupPirateMaterials()
        {
            Directory.CreateDirectory(PirateMat);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var src in AssetDatabase.LoadAllAssetsAtPath(Dir + "/PirateShip/PirateShip.glb").OfType<Material>())
            {
                var path = $"{PirateMat}/{src.name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) { mat = new Material(lit); AssetDatabase.CreateAsset(mat, path); }
                mat.shader = lit;
                var tex = src.HasProperty("baseColorTexture") ? src.GetTexture("baseColorTexture") : null;
                mat.SetTexture("_BaseMap", tex);
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_Metallic", 0.15f);
                mat.SetFloat("_Smoothness", 0.25f);
                Fill(mat, tex);
                EditorUtility.SetDirty(mat);
            }
            AssetDatabase.SaveAssets();
        }

        // 모델 모양에 맞춘 충돌체: 플레이어가 놀이기구 안으로 못 들어가고, 괴물(마네킹) 자리도 겹치지 않게 한다.
        //   회전목마: 둥근 바닥판 전체(원기둥) · 관람차: 받침 다리가 닿는 바닥 전체 · 해적선: 받침대와 배가 흔들리는 범위
        static void AddBlockers(GameObject root, string name)
        {
            var b = ZoneKit.Bounds(root);
            var go = new GameObject("Blocker");
            go.transform.SetParent(root.transform, false);
            if (name == Carousel)
            {
                // 캡슐은 바닥 쪽이 반구라 가장자리를 못 막는다 → 높이 3m 원기둥(볼록 메시) 충돌체
                var mesh = WorldAssets.SaveMesh(WorldAssets.Cylinder(Mathf.Max(b.size.x, b.size.z) / 2f, 3f, 24), "Assets/Structure/AmusementPark", "CarouselRideBlockerMesh");
                var c = go.AddComponent<MeshCollider>();
                c.sharedMesh = mesh;
                c.convex = true;
            }
            else
            {
                var c = go.AddComponent<BoxCollider>();
                c.size = new Vector3(b.size.x, 3f, b.size.z);
                c.center = new Vector3(0f, 1.5f, 0f);
                if (name == Ferris)
                {
                    // 바퀴는 바닥까지 내려오지만 다리 밑동은 바퀴 폭보다 좁다: 받침(foot base) 크기로 맞춘다.
                    var foot = root.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name.StartsWith("Ferris foot"));
                    if (foot != null) { var fb = foot.bounds; c.size = new Vector3(fb.size.x, 3f, Mathf.Max(fb.size.z, 6f)); c.center = new Vector3(fb.center.x - root.transform.position.x, 1.5f, fb.center.z - root.transform.position.z); }
                }
            }
        }

        // 관람차 모델은 바퀴 맨 아래가 받침 다리 끝보다 1.2m쯤 낮아, 바퀴를 바닥에 맞추면 다리가 공중에 뜬다.
        // 바퀴를 땅에 묻지 않고, 다리 끝마다 콘크리트 기초(받침대)를 바닥에서 다리 끝까지 세운다.
        static void AddFerrisFootings(GameObject root)
        {
            var feet = root.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name.StartsWith("Ferris foot") && f.sharedMesh != null).ToList();
            if (feet.Count == 0) { Debug.LogWarning("[Backrooms] 관람차 다리를 못 찾음"); return; }
            float minY = feet.Min(f => f.GetComponent<Renderer>().bounds.min.y);
            if (minY < 0.05f) return;
            // 다리 끝(가장 낮은 0.25m 안의 꼭짓점)을 1m 안끼리 묶어 기초 하나씩
            var low = new List<Vector3>();
            foreach (var f in feet)
                foreach (var v in f.sharedMesh.vertices)
                {
                    var w = f.transform.TransformPoint(v);
                    if (w.y < minY + 0.25f) low.Add(w);
                }
            var groups = new List<List<Vector3>>();
            foreach (var p in low)
            {
                var g = groups.FirstOrDefault(gr => gr.Any(q => new Vector2(q.x - p.x, q.z - p.z).sqrMagnitude < 1f));
                if (g == null) groups.Add(g = new List<Vector3>());
                g.Add(p);
            }
            var mat = WorldAssets.Lit("Assets/Structure/AmusementPark", "FerrisFootingMaterial", new Color(0.55f, 0.54f, 0.56f), smoothness: 0.2f);
            var parent = new GameObject("Footings").transform;
            parent.SetParent(root.transform, false);
            int n = 0;
            foreach (var g in groups)
            {
                float x0 = g.Min(p => p.x), x1 = g.Max(p => p.x), z0 = g.Min(p => p.z), z1 = g.Max(p => p.z);
                var size = new Vector3(Mathf.Max(x1 - x0, 0.3f) + 0.4f, minY + 0.05f, Mathf.Max(z1 - z0, 0.3f) + 0.4f);
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = "Footing";
                box.transform.SetParent(parent, true);
                box.transform.position = new Vector3((x0 + x1) / 2f, size.y / 2f, (z0 + z1) / 2f);
                box.transform.localScale = size;
                box.GetComponent<MeshRenderer>().sharedMaterial = mat;
                n++;
            }
            Debug.Log($"[Backrooms] 관람차 기초 {n}개 (다리 끝 높이 {minY:0.00}m)");
        }

        // 관람차 바퀴(Arm)와 탑승칸(Car Main.*)을 천천히 돌린다. 움직이는 부품은 정적 배칭에서 빼야 한다.
        static void AddFerrisSpin(GameObject root)
        {
            var model = root.transform.Find("Model");
            var spin = root.AddComponent<Backrooms.FerrisWheelSpin>();
            spin.wheel = model.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("Arm"));
            spin.cars = model.Cast<Transform>().Where(t => t.name.StartsWith("Car Main")).ToArray();
            spin.localAxis = Vector3.right;
            KeepMovable(spin);
        }

        public static void KeepMovable(Backrooms.FerrisWheelSpin spin)
        {
            foreach (var t in spin.cars.Append(spin.wheel))
                if (t != null)
                    foreach (var r in t.GetComponentsInChildren<Transform>(true))
                        GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0);
        }

        static void SwapPirateMaterials(GameObject root)
        {
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                r.sharedMaterials = r.sharedMaterials.Select(m => m == null ? null : AssetDatabase.LoadAssetAtPath<Material>($"{PirateMat}/{m.name}.mat") ?? m).ToArray();
        }

        // 관람차 FBX에는 텍스처가 연결되지 않은 빈 재질만 있어, 이름이 맞는 텍스처로 URP Lit 재질을 만들어 바꿔 끼운다.
        public static void SetupFerrisMaterials()
        {
            Directory.CreateDirectory(FerrisMat);
            var fbx = Dir + "/FerrisWheel/FerrisWheel.fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(fbx);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            int n = 0;
            // 처음엔 FBX 안의 재질, 한 번 바꿔 끼운 뒤에는 외부 재질 연결 목록에서 이름을 얻는다.
            var names = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Material>().Select(m => m.name)
                .Concat(importer.GetExternalObjectMap().Keys.Where(k => k.type == typeof(Material)).Select(k => k.name)).Distinct().ToList();
            foreach (var srcName in names)
            {
                var src = new { name = srcName };
                string prefix = src.name.StartsWith("T_Car_") ? $"Car{int.Parse(src.name.Substring(6))}_" : "FerrisWheel_" + src.name.Substring(2) + "_";
                Texture2D Tex(string kind, bool normal = false, bool linear = false)
                {
                    var file = Directory.GetFiles(FerrisTex, prefix + "*.png").FirstOrDefault(f => Path.GetFileNameWithoutExtension(f).Contains("_" + kind));
                    if (file == null) return null;
                    file = file.Replace('\\', '/');
                    var ti = (TextureImporter)AssetImporter.GetAtPath(file);
                    bool dirty = false;
                    if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
                    if (linear && ti.sRGBTexture) { ti.sRGBTexture = false; dirty = true; }
                    if (ti.maxTextureSize != 1024) { ti.maxTextureSize = 1024; dirty = true; }
                    if (dirty) ti.SaveAndReimport();
                    return AssetDatabase.LoadAssetAtPath<Texture2D>(file);
                }
                var path = $"{FerrisMat}/{src.name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) { mat = new Material(lit); AssetDatabase.CreateAsset(mat, path); }
                mat.shader = lit;
                var baseMap = Tex("Bas");
                var ms = Tex("MetSmooth", linear: true);
                var nrm = Tex("Nor", normal: true);
                mat.SetTexture("_BaseMap", baseMap);
                mat.SetColor("_BaseColor", Color.white);
                if (ms != null) { mat.SetTexture("_MetallicGlossMap", ms); mat.EnableKeyword("_METALLICSPECGLOSSMAP"); mat.SetFloat("_Smoothness", 1f); }
                if (nrm != null) { mat.SetTexture("_BumpMap", nrm); mat.EnableKeyword("_NORMALMAP"); }
                Fill(mat, baseMap);
                EditorUtility.SetDirty(mat);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), src.name), mat);
                n++;
            }
            importer.SaveAndReimport();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Backrooms] 관람차 재질 {n}개 연결");
        }

        // 모델을 바닥 가운데 원점 · 정해진 크기로 맞춘 프리팹으로 저장한다.
        // 큰 모델이라 라이트맵 UV가 없어서, 라이트맵 대신 라이트 프로브로 조명을 받게 한다.
        public static void BuildPrefabs()
        {
            Directory.CreateDirectory(PrefabDir);
            foreach (var (path, name, axis, size) in Rides)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model == null) { Debug.LogError($"[Backrooms] 모델 없음: {path}"); continue; }
                var root = new GameObject(name);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                inst.name = "Model";
                var b = ZoneKit.Bounds(inst);
                float cur = axis == 'y' ? b.size.y : Mathf.Max(b.size.x, b.size.z);
                float s = size / Mathf.Max(0.001f, cur);
                inst.transform.localScale *= s;
                b = ZoneKit.Bounds(inst);
                inst.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
                if (name == PirateShip) SwapPirateMaterials(root);
                AddBlockers(root, name);
                if (name == Ferris) AddFerrisFootings(root);
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (name == Ferris && !r.name.StartsWith("Ferris foot")) { r.receiveGI = ReceiveGI.LightProbes; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes; continue; }
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
                    r.receiveGI = ReceiveGI.LightProbes;
                    r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
                }
                if (name == Ferris) AddFerrisSpin(root);
                var file = $"{PrefabDir}/{name}.prefab";
                PrefabUtility.SaveAsPrefabAsset(root, file);
                Object.DestroyImmediate(root);
                b = ZoneKit.Bounds(PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(file)) as GameObject);
                Debug.Log($"[Backrooms] 놀이기구 프리팹 {name}: 배율 {s:0.###}, 크기 {b.size}");
                foreach (var g in Object.FindObjectsOfType<GameObject>().Where(g => g.name == name && g.transform.parent == null)) Object.DestroyImmediate(g);
            }
            ZoneKit.ResetIndex();
            AssetDatabase.SaveAssets();
        }

        // 열린 씬에 배치된 놀이기구를 사람 눈높이에서 비스듬히 찍어 Temp/RidePreviews에 저장한다.
        public static void CaptureRides()
        {
            var dir = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "", "Temp/RidePreviews");
            Directory.CreateDirectory(dir);
            var camGo = new GameObject("RidePreviewCam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 70f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 300f;
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            foreach (var name in new[] { Carousel, Ferris, PirateShip })
            {
                var ride = Object.FindObjectsOfType<Transform>().FirstOrDefault(t => t.name == name);
                if (ride == null) { Debug.LogWarning($"[Backrooms] 씬에 {name} 없음"); continue; }
                var b = ZoneKit.Bounds(ride.gameObject);
                float dist = Mathf.Max(b.size.x, b.size.z) * 0.85f + 4f;
                var spin = ride.GetComponent<Backrooms.FerrisWheelSpin>();
                foreach (var (tag, ang) in new[] { ("A", 200f), ("B", 330f), ("Spin", 200f) })
                {
                    if (tag == "Spin") { if (spin == null) continue; spin.SetAngle(40f); }
                    var dirv = Quaternion.Euler(0, ang, 0) * Vector3.forward;
                    cam.transform.position = new Vector3(b.center.x, b.min.y + 1.6f, b.center.z) + dirv * dist;
                    cam.transform.LookAt(new Vector3(b.center.x, b.min.y + b.size.y * 0.45f, b.center.z));
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
                    File.WriteAllBytes(Path.Combine(dir, $"{name}_{tag}.png"), tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                }
                if (spin != null) spin.ResetPose();
            }
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(camGo);
            Debug.Log($"[Backrooms] 놀이기구 사진 저장: {dir}");
        }

        // 괴물(마네킹)이 나타날 자리 중 놀이기구 모델과 겹치는 곳이 있는지 센다.
        public static void MonsterSpotCheck()
        {
            var sb = new StringBuilder("[Backrooms] 괴물 자리 점검\n");
            var rides = new[] { Carousel, Ferris, PirateShip }
                .Select(n => Object.FindObjectsOfType<Transform>().FirstOrDefault(t => t.name == n)).Where(t => t != null)
                .Select(t => (t.name, b: ZoneKit.Bounds(t.gameObject))).ToList();
            foreach (var m in Object.FindObjectsOfType<Backrooms.MannequinPresence>(true))
            {
                int bad = 0;
                foreach (var s in m.spots)
                    foreach (var (n, b) in rides)
                    {
                        var e = new Bounds(b.center, b.size + new Vector3(0.8f, 0f, 0.8f));
                        if (e.Contains(new Vector3(s.x, b.center.y, s.z))) { bad++; sb.AppendLine($"  {m.gameObject.scene.name}/{m.name} 자리 {s} → {n} 안 (중심 {b.center}, 수평거리 {Vector2.Distance(new Vector2(s.x, s.z), new Vector2(b.center.x, b.center.z)):0.0}m, 크기 {b.size})"); }
                    }
                sb.AppendLine($"  {m.gameObject.scene.name}/{m.name}: 자리 {m.spots.Length}곳, 놀이기구와 겹침 {bad}");
            }
            // 놀이기구 충돌체(Blocker)가 켜져 있고 모델 크기에 맞는지
            foreach (var c in Object.FindObjectsOfType<Collider>().Where(c => c.name == "Blocker"))
                sb.AppendLine($"  Blocker {c.transform.parent.name} {c.GetType().Name} enabled {c.enabled} bounds {c.bounds.center} {c.bounds.size}");
            Debug.Log(sb.ToString());
        }

        // 놀이기구가 바닥에 붙어 있는지: 루트 높이 · 모델 맨 아래 · 그 아래 바닥 높이를 로그로 남긴다.
        public static void GroundReport()
        {
            var sb = new StringBuilder("[Backrooms] 놀이기구 바닥 점검\n");
            foreach (var name in new[] { Carousel, Ferris, PirateShip, "DropTower" })
            {
                var ride = Object.FindObjectsOfType<Transform>(true).FirstOrDefault(t => t.name == name);
                if (ride == null) { sb.AppendLine($"  {name}: 씬에 없음"); continue; }
                var b = ZoneKit.Bounds(ride.gameObject);
                string floor = "없음";
                foreach (var h in Physics.RaycastAll(new Vector3(b.center.x + b.extents.x * 0.6f, b.max.y + 5f, b.center.z), Vector3.down, 200f).OrderBy(h => h.distance))
                    if (!h.transform.IsChildOf(ride)) { floor = $"{h.point.y:0.00} ({h.collider.name})"; break; }
                sb.AppendLine($"  {name}: 루트 {ride.position} · 모델 맨 아래 {b.min.y:0.00} · 크기 {b.size} · 바닥 {floor}");
                foreach (var r in ride.GetComponentsInChildren<Renderer>().OrderBy(r => r.bounds.min.y).Take(4))
                    sb.AppendLine($"     낮은 부품 {r.name} min {r.bounds.min.y:0.00} 중심 {r.bounds.center}");
                foreach (var c in ride.GetComponentsInChildren<Collider>(true))
                    sb.AppendLine($"     충돌체 {c.name} {c.GetType().Name} {(c.enabled ? "켜짐" : "꺼짐")} {c.bounds.center} {c.bounds.size}");
            }
            Debug.Log(sb.ToString());
        }

        // 관람차 프리팹의 부품 구조(이름 · 피벗 · 경계)를 로그로 남긴다.
        public static void FerrisParts()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{Ferris}.prefab");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var sb = new StringBuilder("[Backrooms] 관람차 부품\n");
            void Walk(Transform t, int depth)
            {
                var r = t.GetComponent<Renderer>();
                sb.AppendLine($"{new string(' ', depth * 2)}{t.name} pivot {t.position} rot {t.rotation.eulerAngles}" + (r ? $" bounds c {r.bounds.center} s {r.bounds.size}" : ""));
                if (depth < 4) foreach (Transform c in t) Walk(c, depth + 1);
            }
            Walk(inst.transform, 0);
            Object.DestroyImmediate(inst);
            Debug.Log(sb.ToString());
        }

        // 놀이기구 위치의 라이트 프로브 밝기와 렌더러 설정을 로그로 남긴다 (조명 점검용).
        public static void ProbeReport()
        {
            var sb = new StringBuilder("[Backrooms] 놀이기구 프로브 점검\n");
            sb.AppendLine($"  프로브 수 {(LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0)}");
            foreach (var name in new[] { Carousel, Ferris, PirateShip })
            {
                var ride = Object.FindObjectsOfType<Transform>().FirstOrDefault(t => t.name == name);
                if (ride == null) continue;
                var b = ZoneKit.Bounds(ride.gameObject);
                foreach (var y in new[] { 1f, 5f })
                {
                    var p = new Vector3(b.center.x, b.min.y + y, b.center.z);
                    LightProbes.GetInterpolatedProbe(p, null, out var sh);
                    var c = new Color[1];
                    sh.Evaluate(new[] { Vector3.up }, c);
                    sb.AppendLine($"  {name} y+{y}: 프로브 밝기 {c[0]}");
                }
                var r = ride.GetComponentsInChildren<MeshRenderer>().First();
                var m = r.sharedMaterial;
                sb.AppendLine($"  {name} 렌더러 {r.name}: receiveGI {r.receiveGI}, probe {r.lightProbeUsage}, 재질 {m.name} [{m.shader.name}] metallic {(m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : -1)} metallicFactor {(m.HasProperty("metallicFactor") ? m.GetFloat("metallicFactor") : -1)}");
            }
            Debug.Log(sb.ToString());
        }

        // 각 모델의 크기 · 삼각형 수 · 재질 · 텍스처를 로그로 남긴다.
        public static void Inspect()
        {
            foreach (var path in Models)
            {
                var sb = new StringBuilder();
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) { Debug.LogWarning($"[Backrooms] 모델 없음/미임포트: {path}"); continue; }
                var inst = Object.Instantiate(go);
                var rs = inst.GetComponentsInChildren<Renderer>();
                var b = rs.Length > 0 ? rs[0].bounds : new Bounds();
                foreach (var r in rs) b.Encapsulate(r.bounds);
                int tris = 0;
                foreach (var mf in inst.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh) tris += mf.sharedMesh.triangles.Length / 3;
                sb.AppendLine($"[Backrooms] 모델 {path}: 렌더러 {rs.Length}, 삼각형 {tris}, 크기 {b.size}, 중심 {b.center}");
                foreach (var m in rs.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct())
                {
                    var tex = m.GetTexturePropertyNames().Select(n => m.GetTexture(n)).Where(t => t != null).Select(t => $"{t.name}({t.width})");
                    sb.AppendLine($"   재질 {m.name} [{m.shader.name}] {string.Join(", ", tex)}");
                }
                Object.DestroyImmediate(inst);
                Debug.Log(sb.ToString());
            }
        }
    }
}
