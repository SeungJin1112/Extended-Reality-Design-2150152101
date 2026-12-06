using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace Backrooms.EditorTools.World
{
    // 동선 점검: 구역마다 충돌체로 임시 NavMesh를 만들어 실제로 걸어갈 수 있는지 확인한다.
    //   입구(도착 엘리베이터) → 카드 캐비닛 앞 → 출발 엘리베이터 승강장 → 칸 안
    //   마지막 구역은 입구 → 엔딩 지점
    // 결과: Temp/RouteCheck/RouteReport.txt + 배치 확인용 스크린샷 (BACKROOMS_REPORT_DIR로 위치 변경 가능)
    public static class RouteValidator
    {
        static string OutDir => Environment.GetEnvironmentVariable("BACKROOMS_REPORT_DIR") ?? Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "", "Temp", "RouteCheck");

        [MenuItem("Backrooms/8b. Validate Routes", priority = 26)]
        public static void Run()
        {
            if (EditorApplication.isPlaying) return;
            BackroomsWorldBuilder.OpenWorld();
            Directory.CreateDirectory(OutDir);
            var report = new StringBuilder();
            int fails = 0;
            foreach (var name in ZoneEvents.Order)
            {
                var root = ZoneRoot(name);
                if (root == null) { report.AppendLine($"{name}: 씬 없음"); fails++; continue; }
                fails += Validate(root, report);
                Capture(root);
            }
            report.AppendLine(fails == 0 ? "RESULT PASS" : $"RESULT FAIL ({fails})");
            File.WriteAllText(Path.Combine(OutDir, "RouteReport.txt"), report.ToString(), new UTF8Encoding(false));
            Debug.Log($"[Backrooms] 동선 점검 {(fails == 0 ? "통과" : $"실패 {fails}건")}\n{report}");
        }

        public static Transform ZoneRoot(string name)
        {
            var scene = SceneManager.GetSceneByPath(BackroomsWorldBuilder.ZoneScenePath(name));
            if (!scene.IsValid() || !scene.isLoaded) return null;
            return scene.GetRootGameObjects().FirstOrDefault(g => g.name == name)?.transform;
        }

        static int Validate(Transform root, StringBuilder report)
        {
            var elevators = root.GetComponentsInChildren<ElevatorController>(true);
            var departure = elevators.FirstOrDefault(e => e.role == ElevatorController.Role.Departure);
            var arrival = elevators.FirstOrDefault(e => e.role == ElevatorController.Role.Arrival);
            var cabinet = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "KeycardCabinet");
            var ending = root.GetComponentInChildren<EndingSequence>(true);

            var points = new List<(string label, Vector3 pos)>();
            if (arrival != null) points.Add(("도착 엘리베이터 칸", arrival.transform.TransformPoint(new Vector3(0, 0, arrival.cabinCenter.z))));
            else
            {
                var entry = root.Find("Markers/EntryPoint");
                if (entry != null) points.Add(("입구", entry.position));
            }
            if (cabinet != null) points.Add(("카드 캐비닛 앞", cabinet.position + cabinet.forward * 0.95f));
            if (departure != null)
            {
                var landing = departure.transform.Find("Landing");
                points.Add(("승강장 앞(리더기)", landing.position - departure.transform.forward * 0.7f));
                points.Add(("출발 엘리베이터 칸", departure.transform.TransformPoint(new Vector3(0, 0, departure.cabinCenter.z))));
            }
            if (ending != null) points.Add(("엔딩 지점", ending.transform.position));

            int fails = 0;
            report.AppendLine($"[{root.name}]");
            if (departure == null && ending == null) { report.AppendLine("  출발 엘리베이터/엔딩 없음"); fails++; }
            if (departure != null && cabinet == null) { report.AppendLine("  카드 캐비닛 없음"); fails++; }

            var data = BuildNavMesh(root);
            if (data == null) { report.AppendLine("  NavMesh 생성 실패"); return fails + 1; }
            var instance = NavMesh.AddNavMeshData(data);
            try
            {
                float total = 0f;
                for (int i = 0; i + 1 < points.Count; i++)
                {
                    var (la, a) = points[i];
                    var (lb, b) = points[i + 1];
                    bool okA = NavMesh.SamplePosition(a, out var ha, 1.6f, NavMesh.AllAreas);
                    bool okB = NavMesh.SamplePosition(b, out var hb, 1.6f, NavMesh.AllAreas);
                    var path = new NavMeshPath();
                    bool found = okA && okB && NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
                    float len = 0f;
                    if (found) for (int c = 1; c < path.corners.Length; c++) len += Vector3.Distance(path.corners[c - 1], path.corners[c]);
                    total += len;
                    report.AppendLine($"  {(found ? "OK  " : "FAIL")} {la} → {lb}: {(found ? $"{len:0.0}m" : okA && okB ? $"경로 {path.status}, 끊긴 곳 {Local(root, path.corners.Length > 0 ? path.corners[path.corners.Length - 1] : ha.position)} (출발 {Local(root, ha.position)} 도착 {Local(root, hb.position)})" : $"NavMesh 밖 (A={okA}, B={okB})")}");
                    if (!found) fails++;
                }
                report.AppendLine($"  총 이동 거리 {total:0.0}m");
            }
            finally
            {
                NavMesh.RemoveNavMeshData(instance);
            }
            if (cabinet != null && departure != null)
                report.AppendLine($"  캐비닛 ↔ 승강장 직선거리 {Vector3.Distance(cabinet.position, departure.transform.Find("Landing").position):0.0}m");
            return fails;
        }

        static string Local(Transform root, Vector3 world)
        {
            var l = root.InverseTransformPoint(world);
            return $"({l.x:0.0}, {l.y:0.0}, {l.z:0.0})";
        }

        public static NavMeshData BuildNavMesh(Transform root)
        {
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(root, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            // 트리거 · 엘리베이터 문짝(평소 닫혀 있음) · 서랍 손잡이 같은 작은 상호작용 콜라이더는 제외
            sources = sources.Where(s =>
            {
                var c = s.component as Collider;
                if (c == null) return true;
                if (c.isTrigger) return false;
                if (c.name.StartsWith("Door") && c.GetComponentInParent<ElevatorController>() != null) return false;
                if (c.GetComponentInParent<DoorController>() != null) return false;
                return true;
            }).ToList();
            var settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.25f;
            settings.agentHeight = 1.7f;
            settings.agentClimb = 0.32f;
            settings.agentSlope = 40f;
            settings.overrideVoxelSize = true;
            settings.voxelSize = 0.08f;
            var bounds = ZoneBounds(root);
            bounds.Expand(new Vector3(6f, 4f, 6f));
            return NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
        }

        static Bounds ZoneBounds(Transform root)
        {
            var cs = root.GetComponentsInChildren<Collider>(true);
            var b = cs.Length > 0 ? cs[0].bounds : new Bounds(root.position, Vector3.one * 10f);
            foreach (var c in cs) b.Encapsulate(c.bounds);
            return b;
        }

        // ---------------- 배치 확인 스크린샷 ----------------

        static void Capture(Transform root)
        {
            var atmo = root.GetComponent<ZoneAtmosphere>();
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            if (atmo != null) { RenderSettings.fogColor = atmo.fogColor; RenderSettings.fogStartDistance = atmo.fogStart; RenderSettings.fogEndDistance = atmo.fogEnd; }

            var camGo = new GameObject("RouteCheckCamera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 80f;
            cam.nearClipPlane = 0.03f;
            if (atmo != null) atmo.ApplyTo(cam); else { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.farClipPlane = 80f; }
            var rt = new RenderTexture(1280, 720, 24) { antiAliasing = 4 };
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);

            var views = new List<(string, Vector3, Vector3)>();
            foreach (var e in root.GetComponentsInChildren<ElevatorController>(true))
            {
                var t = e.transform;
                var landing = t.Find("Landing").position;
                views.Add(($"{e.name}_Landing", landing - t.forward * 2.6f + t.right * 0.4f + Vector3.up * 1.6f, t.forward + Vector3.down * 0.08f));
                views.Add(($"{e.name}_Inside", t.TransformPoint(new Vector3(-0.3f, 1.6f, 1.45f)), -t.forward + t.right * 0.35f + Vector3.down * 0.15f));
            }
            var cab = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "KeycardCabinet");
            if (cab != null)
                views.Add(("KeycardCabinet", cab.position + cab.forward * 1.6f + cab.right * 0.5f + Vector3.up * 1.55f, -cab.forward - cab.right * 0.3f + Vector3.down * 0.55f));
            var ending = root.GetComponentInChildren<EndingSequence>(true);
            if (ending != null)
                views.Add(("Ending", ending.transform.position + Vector3.up * 0.2f - Vector3.forward * 4f, Vector3.forward));

            // 마네킹: 실행 중에만 나타나므로 촬영할 때만 잠깐 첫 자리에 세운다.
            var shown = new List<GameObject>();
            foreach (var m in root.GetComponentsInChildren<MannequinPresence>(true))
            {
                if (m.body == null || m.spots == null || m.spots.Length == 0) continue;
                var p = m.spots[0];
                // 가장 트인 방향에서 바라본다 (벽 안에 카메라가 박히지 않게)
                var look = Vector3.forward;
                float best = -1f;
                for (int a = 0; a < 8; a++)
                {
                    var d = Quaternion.Euler(0f, a * 45f, 0f) * Vector3.forward;
                    float free = Physics.Raycast(p + Vector3.up * 1.6f, d, out var h, 6f, ~0, QueryTriggerInteraction.Ignore) ? h.distance : 6f;
                    if (free > best) { best = free; look = d; }
                }
                m.body.transform.SetPositionAndRotation(p, Quaternion.LookRotation(look));
                m.body.SetActive(true);
                shown.Add(m.body);
                views.Add(($"{m.name}", p + look * 3.2f + Vector3.up * 1.6f, -look + Vector3.down * 0.12f));
            }

            foreach (var (label, pos, dir) in views)
            {
                cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir));
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(OutDir, $"{root.name}_{label}.png"), tex.EncodeToPNG());
                cam.targetTexture = null;
            }
            RenderTexture.active = null;
            foreach (var b in shown) b.SetActive(false);
            UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
