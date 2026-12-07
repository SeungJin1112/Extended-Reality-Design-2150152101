using UnityEngine;
using Faces = Backrooms.EditorTools.BackroomsMeshFactory.Faces;

namespace Backrooms.EditorTools.World
{
    public static class ZonePoolRooms
    {
        const string S = "Assets/Structure/PoolRooms";
        const float HallW = 36f, HallD = 92f, HallH = 3.4f;
        const float GalX = 36f, GalZ = 44f, GalW = 30f, GalD = 44f, GalH = 8.5f;
        const float WaterLevel = -0.28f;

        static Material water, hallTile, hallWall, hallCeiling, basinTile, coping, trim, galTile, galWall, galCeiling, lightPanel, lightFrame, glow;

        public static ZoneKit Build(string name, Vector3 origin)
        {
            CreateMaterials();
            var k = new ZoneKit(name, S, origin, HallW, HallD, HallH, 3030) { WallThickness = 0.3f };
            BuildHall(k, name);
            BuildGallery(k, name);
            PlaceDucks(k);
            k.Marker("EntryPoint", 18f, 1.4f, 0f);
            k.LightProbes(4f, 0.5f, 2f);
            return k;
        }

        static void CreateMaterials()
        {
            var tex = $"{S}/Textures";
            var ripple = ProceduralTextures.WaterRippleNormal($"{tex}/Generated/WaterRippleNormal.png");
            water = WorldAssets.Transparent(S, "PoolWaterMaterial", new Color(0.1f, 0.24f, 0.2f, 0.78f), null, 0.97f);
            water.SetTexture("_BumpMap", ripple);
            water.SetFloat("_BumpScale", 0.35f);
            water.EnableKeyword("_NORMALMAP");
            hallTile = WorldAssets.SetMaterial(S, "HallFloorMaterial", tex, "Tiles133A", 1.0f, new Color(0.86f, 0.87f, 0.72f), 0.55f);
            hallWall = WorldAssets.SetMaterial(S, "HallWallMaterial", tex, "Tiles133A", 1.0f, new Color(0.84f, 0.86f, 0.72f), 0.6f);
            hallCeiling = WorldAssets.SetMaterial(S, "HallCeilingMaterial", "Assets/Structure/Common/Textures", "Plaster001", 2.5f, new Color(0.5f, 0.54f, 0.46f), 0.1f);
            basinTile = WorldAssets.SetMaterial(S, "BasinTileMaterial", tex, "Tiles133B", 0.8f, new Color(0.7f, 0.78f, 0.66f), 0.75f);
            coping = WorldAssets.SetMaterial(S, "PoolCopingMaterial", tex, "Tiles105", 0.6f, new Color(0.9f, 0.9f, 0.82f), 0.6f);
            trim = WorldAssets.Lit(S, "PoolTrimMaterial", new Color(0.55f, 0.6f, 0.5f), smoothness: 0.7f);
            galTile = WorldAssets.SetMaterial(S, "GalleryTileMaterial", tex, "Tiles107", 0.8f, new Color(0.96f, 0.98f, 0.98f), 0.8f);
            galWall = WorldAssets.SetMaterial(S, "GalleryWallMaterial", tex, "Tiles107", 0.8f, new Color(0.95f, 0.97f, 0.97f), 0.8f);
            galCeiling = WorldAssets.SetMaterial(S, "GalleryCeilingMaterial", "Assets/Structure/Common/Textures", "Plaster001", 2.5f, new Color(0.82f, 0.86f, 0.86f), 0.1f);
            lightPanel = WorldAssets.Unlit(S, "RecessedLightMaterial", new Color(0.97f, 1f, 0.88f));
            lightFrame = WorldAssets.Lit(S, "RecessedFrameMaterial", new Color(0.3f, 0.32f, 0.28f), smoothness: 0.4f);
            glow = WorldAssets.Unlit(S, "WarmGlowMaterial", new Color(1f, 0.86f, 0.6f));
        }

