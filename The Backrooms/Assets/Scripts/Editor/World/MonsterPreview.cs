using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Backrooms.EditorTools.World
{
    // 구역별 괴물 프리팹을 빈 공간에 세워 정면 · 측면 사진을 찍는다. (BACKROOMS_REPORT_DIR, 확인용)
    public static class MonsterPreview
    {
        public static void Run()
        {
            var dir = System.Environment.GetEnvironmentVariable("BACKROOMS_REPORT_DIR");
            if (string.IsNullOrEmpty(dir)) dir = "Temp/MonsterPreview";
            Directory.CreateDirectory(dir);
            var paths = new[] { InteractionPropGenerator.MonsterBackroomsPath, InteractionPropGenerator.MonsterParkPath, InteractionPropGenerator.MonsterPoolPath };
            var origin = new Vector3(0f, -600f, 0f);
            var lightGo = new GameObject("PreviewLight");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            lightGo.transform.rotation = Quaternion.Euler(35f, 160f, 0f);
            var camGo = new GameObject("PreviewCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.35f, 0.35f, 0.38f);
            cam.fieldOfView = 40f;
            var rt = new RenderTexture(768, 768, 24);
            var tex = new Texture2D(768, 768, TextureFormat.RGB24, false);
            try
            {
                foreach (var p in paths)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                    if (prefab == null) continue;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    go.transform.SetPositionAndRotation(origin, Quaternion.identity);
                    try
                    {
                        foreach (var (label, angle) in new[] { ("front", 0f), ("side", 60f) })
                        {
                            var d = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                            cam.transform.position = origin + d * 3.4f + Vector3.up * 1.4f;
                            cam.transform.LookAt(origin + Vector3.up * 1.15f);
                            cam.targetTexture = rt;
                            cam.Render();
                            RenderTexture.active = rt;
                            tex.ReadPixels(new Rect(0, 0, 768, 768), 0, 0);
                            tex.Apply();
                            File.WriteAllBytes(Path.Combine(dir, $"{prefab.name}_{label}.png"), tex.EncodeToPNG());
                        }
                    }
                    finally { Object.DestroyImmediate(go); }
                }
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = null;
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(lightGo);
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
            }
            Debug.Log($"[Backrooms] 괴물 미리보기 저장: {dir}");
        }

        // 놀이공원 여러 지점에서 사람 눈높이로 둘러본 사진 (하늘 · 벽 윗선 · 랜드마크 확인용)
        public static void ParkViews()
        {
            var dir = System.Environment.GetEnvironmentVariable("BACKROOMS_REPORT_DIR");
            if (string.IsNullOrEmpty(dir)) dir = "Temp/ParkViews";
            Directory.CreateDirectory(dir);
            var atmo = Object.FindObjectsOfType<ZoneAtmosphere>().FirstOrDefault(a => a.name == "Zone02AmusementPark");
            if (atmo == null) { Debug.LogWarning("[Backrooms] 놀이공원 씬이 열려 있지 않음"); return; }
            var o = atmo.transform.position;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = atmo.fogColor; RenderSettings.fogStartDistance = atmo.fogStart; RenderSettings.fogEndDistance = atmo.fogEnd;
            var camGo = new GameObject("ParkViewCam") { hideFlags = HideFlags.HideAndDontSave };
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 75f; cam.nearClipPlane = 0.05f;
            atmo.ApplyTo(cam);
            UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
            var rt = new RenderTexture(1280, 720, 24) { antiAliasing = 4 };
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            var views = new (string name, Vector3 pos, Vector3 look)[]
            {
                ("Entry", new Vector3(46f, 1.6f, 3f), new Vector3(46f, 5f, 40f)),
                ("PlazaToFerris", new Vector3(40f, 1.6f, 40f), new Vector3(76f, 8f, 76f)),
                ("Plaza", new Vector3(36f, 1.6f, 30f), new Vector3(46f, 2f, 46f)),
                ("TentOutside", new Vector3(28f, 1.6f, 72f), new Vector3(16f, 3f, 72f)),
                ("TentInside", new Vector3(20f, 1.6f, 70f), new Vector3(10f, 1.5f, 74f)),
                ("Corridor", new Vector3(30f, 1.6f, 18f), new Vector3(30f, 2.5f, 30f)),
                ("Skyline", new Vector3(60f, 1.6f, 20f), new Vector3(20f, 6f, 70f)),
            };
            foreach (var v in views)
            {
                cam.transform.SetPositionAndRotation(o + v.pos, Quaternion.LookRotation(v.look - v.pos));
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(dir, $"Park_{v.name}.png"), tex.EncodeToPNG());
            }
            cam.targetTexture = null; RenderTexture.active = null;
            Object.DestroyImmediate(camGo); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
            Debug.Log($"[Backrooms] 놀이공원 사진 저장: {dir}");
        }
    }
}
