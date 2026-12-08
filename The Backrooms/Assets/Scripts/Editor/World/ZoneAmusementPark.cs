using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Backrooms.EditorTools.World
{
    // 놀이공원 백룸: 하늘이 뚫린 92m 정사각 구역을 파스텔 벽돌 미로가 가득 채우고, 미로 곳곳에 빈 광장이 박혀 있다.
    //   입구 광장(남) → 미로 → 회전목마 광장(중앙) / 관람차 광장(북동) / 노점 골목(남서) / 피크닉 마당(남동) → 미로 → 펀하우스 출구(북)
    // 벽 너머로 관람차 · 회전목마 꼭대기가 보여 길잡이가 되지만, 길은 막다른 곳이 많다.
    public static class ZoneAmusementPark
    {
        const string S = "Assets/Structure/AmusementPark";
        const int N = 23;
        const float Cell = 4f, W = N * Cell, D = N * Cell, H = 4.2f;

        static readonly Color Pink = new Color(1f, 0.72f, 0.82f), Blue = new Color(0.66f, 0.84f, 1f), Mint = new Color(0.68f, 0.96f, 0.82f),
            Lavender = new Color(0.8f, 0.72f, 1f), Butter = new Color(1f, 0.94f, 0.62f), Peach = new Color(1f, 0.79f, 0.64f);
        static readonly Color[] Pastels = { Pink, Blue, Mint, Lavender, Butter, Peach };
        static readonly Color Warm = new Color(1f, 0.82f, 0.6f);

        // 광장(벽 없는 칸 묶음): 셀 좌표 x0, z0, 폭, 깊이
        static readonly RectInt Plaza = new RectInt(8, 8, 7, 7);
        static readonly RectInt FerrisCourt = new RectInt(16, 16, 6, 6);
        static readonly RectInt StallCourt = new RectInt(1, 2, 6, 5);
        static readonly RectInt PicnicCourt = new RectInt(16, 2, 5, 4);
        static readonly RectInt EntryCourt = new RectInt(9, 0, 5, 2);
        static readonly RectInt ExitCourt = new RectInt(9, 21, 5, 2);
        static readonly RectInt TentCourt = new RectInt(1, 15, 6, 6);
        static readonly RectInt TowerCourt = new RectInt(17, 9, 4, 4);
        static readonly RectInt[] Courts = { Plaza, FerrisCourt, StallCourt, PicnicCourt, EntryCourt, ExitCourt, TentCourt, TowerCourt };

        static Vector3 CourtCenter(RectInt r) => new Vector3((r.x + r.width / 2f) * Cell, 0f, (r.y + r.height / 2f) * Cell);

        public static ZoneKit Build(string name, Vector3 origin)
        {
            var k = new ZoneKit(name, S, origin, W, D, H, 777) { WallThickness = 0.3f };
            k.Room(0, 0, W, D);

            bool[,] court = new bool[N, N];
            foreach (var r in Courts)
                for (int x = r.xMin; x < r.xMax; x++)
                    for (int z = r.yMin; z < r.yMax; z++) court[x, z] = true;

            var maze = new MazeLayout(N, N, 7070, 0.16, 0);
            // 광장 안쪽 벽은 모두 없앤다.
            for (int i = 1; i < N; i++) for (int z = 0; z < N; z++) if (court[i - 1, z] && court[i, z]) maze.WallZ[i, z] = false;
            for (int x = 0; x < N; x++) for (int j = 1; j < N; j++) if (court[x, j - 1] && court[x, j]) maze.WallX[x, j] = false;
            AddMazeWalls(k, maze);

            k.Opening(W / 2, 0f, 1.08f);
            k.Opening(W / 2, D, 1.08f);

            var (ground, bricks, lower, trim) = SurfaceMaterials();
            k.Build(new ZoneKit.Surfaces { Floor = ground, Wall = bricks, WallLower = lower, WainscotHeight = 1.1f, HasCeiling = false, Baseboard = trim, BaseboardHeight = 0.25f });
            BoundaryBushes(k, bricks);

            k.Reserve(W / 2 - 2f, 0f, 4f, 5f);
            k.Reserve(W / 2 - 3f, D - 6f, 6f, 6f);

            var plazaCenter = CourtCenter(Plaza);
            var plaza = WorldAssets.SetMaterial(S, "ParkPlazaMaterial", "Assets/Structure/Common/Textures", "Terrazzo004", 2f, new Color(1f, 0.93f, 0.96f), 0.35f);
            WorldAssets.MeshGo("Plaza", WorldAssets.SaveMesh(WorldAssets.Cylinder(13f, 0.03f, 64), S, $"{name}PlazaMesh"), plaza, k.Architecture, plazaCenter, Vector3.zero, Vector3.one);

            BuildCarousel(k, name, plazaCenter);
            BuildFerrisWheel(k, name, CourtCenter(FerrisCourt));
            BuildStalls(k, name);
            BuildLamps(k, name, plazaCenter);
            BuildPlazaDecor(k, plazaCenter);
            BuildTeacups(k, name, CourtCenter(PicnicCourt));
            BuildDropTower(k, name, CourtCenter(TowerCourt));
            BuildCoaster(k, name);
            BuildEntranceGate(k, name);
            BuildFunhouse(k, name);
            BuildBigTop(k, name, CourtCenter(TentCourt));
            BuildMazeDetails(k, name, maze, court);

            k.Place("DoorPink", W / 2, -0.2f, 0f, isStatic: false).name = "EntryDoor";
            k.Marker("EntryPoint", W / 2, 1.5f, 0f);
            k.Marker("ExitPoint", W / 2, D - 1.5f, 180f);

            LightmapBudget(k);
            k.LightProbes(5f, 0.5f, 2f);
            k.ReflectionProbe(plazaCenter.x, 3f, plazaCenter.z, new Vector3(30f, 10f, 30f));
            k.ReflectionProbe(W / 2, 2f, D / 2, new Vector3(W, 8f, D));
            return k;
        }

        // 바닥: 놀이공원 보도 블록. 바깥 경계: 높은 산울타리(숲 가장자리). 경계석: 회색 연석.
        static (Material ground, Material wall, Material lower, Material trim) SurfaceMaterials()
        {
            const string common = "Assets/Structure/Common/Textures";
            var ground = WorldAssets.SetMaterial(S, "ParkGroundMaterial", common, "PavingStones136", 2.5f, new Color(0.72f, 0.68f, 0.72f), 0.25f);
            var hedge = HedgeMaterial();
            var trim = WorldAssets.Lit(S, "ParkCurbMaterial", new Color(0.55f, 0.54f, 0.56f), smoothness: 0.2f);
            return (ground, hedge, hedge, trim);
        }

        // 구운 조명은 그대로 두고 벽 재질만 다시 만든다. (EditorJobBridge)
        public static void RefreshMaterials()
        {
            SurfaceMaterials();
            UnityEditor.AssetDatabase.SaveAssets();
        }

        // 라이트맵 메모리 절약: 92m 미로는 작은 장식(전구 · 전선 · 풍선 · 소품)이 수천 개라 전부 라이트맵에 넣으면
        // 라이트매퍼가 메모리 부족으로 멈춘다. 작은 것은 라이트 프로브로 받게 하고, 넓은 벽 · 바닥은 해상도를 낮춘다.
        static void LightmapBudget(ZoneKit k)
        {
            int probes = 0;
            foreach (var r in k.Root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var go = r.gameObject;
                bool big = r.bounds.size.x > 1.5f || r.bounds.size.y > 1.5f || r.bounds.size.z > 1.5f;
                if (go.transform.IsChildOf(k.Architecture))
                {
                    if (go.name.EndsWith("Walls") || go.name.EndsWith("WallsLower") || go.name.EndsWith("Floor") || go.name.EndsWith("Hedges") || go.name.EndsWith("QueueRails") || go.name.StartsWith("BoothWalls") || go.name.EndsWith("BoothAwnings") || go.name.EndsWith("Baseboards"))
                    {
                        var so = new UnityEditor.SerializedObject(r);
                        so.FindProperty("m_ScaleInLightmap").floatValue = go.name.EndsWith("Floor") ? 0.5f : 0.35f;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                    continue;
                }
                if (big) continue;
                var flags = UnityEditor.GameObjectUtility.GetStaticEditorFlags(go);
                UnityEditor.GameObjectUtility.SetStaticEditorFlags(go, flags & ~UnityEditor.StaticEditorFlags.ContributeGI);
                r.receiveGI = ReceiveGI.LightProbes;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
                probes++;
            }
            Debug.Log($"[Backrooms] {k.Name}: 작은 장식 {probes}개를 라이트 프로브로 전환");
        }

        // ---------------- 미로 ----------------
        // 높은 벽 대신 놀이공원에 있을 법한 것들로 길을 막는다: 산울타리 · 줄서기 난간 · 노점 뒷벽.
        // 눈높이 위로는 트여 있어 관람차 · 롤러코스터 · 자이로드롭이 늘 보이지만, 발밑 길은 끝없는 줄서기 미로다.
        // (난간은 낮아도 넘어갈 수 없게 보이지 않는 2.4m 콜라이더를 둔다)

        enum Seg { Open, Hedge, Rail, Booth }
        static readonly Dictionary<(bool v, int line, int cell), Seg> Segs = new Dictionary<(bool, int, int), Seg>();
        // 비어 있는 벽 칸 (지나갈 수 있는 틈) — 안내판 등이 틈을 가리지 않게
        static readonly HashSet<(bool v, int line, int cell)> DoorCells = new HashSet<(bool, int, int)>();
        const float HedgeH = 1.9f, HedgeT = 0.9f, RailH = 1.05f, BoothH = 2.7f, BoothT = 0.5f;

        static float SegThickness(Seg s) => s == Seg.Hedge ? HedgeT : s == Seg.Booth ? BoothT : 0.1f;

        static void AddMazeWalls(ZoneKit k, MazeLayout maze)
        {
            Segs.Clear();
            DoorCells.Clear();
            var all = BackroomsMeshFactory.Faces.All;
            var noBottom = all & ~BackroomsMeshFactory.Faces.NegY;
            var hedge = new BackroomsMeshFactory();
            var rails = new BackroomsMeshFactory();
            var boothA = new BackroomsMeshFactory();
            var boothB = new BackroomsMeshFactory();
            var awning = new BackroomsMeshFactory();

            void Segment(bool v, int line, int cell)
            {
                var c = v ? new Vector3(line * Cell, 0f, cell * Cell + Cell / 2) : new Vector3(cell * Cell + Cell / 2, 0f, line * Cell);
                var along = v ? Vector3.forward : Vector3.right;
                Vector3 Size(float len, float h, float th) => v ? new Vector3(th, h, len) : new Vector3(len, h, th);
                if (k.Rng.NextDouble() < 0.08) { Segs[(v, line, cell)] = Seg.Open; DoorCells.Add((v, line, cell)); return; }
                // 같은 종류가 몇 칸씩 이어지도록 넓은 구역 단위로 섞는다
                float zone = Mathf.PerlinNoise(c.x * 0.045f + 3.1f, c.z * 0.045f + 7.7f);
                double r = k.Rng.NextDouble() * 0.35 + zone * 0.65;
                var s = r < 0.42 ? Seg.Rail : r > 0.78 ? Seg.Booth : Seg.Hedge;
                Segs[(v, line, cell)] = s;
                switch (s)
                {
                    case Seg.Hedge:
                        hedge.AddBox(c + Vector3.up * HedgeH / 2, Size(Cell + HedgeT, HedgeH, HedgeT), noBottom);
                        k.Collider(c + Vector3.up * 1.2f, Size(Cell + HedgeT * 0.5f, 2.4f, HedgeT));
                        break;
                    case Seg.Rail:
                        // 크롬 기둥 3개 + 가로 봉 2개 (줄서기 난간)
                        foreach (var o in new[] { -Cell / 2, 0f, Cell / 2 })
                        {
                            rails.AddBox(c + along * o + Vector3.up * RailH / 2, new Vector3(0.07f, RailH, 0.07f), all);
                            rails.AddBox(c + along * o + Vector3.up * 0.02f, new Vector3(0.22f, 0.04f, 0.22f), noBottom);
                        }
                        foreach (var y in new[] { 0.55f, RailH - 0.03f })
                            rails.AddBox(c + Vector3.up * y, Size(Cell, 0.05f, 0.05f), all);
                        k.Collider(c + Vector3.up * 1.2f, Size(Cell, 2.4f, 0.25f));
                        break;
                    case Seg.Booth:
                        // 노점 뒷벽: 칠한 판자 벽 + 줄무늬 차양 테두리
                        ((line + cell) % 2 == 0 ? boothA : boothB).AddBox(c + Vector3.up * BoothH / 2, Size(Cell + 0.04f, BoothH, BoothT), noBottom);
                        awning.AddBox(c + Vector3.up * (BoothH + 0.14f), Size(Cell + 0.3f, 0.28f, BoothT + 0.7f), all);
                        k.Collider(c + Vector3.up * 1.35f, Size(Cell, 2.7f, BoothT));
                        break;
                }
            }

            for (int i = 1; i < N; i++) for (int z = 0; z < N; z++) if (maze.WallZ[i, z]) Segment(true, i, z);
            for (int j = 1; j < N; j++) for (int x = 0; x < N; x++) if (maze.WallX[x, j]) Segment(false, j, x);

            k.MeshObject("Hedges", hedge, HedgeMaterial(), 4f);
            k.MeshObject("QueueRails", rails, WorldAssets.Lit(S, "ParkChromeMaterial", new Color(0.78f, 0.79f, 0.83f), smoothness: 0.75f, metallic: 0.85f), 4f);
            const string common = "Assets/Structure/Common/Textures";
            k.MeshObject("BoothWallsA", boothA, WorldAssets.SetMaterial(S, "ParkBoothPinkMaterial", $"{S}/Textures", "Planks010", 2f, new Color(1f, 0.74f, 0.82f), 0.3f), 4f);
            k.MeshObject("BoothWallsB", boothB, WorldAssets.SetMaterial(S, "ParkBoothMintMaterial", $"{S}/Textures", "Planks010", 2f, new Color(0.72f, 0.95f, 0.86f), 0.3f), 4f);
            var awningTex = ProceduralTextures.Stripes($"{S}/Textures/Generated/ParkAwningStripesBaseColor.png", new Color(0.92f, 0.45f, 0.55f), new Color(0.98f, 0.95f, 0.9f), 6);
            k.MeshObject("BoothAwnings", awning, WorldAssets.Lit(S, "ParkAwningMaterial", Color.white, awningTex, metersPerTile: 1.5f, smoothness: 0.3f), 4f);
        }

        // 산울타리 잎 텍스처 (반복되는 값 노이즈 + 잎 사이 그늘)
        static Material HedgeMaterial()
        {
            var tex = ProceduralTextures.Create($"{S}/Textures/Generated/ParkHedgeBaseColor.png", 512, 512, false, (x, y, w, h) =>
            {
                float n = 0f, amp = 0.55f;
                foreach (var f in new[] { 8, 24, 64 })
                {
                    n += amp * ValueNoise(x * f / (float)w, y * f / (float)h, f);
                    amp *= 0.6f;
                }
                n /= 0.55f + 0.33f + 0.198f;
                uint hs = Hash((uint)x, (uint)y);
                float speck = ((hs & 0xff) / 255f) * 0.12f;
                var dark = new Color(0.07f, 0.14f, 0.05f);
                var lite = new Color(0.32f, 0.5f, 0.2f);
                var c = Color.Lerp(dark, lite, Mathf.SmoothStep(0.25f, 0.8f, n));
                return c * (0.9f + speck);
            });
            return WorldAssets.Lit(S, "ParkHedgeMaterial", Color.white, tex, metersPerTile: 1.6f, smoothness: 0.08f);
        }

        // 주기 p로 반복되는 값 노이즈 (u, v는 셀 단위)
        static float ValueNoise(float u, float v, int p)
        {
            int x0 = Mathf.FloorToInt(u), y0 = Mathf.FloorToInt(v);
            float fx = u - x0, fy = v - y0;
            float R(int x, int y) => (Hash((uint)(((x % p) + p) % p), (uint)(((y % p) + p) % p)) & 0xffff) / 65535f;
            float sx = fx * fx * (3 - 2 * fx), sy = fy * fy * (3 - 2 * fy);
            return Mathf.Lerp(Mathf.Lerp(R(x0, y0), R(x0 + 1, y0), sx), Mathf.Lerp(R(x0, y0 + 1), R(x0 + 1, y0 + 1), sx), sy);
        }

        // 바깥 경계: 높은 산울타리 벽 위로 둥근 덤불이 들쭉날쭉 솟아 숲 가장자리처럼 보인다.
        static void BoundaryBushes(ZoneKit k, Material hedgeMat)
        {
            var bushes = k.Child("BoundaryBushes", k.Props);
            var sphere = SphereMesh();
            void Line(Vector3 a, Vector3 b)
            {
                float len = Vector3.Distance(a, b);
                for (float s = 0.8f; s < len; s += 1.7f + (float)k.Rng.NextDouble() * 0.8f)
                {
                    var p = Vector3.Lerp(a, b, s / len);
                    float d = 1.6f + (float)k.Rng.NextDouble() * 1.4f;
                    var go = WorldAssets.MeshGo("Bush", sphere, hedgeMat, bushes, p + Vector3.up * (H - 0.2f + (float)k.Rng.NextDouble() * 0.6f), new Vector3(0f, (float)k.Rng.NextDouble() * 360f, 0f), new Vector3(d, d * 0.8f, d));
                    WorldAssets.UseProbes(go);
                    UnityEditor.GameObjectUtility.SetStaticEditorFlags(go, UnityEditor.GameObjectUtility.GetStaticEditorFlags(go) & ~UnityEditor.StaticEditorFlags.ContributeGI);
                }
            }
            Line(new Vector3(0, 0, 0), new Vector3(W, 0, 0));
            Line(new Vector3(0, 0, D), new Vector3(W, 0, D));
            Line(new Vector3(0, 0, 0), new Vector3(0, 0, D));
            Line(new Vector3(W, 0, 0), new Vector3(W, 0, D));
        }

        // 구 (지름 = scale). 기본 리소스 "Sphere.fbx"는 지름 2m 메시라 프리미티브 구를 쓴다.
        static GameObject Ball(string name, Vector3 pos, Vector3 scale, Material mat, Transform parent, bool isStatic = true)
            => WorldAssets.MeshGo(name, SphereMesh(), mat, parent, pos, Vector3.zero, scale, isStatic);
        // 밤에도 읽히도록 간판 글자 면을 스스로 빛나는(Unlit) 재질로 바꾼다
        static void LitSign(GameObject sign)
        {
            var face = sign.transform.Find("Face")?.GetComponent<MeshRenderer>();
            if (face == null) return;
            var tex = face.sharedMaterial.GetTexture("_BaseMap") as Texture2D;
            face.sharedMaterial = WorldAssets.Unlit(S, $"{sign.name}GlowMaterial", new Color(0.85f, 0.82f, 0.78f), tex);
        }

        static Mesh sphereMesh;
        static Mesh SphereMesh()
        {
            if (sphereMesh == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphereMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                Object.DestroyImmediate(tmp);
            }
            return sphereMesh;
        }

        // ---------------- 밤하늘 ----------------

        // 별이 박힌 보랏빛 밤하늘 파노라마 + 달. 지평선 쪽은 놀이공원 불빛이 번진 듯 분홍빛으로 밝다.
        public static Material NightSky()
        {
            var path = $"{S}/Textures/Generated/ParkNightSkyBaseColor.png";
            var moonDir = Dir(0.62f, 0.34f);
            var glowDir = Dir(0.2f, 0f);
            var tex = ProceduralTextures.Create(path, 2048, 1024, false, (x, y, w, h) =>
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                float alt = (v - 0.5f) * 2f;
                var ground = new Color(0.03f, 0.02f, 0.045f);
                var horizon = new Color(0.3f, 0.13f, 0.32f);
                var mid = new Color(0.075f, 0.045f, 0.17f);
                var zenith = new Color(0.012f, 0.012f, 0.04f);
                if (alt < 0f) return Color.Lerp(horizon * 0.45f, ground, Mathf.Clamp01(-alt * 6f));
                var c = alt < 0.22f ? Color.Lerp(horizon, mid, alt / 0.22f) : Color.Lerp(mid, zenith, Mathf.Clamp01((alt - 0.22f) / 0.6f));
                var d = Dir(u, alt);
                // 먼 놀이공원 불빛 번짐 (한쪽 지평선)
                c += new Color(0.22f, 0.09f, 0.14f) * Mathf.Exp(-alt * 9f) * Mathf.Max(0f, Vector3.Dot(d, glowDir));
                // 별
                uint hsh = Hash((uint)x, (uint)y);
                float r = (hsh & 0xffff) / 65535f;
                if (r < 0.0035f * Mathf.Clamp01(alt * 3f))
                {
                    float b = 0.3f + ((hsh >> 16) & 0xff) / 255f * 0.7f;
                    c += new Color(b, b, b * 1.08f) * 0.85f;
                }
                // 달 + 달무리
                float ang = Mathf.Acos(Mathf.Clamp(Vector3.Dot(d, moonDir), -1f, 1f)) * Mathf.Rad2Deg;
                if (ang < 2.2f) c = Color.Lerp(new Color(1f, 0.96f, 0.88f), new Color(0.85f, 0.82f, 0.78f), Mathf.Clamp01((Hash((uint)(x / 3), (uint)(y / 3)) & 0xff) / 255f * 0.6f));
                else c += new Color(0.35f, 0.3f, 0.4f) * Mathf.Exp(-(ang - 2.2f) / 5f) * 0.6f;
                return c;
            });
            var imp = (UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(path);
            if (imp != null && (imp.mipmapEnabled || imp.wrapModeV != TextureWrapMode.Clamp || imp.maxTextureSize < 2048))
            {
                imp.mipmapEnabled = false;
                imp.wrapModeU = TextureWrapMode.Repeat;
                imp.wrapModeV = TextureWrapMode.Clamp;
                imp.maxTextureSize = 2048;
                imp.textureCompression = UnityEditor.TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
                tex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            var dir = $"{S}/Materials/World";
            QuestProjectSetup.EnsureFolder(dir);
            var matPath = $"{dir}/ParkNightSkyMaterial.mat";
            var mat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Skybox/Panoramic")) { name = "ParkNightSkyMaterial" };
                UnityEditor.AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.shader = Shader.Find("Skybox/Panoramic");
            mat.SetTexture("_MainTex", tex);
            mat.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            mat.SetFloat("_Exposure", 1f);
            mat.SetFloat("_Mapping", 1f); // latitude-longitude
            UnityEditor.EditorUtility.SetDirty(mat);
            return mat;
        }

        // 파노라마 좌표(u: 0~1 경도, alt: -1~1 고도) → 방향
        static Vector3 Dir(float u, float alt)
        {
            float lon = u * Mathf.PI * 2f, lat = alt * Mathf.PI / 2f;
            return new Vector3(Mathf.Cos(lat) * Mathf.Sin(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Cos(lon));
        }

        static uint Hash(uint x, uint y)
        {
            uint h = x * 374761393u + y * 668265263u;
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }

        // ---------------- 놀이기구 ----------------

        // 회전 찻잔: 라벤더 원판 위 커다란 찻주전자를 파스텔 찻잔 6개가 둘러싼다. 멈춘 채 한 잔만 기울어 있다.
        static void BuildTeacups(ZoneKit k, string zone, Vector3 c)
        {
            if (RideModel(k, RideModels.PirateShip, c, 90f))
            {
                // 버려진 바이킹(해적선): 배는 멈춘 채 기울어 있고, 받침대 둘레만 막는다.
                k.Collider(c + new Vector3(0, 2f, 0), new Vector3(13f, 4f, 5f));
                // 큰 모델은 라이트 프로브로만 밝기를 받으므로, 둘레 바닥 근처를 밝혀 프로브에 빛이 담기게 한다.
                RideGlow(k, c, 7.5f, new Color(1f, 0.82f, 0.88f), 3.2f, 13f);
                k.Reserve(c.x - 7f, c.z - 7f, 14f, 14f);
                return;
            }
            var root = k.Child("Teacups", k.Props);
            root.localPosition = c;
            var deck = Paint("TeacupDeckMaterial", new Color(0.78f, 0.7f, 0.95f), 0.45f);
            var white = Paint("TeacupWhiteMaterial", new Color(0.97f, 0.96f, 0.94f), 0.7f);
            var gold = Paint("CarouselGoldMaterial", new Color(1f, 0.84f, 0.45f), 0.55f, 0.3f);
            var pot = Paint("TeapotMaterial", new Color(1f, 0.74f, 0.82f), 0.75f);
            var sphere = SphereMesh();
            WorldAssets.MeshGo("Deck", WorldAssets.SaveMesh(WorldAssets.Cylinder(6.6f, 0.28f, 64), S, $"{zone}TeacupDeckMesh"), deck, root, Vector3.zero, Vector3.zero, Vector3.one);
            WorldAssets.MeshGo("DeckRim", WorldAssets.SaveMesh(WorldAssets.Torus(6.6f, 0.09f, 72, 8), S, $"{zone}TeacupRimMesh"), gold, root, new Vector3(0, 0.26f, 0), Vector3.zero, Vector3.one);
            k.Collider(c + new Vector3(0, 0.14f, 0), new Vector3(9.2f, 0.28f, 9.2f));
            // 찻주전자
            WorldAssets.MeshGo("Pot", sphere, pot, root, new Vector3(0, 1.55f, 0), Vector3.zero, new Vector3(2.6f, 2.2f, 2.6f));
            WorldAssets.MeshGo("Lid", sphere, white, root, new Vector3(0, 2.65f, 0), Vector3.zero, new Vector3(1.2f, 0.45f, 1.2f));
            WorldAssets.MeshGo("Knob", sphere, gold, root, new Vector3(0, 2.95f, 0), Vector3.zero, Vector3.one * 0.3f);
            WorldAssets.MeshGo("Spout", WorldAssets.SaveMesh(WorldAssets.Cylinder(0.16f, 1.3f, 14), S, $"{zone}TeapotSpoutMesh"), pot, root, new Vector3(1.05f, 1.2f, 0), new Vector3(0, 0, -50f), Vector3.one);
            WorldAssets.MeshGo("Handle", WorldAssets.SaveMesh(WorldAssets.Torus(0.55f, 0.11f, 24, 8), S, $"{zone}TeapotHandleMesh"), pot, root, new Vector3(-1.35f, 1.6f, 0), new Vector3(90f, 0, 0), Vector3.one);
            k.Collider(c + new Vector3(0, 1.4f, 0), new Vector3(2.4f, 2.8f, 2.4f));
            // 찻잔 6개
            var cupMesh = WorldAssets.SaveMesh(WorldAssets.Cylinder(0.95f, 0.95f, 32), S, $"{zone}TeacupBodyMesh");
            var saucer = WorldAssets.SaveMesh(WorldAssets.Cylinder(1.3f, 0.1f, 32), S, $"{zone}TeacupSaucerMesh");
            var lip = WorldAssets.SaveMesh(WorldAssets.Torus(0.95f, 0.07f, 40, 8), S, $"{zone}TeacupLipMesh");
            var ear = WorldAssets.SaveMesh(WorldAssets.Torus(0.3f, 0.07f, 20, 6), S, $"{zone}TeacupEarMesh");
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f + 0.3f;
                var cup = k.Child($"Cup{i + 1}", root);
                cup.localPosition = new Vector3(Mathf.Cos(a) * 4.3f, 0.28f, Mathf.Sin(a) * 4.3f);
                cup.localRotation = Quaternion.Euler(i == 4 ? 9f : 0f, -a * Mathf.Rad2Deg + 40f * i, i == 4 ? 6f : 0f); // 한 잔만 기울어 있다
                var col = Paint($"TeacupCup{i % Pastels.Length}Material", Pastels[i % Pastels.Length], 0.75f);
                WorldAssets.MeshGo("Saucer", saucer, white, cup, Vector3.zero, Vector3.zero, Vector3.one);
                WorldAssets.MeshGo("Body", cupMesh, col, cup, new Vector3(0, 0.1f, 0), Vector3.zero, Vector3.one);
                WorldAssets.MeshGo("Lip", lip, white, cup, new Vector3(0, 1.05f, 0), Vector3.zero, Vector3.one);
                WorldAssets.MeshGo("Ear", ear, col, cup, new Vector3(1.05f, 0.6f, 0), new Vector3(90f, 0, 0), Vector3.one);
                WorldAssets.MeshGo("Wheel", WorldAssets.SaveMesh(WorldAssets.Cylinder(0.32f, 0.12f, 20), S, $"{zone}TeacupWheelMesh"), gold, cup, new Vector3(0, 1.12f, 0), Vector3.zero, Vector3.one);
                k.Collider(c + cup.localPosition + Vector3.up * 0.6f, new Vector3(1.9f, 1.2f, 1.9f));
            }
            for (int i = 0; i < 4; i++)
            {
                float a = i / 4f * Mathf.PI * 2f + 0.8f;
                k.PointLight(c.x + Mathf.Cos(a) * 7.5f, 3.2f, c.z + Mathf.Sin(a) * 7.5f, new Color(1f, 0.8f, 0.9f), 2.4f, 9f).shadows = LightShadows.None;
            }
            k.Reserve(c.x - 7f, c.z - 7f, 14f, 14f);
        }

        // 자이로드롭: 24m 탑. 꼭대기 근처에 좌석 링이 걸린 채 멈춰 있고, 탑 모서리를 따라 전구가 줄지어 켜져 있다.
        static void BuildDropTower(ZoneKit k, string zone, Vector3 c)
        {
            var root = k.Child("DropTower", k.Props);
            root.localPosition = c;
            const float TowerH = 24f;
            var white = Paint("DropTowerWhiteMaterial", new Color(0.93f, 0.92f, 0.95f), 0.5f, 0.3f);
            var band = Paint("DropTowerBandMaterial", new Color(0.95f, 0.45f, 0.58f), 0.5f);
            var seat = Paint("DropTowerSeatMaterial", new Color(0.4f, 0.75f, 0.95f), 0.55f);
            var bulb = WorldAssets.Unlit(S, "WarmBulbMaterial", new Color(1f, 0.9f, 0.65f));
            var sphere = SphereMesh();
            WorldAssets.MeshGo("Base", WorldAssets.SaveMesh(WorldAssets.Cylinder(3.2f, 0.45f, 40), S, $"{zone}DropTowerBaseMesh"), band, root, Vector3.zero, Vector3.zero, Vector3.one);
            k.Box("Column", new Vector3(0, TowerH / 2, 0), new Vector3(1.1f, TowerH, 1.1f), white, root, collider: true);
            for (int i = 1; i < 6; i++) k.Box("Band", new Vector3(0, i * 4f, 0), new Vector3(1.18f, 0.5f, 1.18f), band, root);
            // 모서리 전구 줄
            for (float y = 1f; y < TowerH; y += 0.9f)
                foreach (var (sx, sz) in new[] { (1, 1), (-1, 1), (1, -1), (-1, -1) })
                    WorldAssets.UseProbes(WorldAssets.MeshGo("Bulb", sphere, bulb, root, new Vector3(sx * 0.6f, y, sz * 0.6f), Vector3.zero, Vector3.one * 0.13f));
            // 꼭대기 왕관 + 고깔
            k.Box("Crown", new Vector3(0, TowerH + 0.6f, 0), new Vector3(2.2f, 1.2f, 2.2f), band, root);
            WorldAssets.MeshGo("Spire", WorldAssets.SaveMesh(WorldAssets.Cone(1.3f, 3f, 24), S, $"{zone}DropTowerSpireMesh"), white, root, new Vector3(0, TowerH + 1.2f, 0), Vector3.zero, Vector3.one);
            WorldAssets.UseProbes(WorldAssets.MeshGo("Beacon", sphere, WorldAssets.Unlit(S, "BeaconRedMaterial", new Color(1f, 0.2f, 0.25f)), root, new Vector3(0, TowerH + 4.4f, 0), Vector3.zero, Vector3.one * 0.5f));
            // 좌석 링: 위쪽에 걸린 채 멈춤
            float ringY = TowerH - 6f;
            WorldAssets.MeshGo("Ring", WorldAssets.SaveMesh(WorldAssets.Torus(1.7f, 0.28f, 40, 10), S, $"{zone}DropTowerRingMesh"), band, root, new Vector3(0, ringY, 0), Vector3.zero, Vector3.one);
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                var s = k.Box("Seat", new Vector3(Mathf.Cos(a) * 2.1f, ringY - 0.5f, Mathf.Sin(a) * 2.1f), new Vector3(0.7f, 1.1f, 0.6f), seat, root);
                s.transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90f, 0);
            }
            // 울타리
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f;
                k.Box("FencePost", new Vector3(Mathf.Cos(a) * 5f, 0.55f, Mathf.Sin(a) * 5f), new Vector3(0.08f, 1.1f, 0.08f), white, root);
                float a2 = (i + 1) / 16f * Mathf.PI * 2f;
                var p1 = new Vector3(Mathf.Cos(a) * 5f, 1.0f, Mathf.Sin(a) * 5f);
                var p2 = new Vector3(Mathf.Cos(a2) * 5f, 1.0f, Mathf.Sin(a2) * 5f);
                if (i == 0) continue; // 입구
                k.Box("FenceRail", (p1 + p2) / 2, new Vector3(0.05f, 0.05f, Vector3.Distance(p1, p2)), white, root).transform.localRotation = Quaternion.LookRotation(p2 - p1);
            }
            k.PointLight(c.x + 2.2f, 2.6f, c.z, new Color(1f, 0.82f, 0.88f), 3f, 10f).shadows = LightShadows.None;
            k.PointLight(c.x - 2.2f, 2.6f, c.z, new Color(0.85f, 0.85f, 1f), 2.4f, 9f).shadows = LightShadows.None;
            k.PointLight(c.x, ringY - 1.5f, c.z + 2.5f, Warm, 2.5f, 8f).shadows = LightShadows.None;
            // 울타리 안(받침 · 기둥 둘레)에 못 들어가게: 울타리 둘레 원기둥 충돌체 (상자는 모서리가 울타리 밖으로 튀어나온다)
            var blocker = new GameObject("Blocker");
            blocker.transform.SetParent(root, false);
            var mc = blocker.AddComponent<MeshCollider>();
            mc.sharedMesh = WorldAssets.SaveMesh(WorldAssets.Cylinder(5.05f, 3f, 24), S, $"{zone}DropTowerBlockerMesh");
            mc.convex = true;
            k.Reserve(c.x - 5.5f, c.z - 5.5f, 11f, 11f);
        }

        // 롤러코스터: 동쪽 · 북쪽 가장자리를 따라 오르내리는 높은 선로. 북쪽 끝에 빈 열차가 멈춰 있다.
        static void BuildCoaster(ZoneKit k, string zone)
        {
            var root = k.Child("Coaster", k.Props);
            var track = Paint("CoasterTrackMaterial", new Color(0.55f, 0.88f, 0.8f), 0.55f, 0.4f);
            var support = Paint("CoasterSupportMaterial", new Color(0.92f, 0.92f, 0.95f), 0.45f, 0.3f);
            var tie = Paint("CoasterTieMaterial", new Color(0.3f, 0.3f, 0.34f), 0.4f);
            var car = Paint("CoasterCarMaterial", new Color(0.98f, 0.55f, 0.65f), 0.7f);
            var bulb = WorldAssets.Unlit(S, "WarmBulbMaterial", new Color(1f, 0.9f, 0.65f));
            var sphere = SphereMesh();

            // 선로 중심선: (90, 8) → (90, 88) → (58, 90) 를 2m 간격으로
            var pts = new List<Vector3>();
            void Leg(Vector3 a, Vector3 b) { int n = Mathf.CeilToInt(Vector3.Distance(a, b) / 2f); for (int i = 0; i < n; i++) pts.Add(Vector3.Lerp(a, b, i / (float)n)); }
            Leg(new Vector3(90f, 0, 8f), new Vector3(90f, 0, 86f));
            Leg(new Vector3(90f, 0, 86f), new Vector3(88f, 0, 90f));
            Leg(new Vector3(88f, 0, 90f), new Vector3(58f, 0, 90f));
            pts.Add(new Vector3(58f, 0, 90f));
            for (int i = 0; i < pts.Count; i++)
            {
                float s = i * 2f;
                float y = 6.5f + 2f * Mathf.Sin(s * 0.11f) + 7f * Mathf.Exp(-Mathf.Pow((s - 36f) / 9f, 2f)) + 4f * Mathf.Exp(-Mathf.Pow((s - 110f) / 7f, 2f));
                if (s < 8f) y = Mathf.Lerp(2.5f, y, s / 8f);
                pts[i] = new Vector3(pts[i].x, y, pts[i].z);
            }
            for (int i = 1; i < pts.Count; i++)
            {
                var a = pts[i - 1];
                var b = pts[i];
                var dir = (b - a).normalized;
                var side = Vector3.Cross(Vector3.up, dir).normalized;
                var rot = Quaternion.LookRotation(b - a);
                float len = Vector3.Distance(a, b) + 0.05f;
                foreach (var o in new[] { -0.55f, 0.55f })
                    k.Box("Rail", (a + b) / 2 + side * o, new Vector3(0.12f, 0.12f, len), track, root).transform.localRotation = rot;
                k.Box("Spine", (a + b) / 2 + Vector3.down * 0.3f, new Vector3(0.22f, 0.22f, len), track, root).transform.localRotation = rot;
                k.Box("Tie", a + Vector3.down * 0.1f, new Vector3(1.4f, 0.08f, 0.22f), tie, root).transform.localRotation = rot;
                if (i % 2 == 0)
                {
                    WorldAssets.UseProbes(WorldAssets.MeshGo("Bulb", sphere, bulb, root, a + side * 0.7f + Vector3.up * 0.05f, Vector3.zero, Vector3.one * 0.14f));
                    WorldAssets.UseProbes(WorldAssets.MeshGo("Bulb", sphere, bulb, root, a - side * 0.7f + Vector3.up * 0.05f, Vector3.zero, Vector3.one * 0.14f));
                }
                if (i % 3 == 0)
                {
                    float h = a.y - 0.4f;
                    k.Box("Support", new Vector3(a.x, h / 2, a.z), new Vector3(0.3f, h, 0.3f), support, root, collider: true);
                    k.Box("Foot", new Vector3(a.x, 0.1f, a.z), new Vector3(0.7f, 0.2f, 0.7f), support, root);
                    if (h > 6f) k.Box("Brace", new Vector3(a.x, h * 0.55f, a.z), new Vector3(1.4f, 0.12f, 0.12f), support, root).transform.localRotation = Quaternion.LookRotation(side);
                }
            }
            // 북쪽 끝에 멈춘 빈 열차 3칸
            for (int j = 0; j < 3; j++)
            {
                int idx = pts.Count - 4 - j * 2;
                var a = pts[idx];
                var b = pts[idx + 1];
                var trainCar = k.Child($"CoasterCar{j + 1}", root);
                trainCar.localPosition = (a + b) / 2 + Vector3.up * 0.5f;
                trainCar.localRotation = Quaternion.LookRotation(b - a);
                k.Box("Body", Vector3.zero, new Vector3(1.4f, 0.7f, 1.8f), car, trainCar);
                k.Box("Seat", new Vector3(0, 0.25f, -0.2f), new Vector3(1.2f, 0.5f, 0.25f), tie, trainCar);
                k.Box("Bar", new Vector3(0, 0.55f, 0.35f), new Vector3(1.2f, 0.06f, 0.06f), support, trainCar);
            }
            foreach (var i in new[] { 10, 30, 50 })
                if (i < pts.Count) k.PointLight(pts[i].x - 1.5f, pts[i].y - 1.5f, pts[i].z, new Color(0.8f, 0.9f, 1f), 2.4f, 9f).shadows = LightShadows.None;
        }

        // 입구 아치: 줄무늬 탑 두 개 사이에 전구가 박힌 간판. "어서 오세요"
        static void BuildEntranceGate(ZoneKit k, string zone)
        {
            var root = k.Child("EntranceGate", k.Props);
            root.localPosition = new Vector3(W / 2, 0f, 7.6f);
            var stripeTex = ProceduralTextures.Stripes($"{S}/Textures/Generated/GateStripesBaseColor.png", new Color(0.95f, 0.5f, 0.62f), new Color(0.98f, 0.95f, 0.9f), 6);
            var striped = WorldAssets.Lit(S, "GateStripedMaterial", Color.white, stripeTex, metersPerTile: 1.2f, smoothness: 0.35f);
            var roof = Paint("GateRoofMaterial", new Color(0.62f, 0.55f, 0.9f), 0.4f);
            var gold = Paint("CarouselGoldMaterial", new Color(1f, 0.84f, 0.45f), 0.55f, 0.3f);
            var bulb = WorldAssets.Unlit(S, "WarmBulbMaterial", new Color(1f, 0.9f, 0.65f));
            var sphere = SphereMesh();
            foreach (var sx in new[] { -4.6f, 4.6f })
            {
                k.Box("Tower", new Vector3(sx, 2.9f, 0), new Vector3(1.3f, 5.8f, 1.3f), striped, root, collider: true);
                WorldAssets.MeshGo("TowerRoof", WorldAssets.SaveMesh(WorldAssets.Cone(1.1f, 1.9f, 4), S, $"{zone}GateRoofMesh"), roof, root, new Vector3(sx, 5.8f, 0), new Vector3(0, 45, 0), Vector3.one);
                WorldAssets.MeshGo("TowerBall", sphere, gold, root, new Vector3(sx, 7.85f, 0), Vector3.zero, Vector3.one * 0.35f);
            }
            k.Box("Beam", new Vector3(0, 5.0f, 0), new Vector3(8f, 1.1f, 0.4f), roof, root);
            LitSign(WorldAssets.Sign(root, S, "GateSign", new Vector3(0, 5.0f, -0.22f), 0f, new Vector2(6.4f, 0.85f), Paint("GateSignBoardMaterial", new Color(0.98f, 0.94f, 0.86f), 0.4f), "어서 오세요 · 즐거운 하루 되세요", new Color(0.55f, 0.15f, 0.3f), 0.06f));
            for (int i = 0; i <= 20; i++)
                WorldAssets.UseProbes(WorldAssets.MeshGo("Bulb", sphere, bulb, root, new Vector3(-3.9f + i * 0.39f, 5.62f, -0.22f), Vector3.zero, Vector3.one * 0.14f));
            k.PointLight(W / 2, 4.2f, 6.2f, Warm, 3.2f, 10f).shadows = LightShadows.None;
            k.Reserve(W / 2 - 5.4f, 6.8f, 1.6f, 1.6f);
            k.Reserve(W / 2 + 3.8f, 6.8f, 1.6f, 1.6f);
        }

        // ---------------- 서커스 천막 ----------------

        // 북서쪽 마당의 커다란 줄무늬 서커스 천막. 미로 벽 위로 고깔 지붕이 솟아 길잡이가 된다.
        // 안은 텅 빈 관람석이 원형 무대를 둘러싸고, 무대 가운데 의자 하나에만 조명이 떨어진다.
        static void BuildBigTop(ZoneKit k, string zone, Vector3 c)
        {
            var root = k.Child("BigTop", k.Props);
            root.localPosition = c;
            const float R = 8.2f, WallH = 3.4f, RoofH = 6.2f;
            int seg = 28;
            var wallTex = ProceduralTextures.Stripes($"{S}/Textures/Generated/BigTopWallStripesBaseColor.png", new Color(0.86f, 0.5f, 0.62f), new Color(0.97f, 0.94f, 0.88f), 14);
            var roofTex = ProceduralTextures.Stripes($"{S}/Textures/Generated/BigTopRoofStripesBaseColor.png", new Color(0.62f, 0.55f, 0.88f), new Color(0.97f, 0.94f, 0.88f), 16);
            var wallMat = WorldAssets.Lit(S, "BigTopWallMaterial", Color.white, wallTex, smoothness: 0.25f);
            var roofMat = WorldAssets.Lit(S, "BigTopRoofMaterial", Color.white, roofTex, smoothness: 0.25f);
            foreach (var m in new[] { wallMat, roofMat }) { m.SetFloat("_Cull", 0f); m.doubleSidedGI = true; }
            var gold = Paint("CarouselGoldMaterial", new Color(1f, 0.84f, 0.45f), 0.55f, 0.3f);
            var ringMat = Paint("BigTopRingMaterial", new Color(0.62f, 0.12f, 0.16f), 0.4f);
            var sand = Paint("BigTopSandMaterial", new Color(0.55f, 0.47f, 0.4f), 0.1f);

            // 벽: 둥글게 둘러선 천 패널 (동쪽 세 칸은 비워 입구)
            float panelW = 2f * R * Mathf.Sin(Mathf.PI / seg) + 0.05f;
            for (int i = 0; i < seg; i++)
            {
                float a = (i + 0.5f) / seg * Mathf.PI * 2f;
                if (i < 2 || i == seg - 1) continue; // 입구 (+X 쪽)
                var p = new Vector3(Mathf.Cos(a) * R, WallH / 2f, Mathf.Sin(a) * R);
                var panel = k.Box("Canvas", p, new Vector3(panelW, WallH, 0.06f), wallMat, root, collider: true);
                panel.transform.localRotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a))) ;
            }
            // 입구 양옆 기둥과 처진 휘장
            foreach (var a in new[] { -Mathf.PI * 2f / seg, Mathf.PI * 2f / seg * 2f })                WorldAssets.MeshGo("GatePost", WorldAssets.SaveMesh(WorldAssets.Cylinder(0.09f, WallH + 0.6f, 12), S, $"{zone}BigTopPostMesh"), gold, root,                    new Vector3(Mathf.Cos(a) * R, 0f, Mathf.Sin(a) * R), Vector3.zero, Vector3.one);
            // 지붕: 큰 고깔 + 꼭대기 깃대 · 깃발
            WorldAssets.MeshGo("Roof", WorldAssets.SaveMesh(WorldAssets.Cone(R + 0.6f, RoofH, seg * 2, true), S, $"{zone}BigTopRoofMesh"), roofMat, root, new Vector3(0, WallH - 0.15f, 0), Vector3.zero, Vector3.one);
            WorldAssets.MeshGo("Rim", WorldAssets.SaveMesh(WorldAssets.Torus(R + 0.55f, 0.07f, 64, 6), S, $"{zone}BigTopRimMesh"), gold, root, new Vector3(0, WallH - 0.12f, 0), Vector3.zero, Vector3.one);
            WorldAssets.MeshGo("KingPole", WorldAssets.SaveMesh(WorldAssets.Cylinder(0.14f, WallH + RoofH + 1.6f, 14), S, $"{zone}BigTopKingPoleMesh"), gold, root, Vector3.zero, Vector3.zero, Vector3.one);
            var flag = k.Box("Flag", new Vector3(0.45f, WallH + RoofH + 1.2f, 0f), new Vector3(0.8f, 0.45f, 0.02f), ringMat, root);
            flag.transform.localRotation = Quaternion.Euler(0f, 0f, -6f);
            // 처진 등 줄: 꼭대기에서 처마로 내려오는 전구 줄 8가닥
            var bulb = WorldAssets.Unlit(S, "WarmBulbMaterial", new Color(1f, 0.9f, 0.65f));
            var sphere = SphereMesh();
            for (int s = 0; s < 8; s++)
            {
                float a = s / 8f * Mathf.PI * 2f + 0.2f;
                var from = new Vector3(0f, WallH + RoofH - 0.3f, 0f);
                var to = new Vector3(Mathf.Cos(a) * (R + 0.5f), WallH + 0.05f, Mathf.Sin(a) * (R + 0.5f));
                for (int j = 1; j <= 10; j++)
                {
                    var p = Vector3.Lerp(from, to, j / 10f) + Vector3.up * 0.06f;
                    WorldAssets.UseProbes(WorldAssets.MeshGo("Bulb", sphere, bulb, root, p, Vector3.zero, Vector3.one * 0.13f));
                }
            }

            // 안: 모래 바닥 원형 무대 + 붉은 테두리 + 빈 관람석 + 무대 가운데 의자 하나
            WorldAssets.MeshGo("Ring", WorldAssets.SaveMesh(WorldAssets.Cylinder(3.6f, 0.06f, 48), S, $"{zone}BigTopRingMesh"), sand, root, Vector3.zero, Vector3.zero, Vector3.one);
            WorldAssets.MeshGo("RingCurb", WorldAssets.SaveMesh(WorldAssets.Torus(3.7f, 0.18f, 64, 8), S, $"{zone}BigTopCurbMesh"), ringMat, root, new Vector3(0, 0.16f, 0), Vector3.zero, new Vector3(1f, 0.9f, 1f));
            for (int i = 0; i < 9; i++)
            {
                float a = (i + 0.5f) / 9f * Mathf.PI * 1.6f + Mathf.PI * 0.2f; // 입구 쪽은 비움
                var p = new Vector3(Mathf.Cos(a) * 6.1f, 0f, Mathf.Sin(a) * 6.1f);
                k.Place("PaintedWoodenBench", c.x + p.x, c.z + p.z, -a * Mathf.Rad2Deg - 90f, isStatic: true);
                k.Reserve(c.x + p.x - 1f, c.z + p.z - 1f, 2f, 2f);
            }
            k.Place("PaintedWoodenChair01", c.x + 0.3f, c.z, 90f, isStatic: true);
            // 조명 (구역 좌표). 가운데 기둥 속에 묻히지 않게 비켜 단다.
            k.PointLight(c.x + 1.2f, WallH + 1.2f, c.z, new Color(1f, 0.86f, 0.7f), 6f, 12f).shadows = LightShadows.None;
            for (int i = 0; i < 4; i++)
            {
                float a = i / 4f * Mathf.PI * 2f + 0.4f;
                k.PointLight(c.x + Mathf.Cos(a) * 5.5f, 2.8f, c.z + Mathf.Sin(a) * 5.5f, new Color(1f, 0.75f, 0.8f), 1.8f, 6.5f).shadows = LightShadows.None;
            }
            // 바깥: 천막을 아래에서 비추는 투광등과 입구 등
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f + 0.25f;
                k.PointLight(c.x + Mathf.Cos(a) * (R + 2.2f), 1.2f, c.z + Mathf.Sin(a) * (R + 2.2f), new Color(1f, 0.82f, 0.86f), 2.6f, 7.5f).shadows = LightShadows.None;
            }
            k.PointLight(c.x + R + 1.2f, 3.2f, c.z + 0.6f, Warm, 3f, 9f).shadows = LightShadows.None;
            LitSign(WorldAssets.Sign(root, S, "BigTopSign", new Vector3(R + 0.05f, WallH + 0.55f, 0.6f), 270f, new Vector2(2.6f, 0.6f), Paint("BigTopSignBoardMaterial", new Color(0.62f, 0.12f, 0.16f), 0.4f), "서커스 · 오늘 공연 없음", new Color(1f, 0.92f, 0.75f), 0.05f));
            k.Reserve(c.x - R - 0.6f, c.z - R - 0.6f, (R + 0.6f) * 2f, (R + 0.6f) * 2f);
        }


        static int WallCount(MazeLayout m, int x, int z)
        {
            int n = 0;
            if (x == 0 || m.WallZ[x, z]) n++;
            if (x == N - 1 || m.WallZ[x + 1, z]) n++;
            if (z == 0 || m.WallX[x, z]) n++;
            if (z == N - 1 || m.WallX[x, z + 1]) n++;
            return n;
        }

        static void BuildMazeDetails(ZoneKit k, string zone, MazeLayout maze, bool[,] court)
        {
            var bulbMats = new Material[Pastels.Length];
            for (int i = 0; i < Pastels.Length; i++) bulbMats[i] = WorldAssets.Unlit(S, $"StringBulb{i}Material", Color.Lerp(Pastels[i], Color.white, 0.35f));
            var wire = Paint("StringWireMaterial", new Color(0.15f, 0.15f, 0.17f), 0.3f);
            var lights = k.Child("MazeLights", k.Props);
            var balloonMats = new Material[Pastels.Length];
            for (int i = 0; i < Pastels.Length; i++) balloonMats[i] = WorldAssets.Lit(S, $"Balloon{i}Material", Pastels[i], smoothness: 0.85f);
            var pedestal = Paint("PedestalMaterial", new Color(0.97f, 0.96f, 0.99f), 0.5f);

            // 1) 조명: 길가 가로등. 칸마다 있는 건 아니라 불 꺼진 구간이 군데군데 어둡게 남는다.
            int lit = 0;
            for (int x = 0; x < N; x++)
                for (int z = 0; z < N; z++)
                {
                    if (court[x, z] || k.Rng.NextDouble() > 0.24) continue;
                    var c = new Vector3(x * Cell + Cell / 2, 0f, z * Cell + Cell / 2);
                    // 막힌 쪽 벽(울타리 · 노점) 바로 앞에 세운다
                    var sides = new List<(Vector3 n, float th)>();
                    void Side(bool v, int line, int cell, Vector3 n)
                    {
                        if (Segs.TryGetValue((v, line, cell), out var sg) && sg != Seg.Open) sides.Add((n, SegThickness(sg)));
                    }
                    Side(true, x, z, Vector3.left); Side(true, x + 1, z, Vector3.right);
                    Side(false, z, x, Vector3.back); Side(false, z + 1, x, Vector3.forward);
                    if (sides.Count == 0) continue;
                    var sd = sides[k.Rng.Next(sides.Count)];
                    var p = c + sd.n * (Cell / 2 - sd.th / 2 - 0.35f) + Vector3.Cross(Vector3.up, sd.n) * ((float)k.Rng.NextDouble() - 0.5f) * 1.5f;
                    var lamp = k.Place((x + z) % 2 == 0 ? "StreetLamp01" : "StreetLamp02", p.x, p.z, Mathf.Atan2(-sd.n.x, -sd.n.z) * Mathf.Rad2Deg, parent: lights, isStatic: true);
                    float headY = lamp != null ? ZoneKit.Bounds(lamp).max.y - k.Root.position.y : 3.6f;
                    var col = Color.Lerp(new Color(1f, 0.84f, 0.62f), Pastels[k.Rng.Next(Pastels.Length)], 0.2f);
                    k.PointLight(p.x - sd.n.x * 0.3f, headY - 0.45f, p.z - sd.n.z * 0.3f, col, 4.2f + (float)k.Rng.NextDouble() * 1.2f, 10.5f, lights).shadows = LightShadows.None;
                    k.Reserve(p.x - 0.5f, p.z - 0.5f, 1f, 1f);
                    lit++;
                }

            // 2) 막다른 칸: 풍선 · 목마 · 정원 요정 · 의자 같은 놀이공원 잔해가 하나씩 놓여 있다.
            var deadEnds = new List<Vector2Int>();
            for (int x = 0; x < N; x++)
                for (int z = 0; z < N; z++)
                    if (!court[x, z] && WallCount(maze, x, z) >= 3 && !(z < 3 && Mathf.Abs(x - N / 2) < 3) && !(z > N - 4 && Mathf.Abs(x - N / 2) < 3)) deadEnds.Add(new Vector2Int(x, z));
            var statues = new[] { "GothicStatue", "MarbleBust01", "LionHead", "HorseHead", "BullHead", "GardenGnome" };
            var props = new[] { "PaintedWoodenChair01", "PaintedWoodenChair02", "PaintedWoodenStool", "Television01", "SpinningWheel01", "PaintedWoodenSofa", "Football", "BarChairRound01" };
            int si = 0, pi = 0, bi = 0, hi = 0;
            foreach (var d in deadEnds)
            {
                var c = new Vector3(d.x * Cell + Cell / 2, 0f, d.y * Cell + Cell / 2);
                double roll = k.Rng.NextDouble();
                if (roll < 0.25) Balloons(k, c, balloonMats, bi++);
                else if (roll < 0.45 && si < statues.Length * 2)
                {
                    k.Box("Pedestal", c + Vector3.up * 0.55f, new Vector3(0.9f, 1.1f, 0.9f), pedestal, k.Props, collider: true);
                    var s = k.Place(statues[si++ % statues.Length], c.x, c.z, (float)(k.Rng.NextDouble() * 360), y: 1.1f);
                    if (s != null)
                    {
                        var b = ZoneKit.Bounds(s);
                        if (b.size.y < 0.5f) { s.transform.localScale *= 0.8f / Mathf.Max(0.05f, b.size.y); var b2 = ZoneKit.Bounds(s); s.transform.position += Vector3.up * (k.Root.position.y + 1.1f - b2.min.y); }
                    }
                }
                else if (roll < 0.6 && hi < 4)
                {
                    // 회전목마에서 떨어져 나온 목마가 홀로 서 있다
                    var horse = k.Place("HorseStatue01", c.x, c.z, (float)(k.Rng.NextDouble() * 360), isStatic: true);
                    if (horse != null)
                    {
                        var b = ZoneKit.Bounds(horse);
                        if (b.size.y > 0.01f) horse.transform.localScale *= 1.3f / b.size.y;
                        var b2 = ZoneKit.Bounds(horse);
                        horse.transform.position += Vector3.up * (k.Root.position.y - b2.min.y);
                    }
                    hi++;
                }
                else if (roll < 0.85) k.Place(props[pi++ % props.Length], c.x + (float)(k.Rng.NextDouble() - 0.5), c.z + (float)(k.Rng.NextDouble() - 0.5), (float)(k.Rng.NextDouble() * 360));
                k.Reserve(c.x - 1f, c.z - 1f, 2f, 2f);
            }

            // 3) 벽 안내판: 놀이공원 안내문인데 어딘가 어긋나 있다 (가리키는 방향이 맞지 않거나, 말투가 이상하다)
            var texts = new[]
            {
                "← 회전목마", "관람차 →", "출구 →", "← 출구", "미아 보호소 →", "즐거운 하루 되세요!", "웃으세요 :)",
                "길을 잃으셨나요?\n제자리에서 기다리세요", "폐장 시간이\n지났습니다", "뛰지 마세요", "다시 오신 것을\n환영합니다",
                "이 길이 맞습니다", "← 서커스", "솜사탕 →", "보호자와 함께\n다니세요", "← 출구 (임시)", "여기서 기다리면\n데리러 옵니다",
            };
            var boards = new[]
            {
                Paint("ParkSignBoardPink", new Color(0.95f, 0.72f, 0.8f), 0.4f), Paint("ParkSignBoardMint", new Color(0.66f, 0.9f, 0.8f), 0.4f),
                Paint("ParkSignBoardButter", new Color(0.98f, 0.9f, 0.6f), 0.4f), Paint("ParkSignBoardCream", new Color(0.96f, 0.93f, 0.86f), 0.4f),
            };
            var signs = k.Child("WallSigns", k.Props);
            var slots = new List<(Vector3 pos, Vector3 n, float th, float y)>();
            foreach (var kv in Segs)
            {
                if (kv.Value != Seg.Hedge && kv.Value != Seg.Booth) continue;
                var (v, line, cell) = kv.Key;
                var pos = v ? new Vector3(line * Cell, 0f, cell * Cell + Cell / 2) : new Vector3(cell * Cell + Cell / 2, 0f, line * Cell);
                float th = SegThickness(kv.Value), y = kv.Value == Seg.Hedge ? 1.3f : 1.7f;
                int ax = v ? line : cell, az = v ? cell : line;
                if (v ? !court[Mathf.Min(line, N - 1), cell] : !court[cell, Mathf.Min(line, N - 1)]) slots.Add((pos, v ? Vector3.right : Vector3.forward, th, y));
                if (v ? !court[line - 1, cell] : !court[cell, line - 1]) slots.Add((pos, v ? Vector3.left : Vector3.back, th, y));
            }
            int signCount = 0;
            var used = new List<Vector3>();
            foreach (var s in slots.OrderBy(_ => k.Rng.Next()))
            {
                if (signCount >= 34) break;
                if (used.Any(u => Vector3.Distance(u, s.pos) < 9f)) continue;
                used.Add(s.pos);
                var along = Vector3.Cross(Vector3.up, s.n) * (float)((k.Rng.NextDouble() - 0.5) * 1.6);
                var p = s.pos + s.n * (s.th / 2 + 0.02f) + along + Vector3.up * (s.y + (float)k.Rng.NextDouble() * 0.2f);
                float rot = Mathf.Atan2(-s.n.x, -s.n.z) * Mathf.Rad2Deg;
                var text = texts[signCount % texts.Length];
                var sign = WorldAssets.Sign(signs, S, $"ParkWallSign{signCount}", p, rot, new Vector2(0.95f, 0.5f), boards[signCount % boards.Length], text, new Color(0.25f, 0.12f, 0.2f), 0.035f);
                sign.transform.localRotation *= Quaternion.Euler(0f, 0f, (float)(k.Rng.NextDouble() - 0.5) * 7f); // 살짝 삐뚤게
                signCount++;
            }
            Debug.Log($"[Backrooms] {zone}: 미로 조명 {lit}칸, 막다른 칸 {deadEnds.Count}개");
        }

        static void Balloons(ZoneKit k, Vector3 at, Material[] mats, int seed)
        {
            var stringMat = Paint("BalloonStringMaterial", new Color(0.95f, 0.95f, 0.95f), 0.2f);
            var cluster = k.Child("Balloons", k.Props);
            cluster.localPosition = at;
            k.Box("Weight", new Vector3(0, 0.08f, 0), new Vector3(0.18f, 0.16f, 0.18f), Paint("BalloonWeightMaterial", new Color(0.9f, 0.88f, 0.95f), 0.5f), cluster);
            for (int i = 0; i < 6; i++)
            {
                var top = new Vector3((float)(k.Rng.NextDouble() - 0.5) * 0.9f, 2.2f + (float)k.Rng.NextDouble() * 0.9f, (float)(k.Rng.NextDouble() - 0.5) * 0.9f);
                var ball = Ball("Balloon", top, new Vector3(0.36f, 0.44f, 0.36f), mats[(i + seed) % mats.Length], cluster, isStatic: false);
                WorldAssets.UseProbes(ball);
                var from = new Vector3(0, 0.16f, 0);
                var line = k.Box("String", (from + top) / 2, new Vector3(0.008f, 0.008f, Vector3.Distance(from, top)), stringMat, cluster, isStatic: false);
                line.transform.localRotation = Quaternion.LookRotation(top - from);
            }
        }

        static Material Paint(string name, Color c, float smooth = 0.45f, float metal = 0f) => WorldAssets.Lit(S, name, c, smoothness: smooth, metallic: metal);

        // ---------------- 광장 ----------------

        // 외부 놀이기구 모델 프리팹(RideModels)을 놓는다. 없으면 false → 도형으로 만든 예전 놀이기구를 쓴다.
        static bool RideModel(ZoneKit k, string prefab, Vector3 c, float rotY)
        {
            if (ZoneKit.FindPrefab(prefab) == null) return false;
            var go = k.Place(prefab, c.x, c.z, rotY, snap: false, isStatic: true);
            if (go == null) return false;
            // 라이트맵 UV가 없는 모델이라 라이트맵 굽기에서 빼고 프로브로 조명을 받는다.
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var flags = UnityEditor.GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                UnityEditor.GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags & ~UnityEditor.StaticEditorFlags.ContributeGI);
                r.receiveGI = ReceiveGI.LightProbes;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
            }
            // 천천히 도는 관람차: 바퀴 · 탑승칸은 정적(배칭)이면 움직이지 않는다.
            // Place()는 납작하고 넓은 상자 충돌체를 "바닥 깔개"로 보고 끌 수 있어, 놀이기구 Blocker는 다시 켠다.
            foreach (var col in go.GetComponentsInChildren<Collider>(true)) if (col.name == "Blocker") col.enabled = true;
            var spin = go.GetComponent<Backrooms.FerrisWheelSpin>();
            if (spin != null) RideModels.KeepMovable(spin);
            return true;
        }

        // 놀이기구 둘레에 그림자 없는 굽기 조명 6개 (프로브 높이 2m 근처를 밝힘)
        static void RideGlow(ZoneKit k, Vector3 c, float radius, Color color, float intensity, float range)
        {
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f + 0.3f;
                k.PointLight(c.x + Mathf.Cos(a) * radius, 3f, c.z + Mathf.Sin(a) * radius, color, intensity, range).shadows = LightShadows.None;
            }
        }

        static void BuildCarousel(ZoneKit k, string zone, Vector3 c)
        {
            if (RideModel(k, RideModels.Carousel, c, 0f))
            {
                k.Collider(c + new Vector3(0, 1.5f, 0), new Vector3(10f, 3f, 10f));
                for (int i = 0; i < 4; i++) { float a = i / 4f * Mathf.PI * 2f; k.PointLight(c.x + Mathf.Cos(a) * 3.2f, 4.3f, c.z + Mathf.Sin(a) * 3.2f, Warm, 2.4f, 11f); }
                for (int i = 0; i < 4; i++)
                {
                    float a = i / 4f * Mathf.PI * 2f + 0.4f;
                    k.PointLight(c.x + Mathf.Cos(a) * 7.6f, 4.9f, c.z + Mathf.Sin(a) * 7.6f, new Color(1f, 0.88f, 0.7f), 2.2f, 9f);
                }
                k.Reserve(c.x - 7.5f, c.z - 7.5f, 15f, 15f);
                return;
            }
            var root = k.Child("Carousel", k.Props);
            root.localPosition = c;
            var deck = Paint("CarouselDeckMaterial", Lavender, 0.5f);
            var gold = Paint("CarouselGoldMaterial", new Color(1f, 0.84f, 0.45f), 0.55f, 0.3f);
            var canopyTex = ProceduralTextures.Stripes($"{S}/Textures/Generated/CarouselStripesBaseColor.png", Pink, new Color(1f, 0.97f, 0.97f), 24);
            var canopy = WorldAssets.Lit(S, "CarouselCanopyMaterial", Color.white, canopyTex, smoothness: 0.3f);
            var under = Paint("CarouselUnderMaterial", new Color(1f, 0.92f, 0.95f), 0.3f);
            var bulb = WorldAssets.Unlit(S, "WarmBulbMaterial", new Color(1f, 0.9f, 0.65f));

            WorldAssets.MeshGo("Deck", WorldAssets.SaveMesh(WorldAssets.Cylinder(6f, 0.35f, 48), S, $"{zone}CarouselDeckMesh"), deck, root, Vector3.zero, Vector3.zero, Vector3.one);
            WorldAssets.MeshGo("Column", WorldAssets.SaveMesh(WorldAssets.Cylinder(0.7f, 4.8f, 24), S, $"{zone}CarouselColumnMesh"), gold, root, new Vector3(0, 0.35f, 0), Vector3.zero, Vector3.one);
            WorldAssets.MeshGo("Under", WorldAssets.SaveMesh(WorldAssets.Cylinder(7f, 0.12f, 48), S, $"{zone}CarouselUnderMesh"), under, root, new Vector3(0, 5.1f, 0), Vector3.zero, Vector3.one);
            WorldAssets.MeshGo("Canopy", WorldAssets.SaveMesh(WorldAssets.Cone(7.2f, 2.6f, 48), S, $"{zone}CarouselCanopyMesh"), canopy, root, new Vector3(0, 5.22f, 0), Vector3.zero, Vector3.one);
            WorldAssets.MeshGo("Rim", WorldAssets.SaveMesh(WorldAssets.Torus(7.1f, 0.09f, 64, 8), S, $"{zone}CarouselRimMesh"), gold, root, new Vector3(0, 5.12f, 0), Vector3.zero, Vector3.one);
            WorldAssets.MeshGo("Finial", WorldAssets.SaveMesh(WorldAssets.Cone(0.35f, 1.1f, 16), S, $"{zone}CarouselFinialMesh"), gold, root, new Vector3(0, 7.8f, 0), Vector3.zero, Vector3.one);
            k.Collider(c + new Vector3(0, 0.175f, 0), new Vector3(10f, 0.35f, 10f));

            for (int i = 0; i < 40; i++)
            {
                float a = i / 40f * Mathf.PI * 2f;
                Ball("Bulb", new Vector3(Mathf.Cos(a) * 7.1f, 4.98f, Mathf.Sin(a) * 7.1f), Vector3.one * 0.16f, bulb, root);
            }

            var pole = WorldAssets.SaveMesh(WorldAssets.Cylinder(0.035f, 4.75f, 10), S, $"{zone}CarouselPoleMesh");
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2f, r = i % 2 == 0 ? 4.6f : 3.2f;
                var p = new Vector3(Mathf.Cos(a) * r, 0.35f, Mathf.Sin(a) * r);
                WorldAssets.MeshGo("Pole", pole, gold, root, p, Vector3.zero, Vector3.one);
                // 두 자리는 목마가 빠져 있다 (미로 어딘가에 홀로 서 있다)
                if (i == 3 || i == 8) continue;
                var horse = k.Place("HorseStatue01", 0f, 0f, -a * Mathf.Rad2Deg, parent: root, snap: false, isStatic: true);
                if (horse == null) continue;
                var b = ZoneKit.Bounds(horse);
                float scale = b.size.y > 0.01f ? 1.3f / b.size.y : 1f;
                horse.transform.localScale = Vector3.one * scale;
                horse.transform.localPosition = p + Vector3.up * (0.65f + (i % 3) * 0.25f);
                var b2 = ZoneKit.Bounds(horse);
                horse.transform.position += new Vector3(root.position.x + p.x - b2.center.x, 0, root.position.z + p.z - b2.center.z);
            }

            for (int i = 0; i < 4; i++) { float a = i / 4f * Mathf.PI * 2f; k.PointLight(c.x + Mathf.Cos(a) * 3.2f, 4.3f, c.z + Mathf.Sin(a) * 3.2f, Warm, 2.4f, 11f); }
            for (int i = 0; i < 4; i++)
            {
                float a = i / 4f * Mathf.PI * 2f + 0.4f;
                k.PointLight(c.x + Mathf.Cos(a) * 7.1f, 4.9f, c.z + Mathf.Sin(a) * 7.1f, new Color(1f, 0.88f, 0.7f), 2.2f, 9f);
            }
            k.Reserve(c.x - 7.5f, c.z - 7.5f, 15f, 15f);
        }

        static void BuildFerrisWheel(ZoneKit k, string zone, Vector3 c)
        {
            if (RideModel(k, RideModels.Ferris, c, 90f))
            {
                k.Collider(c + new Vector3(0, 1.5f, 0), new Vector3(12f, 3f, 5f));
                RideGlow(k, c, 8f, new Color(1f, 0.85f, 0.95f), 3.6f, 15f);
                FerrisQueue(k, c);
                return;
            }
            var root = k.Child("FerrisWheel", k.Props);
            root.localPosition = c;
            root.localRotation = Quaternion.Euler(0, 90, 0);
            float hub = 10.5f, r = 8.5f;
            var frame = Paint("FerrisFrameMaterial", new Color(0.97f, 0.95f, 1f), 0.5f, 0.2f);
            var ring = WorldAssets.SaveMesh(WorldAssets.Torus(r, 0.14f, 72, 8), S, $"{zone}FerrisRingMesh");
            foreach (var x in new[] { -0.7f, 0.7f })
                WorldAssets.MeshGo("Ring", ring, frame, root, new Vector3(x, hub, 0), new Vector3(0, 0, 90), Vector3.one);
            WorldAssets.MeshGo("Hub", WorldAssets.SaveMesh(WorldAssets.Cylinder(0.5f, 1.8f, 20), S, $"{zone}FerrisHubMesh"), frame, root, new Vector3(-0.9f, hub, 0), new Vector3(0, 0, -90), Vector3.one);
            for (int i = 0; i < 12; i++)
            {
                float a = i * 30f;
                foreach (var x in new[] { -0.7f, 0.7f })
                {
                    var spoke = k.Box("Spoke", Vector3.zero, new Vector3(0.08f, r, 0.08f), frame, root);
                    spoke.transform.localPosition = new Vector3(x, hub, 0) + Quaternion.Euler(a, 0, 0) * (Vector3.up * r / 2);
                    spoke.transform.localRotation = Quaternion.Euler(a, 0, 0);
                }
            }
            foreach (var s in new[] { -1f, 1f })
            foreach (var x in new[] { -1.4f, 1.4f })
            {
                var leg = k.Box("Leg", Vector3.zero, new Vector3(0.25f, 11.55f, 0.25f), frame, root, collider: true);
                leg.transform.localPosition = new Vector3(x, hub / 2, s * 2.4f);
                leg.transform.localRotation = Quaternion.Euler(-s * 24.6f, 0, 0);
            }
            var bulb = WorldAssets.Unlit(S, "PastelBulbMaterial", new Color(1f, 0.85f, 0.95f));
            for (int i = 0; i < 48; i++)
            {
                float a = i / 48f * 360f;
                var p = new Vector3(0.8f, hub, 0) + Quaternion.Euler(a, 0, 0) * (Vector3.up * r);
                Ball("Bulb", p, Vector3.one * 0.2f, bulb, root);
            }
            for (int i = 0; i < 12; i++)
            {
                float a = i * 30f + 15f;
                var p = new Vector3(0, hub, 0) + Quaternion.Euler(a, 0, 0) * (Vector3.up * r);
                var col = Pastels[i % Pastels.Length];
                var cabin = Paint($"FerrisCabin{i % Pastels.Length}Material", col, 0.5f);
                k.Box("Cabin", p + Vector3.down * 1.05f, new Vector3(1.1f, 1.0f, 1.0f), cabin, root);
                k.Box("CabinRoof", p + Vector3.down * 0.45f, new Vector3(1.3f, 0.12f, 1.2f), frame, root);
                k.Box("Hanger", p + Vector3.down * 0.2f, new Vector3(0.05f, 0.45f, 0.05f), frame, root);
            }
            FerrisQueue(k, c);
        }

        static void FerrisQueue(ZoneKit k, Vector3 c)
        {
            // 관람차 아래 빈 매표 울타리
            var rail = Paint("FerrisRailMaterial", new Color(0.92f, 0.9f, 0.96f), 0.45f, 0.2f);
            for (int i = 0; i < 6; i++)
                k.Box("QueueRail", c + new Vector3(-6f + i * 1.6f, 0.9f, -5.5f), new Vector3(1.4f, 0.05f, 0.05f), rail, k.Props);
            for (int i = 0; i <= 6; i++)
                k.Box("QueuePost", c + new Vector3(-6.8f + i * 1.6f, 0.47f, -5.5f), new Vector3(0.06f, 0.94f, 0.06f), rail, k.Props, collider: true);
            k.PointLight(c.x + 2f, 6f, c.z - 3f, new Color(1f, 0.8f, 0.95f), 3.5f, 16f);
            k.PointLight(c.x + 2f, 15f, c.z, new Color(0.85f, 0.85f, 1f), 3f, 14f);
            k.Reserve(c.x - 5f, c.z - 5f, 10f, 10f);
        }

        static void BuildStalls(ZoneKit k, string zone)
        {
            var o = new Vector2(StallCourt.x * Cell, StallCourt.y * Cell);
            var stalls = new (string title, float x, float z, float rot, Color a, string[] goods)[]
            {
                ("FoodStall", o.x + 4f, o.y + 5f, 90f, Pink, new[] { "StrawberryChocolateCake", "CarrotCake", "Croissant", "HamburgerBuns", "Bananas", "FoodApple01", "FoodKiwi01", "FoodPomegranate01", "Lemon", "FoodLychee01" }),
                ("SweetsStall", o.x + 4f, o.y + 15f, 90f, Mint, new[] { "FoodPearsAsian01", "FoodAvocado01", "FoodLime01", "WineBottles01", "TeaSet01", "BrassGoblets", "CarrotCake", "Croissant" }),
                ("GameStall", o.x + 20f, o.y + 5f, 270f, Blue, new[] { "Football", "AmericanFootball", "Baseball01", "BaseballBat", "ChessSet", "SungkaBoard", "DirtyFootball", "SungkaBoard02" }),
                ("GiftStall", o.x + 20f, o.y + 15f, 270f, Lavender, new[] { "CeramicVase01", "CeramicVase02", "CeramicVase03", "CeramicVase04", "AntiqueCeramicVase01", "BrassCandleholders", "Lantern01", "CarvedWoodenElephant" }),
            };
            var wood = WorldAssets.SetMaterial(S, "StallWoodMaterial", $"{S}/Textures", "Planks010", 2f, new Color(1f, 0.95f, 0.9f));
            var white = Paint("StallWhiteMaterial", new Color(0.98f, 0.97f, 0.95f), 0.4f);
            for (int s = 0; s < stalls.Length; s++)
            {
                var st = stalls[s];
                var root = k.Child(st.title, k.Props);
                root.localPosition = new Vector3(st.x, 0, st.z);
                root.localRotation = Quaternion.Euler(0, st.rot, 0);
                var stripes = WorldAssets.Lit(S, $"{st.title}RoofMaterial", Color.white, ProceduralTextures.Stripes($"{S}/Textures/Generated/{st.title}StripesBaseColor.png", st.a, Color.white, 12), smoothness: 0.3f);
                var accent = Paint($"{st.title}AccentMaterial", st.a, 0.45f);

                k.Box("Counter", new Vector3(0, 0.5f, 0.6f), new Vector3(3.6f, 1.0f, 0.6f), wood, root, collider: true);
                k.Box("CounterTop", new Vector3(0, 1.03f, 0.6f), new Vector3(3.8f, 0.06f, 0.75f), accent, root);
                k.Box("Back", new Vector3(0, 1.4f, -1.2f), new Vector3(3.6f, 2.8f, 0.1f), wood, root, collider: true);
                foreach (var x in new[] { -1.75f, 1.75f })
                    k.Box("Post", new Vector3(x, 1.4f, 0.85f), new Vector3(0.12f, 2.8f, 0.12f), white, root);
                WorldAssets.MeshGo("Roof", WorldAssets.SaveMesh(WorldAssets.Cone(2.9f, 1.4f, 4), S, $"{zone}{st.title}RoofMesh"), stripes, root, new Vector3(0, 2.8f, -0.2f), new Vector3(0, 45, 0), new Vector3(1f, 1f, 0.78f));
                k.Box("Valance", new Vector3(0, 2.7f, 0.95f), new Vector3(3.9f, 0.25f, 0.04f), accent, root);
                k.Box("Sign", new Vector3(0, 3.15f, 1.0f), new Vector3(2.0f, 0.45f, 0.06f), white, root);

                for (int g = 0; g < st.goods.Length; g++)
                {
                    float gx = -1.5f + (g % 5) * 0.75f, gz = g < 5 ? 0.6f : -1.0f;
                    var item = k.Place(st.goods[g], 0f, 0f, 0f, parent: root, snap: false);
                    if (item == null) continue;
                    item.transform.localPosition = new Vector3(gx, 0, gz);
                    item.transform.localRotation = Quaternion.Euler(0, 180 + (g * 37 % 40) - 20, 0);
                    float top = g < 5 ? 1.06f : 0f;
                    var b = ZoneKit.Bounds(item);
                    item.transform.position += Vector3.up * (k.Root.position.y + top - b.min.y);
                    if (g >= 5) item.transform.localPosition += new Vector3(0, 0, 0.6f);
                }
                if (st.title == "GameStall") k.Place("Dartboard", 0f, -1.12f, 0f, y: 1.7f, parent: root, snap: false);
                var lp = root.TransformPoint(new Vector3(0, 2.4f, 0.3f)) - k.Root.position;
                k.PointLight(lp.x, lp.y, lp.z, Warm, 2.2f, 7f);
                k.Reserve(st.x - 2.5f, st.z - 2.5f, 5f, 5f);
            }
            // 노점 골목 가운데 빈 테이블
            k.Place("WoodenPicnicTable", o.x + 12f, o.y + 10f, 20f, isStatic: true);
            k.Reserve(o.x + 10.5f, o.y + 8.5f, 3f, 3f);
            k.Place("StreetRat", o.x + 13f, o.y + 6f, 120f);

            // 입구 광장 매표소
            var booth = k.Child("TicketBooth", k.Props);
            booth.localPosition = new Vector3(W / 2 - 5f, 0, 5.5f);
            var boothMat = Paint("TicketBoothMaterial", Butter, 0.45f);
            k.Box("Booth", new Vector3(0, 1.2f, 0), new Vector3(2f, 2.4f, 1.6f), boothMat, booth, collider: true);
            k.Box("Window", new Vector3(0, 1.3f, 0.81f), new Vector3(1.2f, 0.7f, 0.02f), WorldAssets.Unlit(S, "BoothWindowMaterial", new Color(1f, 0.93f, 0.75f)), booth);
            WorldAssets.MeshGo("BoothRoof", WorldAssets.SaveMesh(WorldAssets.Cone(1.7f, 1.1f, 4), S, $"{zone}BoothRoofMesh"), Paint("BoothRoofMaterial", Pink, 0.4f), booth, new Vector3(0, 2.4f, 0), new Vector3(0, 45, 0), Vector3.one);
            k.Place("CashRegister01", 0f, 0.75f, 180f, y: 1.0f, parent: booth, snap: false);
            k.Place("Megaphone01", 0.6f, 0.75f, 160f, y: 1.0f, parent: booth, snap: false);
            k.Place("StandingChalkboard01", W / 2 + 2.4f, 5.6f, 200f);
            k.PointLight(W / 2 - 5f, 2.1f, 6.7f, Warm, 1.8f, 6f);
            k.PointLight(W / 2, 3.4f, 4f, new Color(1f, 0.85f, 0.9f), 2f, 9f);
            k.Reserve(W / 2 - 6.5f, 4f, 3.5f, 4f);
        }

        static void BuildLamps(ZoneKit k, string zone, Vector3 center)
        {
            var bulbMats = new Material[Pastels.Length];
            for (int i = 0; i < Pastels.Length; i++) bulbMats[i] = WorldAssets.Unlit(S, $"StringBulb{i}Material", Color.Lerp(Pastels[i], Color.white, 0.35f));
            var wire = Paint("StringWireMaterial", new Color(0.15f, 0.15f, 0.17f), 0.3f);
            var posts = new Vector3[10];
            for (int i = 0; i < posts.Length; i++)
            {
                float a = i / (float)posts.Length * Mathf.PI * 2f + 0.3f;
                posts[i] = new Vector3(center.x + Mathf.Cos(a) * 12.3f, 0, center.z + Mathf.Sin(a) * 12.3f);
            }
            var lamps = k.Child("Lamps", k.Props);
            float headY = 4f;
            for (int i = 0; i < posts.Length; i++)
            {
                var lamp = k.Place(i % 2 == 0 ? "StreetLamp01" : "StreetLamp02", posts[i].x, posts[i].z, i * 36f, parent: lamps, isStatic: true);
                if (lamp != null) headY = ZoneKit.Bounds(lamp).max.y - k.Root.position.y;
                k.PointLight(posts[i].x, headY - 0.4f, posts[i].z, new Color(1f, 0.86f, 0.66f), 3.2f, 12f, lamps);
                k.Reserve(posts[i].x - 0.6f, posts[i].z - 0.6f, 1.2f, 1.2f);
            }
            var strings = k.Child("StringLights", k.Props);
            for (int i = 0; i < posts.Length; i++)
            {
                var a = posts[i] + Vector3.up * (headY - 0.6f);
                var b = posts[(i + 1) % posts.Length] + Vector3.up * (headY - 0.6f);
                int n = 14;
                for (int j = 0; j <= n; j++)
                {
                    float t = j / (float)n;
                    var p = Vector3.Lerp(a, b, t) + Vector3.down * Mathf.Sin(t * Mathf.PI) * 0.8f;
                    Ball("Bulb", p, Vector3.one * 0.14f, bulbMats[(i + j) % bulbMats.Length], strings);
                    if (j < n)
                    {
                        float t2 = (j + 1) / (float)n;
                        var p2 = Vector3.Lerp(a, b, t2) + Vector3.down * Mathf.Sin(t2 * Mathf.PI) * 0.8f;
                        var seg = k.Box("Wire", (p + p2) / 2, new Vector3(0.015f, 0.015f, Vector3.Distance(p, p2)), wire, strings);
                        seg.transform.localRotation = Quaternion.LookRotation(p2 - p);
                    }
                }
            }
        }

        static void BuildPlazaDecor(ZoneKit k, Vector3 c)
        {
            var benchRing = new[] { 0.9f, 2.2f, 3.5f, 4.8f };
            for (int i = 0; i < benchRing.Length; i++)
            {
                float a = benchRing[i];
                var p = new Vector3(c.x + Mathf.Cos(a) * 9.8f, 0, c.z + Mathf.Sin(a) * 9.8f);
                float rot = -a * Mathf.Rad2Deg - 90f;
                k.Place(i % 2 == 0 ? "ModularStreetSeating" : "PaintedWoodenBench", p.x, p.z, rot, isStatic: true);
                k.Reserve(p.x - 1.2f, p.z - 1.2f, 2.4f, 2.4f);
            }
            k.Place("ThrowPillows01", c.x + Mathf.Cos(2.2f) * 9.8f, c.z + Mathf.Sin(2.2f) * 9.8f, 0f, y: 0.45f);
            k.Place("Ukulele01", c.x + Mathf.Cos(4.8f) * 9.8f, c.z + Mathf.Sin(4.8f) * 9.8f, 40f, y: 0.45f);
        }

        static void BuildPicnic(ZoneKit k)
        {
            var o = new Vector2(PicnicCourt.x * Cell, PicnicCourt.y * Cell);
            foreach (var (x, z) in new[] { (4f, 4f), (9f, 9f), (14f, 4.5f) })
            {
                k.Place("WoodenPicnicTable", o.x + x, o.y + z, (float)(k.Rng.NextDouble() * 60 - 30), isStatic: true);
                k.Reserve(o.x + x - 1.5f, o.y + z - 1.5f, 3f, 3f);
            }
            var toys = new Rect(o.x + 2f, o.y + 10f, 14f, 5f);
            foreach (var p in new[] { "Baseball01", "Football", "PaintedWoodenChair01", "PaintedWoodenChair02", "PaintedWoodenStool", "MetalStool01", "BarChairRound01" })
                k.Scatter(p, toys, 0.5f);
            k.Place("PaintedWoodenTable", o.x + 16f, o.y + 12f, 15f);
            var balloonMats = new Material[Pastels.Length];
            for (int i = 0; i < Pastels.Length; i++) balloonMats[i] = WorldAssets.Lit(S, $"Balloon{i}Material", Pastels[i], smoothness: 0.85f);
            Balloons(k, new Vector3(o.x + 18f, 0, o.y + 2f), balloonMats, 3);
            k.PointLight(o.x + 10f, 3.6f, o.y + 8f, Warm, 2.4f, 12f);
        }

        static void BuildFunhouse(ZoneKit k, string zone)
        {
            var root = k.Child("Funhouse", k.Props);
            root.localPosition = new Vector3(W / 2, 0, D);
            var facade = Paint("FunhouseFacadeMaterial", new Color(0.78f, 0.7f, 1f), 0.4f);
            var trim = Paint("FunhouseTrimMaterial", new Color(1f, 0.97f, 0.9f), 0.5f);
            var awning = WorldAssets.Lit(S, "FunhouseAwningMaterial", Color.white, ProceduralTextures.Stripes($"{S}/Textures/Generated/FunhouseStripesBaseColor.png", Mint, Color.white, 16), smoothness: 0.3f);
            k.Box("FacadeLeft", new Vector3(-3.55f, 3f, -0.45f), new Vector3(6f, 6f, 0.5f), facade, root, collider: true);
            k.Box("FacadeRight", new Vector3(3.55f, 3f, -0.45f), new Vector3(6f, 6f, 0.5f), facade, root, collider: true);
            k.Box("FacadeTop", new Vector3(0, 4.3f, -0.45f), new Vector3(1.1f, 3.4f, 0.5f), facade, root, collider: true);
            k.Box("ArchTrim", new Vector3(0, 2.4f, -0.72f), new Vector3(2.2f, 0.18f, 0.06f), trim, root);
            k.Box("Awning", new Vector3(0, 2.75f, -1.3f), new Vector3(3.4f, 0.06f, 1.4f), awning, root).transform.localRotation = Quaternion.Euler(-15f, 0, 0);
            WorldAssets.MeshGo("Moon", WorldAssets.SaveMesh(WorldAssets.Cylinder(1.3f, 0.2f, 40), S, $"{zone}FunhouseMoonMesh"), WorldAssets.Unlit(S, "FunhouseMoonMaterial", new Color(1f, 0.96f, 0.82f)), root, new Vector3(0, 5.2f, -0.75f), new Vector3(90, 0, 0), Vector3.one);
            k.Place("DoorLavender", 0f, -0.25f, 0f, parent: root, isStatic: false).name = "ExitDoor";
            var lp = root.TransformPoint(new Vector3(0, 3.4f, -2.2f)) - k.Root.position;
            k.PointLight(lp.x, lp.y, lp.z, new Color(0.95f, 0.85f, 1f), 3f, 9f);
        }
    }
}