        static void BuildHall(ZoneKit k, string zone)
        {
            k.Room(0, 0, HallW, HallD);
            k.Opening(18f, 0f, 1.08f);
            k.Opening(HallW, GalZ + 22f, 3f, 3f);

            var pools = new (string n, float x, float z, float w, float d, float depth, (char, float, float)[] gaps)[]
            {
                // 서쪽 수로와 가로 수로는 물속으로 이어진다 (사이 벽 없음)
                ("CanalWest", 5f, 6f, 5f, 44f, 1.1f, new[] { ('E', 24f, 28f) }),
                ("CanalCross", 10f, 24f, 19.4f, 4f, 1.1f, new[] { ('W', 24f, 28f) }),
                ("BasinNorth", 18f, 36f, 14f, 14f, 1.5f, new (char, float, float)[0]),
                ("BasinSouth", 14f, 7f, 16f, 8f, 0.9f, new (char, float, float)[0]),
                // 북쪽 별관: 서쪽 수로가 다리(z 50~52) 너머로 이어지고, 칸막이 타일 벽 너머 깊은 수조 · 발 씻는 곳
                ("CanalNorth", 5f, 52f, 5f, 37f, 1.2f, new (char, float, float)[0]),
                ("BasinDeep", 16.5f, 60f, 12.5f, 17f, 2.2f, new (char, float, float)[0]),
                ("Footbath", 19f, 84f, 12f, 4f, 0.35f, new (char, float, float)[0]),
            };

            // 타일 칸막이 벽: 넓은 홀 → 좁은 통로 · 방으로 갈라지는 수영장 미로
            k.Partition(12f, 56f, HallW, 56f, (4f, 3f), (16.5f, 3f));
            k.Partition(14f, 56f, 14f, HallD, (10f, 2f), (28f, 3f));
            k.Partition(14f, 80f, HallW, 80f, (4.5f, 2.5f), (19f, 2.5f));
            foreach (var p in pools)
            {
                k.PoolBasin(p.n, p.x, p.z, p.w, p.d, p.depth, WaterLevel, basinTile, coping, water, p.gaps);
                var w = k.Architecture.Find($"{p.n}Water");
                if (w != null) w.gameObject.AddComponent<WaterSurface>();
            }

            // 입수 계단: 점프(0.9m)로는 깊은 수조를 못 빠져나오므로, 수조마다 걸어서 올라오는 계단을 둔다.
            var stairs = new (float x, float z, float w, float depth, int dx, int dz)[]
            {
                (7.5f, 6f, 2.6f, 1.1f, 0, 1), (7.5f, 50f, 2.6f, 1.1f, 0, -1), (5f, 40f, 2.4f, 1.1f, 1, 0),
                (29.4f, 26f, 2.4f, 1.1f, -1, 0),
                (25f, 36f, 3f, 1.5f, 0, 1), (25f, 50f, 3f, 1.5f, 0, -1),
                (14f, 11f, 2.4f, 0.9f, 1, 0), (30f, 11f, 2.4f, 0.9f, -1, 0),
                (7.5f, 52f, 2.6f, 1.2f, 0, 1), (7.5f, 89f, 2.6f, 1.2f, 0, -1), (10f, 64f, 2.4f, 1.2f, -1, 0),
                (22.75f, 60f, 3f, 2.2f, 0, 1), (22.75f, 77f, 3f, 2.2f, 0, -1),
                (25f, 84f, 2.4f, 0.35f, 0, 1),
            };
            for (int i = 0; i < stairs.Length; i++)
            {
                var s = stairs[i];
                k.PoolSteps($"PoolSteps{i}", s.x, s.z, s.w, s.depth, s.dx, s.dz, coping);
            }

            k.Build(new ZoneKit.Surfaces { Floor = hallTile, Wall = hallWall, Ceiling = hallCeiling, Baseboard = trim, BaseboardHeight = 0.12f });

            var pillars = new BackroomsMeshFactory();
            var pillarSpots = new System.Collections.Generic.List<Vector2>();
            foreach (var x in new[] { 3f, 13f, 23f, 33f })
                foreach (var z in new[] { 4f, 17f, 31f, 45f })
                    pillarSpots.Add(new Vector2(x, z));
            pillarSpots.AddRange(new[] { new Vector2(3f, 62f), new Vector2(3f, 74f), new Vector2(3f, 86f), new Vector2(33f, 61f), new Vector2(33f, 73f), new Vector2(24f, 86f) });
            foreach (var s in pillarSpots)
            {
                bool wet = !k.IsFloor(s.x, s.y);
                float y0 = wet ? -2.4f : 0f;
                pillars.AddBox(new Vector3(s.x, (y0 + HallH) / 2, s.y), new Vector3(1.4f, HallH - y0, 1.4f), Faces.Sides);
                k.Collider(new Vector3(s.x, (y0 + HallH) / 2, s.y), new Vector3(1.4f, HallH - y0, 1.4f));
                k.Reserve(s.x - 1f, s.y - 1f, 2f, 2f);
            }
            k.MeshObject("Pillars", pillars, hallWall, 1f);

            var lights = k.Child("RecessedLights", k.Details);
            for (float x = 6f; x < HallW; x += 6f)
            for (float z = 4f; z < HallD; z += 6.5f)
            {
                if (pillarSpots.Exists(p => Mathf.Abs(p.x - x) < 1.4f && Mathf.Abs(p.y - z) < 1.4f)) continue;
                if (k.HitsWall(new Rect(x - 0.7f, z - 0.7f, 1.4f, 1.4f))) continue;
                // 북쪽 별관은 군데군데 등이 나가 있어 더 어둡다
                if (z > 56f && k.Rng.NextDouble() < 0.3) continue;
                k.Box("LightFrame", new Vector3(x, HallH - 0.03f, z), new Vector3(1.25f, 0.06f, 1.25f), lightFrame, lights);
                k.Quad("LightPanel", new Vector3(x, HallH - 0.065f, z), new Vector2(1.1f, 1.1f), new Vector3(-90, 0, 0), lightPanel, lights);
                k.AreaLight(x, HallH - 0.09f, z, 1.1f, 1.1f, new Color(0.92f, 1f, 0.82f), 6.5f);
            }

            foreach (var (x, z, r) in new[] { (10.4f, 12f, 90f), (4.6f, 30f, 270f), (17.6f, 40f, 270f), (30f, 7.4f, 180f) })
                k.Place("PoolLadder", x, z, r, y: -1.2f, snap: false);
            k.Place("WetFloorSign01", 13f, 3f, 200f);
            k.Place("WetFloorSign01", 32f, 20f, 30f);
            k.Place("PlasticMonoblocChair01", 34f, 14f, 250f);
            k.Place("PlasticMonoblocChair01", 34.2f, 15.2f, 230f);
            // 벽걸이 소품은 벽에서 11~17cm 떠 있어 허공에 뜬 밧줄(호스)처럼 보였다. 벽면에 붙인다.
            k.FlushToWallX(k.Place("Lifebuoy", 0.18f, 20f, 90f, y: 1.5f, snap: false), 0.005f, true);
            k.FlushToWallX(k.Place("GardenHoseWallMounted01", HallW - 0.18f, 10f, 270f, y: 0.9f, snap: false), HallW - 0.005f, false);
            k.Place("WaterManholeCover", 26f, 18.5f, 0f);
            k.Place("PottedPlant02", 1f, 54.8f, 0f);
            // 화분 여러 개가 한 줄인 세트: 오른쪽 화분이 벽을 뚫지 않게 안쪽으로 옮기고, 화분마다 충돌체를 둬 사이로 지나갈 수 있게 한다.
            k.SplitColliders(k.Place("AnthuriumBotany01", 34.5f, 54.4f, 0f));

            // 북쪽 별관 소품
            k.Place("PoolLadder", 10.4f, 70f, 90f, y: -1.2f, snap: false);
            k.Place("PoolLadder", 29.4f, 66f, 90f, y: -1.2f, snap: false);
            k.Place("PoolLadder", 16.1f, 74f, 270f, y: -1.2f, snap: false);
            k.Place("WetFloorSign01", 12f, 58f, 160f);
            k.Place("WetFloorSign01", 31.5f, 82f, 20f);
            k.Place("Lifebuoy", 14.2f, 70f, 90f, y: 1.5f, snap: false);
            k.Place("PlasticMonoblocChair01", 34.5f, 77f, 200f);
            k.Place("PlasticMonoblocChair01", 1.2f, 90.5f, 30f);
            k.FlushToWallX(k.Place("GardenHoseWallMounted01", 0.18f, 80f, 90f, y: 0.9f, snap: false), 0.005f, true);
            k.Place("WaterManholeCover", 33f, 89f, 0f);
            k.Place("PottedPlant02", 35f, 91f, 0f);

            var door = k.Place("DoorMint", 18f, -0.15f, 0f, isStatic: false);
            if (door != null) door.name = "EntryDoor";
            k.Reserve(16f, 0f, 4f, 4f);
        }

