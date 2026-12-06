using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.AI;

namespace Backrooms.EditorTools.World
{
    // 테스트용 키카드 위치 지도: 구역마다 위에서 본 평면도(벽 = 진한색, 바닥 = 밝은색)에
    // 도착 지점(초록) · 진짜 카드 캐비닛(빨강) · 가짜 캐비닛(회색) · 출발 엘리베이터(파랑) · 가는 길(노랑)을 그린다.
    // BACKROOMS_REPORT_DIR (없으면 Temp/KeyMaps)에 {구역}_KeyMap.png 와 KeyLocations.txt 를 남긴다.
    public static class KeyMap
    {
        const float Px = 0.25f; // 픽셀당 m

        public static void Run()
        {
            var dir = System.Environment.GetEnvironmentVariable("BACKROOMS_REPORT_DIR");
            if (string.IsNullOrEmpty(dir)) dir = "Temp/KeyMaps";
            Directory.CreateDirectory(dir);
            var report = new StringBuilder();
            foreach (var atmo in Object.FindObjectsOfType<ZoneAtmosphere>(true).OrderBy(a => a.name))
                Draw(atmo.transform, dir, report);
            File.WriteAllText(Path.Combine(dir, "KeyLocations.txt"), report.ToString(), new UTF8Encoding(false));
            Debug.Log("[Backrooms] 키 위치\n" + report);
        }

        static void Draw(Transform root, string dir, StringBuilder report)
        {
            var cabinet = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "KeycardCabinet");
            if (cabinet == null) return;
            var arrival = root.GetComponentsInChildren<ElevatorController>(true).FirstOrDefault(e => e.name == "ArrivalElevator");
            var departure = root.GetComponentsInChildren<ElevatorController>(true).FirstOrDefault(e => e.name == "DepartureElevator");
            var entryMarker = root.Find("Markers/EntryPoint");
            Vector3 entry = arrival != null ? arrival.transform.TransformPoint(new Vector3(0, 0, arrival.cabinCenter.z))
                : entryMarker != null ? entryMarker.position : root.position;
            var decoys = root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("DecoyCabinet")).ToList();

            var bounds = new Bounds(root.position, Vector3.zero);
            foreach (var c in root.GetComponentsInChildren<Collider>()) if (!c.isTrigger && c.bounds.size.magnitude < 400f) bounds.Encapsulate(c.bounds);
            float floorY = entry.y;
            int w = Mathf.CeilToInt(bounds.size.x / Px) + 8, h = Mathf.CeilToInt(bounds.size.z / Px) + 8;
            var min = new Vector3(bounds.min.x - 4 * Px, floorY, bounds.min.z - 4 * Px);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var p = new Vector3(min.x + x * Px, floorY, min.z + y * Px);
                    Color c;
                    if (Physics.CheckBox(p + Vector3.up * 1.2f, new Vector3(Px / 2, 0.5f, Px / 2), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) c = new Color(0.18f, 0.17f, 0.2f);
                    else if (Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore)) c = new Color(0.86f, 0.84f, 0.8f);
                    else c = new Color(0.45f, 0.45f, 0.5f);
                    px[y * w + x] = c;
                }

            Vector2Int ToPx(Vector3 p) => new Vector2Int(Mathf.RoundToInt((p.x - min.x) / Px), Mathf.RoundToInt((p.z - min.z) / Px));
            void Dot(Vector3 p, Color c, int r)
            {
                var q = ToPx(p);
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (dx * dx + dy * dy > r * r) continue;
                        int x = q.x + dx, y = q.y + dy;
                        if (x >= 0 && y >= 0 && x < w && y < h) px[y * w + x] = c;
                    }
            }

            // 길: 도착 지점 → 진짜 캐비닛
            float pathLen = -1f;
            var data = RouteValidator.BuildNavMesh(root);
            if (data != null)
            {
                var inst = NavMesh.AddNavMeshData(data);
                try
                {
                    if (NavMesh.SamplePosition(entry, out var ha, 2f, NavMesh.AllAreas) &&
                        NavMesh.SamplePosition(cabinet.position + cabinet.forward * 0.8f, out var hb, 1.5f, NavMesh.AllAreas))
                    {
                        var path = new NavMeshPath();
                        if (NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path))
                        {
                            pathLen = 0f;
                            for (int i = 1; i < path.corners.Length; i++)
                            {
                                var a = path.corners[i - 1];
                                var b = path.corners[i];
                                pathLen += Vector3.Distance(a, b);
                                int steps = Mathf.CeilToInt(Vector3.Distance(a, b) / (Px * 0.5f));
                                for (int s = 0; s <= steps; s++) Dot(Vector3.Lerp(a, b, s / (float)Mathf.Max(1, steps)), new Color(1f, 0.82f, 0.1f), 1);
                            }
                        }
                    }
                }
                finally { NavMesh.RemoveNavMeshData(inst); }
            }

            foreach (var d in decoys) Dot(d.position, new Color(0.55f, 0.55f, 0.55f), 5);
            if (departure != null) Dot(departure.transform.Find("Landing")?.position ?? departure.transform.position, new Color(0.2f, 0.45f, 1f), 7);
            Dot(entry, new Color(0.1f, 0.8f, 0.25f), 7);
            Dot(cabinet.position, new Color(0.95f, 0.1f, 0.1f), 8);
            Dot(cabinet.position, Color.white, 3);

            // 북쪽(+Z)이 위로 오도록 그대로 저장 (텍스처 y = +Z)
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.SetPixels(px);
            tex.Apply();
            var big = Upscale(tex, 2);
            File.WriteAllBytes(Path.Combine(dir, $"{root.name}_KeyMap.png"), big.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(big);

            var local = cabinet.position - root.position;
            var rel = cabinet.position - entry;
            report.AppendLine($"[{root.name}]");
            report.AppendLine($"  진짜 카드 캐비닛: 구역 좌표 x={local.x:0.0}, z={local.z:0.0}  (월드 {cabinet.position.x:0.0}, {cabinet.position.z:0.0})");
            report.AppendLine($"  도착 지점 기준: {Compass(rel)} 직선 {new Vector2(rel.x, rel.z).magnitude:0}m, 걸어서 {(pathLen < 0 ? "?" : pathLen.ToString("0"))}m");
            report.AppendLine($"  카드는 가운데(2번) 서랍 안. 가짜 캐비닛 {decoys.Count}개");
        }

        static string Compass(Vector3 v)
        {
            float a = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
            if (a < 0) a += 360f;
            string[] names = { "북(+Z)", "북동", "동(+X)", "남동", "남(-Z)", "남서", "서(-X)", "북서" };
            return names[Mathf.RoundToInt(a / 45f) % 8] + "쪽";
        }

        static Texture2D Upscale(Texture2D src, int k)
        {
            var dst = new Texture2D(src.width * k, src.height * k, TextureFormat.RGB24, false);
            var s = src.GetPixels();
            var d = new Color[dst.width * dst.height];
            for (int y = 0; y < dst.height; y++)
                for (int x = 0; x < dst.width; x++)
                    d[y * dst.width + x] = s[(y / k) * src.width + x / k];
            dst.SetPixels(d);
            dst.Apply();
            return dst;
        }
    }
}
