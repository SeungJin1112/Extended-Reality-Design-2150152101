using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Backrooms.EditorTools.World
{
    // 구역 사운드 배치.
    // - ZoneAudio(구역 루트): 배경음(2D, 루프) + 멀리서 들리는 소리 + 기본 발소리
    // - AmbientEmitter: 소품 위치에서 나는 3D 소리 (서버 랙, 회전목마, 정수 필터 …)
    // - FlickerFixture: 일부 조명이 가끔 깜빡이며 지직거림
    // - FootstepSurface: 구역 안에서 바닥 재질이 다른 곳 (연구 기지 안 Level 0 카펫)
    public static class ZoneAudioPlacement
    {
        const string GroupName = "ZoneAudioEmitters";

        public static void Place(Transform root, string zoneName)
        {
            foreach (var old in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == GroupName || t.name == "AmbientHum").ToList())
                if (old != null) Object.DestroyImmediate(old.gameObject);
            foreach (var f in root.GetComponentsInChildren<FlickerFixture>(true)) Object.DestroyImmediate(f);
            var za = root.GetComponent<ZoneAudio>();
            if (za == null) za = root.gameObject.AddComponent<ZoneAudio>();
            var group = new GameObject(GroupName).transform;
            group.SetParent(root, false);

            switch (zoneName)
            {
                case "Zone00ResearchBase": ResearchBase(root, group, za, false); break;
                case "Zone04ResearchBaseEmpty": ResearchBase(root, group, za, true); break;
                case "Zone01Level0": Level0(root, group, za); break;
                case "Zone02AmusementPark": Amusement(root, group, za); break;
                case "Zone03PoolRooms": Pool(root, group, za); break;
            }
            EncounterMusic(za, zoneName);
            Debug.Log($"[Backrooms] {zoneName}: 사운드 배치 ({group.childCount}개 음원)");
        }

        // 괴물과 마주쳤을 때: 쾅 하는 효과음 + 구역에 맞는 불안한 음악과 심장 박동, 10초 뒤 원래 배경음으로.
        static void EncounterMusic(ZoneAudio za, string zoneName)
        {
            za.encounterSting = Clip("DistantImpact");
            za.encounterStingVolume = 0.85f;
            za.encounterHold = 10f;
            za.encounterIn = 0.6f;
            za.encounterOut = 4f;
            za.duckDuringEncounter = 0.15f;
            switch (zoneName)
            {
                case "Zone02AmusementPark": za.encounterMusic = new[] { Layer("CarnivalWaltzDetuned", 0.34f), Layer("HeartbeatLoop", 0.45f) }; break;
                case "Zone03PoolRooms": za.encounterMusic = new[] { Layer("PoolRoomsUnderwater", 0.4f), Layer("HeartbeatLoop", 0.45f) }; break;
                case "Zone00ResearchBase":
                case "Zone04ResearchBaseEmpty": za.encounterMusic = new ZoneAudio.Layer[0]; break; // 괴물 없음 (시작 · 엔딩 독백 장소)
                default: za.encounterMusic = new[] { Layer("DarkDrone", 0.38f), Layer("HeartbeatLoop", 0.5f) }; break; // Level 0
            }
        }

        // ---------------- 구역별 ----------------

        static void ResearchBase(Transform root, Transform group, ZoneAudio za, bool empty)
        {
            za.music = empty
                ? new[] { Layer("ResearchBaseEmptyTension", 0.34f), Layer("DarkDrone", 0.18f) }
                : new[] { Layer("ResearchBaseCalmPad", 0.32f) };
            za.distantClips = Clips(empty ? new[] { "DistantFootsteps", "SfxWallKnock", "DistantImpact" } : new[] { "DistantImpact", "SfxComputerBeepAlert" });
            za.distantInterval = empty ? new Vector2(12f, 26f) : new Vector2(25f, 50f);
            za.distantVolume = empty ? 0.5f : 0.3f;
            za.footsteps = null; // 기지 바닥은 콘크리트: 발소리 클립이 카펫·물기뿐이라 기지 안은 조용히 둔다.

            foreach (var rack in Named(root, "ServerRack").Take(empty ? 1 : 3))
                Emitter(group, "ServerHum", Top(rack), Clips("ServerRoomHum"), true, empty ? 0.25f : 0.45f, 1.5f, 10f);
            if (!empty)
            {
                foreach (var t in Named(root, "ClassicLaptop").Take(2))
                    Emitter(group, "Typing", Top(t), Clips("SfxKeyboardTyping"), false, 0.35f, 0.8f, 7f, new Vector2(14f, 35f));
                foreach (var t in Named(root, "MonitorFrame").Take(1))
                    Emitter(group, "MonitorBeep", Top(t), Clips("SfxComputerBeepAlert"), false, 0.3f, 0.8f, 9f, new Vector2(20f, 45f));
                foreach (var t in Named(root, "MetalDetector").Take(1))
                    Emitter(group, "Geiger", Top(t), Clips("SfxGeigerCounter"), false, 0.3f, 0.6f, 6f, new Vector2(10f, 25f));
            }
            var radio = Named(root, "VintageRadioTransceiver").FirstOrDefault() ?? root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "SecurityRoom");
            if (radio != null)
                Emitter(group, "RadioStatic", Top(radio), Clips("SfxRadioStatic"), false, empty ? 0.45f : 0.3f, 0.8f, 10f, empty ? new Vector2(9f, 20f) : new Vector2(18f, 40f));

            // 벽 너머 Level 0 구역(쉘): 웅웅거리는 형광등 소리, 카펫 발소리, 깜빡이는 조명
            var shell = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "BackroomsShell");
            if (shell == null) return;
            var sb = Bounds(shell);
            Emitter(group, "ShellHum", new Vector3(sb.center.x, root.position.y + 2.2f, sb.center.z), Clips("Level0LiminalHum"), true, 0.4f, 4f, Mathf.Max(sb.extents.x, sb.extents.z) + 4f);
            var surface = new GameObject("ShellCarpet");
            surface.transform.SetParent(group, false);
            surface.transform.position = new Vector3(sb.center.x, root.position.y + 1f, sb.center.z);
            var box = surface.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(sb.size.x - 0.4f, 2f, sb.size.z - 0.4f);
            var fs = surface.AddComponent<FootstepSurface>();
            fs.clip = Clip("SfxCarpetFootsteps");
            fs.volume = 0.45f;
            Flicker(group, LiveTroffers(shell), 3, Clip("LightFlickerBuzz"), 11);
        }

        static void Level0(Transform root, Transform group, ZoneAudio za)
        {
            za.music = new[] { Layer("Level0LiminalHum", 0.42f), Layer("Level0DistantEcho", 0.2f) };
            za.distantClips = Clips("SfxWallKnock", "DistantFootsteps", "DistantImpact", "SfxFluorescentPop", "SfxBuzzShift");
            za.distantInterval = new Vector2(14f, 30f);
            za.distantVolume = 0.5f;
            za.footsteps = Clip("SfxCarpetFootsteps");
            za.footstepVolume = 0.45f;
            foreach (var v in Named(root, "WallVent").Take(4))
                Emitter(group, "VentRumble", v.position, Clips("SfxVentRumbleLoop"), true, 0.35f, 1f, 7f);
            Flicker(group, LiveTroffers(root), 6, Clip("LightFlickerBuzz"), 21);
        }

        static void Amusement(Transform root, Transform group, ZoneAudio za)
        {
            za.music = new[] { Layer("CarouselDreamcore", 0.26f) };
            za.distantClips = Clips("SfxBalloonPop", "DistantFootsteps", "SfxMusicBoxWindDown");
            za.distantInterval = new Vector2(16f, 34f);
            za.distantVolume = 0.45f;
            za.footsteps = null;
            foreach (var c in Named(root, "Carousel").Take(1))
            {
                Emitter(group, "CarouselWaltz", Center(c) + Vector3.up * 1.5f, Clips("CarnivalWaltzDetuned"), true, 0.5f, 3f, 24f);
                Emitter(group, "CarouselBell", Center(c) + Vector3.up * 2.5f, Clips("SfxCarouselStartBell"), false, 0.45f, 3f, 26f, new Vector2(30f, 60f));
            }
            foreach (var f in Named(root, "FerrisWheel").Take(1))
                Emitter(group, "FerrisCreak", Center(f), Clips("SfxRideMotorCreak"), false, 0.5f, 3f, 26f, new Vector2(10f, 22f));
            foreach (var s in Named(root, "GameStall").Take(1))
                Emitter(group, "BoothBuzzer", Center(s) + Vector3.up * 1.2f, Clips("SfxGameBoothBuzzer"), false, 0.4f, 1.5f, 14f, new Vector2(18f, 40f));
            foreach (var h in Named(root, "Funhouse").Take(1))
                Emitter(group, "FunhouseMusicBox", Center(h) + Vector3.up * 1.2f, Clips("EerieMusicBox"), true, 0.4f, 2f, 16f);
        }

        static void Pool(Transform root, Transform group, ZoneAudio za)
        {
            za.music = new[] { Layer("PoolAmbience", 0.4f), Layer("PoolRoomsDreamPad", 0.2f) };
            za.distantClips = Clips("SfxWaterDripEcho", "SfxPipeClank", "SfxWaterSplash");
            za.distantInterval = new Vector2(10f, 24f);
            za.distantVolume = 0.5f;
            za.footsteps = Clip("SfxWetFootsteps");
            za.footstepVolume = 0.4f;
            foreach (var w in root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Basin") && t.name.EndsWith("Water")))
                Emitter(group, "FilterGurgle", Edge(w), Clips("SfxPoolFilterGurgle"), true, 0.3f, 1.5f, 11f);
            foreach (var w in Named(root, "GalleryChannelWater").Take(1))
                Emitter(group, "ChannelUnderwater", Center(w), Clips("PoolRoomsUnderwater"), true, 0.22f, 1.5f, 9f);
            var panels = root.GetComponentsInChildren<Renderer>(true).Where(r => r.name == "LightPanel").ToList();
            Flicker(group, panels, 4, Clip("LightFlickerBuzz"), 31);
        }

        // ---------------- helpers ----------------

        static ZoneAudio.Layer Layer(string clip, float volume) => new ZoneAudio.Layer { clip = Clip(clip), volume = volume };

        static AudioClip Clip(string name) => InteractionPropGenerator.Clip(name);

        static AudioClip[] Clips(params string[] names) => names.Select(Clip).Where(c => c != null).ToArray();

        static IEnumerable<Transform> Named(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).Where(t => t.name == name || t.name.StartsWith(name + " ") || t.name.StartsWith(name + "("));

        static Bounds Bounds(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(t.position, Vector3.one);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static Vector3 Center(Transform t) => Bounds(t).center;

        static Vector3 Top(Transform t)
        {
            var b = Bounds(t);
            return new Vector3(b.center.x, b.max.y - 0.05f, b.center.z);
        }

        // 수면 가장자리 (물 위 30cm) — 소리가 물 한가운데보다 벽 쪽 필터 자리에서 나도록
        static Vector3 Edge(Transform t)
        {
            var b = Bounds(t);
            return new Vector3(b.min.x + 0.3f, b.max.y + 0.3f, b.center.z);
        }

        static List<Renderer> LiveTroffers(Transform scope) =>
            scope.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.name == "Troffer" && r.sharedMaterial != null && r.sharedMaterial.name.Contains("Level0TrofferMaterial"))
                .ToList();

        static void Emitter(Transform group, string name, Vector3 world, AudioClip[] clips, bool loop, float volume, float min, float max, Vector2? interval = null)
        {
            if (clips == null || clips.Length == 0) return;
            var go = new GameObject(name);
            go.transform.SetParent(group, false);
            go.transform.position = world;
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            var e = go.AddComponent<AmbientEmitter>();
            e.clips = clips;
            e.loop = loop;
            e.volume = volume;
            e.minDistance = min;
            e.maxDistance = max;
            if (interval.HasValue) e.interval = interval.Value;
        }

        // 조명 몇 개를 골라 깜빡이게 한다. 같은 seed면 늘 같은 조명이 골라진다.
        static void Flicker(Transform group, List<Renderer> candidates, int count, AudioClip buzz, int seed)
        {
            if (candidates.Count == 0) return;
            var rng = new System.Random(seed);
            var picked = candidates.OrderBy(_ => rng.Next()).Take(count);
            int i = 0;
            foreach (var r in picked)
            {
                var go = new GameObject($"Flicker{i++}");
                go.transform.SetParent(group, false);
                go.transform.position = r.bounds.center;
                var f = go.AddComponent<FlickerFixture>();
                f.targets = new[] { r };
                f.buzz = buzz;
                f.interval = new Vector2(6f + (float)rng.NextDouble() * 4f, 18f + (float)rng.NextDouble() * 10f);
                f.volume = 0.35f;
            }
        }
    }
}
