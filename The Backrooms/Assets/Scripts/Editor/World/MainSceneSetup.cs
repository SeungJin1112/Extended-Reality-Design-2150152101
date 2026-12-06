using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Backrooms.EditorTools.World
{
    // 메인 씬(Backrooms.unity)에 구역 진행에 필요한 오브젝트를 붙인다.
    // - ZoneDirector: 현재 구역만 켜 두고 엘리베이터 이동을 처리
    // - PlayerOrigin: ScreenFader(암전) + PlayerFootsteps(발소리)
    public static class MainSceneSetup
    {
        public static void Configure(GameObject rig)
        {
            if (rig == null) return;
            var fader = rig.GetComponent<ScreenFader>();
            if (fader == null) fader = rig.AddComponent<ScreenFader>();
            fader.fadeMaterial = AssetDatabase.LoadAssetAtPath<Material>(InteractionPropGenerator.FadeMaterialPath);
            if (rig.GetComponent<PlayerFootsteps>() == null) rig.AddComponent<PlayerFootsteps>();
            if (rig.GetComponent<VRCrouch>() == null) rig.AddComponent<VRCrouch>();
            EditorUtility.SetDirty(rig);
        }

        public static void EnsureDirector(Scene scene)
        {
            var existing = scene.GetRootGameObjects().FirstOrDefault(g => g.GetComponent<ZoneDirector>() != null);
            var director = existing != null ? existing.GetComponent<ZoneDirector>() : new GameObject("ZoneDirector").AddComponent<ZoneDirector>();
            if (existing == null) SceneManager.MoveGameObjectToScene(director.gameObject, scene);
            director.startZone = ZoneEvents.Order[0];
            director.isolateZones = true;
            EditorUtility.SetDirty(director);
        }

        // Zone00 씬의 Markers/EntryPoint = 게임 시작 위치
        public static bool TryReadSpawn(out Vector3 pos, out Quaternion rot)
        {
            pos = default; rot = Quaternion.identity;
            var path = BackroomsWorldBuilder.ZoneScenePath(ZoneEvents.Order[0]);
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = false;
            if (!scene.IsValid() || !scene.isLoaded)
            {
                if (!System.IO.File.Exists(path)) return false;
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                opened = true;
            }
            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == ZoneEvents.Order[0]);
            var entry = root != null ? root.transform.Find("Markers/EntryPoint") : null;
            if (entry != null) { pos = entry.position; rot = entry.rotation; }
            if (opened) EditorSceneManager.CloseScene(scene, true);
            return entry != null;
        }

        public static void Apply()
        {
            var scene = SceneManager.GetSceneByPath(BackroomsWorldBuilder.MainScenePath);
            if (!scene.IsValid() || !scene.isLoaded) scene = EditorSceneManager.OpenScene(BackroomsWorldBuilder.MainScenePath, OpenSceneMode.Additive);
            var rig = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "PlayerOrigin");
            if (rig == null) { Debug.LogWarning("[Backrooms] PlayerOrigin을 찾지 못했어요."); return; }
            Configure(rig);
            if (TryReadSpawn(out var pos, out var rot))
            {
                rig.transform.SetPositionAndRotation(pos, rot);
                PrefabUtility.RecordPrefabInstancePropertyModifications(rig.transform);
            }
            EnsureDirector(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}
