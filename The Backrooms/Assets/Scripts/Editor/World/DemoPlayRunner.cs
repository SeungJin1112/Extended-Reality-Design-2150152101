using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace Backrooms.EditorTools.World
{
    // 관전용 자동 플레이 (Play 모드, 데스크톱 조작).
    // 사람이 하듯 천천히 걷고, 둘러보고, 서랍을 당겨 카드를 집고, 엘리베이터를 타서 처음부터 엔딩까지 간다.
    // 길은 구역마다 충돌체로 만든 NavMesh로 찾고, 가는 길의 문은 열고 지나간다. 테스트가 아니라 보여주기용이다.
    [InitializeOnLoad]
    public static class DemoPlayRunner
    {
        const string KeyPending = "Backrooms.Demo.Pending";
        const string KeyRestart = "Backrooms.Demo.Restart";
        public static float WalkSpeed = 1.25f;   // m/s (사람 걷는 속도보다 약간 느리게)
        public static float TurnSpeed = 100f;    // 도/초

        class Wait { public Func<bool> Until; public float Timeout; }

        static IEnumerator routine;
        static float resumeAt, deadline, startedAt = -1f, lastTime;
        static Func<bool> condition;
        static NavMeshDataInstance nav;
        static string navZone;
        static DesktopPlayerControls player;
        static CharacterController body;
        static Vector3 look; // 지금 바라보는 점
        static float nextReport;
        static string Phase = "준비";

        static DemoPlayRunner() => EditorApplication.update += Tick;

        [MenuItem("Backrooms/8d. Demo Play (관전)", priority = 28)]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
            {
                // 이미 Play 중이면 끄고 다시 시작한다
                SessionState.SetBool(KeyRestart, true);
                EditorApplication.ExitPlaymode();
                return;
            }
            BackroomsWorldBuilder.OpenWorld();
            SessionState.SetBool(KeyPending, true);
            EditorApplication.EnterPlaymode();
        }

        public static void Stop()
        {
            SessionState.EraseBool(KeyPending);
            routine = null;
            if (nav.valid) nav.Remove();
            navZone = null;
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying)
            {
                if (routine != null) Stop();
                startedAt = -1f;
                if (SessionState.GetBool(KeyRestart, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    SessionState.EraseBool(KeyRestart);
                    Run();
                }
                return;
            }
            if (!SessionState.GetBool(KeyPending, false)) return;
            // 콘솔 Error Pause가 켜져 있으면 렌더링 경고 하나에도 멈추므로, 관전 중에는 다시 풀어 준다
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            if (routine == null)
            {
                if (startedAt < 0f) startedAt = Time.realtimeSinceStartup;
                if (Time.realtimeSinceStartup - startedAt < 3f) return;
                routine = Play();
                resumeAt = 0f; condition = null; lastTime = Time.time;
            }
            if (body != null && Time.realtimeSinceStartup > nextReport)
            {
                nextReport = Time.realtimeSinceStartup + 4f;
                Debug.Log($"[Backrooms] 관전: {Phase} · 위치 {Feet:F1} · 구역 {ZoneDirector.Instance?.CurrentZone} · t={Time.time:0.0}");
            }
            if (Time.time < resumeAt) return;
            if (condition != null)
            {
                if (!condition() && Time.time < deadline) return;
                condition = null;
            }
            try
            {
                if (!routine.MoveNext()) { Debug.Log("[Backrooms] 관전 플레이 끝"); Stop(); return; }
                switch (routine.Current)
                {
                    case float s: resumeAt = Time.time + s; break;
                    case Wait w: condition = w.Until; deadline = Time.time + w.Timeout; break;
                }
            }
            catch (Exception e) { Debug.LogException(e); Stop(); }
        }

        static Wait Until(Func<bool> c, float timeout) => new Wait { Until = c, Timeout = timeout };
        static float Dt() { float now = Time.time, d = Mathf.Clamp(now - lastTime, 0f, 0.1f); lastTime = now; return d; }

        // ---------------- 시나리오 ----------------

        static IEnumerator Play()
        {
            // 유니티 창이 앞에 없어도 게임 시간이 멈추지 않게 한다 (관전 중 다른 창을 눌러도 계속 움직이도록)
            Application.runInBackground = true;
            var director = ZoneDirector.Instance;
            if (director == null) yield break;
            yield return Until(() => director.Zones.Count >= ZoneEvents.Order.Length, 15f);
            player = UnityEngine.Object.FindObjectOfType<DesktopPlayerControls>();
            body = player != null ? player.GetComponentInParent<CharacterController>() ?? UnityEngine.Object.FindObjectOfType<CharacterController>() : null;
            if (player == null || body == null) { Debug.LogWarning("[Backrooms] 관전 플레이: 데스크톱 플레이어 없음"); yield break; }
            var cam = Camera.main.transform;
            look = cam.position + cam.forward * 5f;
            Debug.Log("[Backrooms] 관전 플레이 시작 (Game 창을 보세요)");

            // 시작: 잠깐 서서 둘러본다 (연구원 무전 자막이 나오는 동안)
            Phase = "시작 둘러보기";
            yield return 1.5f;
            foreach (var e in LookAround(2)) yield return e;

            for (int i = 0; i < ZoneEvents.Order.Length; i++)
            {
                var zone = ZoneEvents.Order[i];
                yield return Until(() => director.CurrentZone == zone, 20f);
                var root = director.Zone(zone);
                if (root == null) yield break;
                BuildNav(root);

                var arrival = root.GetComponentsInChildren<ElevatorController>().FirstOrDefault(e => e.role == ElevatorController.Role.Arrival);
                if (arrival != null)
                {
                    // 도착: 문이 열리길 기다렸다가 천천히 내린다
                    Phase = $"{zone} 도착";
                    yield return Until(() => arrival.DoorsOpen, 12f);
                    yield return 1f;
                    var outside = arrival.transform.Find("Landing").position - arrival.transform.forward * 1.6f;
                    foreach (var e in WalkTo(outside)) yield return e;
                    foreach (var e in LookAround(1)) yield return e;
                }

                if (i == ZoneEvents.Order.Length - 1)
                {
                    // 마지막: 다시 Level 0(노란 방)으로 들어가 서성이며 엔딩을 맞는다
                    Phase = "엔딩 대기";
                    var ending = root.GetComponentInChildren<EndingSequence>();
                    if (ending == null) yield break;
                    foreach (var e in WalkTo(ending.transform.position)) yield return e;
                    while (!ending.Started)
                    {
                        foreach (var e in LookAround(1)) yield return e;
                        yield return 1.5f;
                    }
                    // 독백 · 소등 동안 가만히 서서 천천히 고개를 떨군다
                    var down = cam.position + Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized * 2f + Vector3.down * 1.2f;
                    foreach (var e in Turn(down, 6f)) yield return e;
                    yield return Until(() => ending.Finished, 60f);
                    yield return 8f;
                    yield break;
                }

                var dep = root.GetComponentsInChildren<ElevatorController>().FirstOrDefault(e => e.role == ElevatorController.Role.Departure);
                var cab = root.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "KeycardCabinet");
                if (dep == null || cab == null) yield break;
                var reader = dep.GetComponentInChildren<CardReader>();
                var readerBody = reader.transform.Find("Body");
                var fwd = dep.transform.forward;

                // 첫 구역(튜토리얼)은 리더기부터 만져 보고 거부당한 뒤 캐비닛으로 간다
                if (i == 0)
                {
                    Phase = $"{zone} 리더기(카드 없음)";
                    foreach (var e in WalkTo(readerBody.position - fwd * 0.6f)) yield return e;
                    foreach (var e in Turn(readerBody.position, 0.8f)) yield return e;
                    player.SimulatePress(true); yield return 0.4f; player.SimulatePress(false);
                    yield return 2.5f;
                }

                // 캐비닛: 서랍 손잡이를 잡고 뒤로 물러나 당긴다
                Phase = $"{zone} 캐비닛";
                var drawer = cab.Find("Drawer2").GetComponent<DrawerController>();
                foreach (var e in WalkTo(cab.position + cab.forward * 0.85f)) yield return e;
                foreach (var e in Turn(drawer.handle.position, 0.8f)) yield return e;
                player.SimulatePress(true);
                yield return 0.3f;
                foreach (var e in Backstep(cab.position + cab.forward * 1.4f, drawer.handle)) yield return e;
                yield return Until(() => drawer.Openness > 0.95f, 3f);
                player.SimulatePress(false);
                yield return 0.6f;

                // 카드: 다가가서 (낮으면 웅크려) 집는다
                Phase = $"{zone} 카드";
                var card = drawer.GetComponentInChildren<Keycard>();
                if (card != null)
                {
                    foreach (var e in Step(cab.position + cab.forward * 0.95f, card.transform)) yield return e;
                    bool low = card.transform.position.y < body.transform.position.y + 0.6f;
                    if (low) { player.SimulateCrouch(true); yield return 0.9f; }
                    foreach (var e in Turn(card.transform.position, 0.7f)) yield return e;
                    player.SimulatePress(true); yield return 0.5f; player.SimulatePress(false);
                    yield return 0.4f;
                    if (low) { player.SimulateCrouch(false); yield return 0.9f; }
                    look = card.transform.position;
                    yield return 0.8f;
                }

                // 리더기에 카드를 댄다
                Phase = $"{zone} 리더기";
                foreach (var e in WalkTo(readerBody.position - fwd * 0.6f)) yield return e;
                foreach (var e in Turn(readerBody.position, 0.8f)) yield return e;
                player.SimulatePress(true);
                yield return Until(() => reader.Granted, 3f);
                player.SimulatePress(false);
                if (!reader.Granted) reader.Grant();
                yield return Until(() => dep.DoorsOpen, 8f);
                yield return 0.8f;

                // 칸 안으로 들어가 목표 층 버튼을 누른다
                Phase = $"{zone} 엘리베이터";
                var inside = dep.transform.TransformPoint(new Vector3(-0.15f, 0f, dep.cabinCenter.z + 0.2f));
                foreach (var e in WalkTo(inside, nav: false)) yield return e;
                var target = dep.buttons.First(b => b.isTarget);
                foreach (var e in Turn(target.transform.position, 1f)) yield return e;
                yield return 0.5f;
                player.SimulatePress(true); yield return 0.4f; player.SimulatePress(false);
                yield return Until(() => dep.Busy, 2f);
                if (!dep.Busy) target.Press();
                // 돌아서서 닫히는 문을 본다
                foreach (var e in Turn(dep.transform.Find("Landing").position + Vector3.up * 1.5f, 1.2f)) yield return e;
                yield return Until(() => director.CurrentZone != zone, 20f);
            }
        }

        // ---------------- 움직임 ----------------

        static Vector3 Feet => body.transform.position;
        static Vector3 Eye => Camera.main.transform.position;

        static void Nudge(Vector3 feet)
        {
            body.enabled = false;
            body.transform.position = feet;
            body.enabled = true;
        }

        static void BuildNav(GameObject root)
        {
            if (navZone == root.name) return;
            if (nav.valid) nav.Remove();
            var data = RouteValidator.BuildNavMesh(root.transform);
            if (data != null) nav = NavMesh.AddNavMeshData(data);
            navZone = root.name;
        }

        static List<Vector3> PathTo(Vector3 target)
        {
            var path = new NavMeshPath();
            if (NavMesh.SamplePosition(Feet, out var a, 1.6f, NavMesh.AllAreas) && NavMesh.SamplePosition(target, out var b, 1.6f, NavMesh.AllAreas)
                && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.corners.Length > 0)
            {
                var pts = path.corners.ToList();
                pts[pts.Count - 1] = new Vector3(target.x, pts[pts.Count - 1].y, target.z);
                return pts;
            }
            return new List<Vector3> { Feet, target };
        }

        // 길을 따라 걷는다. 몸은 가는 방향으로 부드럽게 돌고, 시선은 약간 앞 아래를 본다.
        static IEnumerable<object> WalkTo(Vector3 target, bool nav = true)
        {
            var pts = nav ? PathTo(target) : new List<Vector3> { Feet, target };
            Debug.Log($"[Backrooms] 관전 길: {Phase} · {string.Join(" → ", pts.Select(p => $"({p.x:0.0},{p.z:0.0})"))}");
            Dt();
            for (int k = 1; k < pts.Count; k++)
            {
                var goal = pts[k];
                bool last = k == pts.Count - 1;
                float checkAt = Time.time + 1.2f; var checkPos = Feet;
                for (int guard = 0; guard < 20000; guard++)
                {
                    var to = goal - Feet; to.y = 0f;
                    if (to.magnitude < (last ? 0.12f : 0.3f)) break;
                    // 벽에 막혀 1.2초 동안 거의 못 움직이면 이 꺾임점은 건너뛴다
                    if (Time.time > checkAt)
                    {
                        if ((Feet - checkPos).magnitude < 0.08f)
                        {
                            Debug.Log($"[Backrooms] 관전: 막힘 ({Feet.x:0.0},{Feet.z:0.0}) → ({goal.x:0.0},{goal.z:0.0}) 건너뜀");
                            if (last) Nudge(new Vector3(goal.x, Feet.y, goal.z) - to.normalized * 0.1f);
                            break;
                        }
                        checkAt = Time.time + 1.2f; checkPos = Feet;
                    }
                    float dt = Dt();
                    OpenDoorsAhead(to.normalized);
                    // 먼저 그쪽으로 몸을 돌리고, 많이 틀어져 있으면 멈춰서 돈다
                    var want = Eye + to.normalized * 4f + Vector3.down * 0.35f;
                    var flatLook = Vector3.ProjectOnPlane(look - Eye, Vector3.up);
                    float angle = Vector3.Angle(flatLook, to);
                    look = RotateTowards(look, want, TurnSpeed * dt);
                    player.LookAt(look);
                    if (angle < 50f)
                    {
                        float speed = WalkSpeed * Mathf.Lerp(1f, 0.4f, angle / 50f);
                        var step = to.normalized * Mathf.Min(speed * dt, to.magnitude);
                        body.Move(step + Vector3.down * 0.05f);
                    }
                    else { checkAt = Time.time + 1.2f; checkPos = Feet; } // 제자리에서 도는 중은 막힘이 아니다
                    yield return null;
                }
            }
        }

        // 바라보는 방향은 두고 뒤로 물러난다 (서랍 당기기)
        static IEnumerable<object> Backstep(Vector3 target, Transform keepLooking)
        {
            Dt();
            float stuckAt = Time.time + Mathf.Max(1.5f, (target - Feet).magnitude / 0.4f);
            for (int guard = 0; guard < 2000; guard++)
            {
                var to = target - Feet; to.y = 0f;
                if (to.magnitude < 0.05f) break;
                if (guard > 0 && Time.time > stuckAt) { Nudge(new Vector3(target.x, Feet.y, target.z)); break; } // 서랍 등에 막히면 그 자리로 옮긴다
                float dt = Dt();
                body.Move(to.normalized * Mathf.Min(0.5f * dt, to.magnitude) + Vector3.down * 0.05f);
                look = keepLooking.position; player.LookAt(look);
                yield return null;
            }
        }

        static IEnumerable<object> Step(Vector3 target, Transform keepLooking)
        {
            Dt();
            float stuckAt = Time.time + Mathf.Max(1.5f, (target - Feet).magnitude / 0.4f);
            for (int guard = 0; guard < 2000; guard++)
            {
                var to = target - Feet; to.y = 0f;
                if (to.magnitude < 0.05f) break;
                if (guard > 0 && Time.time > stuckAt) { Nudge(new Vector3(target.x, Feet.y, target.z)); break; } // 서랍 등에 막히면 그 자리로 옮긴다
                float dt = Dt();
                body.Move(to.normalized * Mathf.Min(0.6f * dt, to.magnitude) + Vector3.down * 0.05f);
                look = RotateTowards(look, keepLooking.position, TurnSpeed * dt); player.LookAt(look);
                yield return null;
            }
        }

        // 한 점으로 고개를 돌린다
        static IEnumerable<object> Turn(Vector3 target, float seconds)
        {
            var from = look;
            float t = 0f; Dt();
            while (t < seconds)
            {
                t += Dt();
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                var a = from - Eye; var b = target - Eye;
                look = Eye + Vector3.Slerp(a.normalized, b.normalized, k) * Mathf.Lerp(a.magnitude, b.magnitude, k);
                player.LookAt(look);
                yield return null;
            }
        }

        // 좌우를 천천히 둘러본다
        static IEnumerable<object> LookAround(int times)
        {
            var baseDir = Vector3.ProjectOnPlane(look - Eye, Vector3.up).normalized;
            if (baseDir.sqrMagnitude < 0.01f) baseDir = Vector3.forward;
            for (int n = 0; n < times; n++)
            {
                foreach (var yaw in new[] { -55f, 50f, 0f })
                {
                    var dir = Quaternion.Euler(0, yaw, 0) * baseDir;
                    foreach (var e in Turn(Eye + dir * 4f + Vector3.down * 0.2f, 1.6f)) yield return e;
                    yield return 0.4f;
                }
            }
        }

        static Vector3 RotateTowards(Vector3 current, Vector3 target, float maxDegrees)
        {
            var a = current - Eye; var b = target - Eye;
            var dir = Vector3.RotateTowards(a.normalized, b.normalized, maxDegrees * Mathf.Deg2Rad, 0f);
            return Eye + dir * b.magnitude;
        }

        static void OpenDoorsAhead(Vector3 dir)
        {
            foreach (var hit in Physics.SphereCastAll(Eye + Vector3.down * 0.6f, 0.3f, dir, 1.6f, ~0, QueryTriggerInteraction.Ignore))
            {
                var door = hit.collider.GetComponentInParent<DoorController>();
                if (door != null && !door.IsOpen) door.Open();
            }
        }
    }
}
