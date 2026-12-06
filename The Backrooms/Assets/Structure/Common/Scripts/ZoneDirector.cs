using System;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Backrooms
{
    // 구역 진행을 관리한다.
    // - 구역 씬이 로드되면 현재 구역만 켜 두고 나머지는 비활성화 (Quest 렌더링 · 메모리 부담 감소)
    // - 엘리베이터가 Transfer()를 부르면 다음 구역을 켜고, 플레이어를 도착 엘리베이터 안으로 옮긴 뒤 지나온 구역을 끈다.
    public class ZoneDirector : MonoBehaviour
    {
        public static ZoneDirector Instance { get; private set; }

        public string startZone = "Zone00ResearchBase";
        [Tooltip("끄면 모든 구역을 켜 둔다 (에디터 확인용)")] public bool isolateZones = true;

        readonly Dictionary<string, GameObject> zones = new Dictionary<string, GameObject>();

        public string CurrentZone { get; private set; }
        public event Action<string> ZoneChanged;
        public IReadOnlyDictionary<string, GameObject> Zones => zones;

        void Awake()
        {
            Instance = this;
            CurrentZone = startZone;
            SceneManager.sceneLoaded += OnSceneLoaded;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s.isLoaded) Register(s);
            }
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (Instance == this) Instance = null;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Register(scene);

        void Register(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.GetComponent<ZoneAtmosphere>() == null) continue;
                zones[root.name] = root;
                if (isolateZones && root.name != CurrentZone) root.SetActive(false);
            }
        }

        public GameObject Zone(string name) => zones.TryGetValue(name, out var go) ? go : null;

        public ElevatorController Transfer(ElevatorController from, string target)
        {
            var next = Zone(target);
            if (next == null) { Debug.LogWarning($"[Backrooms] 구역을 찾지 못함: {target}"); return null; }
            next.SetActive(true);

            ElevatorController arrival = null;
            foreach (var e in next.GetComponentsInChildren<ElevatorController>(true))
                if (e.role == ElevatorController.Role.Arrival) { arrival = e; break; }

            if (arrival != null) MovePlayer(from.transform, arrival.transform);
            else
            {
                var entry = next.transform.Find("Markers/EntryPoint");
                if (entry != null) MovePlayer(null, entry);
            }

            // 이전 구역의 출입 카드는 엘리베이터에 두고 내린다. (다음 구역 리더기를 옛 카드로 여는 것 방지, 화면이 어두울 때 처리)
            foreach (var card in FindObjectsOfType<Keycard>())
                if (card.Taken) Destroy(card.gameObject);

            var atmosphere = next.GetComponent<ZoneAtmosphere>();
            if (atmosphere != null) atmosphere.Apply();

            var previous = CurrentZone;
            CurrentZone = target;
            if (isolateZones && previous != target)
            {
                var prev = Zone(previous);
                if (prev != null) prev.SetActive(false);
            }
            ZoneChanged?.Invoke(target);
            return arrival;
        }

        // from 기준의 머리 위치 · 방향을 to 기준으로 그대로 옮긴다. (엘리베이터 안에서 서 있던 자리 그대로 도착)
        public static void MovePlayer(Transform from, Transform to)
        {
            var origin = FindObjectOfType<XROrigin>();
            if (origin == null || origin.Camera == null) return;
            var cam = origin.Camera.transform;

            Vector3 targetPos;
            Vector3 targetFwd;
            if (from != null)
            {
                targetPos = to.TransformPoint(from.InverseTransformPoint(cam.position));
                targetFwd = to.TransformDirection(from.InverseTransformDirection(cam.forward));
            }
            else
            {
                targetPos = to.position + Vector3.up * origin.CameraInOriginSpaceHeight;
                targetFwd = to.forward;
            }
            targetFwd.y = 0f;
            if (targetFwd.sqrMagnitude < 1e-4f) targetFwd = to.forward;

            var controller = origin.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            origin.MatchOriginUpCameraForward(Vector3.up, targetFwd.normalized);
            origin.MoveCameraToWorldLocation(targetPos);
            if (controller != null) controller.enabled = true;
            Physics.SyncTransforms();
        }
    }
}
