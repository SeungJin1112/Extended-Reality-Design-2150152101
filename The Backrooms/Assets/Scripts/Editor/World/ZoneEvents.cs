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

            ElevatorController arrival = null;
            if (index > 0)
                arrival = PlaceElevator(root, group, elevatorPrefab, zoneName, ElevatorController.Role.Arrival, "EntryDoor", "EntryPoint", Order[index - 1]);

            ElevatorController departure = null;
            if (index < Order.Length - 1)
            {
                departure = PlaceElevator(root, group, elevatorPrefab, zoneName, ElevatorController.Role.Departure, "ExitDoor", "ExitPoint", Order[index + 1]);
                // 첫 구역(연구 기지)은 튜토리얼: 승강장 근처 눈에 띄는 곳에 캐비닛 하나.
                // 나머지 구역은 진짜 캐비닛을 멀리 숨기고, 똑같이 생긴 빈 캐비닛을 여기저기 둔다.
                if (departure != null)
                {
                    if (index == 0) PlaceCabinet(root, group, cabinetPrefab, departure);
                    else PlaceHiddenCabinets(root, group, cabinetPrefab, departure, arrival, zoneName);
                }
            }
            else PlaceEnding(root, group);
            // 괴물은 중간 구역에만. 첫 구역(튜토리얼)과 마지막 구역(엔딩 · 주인공 독백)에는 없다.
            if (index > 0 && index < Order.Length - 1) PlaceMannequins(root, group, departure, arrival, zoneName);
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
            if (role == ElevatorController.Role.Arrival && zoneName == "Zone01Level0")
                PlaceArrivalSeal(group, go, basePos, outward, right, inner, outer, hl, hr, root);
            var reader = go.GetComponentInChildren<CardReader>(true);
            // 카드 없이 (또는 다른 구역 카드로) 대면 주인공이 혼잣말을 한다. (처음 한 번)
            reader.hintSpeaker = ReaderHintSpeaker;
            reader.hint = ReaderHint;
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

        // Level 0 도착 엘리베이터: 플레이어가 내려서 멀어지고 그쪽을 안 보고 있을 때, 엘리베이터가 사라지고 벽지 벽이 된다. (흔들림 없음)
        static void PlaceArrivalSeal(Transform group, GameObject elevator, Vector3 basePos, Vector3 outward, Vector3 right, float inner, float outer, float hl, float hr, Transform root)
        {
            Material Mat(string n) => AssetDatabase.FindAssets($"{n} t:Material").Select(AssetDatabase.GUIDToAssetPath).Where(p => System.IO.Path.GetFileNameWithoutExtension(p) == n).Select(AssetDatabase.LoadAssetAtPath<Material>).FirstOrDefault();
            var wallpaper = Mat("Level0WallpaperMaterial");
            var baseboard = Mat("Level0BaseboardMaterial");
            var holeCenter = basePos + outward * ((inner + outer) / 2f) + right * ((hr - hl) / 2f); // 넓힌 벽 가운데가 아니라 원래 엘리베이터 문 자리
            // 엘리베이터 문틀이 가리던 벽(문 위 상인방 등)은 문틀 그늘로 어둡게 구워져 있어서, 엘리베이터가 사라지면 어두운 띠로 드러난다.
            // 그래서 벽은 구멍만이 아니라 문틀이 덮던 넓이 전체를 천장까지 덮고, 방 쪽 벽면보다 1cm 앞에 선다.
            float lo = -hl, hi = hr;
            foreach (var r in elevator.GetComponentsInChildren<Renderer>(true))
            {
                if (Vector3.Dot(r.bounds.center - basePos, outward) > inner + 0.1f) continue; // 벽 너머 칸 안쪽은 제외
                var b = r.bounds;
                for (int c = 0; c < 8; c++)
                {
                    var p = new Vector3((c & 1) == 0 ? b.min.x : b.max.x, b.min.y, (c & 4) == 0 ? b.min.z : b.max.z);
                    float s = Vector3.Dot(p - basePos, right);
                    lo = Mathf.Min(lo, s); hi = Mathf.Max(hi, s);
                }
            }
            lo -= 0.02f; hi += 0.02f;
            // 그래도 옆 벽과 밝기 결이 달라 네모난 자국이 보이므로, 가까운 방 모서리까지 벽 한 면 전체를 덮는다 (경계가 모서리에 숨는다).
            var probe = basePos + outward * (inner - 0.15f) + Vector3.up * 1.3f;
            if (Hit(probe, -right, 6f, root, out var leftHit)) lo = Mathf.Min(lo, Vector3.Dot(leftHit.point - basePos, right));
            if (Hit(probe, right, 6f, root, out var rightHit)) hi = Mathf.Max(hi, Vector3.Dot(rightHit.point - basePos, right));
            const float proud = 0.01f;
            float depth = Mathf.Max(0.05f, outer - inner + proud);
            var center = basePos + outward * ((inner - proud + outer) / 2f) + right * ((lo + hi) / 2f);
            var roomSide = basePos + outward * (inner - 0.5f) + right * ((lo + hi) / 2f);
            float height = Hit(roomSide + Vector3.up * 0.5f, Vector3.up, 5f, root, out var top) ? top.point.y - basePos.y : 2.75f;
            hl = -lo; hr = hi;
            var seal = new GameObject("ArrivalSeal").transform;
            seal.SetParent(group, false);
            // 방 쪽(-outward)이 벽의 +z 면이 되게 돌린다.
            var wall = ZoneKit.SealWall("Level0ArrivalSealWall", "Assets/Structure/Level0/Meshes/Generated", seal, center, Quaternion.LookRotation(-outward),
                new Vector3(hl + hr, height, depth), wallpaper, baseboard, 0.09f);
            var ps = seal.gameObject.AddComponent<PassageSeal>();
            ps.hide = new[] { elevator };
            ps.show = new[] { wall };
            ps.passage = ZoneKit.PassageMarker(seal, holeCenter, Quaternion.LookRotation(-outward));
            ps.useArea = false;
            ps.armDistance = 3f;
            ps.minDistance = 4f;
            ps.lookAway = true;
            ps.shake = false;
            Debug.Log($"[Backrooms] Zone01Level0: 도착 엘리베이터 봉인 벽 {hl + hr:0.00} x {height:0.00} x {depth:0.00}m");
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

        // ---------------- 숨긴 캐비닛 · 가짜 캐비닛 ----------------

        // 구역마다 가짜 캐비닛 수 (진짜 1개는 별도)
        static readonly Dictionary<string, int> DecoyCount = new Dictionary<string, int>
        {
            { "Zone01Level0", 5 }, { "Zone02AmusementPark", 6 }, { "Zone03PoolRooms", 4 },
        };

        struct WallSpot { public Vector3 Pos, Fwd; public float FromEntry, FromLanding; public bool SeenFromLanding; }

        static Vector3 EntryOf(Transform root, ElevatorController arrival)
        {
            if (arrival != null) return arrival.transform.TransformPoint(new Vector3(0, 0, arrival.cabinCenter.z));
            var entry = root.Find("Markers/EntryPoint");
            return entry != null ? entry.position : root.position;
        }

        static float PathLength(Vector3 a, Vector3 b)
        {
            if (!UnityEngine.AI.NavMesh.SamplePosition(a, out var ha, 1.6f, UnityEngine.AI.NavMesh.AllAreas)) return -1f;
            if (!UnityEngine.AI.NavMesh.SamplePosition(b, out var hb, 1.2f, UnityEngine.AI.NavMesh.AllAreas)) return -1f;
            var path = new UnityEngine.AI.NavMeshPath();
            if (!UnityEngine.AI.NavMesh.CalculatePath(ha.position, hb.position, UnityEngine.AI.NavMesh.AllAreas, path) || path.status != UnityEngine.AI.NavMeshPathStatus.PathComplete) return -1f;
            float len = 0f;
            for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            return len;
        }

        // 구역 전체를 격자로 훑어 캐비닛을 벽에 붙일 수 있는 자리를 모은다. (걸어서 닿는 곳만)
        static List<WallSpot> CabinetCandidates(Transform root, ElevatorController departure, Vector3 entry, float step)
        {
            var result = new List<WallSpot>();
            float baseY = root.position.y;
            var landing = departure.transform.Find("Landing");
            var landingFront = landing.position - departure.transform.forward * 0.9f;
            var eye = landingFront + Vector3.up * 1.5f;
            var bounds = new Bounds(root.position, Vector3.zero);
            foreach (var c in root.GetComponentsInChildren<Collider>()) if (!c.isTrigger) bounds.Encapsulate(c.bounds);
            var taken = new List<Vector3>();
            for (float x = bounds.min.x + 0.6f; x < bounds.max.x; x += step)
                for (float z = bounds.min.z + 0.6f; z < bounds.max.z; z += step)
                {
                    var p = new Vector3(x, baseY + 2.2f, z);
                    if (!Physics.Raycast(p, Vector3.down, out var floorHit, 3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (!floorHit.collider.transform.IsChildOf(root) || floorHit.point.y < baseY - 0.1f || floorHit.normal.y < 0.95f) continue;
                    p = floorHit.point;
                    float floorY = p.y;
                    RaycastHit wall = default;
                    float wallDist = float.MaxValue;
                    for (int w = 0; w < 4; w++)
                    {
                        var wd = Quaternion.Euler(0f, w * 90f, 0f) * Vector3.forward;
                        if (Physics.Raycast(p + Vector3.up * 0.5f, wd, out var h, 0.9f, ~0, QueryTriggerInteraction.Ignore) && h.distance < wallDist && Mathf.Abs(h.normal.y) < 0.1f)
                        {
                            if (!Physics.Raycast(p + Vector3.up * 1.4f, wd, h.distance + 0.15f, ~0, QueryTriggerInteraction.Ignore)) continue;
                            wall = h; wallDist = h.distance;
                        }
                    }
                    if (wallDist == float.MaxValue || !wall.collider.transform.IsChildOf(root) || wall.collider.GetComponentInParent<ElevatorController>() != null) continue;
                    var fwd = SnapAxis(new Vector3(wall.normal.x, 0f, wall.normal.z));
                    var pos = new Vector3(wall.point.x, floorY, wall.point.z) + fwd * (CabD / 2f + 0.03f);
                    var rot = Quaternion.LookRotation(fwd);
                    if (taken.Exists(t => (t - pos).sqrMagnitude < 1.2f)) continue;
                    if (Physics.CheckBox(pos + Vector3.up * (CabH / 2f + 0.04f), new Vector3(CabW / 2f + 0.03f, CabH / 2f - 0.02f, CabD / 2f - 0.01f), rot, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.CheckBox(pos + fwd * (CabD / 2f + 0.5f) + Vector3.up * 0.9f, new Vector3(0.35f, 0.6f, 0.45f), rot, ~0, QueryTriggerInteraction.Ignore)) continue;
                    var front = pos + fwd * (CabD / 2f + 0.6f);
                    float fromLanding = PathLength(landingFront, front);
                    if (fromLanding < 0f) continue;
                    float fromEntry = PathLength(entry, front);
                    if (fromEntry < 0f) continue;
                    taken.Add(pos);
                    result.Add(new WallSpot
                    {
                        Pos = pos, Fwd = fwd, FromEntry = fromEntry, FromLanding = fromLanding,
                        SeenFromLanding = !Physics.Linecast(eye, pos + fwd * (CabD / 2f + 0.05f) + Vector3.up * 0.9f, ~0, QueryTriggerInteraction.Ignore),
                    });
                }
            return result;
        }

        static void PlaceHiddenCabinets(Transform root, Transform group, GameObject cabinetPrefab, ElevatorController departure, ElevatorController arrival, string zoneName)
        {
            var decoyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(InteractionPropGenerator.DecoyCabinetPath);
            var data = RouteValidator.BuildNavMesh(root);
            var instance = data != null ? UnityEngine.AI.NavMesh.AddNavMeshData(data) : default;
            try
            {
                var entry = EntryOf(root, arrival);
                var spots = CabinetCandidates(root, departure, entry, 1.5f);
                var landingPos = departure.transform.Find("Landing").position;
                spots.RemoveAll(s => Vector3.Distance(s.Pos, landingPos) < 3f || Vector3.Distance(s.Pos, entry) < 3f);
                if (spots.Count == 0) { Debug.LogWarning($"[Backrooms] {zoneName}: 숨길 캐비닛 자리 없음 → 승강장 근처에 배치"); PlaceCabinet(root, group, cabinetPrefab, departure); return; }

                var rng = new System.Random(zoneName.GetHashCode() & 0x7fffffff);
                // 진짜: 승강장에서 보이지 않고, 입구 · 승강장 양쪽에서 모두 먼 곳 (상위 25% 중 무작위)
                var hidden = spots.Where(s => !s.SeenFromLanding && s.FromLanding > 10f).ToList();
                if (hidden.Count == 0) hidden = spots;
                hidden = hidden.OrderByDescending(s => Mathf.Min(s.FromEntry, s.FromLanding)).ToList();
                var real = hidden[rng.Next(Mathf.Max(1, hidden.Count / 4))];
                Spawn(cabinetPrefab, group, "KeycardCabinet", real);

                // 가짜: 서로 · 진짜와 최대한 떨어지게 (입구 근처에도 하나쯤 있어야 헷갈린다)
                var chosen = new List<Vector3> { real.Pos };
                int decoys = DecoyCount.TryGetValue(zoneName, out var n) ? n : 4;
                for (int d = 0; d < decoys && decoyPrefab != null; d++)
                {
                    var pool = spots.Where(s => chosen.All(c => Vector3.Distance(c, s.Pos) > 7f)).ToList();
                    if (pool.Count == 0) break;
                    var pick = pool.OrderByDescending(s => chosen.Min(c => Vector3.Distance(c, s.Pos)) + (float)rng.NextDouble() * 6f).First();
                    Spawn(decoyPrefab, group, $"DecoyCabinet{d + 1}", pick);
                    chosen.Add(pick.Pos);
                }
                Debug.Log($"[Backrooms] {zoneName}: 진짜 캐비닛 (입구에서 {real.FromEntry:0}m, 승강장에서 {real.FromLanding:0}m) + 가짜 {chosen.Count - 1}개, 후보 {spots.Count}곳");
            }
            finally
            {
                if (data != null) UnityEngine.AI.NavMesh.RemoveNavMeshData(instance);
            }
        }

        static void Spawn(GameObject prefab, Transform group, string name, WallSpot s)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
            go.name = name;
            go.transform.SetPositionAndRotation(s.Pos, Quaternion.LookRotation(s.Fwd));
            Physics.SyncTransforms();
        }

        // ---------------- 마네킹 ----------------

        const int SpotsPerMonster = 12;

        static readonly Dictionary<string, int> MannequinCount = new Dictionary<string, int>
        {
            { "Zone01Level0", 3 }, { "Zone02AmusementPark", 4 }, { "Zone03PoolRooms", 3 }, { "Zone04ResearchBaseEmpty", 2 },
        };

        // 구역마다 다른 괴물: 백룸(검고 길쭉한 형체) · 놀이공원(광대 마네킹) · 수영장(고무오리 탈을 쓴 불은 몸)
        static readonly Dictionary<string, string> MonsterPrefab = new Dictionary<string, string>
        {
            { "Zone01Level0", InteractionPropGenerator.MonsterBackroomsPath }, { "Zone02AmusementPark", InteractionPropGenerator.MonsterParkPath },
            { "Zone03PoolRooms", InteractionPropGenerator.MonsterPoolPath }, { "Zone04ResearchBaseEmpty", InteractionPropGenerator.MonsterBackroomsPath },
        };

        // 긴 시선 끝(복도 끝, 광장 건너편)처럼 "멀리서 바라보게 되는" 자리를 골라, 괴물마다 12곳씩 나눠 준다 (실행 중엔 그중 플레이어 등 뒤에서 보이는 자리를 고른다).
        static void PlaceMannequins(Transform root, Transform group, ElevatorController departure, ElevatorController arrival, string zoneName)
        {
            var prefab = MonsterPrefab.TryGetValue(zoneName, out var monsterPath) ? AssetDatabase.LoadAssetAtPath<GameObject>(monsterPath) : null;
            if (prefab == null || !MannequinCount.TryGetValue(zoneName, out var count)) return;
            var data = RouteValidator.BuildNavMesh(root);
            if (data == null) return;
            var instance = UnityEngine.AI.NavMesh.AddNavMeshData(data);
            try
            {
                var entry = EntryOf(root, arrival);
                float floorY = arrival != null ? arrival.transform.position.y : root.position.y;
                var avoid = new List<Vector3> { entry };
                if (departure != null) avoid.Add(departure.transform.Find("Landing").position);
                var bounds = new Bounds(root.position, Vector3.zero);
                foreach (var c in root.GetComponentsInChildren<Collider>()) if (!c.isTrigger) bounds.Encapsulate(c.bounds);

                var cands = new List<(Vector3 pos, float sight)>();
                for (float x = bounds.min.x + 1f; x < bounds.max.x; x += 2f)
                    for (float z = bounds.min.z + 1f; z < bounds.max.z; z += 2f)
                    {
                        var p = new Vector3(x, floorY, z);
                        if (!UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 0.3f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                        p = hit.position;
                        if (Mathf.Abs(p.y - floorY) > 0.15f || avoid.Any(a => Vector3.Distance(a, p) < 8f)) continue;
                        if (Physics.CheckCapsule(p + Vector3.up * 0.5f, p + Vector3.up * 1.7f, 0.45f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        // 8방향 중 가장 긴 시야 (멀리서 보이는 자리일수록 좋다)
                        float sight = 0f;
                        for (int a = 0; a < 8; a++)
                        {
                            var dir = Quaternion.Euler(0f, a * 45f, 0f) * Vector3.forward;
                            float d = Physics.Raycast(p + Vector3.up * 1.4f, dir, out var h, 30f, ~0, QueryTriggerInteraction.Ignore) ? h.distance : 30f;
                            sight = Mathf.Max(sight, d);
                        }
                        if (sight < 8f || PathLength(entry, p) < 0f) continue;
                        cands.Add((p, sight));
                    }
                if (cands.Count == 0) { Debug.LogWarning($"[Backrooms] {zoneName}: 마네킹 자리 없음"); return; }

                var rng = new System.Random((zoneName + "mannequin").GetHashCode() & 0x7fffffff);
                var pool = cands.OrderByDescending(c => c.sight + (float)rng.NextDouble() * 4f).Take(Mathf.Max(count * SpotsPerMonster * 2, cands.Count / 2)).ToList();
                var picked = new List<Vector3>();
                for (int i = 0; i < count * SpotsPerMonster; i++)
                {
                    var options = pool.Where(c => picked.All(q => Vector3.Distance(q, c.pos) > 5f)).ToList();
                    if (options.Count == 0) break;
                    picked.Add(options[rng.Next(Mathf.Min(options.Count, 5))].pos);
                }
                var sting = InteractionPropGenerator.Clip("DistantImpact");
                for (int m = 0; m < count; m++)
                {
                    var spots = new List<Vector3>();
                    for (int s = m; s < picked.Count; s += count) spots.Add(picked[s]);
                    if (spots.Count == 0) break;
                    var holder = new GameObject($"Mannequin{m + 1}");
                    holder.transform.SetParent(group, false);
                    holder.transform.position = spots[0];
                    var body = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder.transform);
                    body.transform.position = spots[0];
                    body.SetActive(false); // 처음엔 없다. (실행 중 MannequinPresence가 꺼내 세운다)
                    var presence = holder.AddComponent<MannequinPresence>();
                    presence.body = body;
                    presence.spots = spots.ToArray();
                    presence.sting = sting;
                }
                Debug.Log($"[Backrooms] {zoneName}: 마네킹 {count}개, 자리 {picked.Count}곳 (후보 {cands.Count})");
            }
            finally { UnityEngine.AI.NavMesh.RemoveNavMeshData(instance); }
        }

        // ---------------- 엔딩 ----------------

        static void PlaceEnding(Transform root, Transform group)
        {
            // 다시 돌아온 Level 0(균열 너머 노란 방)에 들어선 뒤 한참 지나면, 포기하고 받아들이며 어둠 속으로 끝난다.
            var go = new GameObject("EndingTrigger");
            go.transform.SetParent(group, false);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            var shell = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "BackroomsShell");
            if (shell != null)
            {
                var rs = shell.GetComponentsInChildren<Renderer>(true);
                var sb = rs[0].bounds;
                foreach (var r in rs) sb.Encapsulate(r.bounds);
                go.transform.position = new Vector3(sb.center.x, root.position.y + 1.4f, sb.center.z);
                box.size = new Vector3(sb.size.x - 0.6f, 2.8f, sb.size.z - 0.6f);
            }
            else
            {
                go.transform.localPosition = new Vector3(19f, 1.4f, 27.5f);
                box.size = new Vector3(4f, 2.8f, 3f);
            }
            var ending = go.AddComponent<EndingSequence>();
            ending.radioStatic = InteractionPropGenerator.Clip("SfxRadioStatic");
            ending.heartbeat = InteractionPropGenerator.Clip("HeartbeatLoop");
            ending.lightPop = InteractionPropGenerator.Clip("SfxFluorescentPop");
            ending.delay = 25f;
            // 무전 없이 주인공 혼자 독백으로 끝난다.
            ending.radioLine = "";
            ending.resignedLines = new[]
            {
                new NarrationSubtitles.Line { speaker = "나", text = "……", duration = 2.5f },
                new NarrationSubtitles.Line { speaker = "나", text = "다들 어디로 간 거지… 여기가 아니라고…?", duration = 4f },
                new NarrationSubtitles.Line { speaker = "나", text = "이제 어디로 가야 하지? 간다고… 과연 끝이 있을까…?", duration = 5f },
            };
            ending.fadeRadioLine = "";
            // 먼 기지 복도 등부터 꺼지고, 플레이어가 있는 노란 방 등이 마지막에 꺼진다.
            var p = go.transform.position;
            ending.lightsOut = root.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.name == "Tube" || r.name == "Panel" || r.name == "Troffer")
                .OrderByDescending(r => (r.bounds.center - p).sqrMagnitude)
                .ToArray();
        }

        // ---------------- 기존 씬에 적용 ----------------

        const string ReaderHintSpeaker = "나";
        const string ReaderHint = "안 열려… 어딘가 이걸 열 수 있는 카드키가 있을 거야.";

        // 다시 굽지 않고 모든 구역 리더기 혼잣말만 바꿔 저장한다. (EditorJobBridge)
        static void RefreshReaderHints()
        {
            BackroomsWorldBuilder.OpenWorld();
            foreach (var name in Order)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BackroomsWorldBuilder.ZoneScenePath(name));
                if (!scene.IsValid()) continue;
                int n = 0;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var r in root.GetComponentsInChildren<CardReader>(true)) { r.hintSpeaker = ReaderHintSpeaker; r.hint = ReaderHint; EditorUtility.SetDirty(r); n++; }
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                Debug.Log($"[Backrooms] {name}: 리더기 혼잣말 {n}개 갱신");
            }
        }

        // 마지막 구역만 이벤트 · 사운드를 다시 놓는다. (Zone00 · Zone01의 막는 벽은 구운 상태라 건드리지 않는다)
        static void ApplyToLastZone() => ApplyToZone(Order[Order.Length - 1]);
        // 놀이공원만 다시 만든 뒤 (다른 구역 씬은 건드리지 않음 — Zone01 봉쇄 벽 라이트맵 보존)
        static void ApplyToPark() => ApplyToZone("Zone02AmusementPark");

        static void ApplyToZone(string name)
        {
            if (EditorApplication.isPlaying) return;
            BackroomsWorldBuilder.OpenWorld();
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BackroomsWorldBuilder.ZoneScenePath(name));
            var root = scene.IsValid() ? scene.GetRootGameObjects().FirstOrDefault(g => g.name == name) : null;
            if (root == null) return;
            Place(root.transform, name);
            ZoneAudioPlacement.Place(root.transform, name);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Backrooms] {name}: 괴물 {root.GetComponentsInChildren<MannequinPresence>(true).Length}개");
        }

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
