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
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
                    r.receiveGI = ReceiveGI.LightProbes;
                    r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
                }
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
                foreach (var (tag, ang) in new[] { ("A", 200f), ("B", 330f) })
                {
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
            }
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(camGo);
            Debug.Log($"[Backrooms] 놀이기구 사진 저장: {dir}");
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
