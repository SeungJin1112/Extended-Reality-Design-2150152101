using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Backrooms.EditorTools.World
{
    // 구역 전환 이벤트 배치.
    // - 출구 문 자리에 출발 엘리베이터(카드 리더기 포함), 입구 문 자리에 도착 엘리베이터
    // - 출발 구역에는 출입 카드가 든 캐비닛을 벽에 붙여 둔다 (승강장에서 2~9m, 보이는 곳 우선)
    // - 마지막 구역(Zone04)은 엘리베이터 대신 엔딩 트리거
    // 여러 번 실행해도 결과가 같도록 기존 ZoneEvents 그룹을 지우고 다시 만든다. 원래 문 위치는 Markers/*DoorSlot에 남겨 둔다.
    public static class ZoneEvents
    {
        public static readonly string[] Order = { "Zone00ResearchBase", "Zone01Level0", "Zone02AmusementPark", "Zone03PoolRooms", "Zone04ResearchBaseEmpty" };

        // 이야기상 층: 연구 기지(B3)에서 계속 내려가다 마지막엔 다시 B3의 텅 빈 기지에 도착한다.
        public static readonly Dictionary<string, string> Floors = new Dictionary<string, string>
        {
            { "Zone00ResearchBase", "B3" }, { "Zone01Level0", "B4" }, { "Zone02AmusementPark", "B5" }, { "Zone03PoolRooms", "B6" }, { "Zone04ResearchBaseEmpty", "B3" },
        };

        public const string GroupName = "ZoneEvents";
        const float LandingProbe = 0.85f;

        public static void Place(Transform root, string zoneName)
        {
            int index = Array.IndexOf(Order, zoneName);
            if (index < 0) { Debug.LogWarning($"[Backrooms] ZoneEvents: 알 수 없는 구역 {zoneName}"); return; }
            var elevatorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(InteractionPropGenerator.ElevatorPath);
            var cabinetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(InteractionPropGenerator.CabinetPath);
            if (elevatorPrefab == null || cabinetPrefab == null) InteractionPropGenerator.Run();
            elevatorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(InteractionPropGenerator.ElevatorPath);
            cabinetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(InteractionPropGenerator.CabinetPath);

            var old = root.Find(GroupName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            foreach (var portal in root.GetComponentsInChildren<ZonePortal>(true))
                UnityEngine.Object.DestroyImmediate(portal.gameObject);
            var group = new GameObject(GroupName).transform;
            group.SetParent(root, false);
            Physics.SyncTransforms();

            if (index > 0)
                PlaceElevator(root, group, elevatorPrefab, zoneName, ElevatorController.Role.Arrival, "EntryDoor", "EntryPoint", Order[index - 1]);

            if (index < Order.Length - 1)
            {
                var departure = PlaceElevator(root, group, elevatorPrefab, zoneName, ElevatorController.Role.Departure, "ExitDoor", "ExitPoint", Order[index + 1]);
                if (departure != null) PlaceCabinet(root, group, cabinetPrefab, departure);
            }
            else PlaceEnding(root, group);
            Debug.Log($"[Backrooms] {zoneName}: 구역 이벤트 배치 완료");
        }

        // ---------------- 엘리베이터 ----------------

        static ElevatorController PlaceElevator(Transform root, Transform group, GameObject prefab, string zoneName, ElevatorController.Role role, string doorName, string pointName, string otherZone)
        {
            var markers = root.Find("Markers");
            var point = markers != null ? markers.Find(pointName) : null;
            var slotName = doorName + "Slot";
            var slot = markers != null ? markers.Find(slotName) : null;
            var door = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == doorName && !t.IsChildOf(group));
            if (point == null || (door == null && slot == null)) { Debug.LogWarning($"[Backrooms] {zoneName}: {doorName}/{pointName} 없음"); return null; }

            if (door != null)
            {
                if (slot == null) { slot = new GameObject(slotName).transform; slot.SetParent(markers, false); }
                slot.SetPositionAndRotation(door.position, door.rotation);
                UnityEngine.Object.DestroyImmediate(door.gameObject);
                Physics.SyncTransforms();
            }

            var doorPos = slot.position;
            float floorY = point.position.y - (pointName == "EntryPoint" || pointName == "ExitPoint" ? MarkerHeight(point, root) : 0f);
            var inward = point.position - doorPos;
            inward.y = 0f;
            inward = inward.sqrMagnitude > 1e-4f ? inward.normalized : -slot.forward;
            // 문 축에 맞춘다 (45° 단위 반올림 → 벽과 평행)
            inward = SnapAxis(inward);
            var outward = -inward;
            var right = Vector3.Cross(Vector3.up, outward); // 승강장에서 엘리베이터를 볼 때 오른쪽
            var basePos = new Vector3(doorPos.x, floorY, doorPos.z);

            // 벽 안쪽 면 · 바깥 면 찾기 (문 구멍 옆 ±0.85m 높이 1.4m)
            float inner = float.NaN, outer = float.NaN;
            int readerSide = 1;
            foreach (var side in new[] { 1, -1 })
            {
                var lateral = basePos + right * (LandingProbe * side) + Vector3.up * 1.4f;
                if (!Hit(lateral + inward * 1.5f, outward, 1.8f, root, out var hin)) continue;
                float sIn = Vector3.Dot(hin.point - basePos, outward);
                float sOut = float.NegativeInfinity;
                // 바깥에서 안쪽으로 쏴서 벽(겹겹이 붙은 장식 벽 포함)의 가장 바깥 면을 찾는다. 안쪽 면에서 1.2m 이내만 인정.
                var outside = lateral + outward * (sIn + 2.5f);
                foreach (var h in Physics.RaycastAll(outside, inward, 2.5f + 0.1f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider.GetComponentInParent<ElevatorController>() != null) continue;
                    float s = Vector3.Dot(h.point - basePos, outward);
                    if (s - sIn > 0.02f && s - sIn < 1.2f && s > sOut) sOut = s;
                }
                if (float.IsNegativeInfinity(sOut)) sOut = sIn + 0.2f;
                if (float.IsNaN(inner) || side == 1) { inner = sIn; outer = sOut; }
                // 리더기 쪽은 벽이 실제로 있고 앞이 비어 있는 쪽
                var front = basePos + right * (InteractionPropGenerator.CallPanelX * side) + inward * (-sIn + 0.35f) + Vector3.up * 1.2f;
                if (!Physics.CheckBox(front, new Vector3(0.18f, 0.35f, 0.25f), Quaternion.LookRotation(outward), ~0, QueryTriggerInteraction.Ignore))
                { readerSide = side; inner = sIn; outer = sOut; break; }
            }
            if (float.IsNaN(inner)) { inner = -0.15f; outer = 0.05f; Debug.LogWarning($"[Backrooms] {zoneName}: {doorName} 벽면을 찾지 못해 기본 두께 사용"); }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
            go.name = role == ElevatorController.Role.Departure ? "DepartureElevator" : "ArrivalElevator";
            go.transform.SetPositionAndRotation(basePos + outward * outer, Quaternion.LookRotation(outward));
            var ctrl = go.GetComponent<ElevatorController>();
            ctrl.role = role;
            ctrl.zoneName = zoneName;
            ctrl.floorLabel = Floors[zoneName];
            ctrl.targetZone = role == ElevatorController.Role.Departure ? otherZone : "";
            ctrl.targetFloorLabel = role == ElevatorController.Role.Departure ? Floors[otherZone] : "";
            foreach (var b in ctrl.buttons) b.isTarget = role == ElevatorController.Role.Departure && b.floorLabel == ctrl.targetFloorLabel;

            var landing = go.transform.Find("Landing");
            landing.localPosition = new Vector3(0f, 0f, inner - outer);
            var sill = landing.Find("Sill");
            float depth = outer - inner;
            sill.localPosition = new Vector3(0f, 0.008f, depth / 2f + 0.02f);
            sill.localScale = new Vector3(InteractionPropGenerator.DoorOpening, 0.016f, depth + 0.06f);
            var call = landing.Find("CallPanel");
            call.localPosition = new Vector3(InteractionPropGenerator.CallPanelX * readerSide, call.localPosition.y, call.localPosition.z);

            // 벽 구멍 폭 확인: 엘리베이터 문 폭보다 좁으면 열린 문 양옆으로 벽 단면이 보인다.
            var mid = basePos + outward * ((inner + outer) / 2f) + Vector3.up * 1.2f;
            float hl = Hit(mid, -right, 1.5f, root, out var hL) ? hL.distance : 1.5f;
            float hr = Hit(mid, right, 1.5f, root, out var hR) ? hR.distance : 1.5f;
            if (hl + hr < InteractionPropGenerator.DoorOpening - 0.05f)
                Debug.LogWarning($"[Backrooms] {zoneName}: {doorName} 벽 구멍 폭 {hl + hr:0.00}m < 엘리베이터 문 {InteractionPropGenerator.DoorOpening:0.00}m");
            var reader = go.GetComponentInChildren<CardReader>(true);
            if (role == ElevatorController.Role.Arrival)
            {
                // 도착 엘리베이터: 리더기 대신 호출 버튼 판만 남긴다.
                reader.gameObject.SetActive(false);
                var hint = call.Find("Hint");
                if (hint != null) hint.gameObject.SetActive(false);
            }
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
                foreach (var c in t.GetComponents<Component>()) PrefabUtility.RecordPrefabInstancePropertyModifications(c);
            }

            CheckCabinClearance(go, ctrl, root, zoneName);
            return ctrl;
        }

        // EntryPoint/ExitPoint 마커가 바닥에서 얼마나 떠 있는지 (Zone00 EntryPoint는 1.3m 높이)
        static float MarkerHeight(Transform point, Transform root)
        {
            if (Physics.Raycast(point.position + Vector3.up * 0.2f, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore) && hit.collider.transform.IsChildOf(root))
                return Mathf.Max(0f, point.position.y - hit.point.y);
            return 0f;
        }

        static Vector3 SnapAxis(Vector3 v)
        {
            float a = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
            a = Mathf.Round(a / 90f) * 90f;
            return Quaternion.Euler(0f, a, 0f) * Vector3.forward;
        }

        static bool Hit(Vector3 from, Vector3 dir, float dist, Transform root, out RaycastHit hit, bool any = false)
        {
            foreach (var h in Physics.RaycastAll(from, dir, dist, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            {
                if (!any && !h.collider.transform.IsChildOf(root)) continue;
                if (h.collider.GetComponentInParent<ElevatorController>() != null) continue;
                hit = h;
                return true;
            }
            hit = default;
            return false;
        }

        // 칸이 들어갈 자리(벽 바깥)에 다른 물체가 겹치면 칸 안에서 보이므로, 작은 소품은 끄고 큰 것은 경고만 남긴다.
        static void CheckCabinClearance(GameObject elevator, ElevatorController ctrl, Transform root, string zoneName)
        {
            Physics.SyncTransforms();
            var center = elevator.transform.TransformPoint(ctrl.cabinCenter + new Vector3(0, 0, 0.12f));
            var half = (ctrl.cabinSize + new Vector3(0.1f, 0f, -0.1f)) / 2f;
            var hits = Physics.OverlapBox(center, half, elevator.transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            var blockers = new HashSet<string>();
            foreach (var c in hits)
            {
                if (c.transform.IsChildOf(elevator.transform)) continue;
                // 겹친 콜라이더에서 위로 올라가며, 전체 크기가 작은 범위에서 가장 큰 묶음(소품 하나)을 고른다.
                Transform top = null;
                for (var t = c.transform; t != null && t != root && t.parent != root; t = t.parent)
                {
                    if (!Small(t)) break;
                    top = t;
                }
                if (top != null && top.GetComponentInChildren<ElevatorController>(true) == null)
                {
                    top.gameObject.SetActive(false);
                    blockers.Add($"{top.name}(off)");
                }
                else blockers.Add(c.name);
            }
            if (blockers.Count > 0) Debug.LogWarning($"[Backrooms] {zoneName}: {elevator.name} 칸 자리와 겹침 → {string.Join(", ", blockers)}");
        }

        static bool Small(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>(true);
            var cs = t.GetComponentsInChildren<Collider>(true);
            if (rs.Length == 0 && cs.Length == 0) return false;
            var b = rs.Length > 0 ? rs[0].bounds : cs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            foreach (var c in cs) b.Encapsulate(c.bounds);
            return b.size.x < 1.3f && b.size.z < 1.3f && b.size.y < 2.3f;
        }

        // ---------------- 카드 캐비닛 ----------------

        const float CabW = 0.47f, CabD = 0.62f, CabH = 1.02f;

        static void PlaceCabinet(Transform root, Transform group, GameObject prefab, ElevatorController elevator)
        {
            var landing = elevator.transform.Find("Landing");
            var outward = elevator.transform.forward;
            var landingFront = landing.position - outward * 0.9f;
            float floorY = elevator.transform.position.y;
            var eye = landingFront + Vector3.up * 1.5f;

            Vector3 bestPos = default, bestFwd = default;
            float bestScore = float.MaxValue;
            for (float r = 2f; r <= 9f; r += 0.5f)
            {
                for (int a = 0; a < 360; a += 10)
                {
                    var dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                    var p = landingFront + dir * r;
                    p.y = floorY;
                    // 바닥 확인
                    if (!Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out var floorHit, 2.4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (!floorHit.collider.transform.IsChildOf(root) || Mathf.Abs(floorHit.point.y - floorY) > 0.12f || floorHit.normal.y < 0.95f) continue;
                    // 0.9m 안쪽 가장 가까운 벽
                    RaycastHit wall = default;
                    float wallDist = float.MaxValue;
                    for (int w = 0; w < 4; w++)
                    {
                        var wd = SnapAxis(Quaternion.Euler(0f, w * 90f, 0f) * outward);
                        if (Physics.Raycast(p + Vector3.up * 0.5f, wd, out var h, 0.9f, ~0, QueryTriggerInteraction.Ignore) && h.distance < wallDist && Mathf.Abs(h.normal.y) < 0.1f)
                        {
                            // 벽은 바닥에서 1.3m 이상 이어져야 한다 (낮은 가구에 붙이지 않음)
                            if (!Physics.Raycast(p + Vector3.up * 1.4f, wd, h.distance + 0.15f, ~0, QueryTriggerInteraction.Ignore)) continue;
                            wall = h; wallDist = h.distance;
                        }
                    }
                    if (wallDist == float.MaxValue || !wall.collider.transform.IsChildOf(root)) continue;
                    var fwd = new Vector3(wall.normal.x, 0f, wall.normal.z).normalized;
                    var pos = new Vector3(wall.point.x, floorY, wall.point.z) + fwd * (CabD / 2f + 0.03f);
                    var rot = Quaternion.LookRotation(fwd);
                    if (Vector3.Distance(pos, landingFront) < 1.6f) continue;
                    if (Physics.CheckBox(pos + Vector3.up * (CabH / 2f + 0.04f), new Vector3(CabW / 2f + 0.03f, CabH / 2f - 0.02f, CabD / 2f - 0.01f), rot, ~0, QueryTriggerInteraction.Ignore)) continue;
                    // 서랍을 당기고 설 공간 (서랍 0.42m + 사람)
                    if (Physics.CheckBox(pos + fwd * (CabD / 2f + 0.5f) + Vector3.up * 0.9f, new Vector3(0.35f, 0.6f, 0.45f), rot, ~0, QueryTriggerInteraction.Ignore)) continue;
                    // 승강장 앞에서 보이면 가산점
                    var target = pos + fwd * (CabD / 2f + 0.05f) + Vector3.up * 0.9f;
                    bool visible = !Physics.Linecast(eye, target, ~0, QueryTriggerInteraction.Ignore);
                    float score = Mathf.Abs(r - 4f) - (visible ? 2f : 0f);
                    if (score < bestScore) { bestScore = score; bestPos = pos; bestFwd = fwd; }
                }
            }

            if (bestScore == float.MaxValue)
            {
                // 자리를 못 찾으면 승강장 옆 벽에 붙인다.
                var rightDir = elevator.transform.right;
                bestFwd = -outward;
                bestPos = landing.position - outward * (CabD / 2f + 0.03f) - rightDir * 1.6f;
                bestPos.y = floorY;
                Debug.LogWarning($"[Backrooms] {elevator.zoneName}: 캐비닛 자리 탐색 실패, 승강장 옆에 배치");
            }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
            go.name = "KeycardCabinet";
            go.transform.SetPositionAndRotation(bestPos, Quaternion.LookRotation(bestFwd));
            Physics.SyncTransforms();
        }

        // ---------------- 엔딩 ----------------

        static void PlaceEnding(Transform root, Transform group)
        {
            var go = new GameObject("EndingTrigger");
            go.transform.SetParent(group, false);
            go.transform.localPosition = new Vector3(19f, 1.4f, 27.5f);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(4f, 2.8f, 3f);
            var ending = go.AddComponent<EndingSequence>();
            ending.radioStatic = InteractionPropGenerator.Clip("SfxRadioStatic");
            ending.heartbeat = InteractionPropGenerator.Clip("HeartbeatLoop");
            ending.lightPop = InteractionPropGenerator.Clip("SfxFluorescentPop");
            var p = go.transform.position;
            ending.lightsOut = root.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.name == "Tube" || r.name == "Panel")
                .OrderByDescending(r => (r.bounds.center - p).sqrMagnitude)
                .ToArray();
        }

        // ---------------- 기존 씬에 적용 ----------------

        [MenuItem("Backrooms/8. Apply Zone Events + Audio", priority = 25)]
        public static void ApplyToScenes()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[Backrooms] Play 모드를 끈 다음 실행해 주세요."); return; }
            InteractionPropGenerator.Run();
            BackroomsWorldBuilder.OpenWorld();
            foreach (var name in Order)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BackroomsWorldBuilder.ZoneScenePath(name));
                if (!scene.IsValid()) { Debug.LogWarning($"[Backrooms] {name} 씬이 없어요."); continue; }
                var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == name);
                if (root == null) continue;
                Place(root.transform, name);
                ZoneAudioPlacement.Place(root.transform, name);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            }
            MainSceneSetup.Apply();
            Debug.Log("[Backrooms] 구역 이벤트 · 사운드 적용 완료");
        }
    }
}
