using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Backrooms.EditorTools.World
{
    // 플레이어 몸(반지름 0.25m 캡슐)이 실제로 지나갈 수 있는 곳을 위에서 본 지도로 그린다.
    // 하양 = 입구에서 걸어서 닿는 바닥, 주황 = 바닥인데 막혀서 못 가는 곳, 진회색 = 벽 · 소품, 파랑 = 물 속(풀 바닥).
    // BACKROOMS_ZONE (기본 Zone03PoolRooms), BACKROOMS_REPORT_DIR 사용.
    public static class WalkCheck
    {
        const float Px = 0.1f, Radius = 0.25f, Step = 0.26f, Jump = 0.85f;

        public static void Run()
        {
            var zone = System.Environment.GetEnvironmentVariable("BACKROOMS_ZONE");
            if (string.IsNullOrEmpty(zone)) zone = "Zone03PoolRooms";
            var dir = System.Environment.GetEnvironmentVariable("BACKROOMS_REPORT_DIR");
            if (string.IsNullOrEmpty(dir)) dir = "Temp/WalkCheck";
            Directory.CreateDirectory(dir);
            var root = Object.FindObjectsOfType<ZoneAtmosphere>(true).FirstOrDefault(a => a.name == zone)?.transform;
            if (root == null) { Debug.LogWarning("[Backrooms] 구역 없음: " + zone); return; }

            var bounds = new Bounds(root.position, Vector3.zero);
            foreach (var c in root.GetComponentsInChildren<Collider>()) if (!c.isTrigger && c.bounds.size.magnitude < 400f) bounds.Encapsulate(c.bounds);
            int w = Mathf.CeilToInt(bounds.size.x / Px), h = Mathf.CeilToInt(bounds.size.z / Px);
            var min = bounds.min;
            var ground = new float[w, h];
            var free = new bool[w, h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var p = new Vector3(min.x + (x + 0.5f) * Px, root.position.y + 1.2f, min.z + (y + 0.5f) * Px);
                    ground[x, y] = float.NaN;
                    if (!Physics.Raycast(p, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    ground[x, y] = hit.point.y - root.position.y;
                    var a = hit.point + Vector3.up * (Radius + Step);
                    var b = hit.point + Vector3.up * 1.6f;
                    free[x, y] = !Physics.CheckCapsule(a, b, Radius, ~0, QueryTriggerInteraction.Ignore);
                }

            // 입구에서 출발해 퍼져 나간다: 내려가는 건 자유, 올라가는 건 계단 높이(Step)까지만 (점프는 따로 표시)
            var reach = new bool[w, h];
            var reachJump = new bool[w, h];
            var entry = root.Find("Markers/EntryPoint");
            var start = entry != null ? entry.position : root.position;
            void Flood(bool[,] r, float climb)
            {
                int sx = Mathf.Clamp(Mathf.FloorToInt((start.x - min.x) / Px), 0, w - 1), sy = Mathf.Clamp(Mathf.FloorToInt((start.z - min.z) / Px) + 10, 0, h - 1);
                var q = new Queue<Vector2Int>();
                if (free[sx, sy]) { r[sx, sy] = true; q.Enqueue(new Vector2Int(sx, sy)); }
                var dirs = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
                while (q.Count > 0)
                {
                    var c = q.Dequeue();
                    foreach (var d in dirs)
                    {
                        var n = c + d;
                        if (n.x < 0 || n.y < 0 || n.x >= w || n.y >= h || r[n.x, n.y] || !free[n.x, n.y]) continue;
                        if (ground[n.x, n.y] - ground[c.x, c.y] > climb) continue;
                        r[n.x, n.y] = true;
                        q.Enqueue(n);
                    }
                }
            }
            Flood(reach, Step);
            Flood(reachJump, Jump);

            var dry = EscapeMap(w, h, ground, free, reach);
            bool Escapes(int x, int y) => dry[x, y];
            var px = new Color[w * h];
            int stuck = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color c;
                    float g = ground[x, y];
                    bool wet = !float.IsNaN(g) && g < -0.25f;
                    if (float.IsNaN(g)) c = new Color(0.3f, 0.3f, 0.33f);
                    else if (!free[x, y]) c = new Color(0.15f, 0.15f, 0.17f);
                    else if (wet) c = Escapes(x, y) ? new Color(0.45f, 0.7f, 0.95f) : new Color(0.9f, 0.1f, 0.1f);
                    else if (reach[x, y]) c = new Color(0.92f, 0.92f, 0.9f);
                    else if (reachJump[x, y]) c = new Color(0.75f, 0.5f, 0.95f);
                    else { c = new Color(1f, 0.5f, 0.1f); stuck++; }
                    px[y * w + x] = c;
                }
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, $"{zone}_Walk.png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            int trapped = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (free[x, y] && !float.IsNaN(ground[x, y]) && ground[x, y] < -0.25f && !dry[x, y]) trapped++;
            Debug.Log($"[Backrooms] 걷기 점검 {zone}: 못 가는 칸 {stuck}, 빠지면 못 나오는 칸 {trapped} → {dir}");
            File.WriteAllText(Path.Combine(dir, $"{zone}_Walk.txt"), $"stuck={stuck} trapped={trapped} size={w}x{h} min={min}\n");
        }

        // 물 속 칸에서 계단 높이(Step) 이하로만 올라가며 마른 바닥(입구에서 닿는 곳)까지 갈 수 있는지
        static bool[,] EscapeMap(int w, int h, float[,] ground, bool[,] free, bool[,] reach)
        {
            var dry = new bool[w, h];
            var q = new Queue<Vector2Int>();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (reach[x, y] && ground[x, y] > -0.1f) { dry[x, y] = true; q.Enqueue(new Vector2Int(x, y)); }
            var dirs = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                foreach (var d in dirs)
                {
                    var n = c + d;
                    if (n.x < 0 || n.y < 0 || n.x >= w || n.y >= h || dry[n.x, n.y] || !free[n.x, n.y] || float.IsNaN(ground[n.x, n.y])) continue;
                    if (ground[c.x, c.y] - ground[n.x, n.y] > Step) continue; // n 에서 c 로 걸어 올라갈 수 있어야 함
                    dry[n.x, n.y] = true;
                    q.Enqueue(n);
                }
            }
            return dry;
        }
    }
}