        static void BuildGallery(ZoneKit zone, string zoneName)
        {
            var g = new ZoneKit($"{zoneName}Gallery", S, zone.Root.position + new Vector3(GalX, 0, GalZ), GalW, GalD, GalH, 77) { WallThickness = 0.3f, Thresholds = false };
            g.Root.SetParent(zone.Architecture, true);
            g.Root.name = "Gallery";
            g.Room(0, 0, GalW, GalD);
            g.Opening(0f, 22f, 3f, 3f);
            g.Opening(15f, GalD, 1.08f, 3.35f);
            g.PoolBasin("GalleryChannel", 8f, 1.5f, 14f, 35f, 0.8f, WaterLevel, basinTile, coping, water);
            var ch = g.Architecture.Find("GalleryChannelWater");
            if (ch != null) ch.gameObject.AddComponent<WaterSurface>();
            g.PoolSteps("ChannelStepsSouth", 11f, 1.5f, 2.4f, 0.8f, 0, 1, coping);
            g.PoolSteps("ChannelStepsNorth", 19f, 36.5f, 2.4f, 0.8f, 0, -1, coping);
            g.Build(new ZoneKit.Surfaces { Floor = galTile, Wall = galWall, Ceiling = galCeiling, Baseboard = trim, BaseboardHeight = 0.1f });

            const float pier = 0.8f, opening = 1.7f, spring = 3.2f, thick = 0.6f;
            foreach (var cx in new[] { 6.2f, 23.8f })
            {
                var arches = new BackroomsMeshFactory().AddArchWallX(0f, 36.5f, 0f, GalH, thick, pier, opening, spring);
                var go = g.MeshObject(cx < 15f ? "ArcadeWest" : "ArcadeEast", arches, galWall, 0.5f);
                go.transform.localPosition = new Vector3(cx, 0, 0);
                go.transform.localRotation = Quaternion.Euler(0, -90, 0);
                int bays = Mathf.FloorToInt((36.5f - pier) / (pier + opening));
                float used = bays * (pier + opening) + pier, start = (36.5f - used) / 2;
                for (int i = 0; i <= bays; i++)
                {
                    float z = start + i * (pier + opening) + pier / 2;
                    g.Collider(new Vector3(cx, GalH / 2, z), new Vector3(thick, GalH, pier));
                }
                g.Collider(new Vector3(cx, (spring + GalH) / 2 + 0.6f, 18f), new Vector3(thick, GalH - spring - 1.2f, 36.5f));
            }

            var column = WorldAssets.SaveMesh(WorldAssets.Cylinder(0.9f, GalH + 0.8f, 40, caps: false), S, $"{zoneName}GalleryColumnMesh");
            foreach (var z in new[] { 8f, 18f, 28f })
            {
                WorldAssets.MeshGo("Column", column, galWall, g.Architecture, new Vector3(15f, -0.8f, z), Vector3.zero, Vector3.one);
                g.Collider(new Vector3(15f, GalH / 2, z), new Vector3(1.8f, GalH, 1.8f));
            }

            // 계단 폭을 아케이드 기둥 줄(x 6.2~23.8)까지 넓혀, 수로 양옆 통로에서 바로 올라설 수 있게 한다.
            const float stepW = 17.6f;
            var steps = new BackroomsMeshFactory();
            for (int i = 0; i < 5; i++)
            {
                float y = 0.24f * (i + 1), z0 = 36.6f + i * 0.34f;
                steps.AddBox(new Vector3(15f, y / 2, (z0 + GalD) / 2), new Vector3(stepW, y, GalD - z0), Faces.All & ~Faces.NegY);
                g.Collider(new Vector3(15f, y / 2, (z0 + GalD) / 2), new Vector3(stepW, y, GalD - z0));
            }
            g.MeshObject("Steps", steps, galTile, 1f);

            var exitDoor = g.Place("DoorWhite", 15f, GalD + 0.15f, 0f, y: 1.2f, isStatic: false);
            if (exitDoor != null) exitDoor.name = "ExitDoor";
            g.Quad("DoorGlow", new Vector3(15f, 2.8f, GalD - 0.02f), new Vector2(2.6f, 0.5f), new Vector3(0, 180, 0), glow);
            g.SpotLight(15f, 4.6f, GalD - 1.5f, new Vector3(55f, 180f, 0f), new Color(1f, 0.82f, 0.55f), 9f, 16f, 80f);
            var exitPoint = zone.Marker("ExitPoint", GalX + 15f, GalZ + GalD - 1.4f, 0f);
            exitPoint.localPosition += Vector3.up * 1.2f;

            var windows = g.Child("HighWindows", g.Details);
            for (float z = 3f; z < 36f; z += 5f)
            {
                g.Quad("Window", new Vector3(0.02f, 6.4f, z), new Vector2(1.4f, 1.0f), new Vector3(0, -90, 0), lightPanel, windows);
                g.Quad("Window", new Vector3(GalW - 0.02f, 6.4f, z), new Vector2(1.4f, 1.0f), new Vector3(0, 90, 0), lightPanel, windows);
            }
            for (float z = 4f; z < 36f; z += 6f)
            {
                g.Quad("Skylight", new Vector3(15f, GalH - 0.01f, z), new Vector2(3f, 1.4f), new Vector3(-90, 0, 0), lightPanel, windows);
                g.AreaLight(15f, GalH - 0.03f, z, 3f, 1.4f, new Color(0.9f, 0.97f, 1f), 7f);
            }
            foreach (var x in new[] { 3f, 27f })
                for (float z = 6f; z < 36f; z += 10f)
                    g.PointLight(x, 3.4f, z, new Color(0.85f, 0.95f, 0.9f), 1.1f, 7f);

            g.Place("PoolLadder", 21.6f, 4f, 90f, y: -0.7f, snap: false);
            g.Place("PoolLadder", 8.4f, 30f, 270f, y: -0.7f, snap: false);
            g.Place("BronzeWhaleStatue", 3f, 40f, 140f);
            g.Place("ConcreteCatStatue", 27f, 40f, 220f);
            // 화분 세트: 파키라 4그루는 폭이 7m라 서쪽 벽을 뚫고 있었다. 벽을 따라 세로로 세우고 화분마다 충돌체를 둔다.
            g.SplitColliders(g.Place("PachiraAquatica01", 1.2f, 8f, 90f));
            g.SplitColliders(g.Place("CalatheaOrbifolia01", 28f, 2f, 0f));
            g.ReflectionProbe(15f, 2.5f, 18f, new Vector3(GalW, GalH, 36f));
            g.LightProbes(4f, 0.5f, 2.2f, 5f);
        }

