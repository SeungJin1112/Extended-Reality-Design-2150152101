using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Backrooms.EditorTools.World
{
    // Quest 빌드 테스트에서 나온 버그 점검 도구 (열린 월드 씬 기준).
    //   FloatingProps : 아래(바닥 · 가구)에도 옆(벽)에도 닿지 않고 떠 있는 소품
    //   Narrow        : 소품 사이 · 소품과 벽 사이 틈이 플레이어 몸(지름 0.5m)보다 좁은 곳
    public static class QaChecks
    {
        static IEnumerable<GameObject> PropRoots(Transform zone)
        {
            foreach (var groupName in new[] { "Props", "Details", "Events" })
            {
                var g = zone.Find(groupName);
                if (g == null) continue;
                foreach (Transform t in g)
                {
                    if (PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) yield return t.gameObject;
                    else foreach (Transform c in t) if (PrefabUtility.IsAnyPrefabInstanceRoot(c.gameObject)) yield return c.gameObject;
                }
            }
        }

        static bool IsSelf(Collider c, GameObject root) => c.transform.IsChildOf(root.transform);

        public static void FloatingProps()
        {
            Physics.SyncTransforms();
            var sb = new StringBuilder("[Backrooms] 떠 있는 소품 점검\n");
            foreach (var zone in ZoneRoots())
            {
                int n = 0;
                foreach (var go in PropRoots(zone))
                {
                    if (!go.activeInHierarchy) continue;
                    var b = ZoneKit.Bounds(go);
                    if (b.size == Vector3.zero || b.size.y > 2.6f) continue;
                    // 아래로: 바닥 판정 지점 5곳 중 가장 가까운 지지면
                    float best = float.MaxValue; string under = "";
                    var inset = new Vector3(b.extents.x * 0.6f, 0, b.extents.z * 0.6f);
                    foreach (var o in new[] { Vector3.zero, new Vector3(inset.x, 0, inset.z), new Vector3(-inset.x, 0, inset.z), new Vector3(inset.x, 0, -inset.z), new Vector3(-inset.x, 0, -inset.z) })
                    {
                        var from = new Vector3(b.center.x, b.min.y + 0.03f, b.center.z) + o;
                        foreach (var h in Physics.RaycastAll(from, Vector3.down, 5f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                        {
                            if (IsSelf(h.collider, go)) continue;
                            if (h.distance < best) { best = h.distance; under = h.collider.name; }
                            break;
                        }
                        // 콜라이더 없는 소품(렌더러만) 위에 얹힌 경우: 렌더러 경계로도 본다
                    }
                    float gap = best == float.MaxValue ? 99f : best - 0.03f;
                    if (gap < 0.06f) continue;
                    // 옆으로(벽 · 기둥에 걸린 것): 경계를 6cm 키워 다른 충돌체와 닿는지
                    bool touching = Physics.OverlapBox(b.center, b.extents + Vector3.one * 0.06f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore).Any(c => !IsSelf(c, go));
                    // 아래 다른 소품의 렌더러 위에 얹혀 있는지 (콜라이더 없는 가구)
                    bool onRenderer = Object.FindObjectsOfType<Renderer>().Any(r => !r.transform.IsChildOf(go.transform) && r.gameObject.scene == go.scene
                        && r.bounds.max.y <= b.min.y + 0.05f && r.bounds.max.y >= b.min.y - 0.08f
                        && r.bounds.min.x < b.center.x && r.bounds.max.x > b.center.x && r.bounds.min.z < b.center.z && r.bounds.max.z > b.center.z);
                    if (touching || onRenderer) continue;
                    n++;
                    sb.AppendLine($"  {zone.name}: {go.name} 아래 틈 {gap:0.00}m (아래: {under}) 위치 {zone.InverseTransformPoint(b.center)} 바닥 {b.min.y - zone.position.y:0.00}");
                }
                sb.AppendLine($"  {zone.name}: 떠 있는 소품 {n}개");
            }
            Debug.Log(sb.ToString());
        }

        // 이름에 키워드가 든 오브젝트 위치 · 크기 · 충돌체를 나열한다.
        public static void ListPoolSuspects() => List("Zone03PoolRooms", new[] { "Plant", "Botany", "Pachira", "Calathea", "Rope", "Hose", "Lifebuoy", "Cabinet", "Planter", "Pot" });
        public static void ListBaseSuspects() => List("Zone00ResearchBase", new[] { "Door", "Cart", "Camera", "Clipboard", "Crate", "Detector", "FloodLights", "Entry" });

        static void List(string zoneName, string[] keys)
        {
            var zone = ZoneRoots().FirstOrDefault(z => z.name == zoneName);
            if (zone == null) { Debug.LogWarning($"[Backrooms] {zoneName} 없음"); return; }
            var sb = new StringBuilder($"[Backrooms] {zoneName} 소품 목록\n");
            foreach (var t in zone.GetComponentsInChildren<Transform>(true).Where(t => keys.Any(k => t.name.Contains(k)) && (PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) || t.parent.name == "Markers")))
            {
                var b = ZoneKit.Bounds(t.gameObject);
                var cols = t.GetComponentsInChildren<Collider>(true).Select(c => $"{c.GetType().Name}{(c.enabled ? "" : "(꺼짐)")}{(c.isTrigger ? "(트리거)" : "")} {c.bounds.size}");
                sb.AppendLine($"  {t.parent.name}/{t.name} 로컬 {zone.InverseTransformPoint(t.position)} 경계중심 {zone.InverseTransformPoint(b.center)} 크기 {b.size} 충돌체 [{string.Join(", ", cols)}]");
            }
            Debug.Log(sb.ToString());
        }

        // 시작 지점에서 뒤로 걸을 때: 등 뒤로 무엇이 막는지, 바닥이 어디까지 있는지
        public static void SpawnBackCheck()
        {
            Physics.SyncTransforms();
            var zone = ZoneRoots().FirstOrDefault(z => z.name == "Zone00ResearchBase");
            var entry = zone.Find("Markers/EntryPoint");
            var sb = new StringBuilder($"[Backrooms] 시작 지점 뒤 점검: EntryPoint {zone.InverseTransformPoint(entry.position)} 앞 {entry.forward}\n");
            var p = entry.position;
            var back = -entry.forward;
            var hits = Physics.CapsuleCastAll(p + Vector3.up * 0.4f, p + Vector3.up * 1.6f, 0.2f, back, 4f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance);
            foreach (var h in hits.Take(5)) sb.AppendLine($"  뒤 {h.distance:0.00}m: {h.collider.name} ({h.collider.GetType().Name}) 부모 {h.collider.transform.parent?.name}");
            for (float d = 0f; d <= 3f; d += 0.5f)
            {
                var q = p + back * d + Vector3.up * 0.5f;
                bool floor = Physics.Raycast(q, Vector3.down, out var fh, 3f, ~0, QueryTriggerInteraction.Ignore);
                sb.AppendLine($"  뒤 {d:0.0}m 바닥: {(floor ? fh.collider.name + $" y {fh.point.y - zone.position.y:0.00}" : "없음")}");
            }
            var player = GameObject.Find("PlayerOrigin");
            if (player != null) sb.AppendLine($"  PlayerOrigin 위치 {zone.InverseTransformPoint(player.transform.position)}");
            Debug.Log(sb.ToString());
        }

        // 렌더러별 경계 + 위에서 내려 쏜 메시 표면 높이
        public static void Details()
        {
            var sb = new StringBuilder("[Backrooms] 소품 세부\n");
            foreach (var zone in ZoneRoots())
                foreach (var t in zone.GetComponentsInChildren<Transform>(true).Where(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)
                    && new[] { "PachiraAquatica01", "CalatheaOrbifolia01", "AnthuriumBotany01", "IndustrialStorageCart", "FloodLights", "VintageVideoCamera", "MetalDetector" }.Contains(t.name)))
                {
                    sb.AppendLine($"  {zone.name}/{t.name} 로컬 {zone.InverseTransformPoint(t.position)}");
                    foreach (var r in t.GetComponentsInChildren<Renderer>())
                        sb.AppendLine($"     {r.name} 중심 {zone.InverseTransformPoint(r.bounds.center)} 크기 {r.bounds.size}");
                    if (t.name == "IndustrialStorageCart")
                    {
                        var temp = new List<MeshCollider>();
                        foreach (var mf in t.GetComponentsInChildren<MeshFilter>()) { var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; temp.Add(mc); }
                        Physics.SyncTransforms();
                        foreach (var (dx, dz) in new[] { (0f, -0.1f), (-0.3f, 0.15f), (0f, 0.1f), (0.5f, 0f), (-0.5f, 0f) })
                        {
                            var from = t.position + new Vector3(dx, 3f, dz);
                            var ys = Physics.RaycastAll(from, Vector3.down, 4f).Where(h => temp.Contains(h.collider as MeshCollider)).Select(h => h.point.y - zone.position.y).OrderByDescending(y => y);
                            sb.AppendLine($"     카트 표면 ({dx},{dz}): {string.Join(", ", ys.Select(y => y.ToString("0.00")))}");
                        }
                        foreach (var mc in temp) Object.DestroyImmediate(mc);
                    }
                }
            Debug.Log(sb.ToString());
        }

        // 화분 세트에서 이웃한 화분 사이 한가운데에 플레이어 몸(캡슐)이 들어가는지
        public static void PlantGaps()
        {
            Physics.SyncTransforms();
            var player = Object.FindObjectOfType<CharacterController>();
            float radius = player != null ? player.radius : 0.25f;
            var sb = new StringBuilder($"[Backrooms] 화분 사이 통과 점검 (몸 반지름 {radius:0.00})\n");
            foreach (var zone in ZoneRoots())
                foreach (var t in zone.GetComponentsInChildren<Transform>(true).Where(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)
                    && new[] { "PachiraAquatica01", "CalatheaOrbifolia01", "AnthuriumBotany01" }.Contains(t.name)))
                {
                    var pots = t.GetComponentsInChildren<Renderer>().Where(r => r.bounds.size.y > 0.2f && !r.name.Contains("leaves")).Select(r => r.bounds.center).ToList();
                    var axis = t.right;
                    pots = pots.OrderBy(p => Vector3.Dot(p, axis)).ToList();
                    var res = new List<string>();
                    for (int i = 0; i + 1 < pots.Count; i++)
                    {
                        var mid = (pots[i] + pots[i + 1]) / 2; mid.y = zone.position.y;
                        var blockers = Physics.OverlapCapsule(mid + Vector3.up * (radius + 0.05f), mid + Vector3.up * 1.6f, radius, ~0, QueryTriggerInteraction.Ignore).Where(c => !(c is CharacterController)).Select(c => c.name).ToList();
                        res.Add(blockers.Count == 0 ? "통과" : "막힘(" + string.Join("/", blockers) + ")");
                    }
                    sb.AppendLine($"  {zone.name}/{t.name} 로컬 {zone.InverseTransformPoint(t.position)}: {string.Join(", ", res)} · 켜진 충돌체 {t.GetComponentsInChildren<Collider>().Count(c => c.enabled)}");
                }
            Debug.Log(sb.ToString());
        }

        public static void ResearcherReport()
        {
            var sb = new StringBuilder("[Backrooms] 연구원 상태\n");
            foreach (var zone in ZoneRoots().Where(z => z.name == "Zone00ResearchBase"))
                foreach (var t in zone.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Researcher_")))
                {
                    var anim = t.GetComponentInChildren<Animator>(true);
                    var hips = anim != null ? anim.GetBoneTransform(HumanBodyBones.Hips) : null;
                    var smr = t.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    sb.AppendLine($"  {t.name}: 활성 {t.gameObject.activeInHierarchy} 로컬 {zone.InverseTransformPoint(t.position)} 크기 {t.lossyScale.y:0.00} 골반 {(hips != null ? zone.InverseTransformPoint(hips.position).ToString() : "-")} 애니 {(anim != null ? anim.enabled + "/" + anim.runtimeAnimatorController?.name : "-")} 메시 {(smr != null ? smr.enabled + " " + zone.InverseTransformPoint(smr.bounds.center) + " " + smr.bounds.size : "-")}");
                }
            Debug.Log(sb.ToString());
        }

        // 구운 막는 벽의 평균 밝기를 양옆 (구운) 벽에 맞춘다: 방 안에서 찍어 벽 · 양옆 띠의 평균 밝기(선형)를 비교하고 재질 색을 그만큼 곱한다.
        public static void CalibrateSeals()
        {
            var sb = new StringBuilder("[Backrooms] 막는 벽 밝기 맞춤\n");
            var src = AssetDatabase.FindAssets("Level0WallpaperMaterial t:Material").Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<Material>).FirstOrDefault(m => m != null && m.name == "Level0WallpaperMaterial");
            foreach (var seal in Object.FindObjectsOfType<PassageSeal>(true))
            {
                var wall = seal.show.FirstOrDefault();
                if (wall == null) continue;
                var mat = wall.GetComponent<MeshRenderer>().sharedMaterial;
                if (mat == null || mat.name != $"{wall.name}Material") { sb.AppendLine($"  {wall.name}: 전용 재질 아님"); continue; }
                if (src != null) mat.SetColor("_BaseColor", src.GetColor("_BaseColor")); // 원래 벽지 색에서 다시 시작
                foreach (var g in seal.hide) if (g != null) g.SetActive(false);
                wall.SetActive(true);
                // 벽 한 면을 모서리까지 다 덮는 벽은 비교할 옆 벽이 없다 (구운 그대로 둔다)
                var wt = wall.transform; var half = wall.GetComponent<BoxCollider>().size.x / 2f + 0.25f;
                var from = wt.position + wt.forward * 0.5f + Vector3.up * 1.3f;
                bool Corner(Vector3 dir) => Physics.Raycast(from, dir, out var h, half, ~0, QueryTriggerInteraction.Ignore) && !h.collider.transform.IsChildOf(wt);
                if (Corner(wt.right) && Corner(-wt.right))
                {
                    sb.AppendLine($"  {seal.transform.root.name}/{wall.name}: 모서리까지 덮음 → 구운 그대로");
                    EditorUtility.SetDirty(mat);
                    wall.SetActive(false);
                    foreach (var g in seal.hide) if (g != null) g.SetActive(true);
                    continue;
                }
                for (int iter = 0; iter < 3; iter++)
                {
                    var (s, n) = MeasureSeal(wall);
                    if (s <= 1e-4f || n <= 1e-4f) { sb.AppendLine($"  {wall.name}: 측정 실패"); break; }
                    float ratio = Mathf.Clamp(n / s, 0.33f, 3f);
                    sb.AppendLine($"  {seal.transform.root.name}/{wall.name} #{iter}: 벽 {s:0.000} 양옆 {n:0.000} → x{ratio:0.00}");
                    if (Mathf.Abs(ratio - 1f) < 0.02f) break;
                    var c = mat.GetColor("_BaseColor");
                    float k = Mathf.Pow(ratio, 1f / 2.2f); // 재질 색은 감마 값이라 (선형 밝기 ∝ 색^2.2)
                    mat.SetColor("_BaseColor", new Color(c.r * k, c.g * k, c.b * k, c.a));
                    EditorUtility.SetDirty(mat);
                }
                wall.SetActive(false);
                foreach (var g in seal.hide) if (g != null) g.SetActive(true);
            }
            AssetDatabase.SaveAssets();
            Debug.Log(sb.ToString());
        }

        // (봉인 벽 평균, 양옆 벽 평균) 선형 밝기
        static (float seal, float neighbors) MeasureSeal(GameObject wall)
        {
            var col = wall.GetComponent<BoxCollider>();
            var size = col.size;
            var t = wall.transform;
            const int W = 640, H = 480;
            var go = new GameObject("SealCam");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 70f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 50f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            var face = t.position + t.forward * (size.z / 2 + 0.005f);
            go.transform.position = face + t.forward * 2.4f + Vector3.up * size.y * 0.55f;
            go.transform.rotation = Quaternion.LookRotation(-t.forward);
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = null; // targetTexture는 점을 화면에 옮길 때까지 유지 (해제하면 게임 뷰 크기로 투영됨)

            var marks = new List<Vector2Int>();
            float Avg(float x0, float x1)
            {
                // 벽 면 위 띠 (가로 x0~x1, 높이 25~85%) 를 화면으로 옮겨 평균
                double sum = 0; int cnt = 0;
                for (int i = 0; i <= 12; i++)
                for (int j = 0; j <= 12; j++)
                {
                    float x = Mathf.Lerp(x0, x1, i / 12f), y = Mathf.Lerp(0.25f, 0.85f, j / 12f) * size.y;
                    var wp = face + t.right * x + Vector3.up * y;
                    var sp = cam.WorldToScreenPoint(wp);
                    if (sp.z <= 0 || sp.x < 0 || sp.y < 0 || sp.x >= W || sp.y >= H) continue;
                    var px = tex.GetPixel((int)sp.x, (int)sp.y);
                    marks.Add(new Vector2Int((int)sp.x, (int)sp.y));
                    sum += Mathf.GammaToLinearSpace(px.r) * 0.2126 + Mathf.GammaToLinearSpace(px.g) * 0.7152 + Mathf.GammaToLinearSpace(px.b) * 0.0722;
                    cnt++;
                }
                return cnt == 0 ? 0f : (float)(sum / cnt);
            }
            float hw = size.x / 2;
            float seal = Avg(-hw * 0.8f, hw * 0.8f);
            float band = Mathf.Max(0.3f, size.x * 0.45f);
            float left = Avg(-hw - 0.06f - band, -hw - 0.06f), right = Avg(hw + 0.06f, hw + 0.06f + band);
            cam.targetTexture = null;
            foreach (var m in marks) tex.SetPixel(m.x, m.y, Color.red);
            tex.Apply();
            Directory.CreateDirectory("Temp/QaShots");
            File.WriteAllBytes($"Temp/QaShots/calib_{wall.name}.png", tex.EncodeToPNG());
            Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); Object.DestroyImmediate(go);
            return (seal, (left + right) / 2f);
        }

        // 통로 봉인 전 · 후 사진 (편집 모드에서 잠깐 켰다가 되돌린다)
        public static void SealShots()
        {
            var dir = "Temp/QaShots"; Directory.CreateDirectory(dir);
            var sb = new StringBuilder("[Backrooms] 통로 봉인 점검\n");
            foreach (var seal in Object.FindObjectsOfType<PassageSeal>(true))
            {
                var zone = seal.transform.root;
                var wall = seal.show.FirstOrDefault();
                if (wall == null) { sb.AppendLine($"  {zone.name}/{seal.name}: 벽 없음"); continue; }
                // 방 쪽(+z)으로 3m 물러나 벽을 본다
                var p = wall.transform.position + wall.transform.forward * 3f + Vector3.up * 1.6f;
                var at = wall.transform.position + Vector3.up * 1.1f;
                var eye = zone.InverseTransformPoint(p); var tgt = zone.InverseTransformPoint(at);
                var prevActive = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                UnityEngine.SceneManagement.SceneManager.SetActiveScene(zone.gameObject.scene);
                LightProbes.Tetrahedralize();
                sb.AppendLine($"  {zone.name}: 프로브 {(LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0)}개");
                Shot(zone.name, eye, tgt, $"{dir}/seal_{seal.name}_before.png");
                foreach (var g in seal.hide) if (g != null) g.SetActive(false);
                wall.SetActive(true);
                Shot(zone.name, eye, tgt, $"{dir}/seal_{seal.name}_after.png");
                // 막힌 상태에서 벽 · 양옆 벽 밝기 비교 (1.00에 가까울수록 이음매가 안 보인다)
                var (s, n) = MeasureSeal(wall);
                var wr = wall.GetComponent<MeshRenderer>();
                sb.AppendLine($"    밝기 벽 {s:0.000} 양옆 {n:0.000} (비 {(n > 1e-4f ? s / n : 0f):0.00}) 라이트맵 {wr.lightmapIndex} {wr.lightmapScaleOffset}");
                wall.SetActive(false);
                foreach (var g in seal.hide) if (g != null) g.SetActive(true);
                UnityEngine.SceneManagement.SceneManager.SetActiveScene(prevActive);
                var b = wall.GetComponent<BoxCollider>();
                sb.AppendLine($"  {zone.name}/{seal.name}: 벽 위치 {zone.InverseTransformPoint(wall.transform.position)} 크기 {b.size} 숨길 것 {seal.hide.Length}개 흔들림 {seal.shake}");
            }
            Debug.Log(sb.ToString());
        }

        public static void Shots()
        {
            var dir = "Temp/QaShots"; Directory.CreateDirectory(dir);
            Shot("Zone00ResearchBase", new Vector3(20f, 1.6f, 26.6f), new Vector3(22f, 0.8f, 28.6f), $"{dir}/breach_cart.png");
            Shot("Zone00ResearchBase", new Vector3(19f, 1.6f, 27.5f), new Vector3(25f, 1f, 27.5f), $"{dir}/breach_hole.png");
            Shot("Zone00ResearchBase", new Vector3(13.5f, 1.6f, 3.5f), new Vector3(13.5f, 1f, -1f), $"{dir}/entry_back.png");
            Shot("Zone03PoolRooms", new Vector3(40.5f, 1.7f, 48f), new Vector3(37.2f, 0.6f, 53f), $"{dir}/pool_pachira.png");
            Shot("Zone03PoolRooms", new Vector3(64f, 1.7f, 50f), new Vector3(64f, 0.4f, 46f), $"{dir}/pool_calathea.png");
            Shot("Zone03PoolRooms", new Vector3(35f, 1.7f, 51f), new Vector3(35f, 0.3f, 54.4f), $"{dir}/pool_anthurium.png");
            Shot("Zone03PoolRooms", new Vector3(3f, 1.6f, 77f), new Vector3(0.3f, 0.8f, 75.5f), $"{dir}/pool_cabinet_a.png");
            Shot("Zone03PoolRooms", new Vector3(3f, 1.6f, 32f), new Vector3(0.3f, 0.8f, 30f), $"{dir}/pool_cabinet_b.png");
            Shot("Zone03PoolRooms", new Vector3(3f, 1.6f, 82f), new Vector3(0.2f, 0.9f, 80f), $"{dir}/pool_hose.png");
            Debug.Log("[Backrooms] QA 사진 저장: " + dir);
        }

        static void Shot(string zoneName, Vector3 eye, Vector3 at, string path)
        {
            var zone = ZoneRoots().FirstOrDefault(z => z.name == zoneName);
            if (zone == null) return;
            var go = new GameObject("QaCam");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 75f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 80f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            go.transform.position = zone.TransformPoint(eye);
            go.transform.LookAt(zone.TransformPoint(at));
            var rt = new RenderTexture(960, 640, 24);
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(960, 640, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 960, 640), 0, 0); tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null;
            Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); Object.DestroyImmediate(go);
        }

        static IEnumerable<Transform> ZoneRoots()
        {
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                var s = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (!s.isLoaded) continue;
                foreach (var g in s.GetRootGameObjects()) if (g.name.StartsWith("Zone")) yield return g.transform;
            }
        }
    }
}