        static void PlaceDucks(ZoneKit k)
        {
            GameObject Float(string prefab, float x, float z, float scale = 1f, float sink = 0.04f)
            {
                var go = k.Place(prefab, x, z, (float)(k.Rng.NextDouble() * 360f), scale, WaterLevel - sink);
                if (go != null) WorldAssets.UseProbes(go);
                return go;
            }

            // 눈을 돌린 사이 자리를 옮기는 오리: 같은 물(또는 바닥) 위 다른 자리 후보를 미리 만들어 둔다.
            void Shifty(GameObject go, Rect area, float y, bool facePlayer = false, int count = 6)
            {
                if (go == null) return;
                var s = go.AddComponent<UnseenShifter>();
                s.facePlayer = facePlayer;
                s.positions = new Vector3[count];
                s.yaws = new float[count];
                for (int i = 0; i < count; i++)
                {
                    var p = new Vector3(Mathf.Lerp(area.xMin, area.xMax, (float)k.Rng.NextDouble()), y, Mathf.Lerp(area.yMin, area.yMax, (float)k.Rng.NextDouble()));
                    s.positions[i] = k.Root.TransformPoint(p);
                    s.yaws[i] = (float)(k.Rng.NextDouble() * 360f);
                }
            }

            // 물 위: 수로 · 수조마다 몇 마리씩
            Shifty(Float("RubberDuckToy", 20f, 40f, 1.3f), new Rect(19f, 37f, 12f, 12f), WaterLevel - 0.04f);
            Shifty(Float("RubberDuckPink", 27f, 46f, 1.3f), new Rect(19f, 37f, 12f, 12f), WaterLevel - 0.04f);
            Shifty(Float("RubberDuckToy", 7f, 20f, 1.2f), new Rect(5.6f, 8f, 3.8f, 40f), WaterLevel - 0.04f);
            Shifty(Float("RubberDuckToy", 7.5f, 60f, 1.2f), new Rect(5.6f, 53f, 3.8f, 34f), WaterLevel - 0.04f);
            Shifty(Float("RubberDuckToy", 22f, 66f, 1.3f), new Rect(17.5f, 61f, 10.5f, 15f), WaterLevel - 0.04f);
            Shifty(Float("RubberDuckPink", 25f, 72f, 1.3f), new Rect(17.5f, 61f, 10.5f, 15f), WaterLevel - 0.04f);
            // 마른 바닥: 통로에 놓인 오리가 돌아볼 때마다 다른 자리에서 이쪽을 보고 있다
            Shifty(k.Place("RubberDuckToy", 31.5f, 58.5f, 180f, 1.5f), new Rect(30.2f, 57.5f, 4.5f, 21f), 0f, facePlayer: true, count: 8);
            Shifty(k.Place("RubberDuckToy", 2f, 66f, 90f, 1.5f), new Rect(0.6f, 57f, 3.6f, 33f), 0f, facePlayer: true, count: 8);
            Shifty(k.Place("RubberDuckPink", 16f, 90f, 180f, 1.5f), new Rect(15f, 81f, 3f, 10f), 0f, facePlayer: true, count: 6);
            for (int i = 0; i < 5; i++) Float("RubberDuckToy", 6f + (float)k.Rng.NextDouble() * 3f, 54f + (float)k.Rng.NextDouble() * 32f, 1.2f);
            for (int i = 0; i < 3; i++) Float("RubberDuckToy", 18f + (float)k.Rng.NextDouble() * 10f, 62f + (float)k.Rng.NextDouble() * 14f, 1.2f);
            Float("RubberDuckGiant", 23f, 75f, 1f, 0.25f);
            for (int i = 0; i < 7; i++) Float("RubberDuckToy", 5.5f + (float)k.Rng.NextDouble() * 4f, 8f + (float)k.Rng.NextDouble() * 40f, 1.2f);
            for (int i = 0; i < 5; i++) Float(i % 2 == 0 ? "RubberDuckToy" : "RubberDuckPink", 19f + (float)k.Rng.NextDouble() * 12f, 37f + (float)k.Rng.NextDouble() * 12f, 1.3f);
            Float("RubberDuckFamily", 22f, 10f);
            Float("RubberDuckGiant", 25f, 43f, 1f, 0.25f);
            Float("SwimRingButter", 27f, 9.5f, 1f, 0.12f);
            Float("PoolNoodleMint", 20f, 26f, 1f, 0.03f);
            Float("BeachBallCloud", 29f, 39f, 1f, 0.18f);
            Float("RubberDuckFamily", GalX + 15f, GalZ + 14f);
            for (int i = 0; i < 6; i++) Float("RubberDuckToy", GalX + 9f + (float)k.Rng.NextDouble() * 12f, GalZ + 3f + (float)k.Rng.NextDouble() * 30f, 1.2f);
        }
    }
}
