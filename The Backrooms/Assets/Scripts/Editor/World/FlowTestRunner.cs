using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Backrooms.EditorTools.World
{
    // 전체 진행 자동 점검 (Play 모드, 데스크톱 조작 경로)
    // 구역마다: 리더기(카드 없음 → 거부 · 안내 자막) → 캐비닛 서랍 열기 → 카드 집기 → 리더기에 카드 대기
    //          → 문 열림 → 칸 밖/틀린 층 버튼 무시 확인 → 칸 안에서 목표 층 → 다음 구역 도착 · 이전 구역 비활성화
    // 마지막 구역: 엔딩 지점 진입 → 무전 · 소등 · 타이틀
    // 결과: Temp/FlowTest/FlowReport.txt + 단계별 스크린샷 (BACKROOMS_REPORT_DIR로 위치 변경 가능)
    [InitializeOnLoad]
    public static class FlowTestRunner
    {
        const string KeyPending = "Backrooms.Flow.Pending";
        const string KeyExit = "Backrooms.Flow.Exit";
        static string OutDir => Path.Combine(Environment.GetEnvironmentVariable("BACKROOMS_REPORT_DIR") ?? Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "", "Temp"), "FlowTest");

        class Wait
        {
            public Func<bool> Until;
            public float Timeout;
        }

        static IEnumerator routine;
        static float resumeAt, deadline;
        static Func<bool> condition;
        static StringBuilder report;
        static int fails, shotIndex;
        static float startedAt = -1f;

        static FlowTestRunner() => EditorApplication.update += Tick;

        [MenuItem("Backrooms/8c. Run Flow Test (Play)", priority = 27)]
        public static void Run()
        {
            if (EditorApplication.isPlaying) return;
            BackroomsWorldBuilder.OpenWorld();
            Directory.CreateDirectory(OutDir);
            foreach (var f in Directory.GetFiles(OutDir)) File.Delete(f);
            SessionState.SetBool(KeyPending, true);
            SessionState.EraseInt(KeyExit);
            EditorApplication.EnterPlaymode();
        }

        // 배치 모드: 이벤트 적용 → 동선 점검 → 진행 테스트 → 종료
        public static void BatchAll()
        {
            try
            {
                ZoneEvents.ApplyToScenes();
                RouteValidator.Run();
                Run();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying)
            {
                int code = SessionState.GetInt(KeyExit, -1);
                if (code >= 0 && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    SessionState.EraseInt(KeyExit);
                    Debug.Log($"[Backrooms] 진행 테스트 종료 (code {code})");
                    if (Application.isBatchMode) EditorApplication.Exit(code);
                }
                return;
            }
            if (!SessionState.GetBool(KeyPending, false)) return;

            if (routine == null)
            {
                if (startedAt < 0f) startedAt = Time.realtimeSinceStartup;
                if (Time.realtimeSinceStartup - startedAt < 3f) return;
                report = new StringBuilder();
                fails = 0;
                shotIndex = 0;
                routine = Flow();
                resumeAt = 0f;
                condition = null;
            }

            if (Time.time < resumeAt) return;
            if (condition != null)
            {
                if (!condition() && Time.time < deadline) return;
                condition = null;
            }
            try
            {
                if (!routine.MoveNext()) { Finish(); return; }
                switch (routine.Current)
                {
                    case float seconds: resumeAt = Time.time + seconds; break;
                    case Wait w: condition = w.Until; deadline = Time.time + w.Timeout; break;
                }
            }
            catch (Exception e)
            {
                report.AppendLine($"EXCEPTION {e}");
                fails++;
                Finish();
            }
        }

        static void Finish()
        {
            report.AppendLine(fails == 0 ? "RESULT PASS" : $"RESULT FAIL ({fails})");
            Directory.CreateDirectory(OutDir);
            File.WriteAllText(Path.Combine(OutDir, "FlowReport.txt"), report.ToString(), new UTF8Encoding(false));
            Debug.Log($"[Backrooms] 진행 테스트 {(fails == 0 ? "통과" : $"실패 {fails}건")}\n{report}");
            routine = null;
            startedAt = -1f;
            SessionState.EraseBool(KeyPending);
            SessionState.SetInt(KeyExit, fails == 0 ? 0 : 1);
            EditorApplication.ExitPlaymode();
        }

        static void Check(bool ok, string label)
        {
            report.AppendLine($"{(ok ? "PASS" : "FAIL")} {label}");
            if (!ok) fails++;
        }

        static Wait Until(Func<bool> cond, float timeout) => new Wait { Until = cond, Timeout = timeout };

        // ---------------- 시나리오 ----------------

        static IEnumerator Flow()
        {
            var director = ZoneDirector.Instance;
            Check(director != null, "ZoneDirector 존재");
            if (director == null) yield break;
            yield return Until(() => director.Zones.Count >= ZoneEvents.Order.Length, 15f);
            Check(director.Zones.Count == ZoneEvents.Order.Length, $"구역 등록 {director.Zones.Count}/{ZoneEvents.Order.Length}");
            var player = UnityEngine.Object.FindObjectOfType<DesktopPlayerControls>();
            Check(player != null && player.enabled, "데스크톱 조작 활성 (XR 기기 없음)");
            if (player == null) yield break;
            var startCam = Camera.main;
            bool grounded = startCam != null && Physics.Raycast(startCam.transform.position, Vector3.down, out var ground, 3f, ~0, QueryTriggerInteraction.Ignore);
            Check(grounded, $"시작 위치 아래 바닥 ({(startCam != null ? startCam.transform.position.ToString("F1") : "카메라 없음")})");
            Check(ScreenFader.Instance != null, "ScreenFader 존재");
            Check(UnityEngine.Object.FindObjectOfType<PlayerFootsteps>() != null, "PlayerFootsteps 존재");
            yield return 1f;

            for (int i = 0; i < ZoneEvents.Order.Length; i++)
            {
                var zone = ZoneEvents.Order[i];
                yield return Until(() => director.CurrentZone == zone, 5f);
                var root = director.Zone(zone);
                Check(director.CurrentZone == zone && root != null && root.activeInHierarchy, $"[{zone}] 현재 구역");
                if (root == null) yield break;
                int active = director.Zones.Values.Count(z => z != null && z.activeSelf);
                Check(active == 1, $"[{zone}] 켜진 구역 수 {active}");
                var za = root.GetComponent<ZoneAudio>();
                Check(za != null && za.music.Length > 0 && za.music.All(m => m.clip != null), $"[{zone}] 구역 배경음 {za?.music.Length}개");
                Check(root.GetComponentsInChildren<AmbientEmitter>().Length > 0, $"[{zone}] 3D 음원 {root.GetComponentsInChildren<AmbientEmitter>().Length}개");

                if (i == ZoneEvents.Order.Length - 1)
                {
                    var ending = root.GetComponentInChildren<EndingSequence>();
                    Check(ending != null, $"[{zone}] 엔딩 트리거");
                    if (ending == null) yield break;
                    var ep = ending.transform.position;
                    Check(!root.GetComponentsInChildren<Transform>(true).Any(t => t.name == "ExitDoor"), $"[{zone}] 마지막 맵: 바깥으로 떨어지는 문 없음");
                    Teleport(Flat(ep, root), Vector3.left);
                    yield return 0.6f;
                    Shot("EndingApproach", 0f);
                    Check(ending.Waiting && !ending.Started, $"[{zone}] Level 0에 들어서도 바로 끝나지 않음 ({ending.delay:0}s 대기)");
                    yield return Until(() => ending.Started, ending.delay + 3f);
                    Check(ending.Started, $"[{zone}] 일정 시간 뒤 엔딩 시작");
                    if (!ending.Started) ending.Begin();
                    yield return 3.2f;
                    Shot("EndingRadio", 0f);
                    yield return 9f;
                    Shot("EndingResigned", 0f);
                    var endAudio = root.GetComponent<ZoneAudio>();
                    Check(endAudio == null || endAudio.master < 0.05f, $"[{zone}] 엔딩 중 배경음 잦아듦");
                    yield return 10f;
                    Shot("EndingLightsOut", 0f);
                    yield return Until(() => Camera.main != null && Camera.main.cullingMask == 1 << 5, 25f);
                    yield return 3f;
                    Shot("EndingTitle", 0f);
                    Check(Camera.main != null && Camera.main.cullingMask == 1 << 5, $"[{zone}] 타이틀 화면");
                    yield break;
                }

                // 괴물과 마주침: 효과음 + 배경음 전환, 잠시 뒤 원래 배경음으로
                if (za != null && za.encounterMusic.Length > 0)
                {
                    float hold = za.encounterHold;
                    za.encounterHold = 1.5f;
                    var normal = za.GetComponents<AudioSource>().Where(s => za.music.Any(m => m.clip == s.clip) && s.isPlaying).ToList();
                    yield return 4.5f; // 구역 배경음 fadeIn
                    float before = normal.Sum(s => s.volume);
                    ZoneAudio.Encounter();
                    yield return za.encounterIn + 0.3f;
                    var enc = za.GetComponents<AudioSource>().Where(s => za.encounterMusic.Any(m => m.clip == s.clip)).ToList();
                    Check(za.InEncounter && enc.Count > 0 && enc.All(s => s.isPlaying && s.volume > 0.05f) && normal.Sum(s => s.volume) < before * 0.3f,
                        $"[{zone}] 괴물과 마주침 → 효과음 + 배경음 전환 ({string.Join("/", za.encounterMusic.Select(m => m.clip?.name))})");
                    yield return za.encounterHold + za.encounterOut + 0.6f;
                    Check(!za.InEncounter && enc.All(s => !s.isPlaying) && normal.Sum(s => s.volume) > before * 0.9f, $"[{zone}] 잠시 뒤 원래 배경음으로");
                    za.encounterHold = hold;
                }

                // 지나온 통로 봉인: 연구 거점은 노란 방에 들어서면 흔들리며 구멍이 벽으로, Level 0은 도착 엘리베이터에서 멀어져 등을 돌리면 벽으로.
                foreach (var seal in root.GetComponentsInChildren<PassageSeal>())
                {
                    var wall = seal.show.FirstOrDefault();
                    if (wall == null) continue;
                    var at = seal.passage != null ? seal.passage : wall.transform; // 통로 자리 (벽은 벽면 전체라 가운데가 다르다)
                    var into = at.forward; // 방 쪽
                    if (seal.shake)
                    {
                        Teleport(Flat(at.position + into * 0.6f, root), into);
                        yield return 0.3f;
                        Check(!seal.Sealed, $"[{zone}] 구멍 바로 앞에서는 아직 안 막힘");
                        Teleport(Flat(at.position + into * 2.5f, root), -into);
                        yield return seal.shakeDuration * seal.swapAt + 0.4f; // 흔들리는 도중(swapAt)에 바뀐다
                        Check(seal.Sealed && wall.activeInHierarchy, $"[{zone}] 노란 방에 들어서면 흔들리며 구멍이 벽으로");
                        Shot($"{i}_S_Sealed", 4f);
                        yield return seal.shakeDuration + 0.3f;
                        var offset = UnityEngine.Object.FindObjectOfType<Unity.XR.CoreUtils.XROrigin>()?.CameraFloorOffsetObject;
                        Check(offset == null || new Vector2(offset.transform.localPosition.x, offset.transform.localPosition.z).magnitude < 1e-4f, $"[{zone}] 흔들림 뒤 시점 원위치");
                        if (seal.afterLines != null && seal.afterLines.Length > 0)
                        {
                            yield return seal.afterDelay + 0.8f;
                            var body = (UnityEngine.UI.Text)typeof(NarrationSubtitles).GetField("bodyText", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(NarrationSubtitles.Instance);
                            Check(body != null && body.text == seal.afterLines[0].text, $"[{zone}] 막힌 뒤 주인공 혼잣말 ({body?.text})");
                        }
                    }
                    else
                    {
                        var hidden = seal.hide.FirstOrDefault();
                        Teleport(Flat(at.position + into * 5f, root), -into);
                        yield return 0.5f;
                        Check(!seal.Sealed && hidden != null && hidden.activeInHierarchy, $"[{zone}] 엘리베이터를 보고 있으면 그대로");
                        Teleport(Flat(at.position + into * 5f, root), into);
                        yield return 0.5f;
                        Check(seal.Sealed && wall.activeInHierarchy && hidden != null && !hidden.activeInHierarchy, $"[{zone}] 등을 돌리면 엘리베이터가 사라지고 벽으로");
                        Teleport(Flat(at.position + into * 3f, root), -into);
                        yield return 0.4f;
                        Shot($"{i}_S_Sealed", 4f);
                    }
                }

                var dep = root.GetComponentsInChildren<ElevatorController>().FirstOrDefault(e => e.role == ElevatorController.Role.Departure);
                var cab = root.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "KeycardCabinet");
                Check(dep != null && cab != null, $"[{zone}] 출발 엘리베이터 · 캐비닛");
                if (dep == null || cab == null) yield break;
                var reader = dep.GetComponentInChildren<CardReader>();
                var landing = dep.transform.Find("Landing");
                var fwd = dep.transform.forward;

                // 1) 카드 없이 리더기를 손으로 만지기 → 거부
                var readerBody = reader.transform.Find("Body");
                Teleport(Flat(readerBody.position - fwd * 0.55f, root), fwd);
                yield return 0.6f;
                Shot($"{i}_1_Landing", 8f);
                player.LookAt(readerBody.position);
                yield return 0.1f;
                Check(player.AimedTarget == reader && player.AimedInReach, $"[{zone}] 리더기 조준 ({player.AimedTarget?.name})");
                player.SimulatePress(true);
                yield return 0.5f;
                player.SimulatePress(false);
                yield return 0.6f;
                Check(!reader.Granted && !dep.Unlocked, $"[{zone}] 카드 없이 리더기 → 거부");
                Shot($"{i}_2_ReaderDenied", 8f);

                // 2) 캐비닛 서랍 손잡이를 잡고 뒤로 물러나 당기기
                var drawer = cab.Find("Drawer2").GetComponent<DrawerController>();
                Teleport(Flat(cab.position + cab.forward * 0.85f, root), -cab.forward);
                yield return 0.5f;
                Shot($"{i}_3_Cabinet", 32f);
                player.LookAt(drawer.handle.position);
                yield return 0.1f;
                Check(player.AimedTarget == drawer && player.AimedInReach, $"[{zone}] 손잡이 조준 ({player.AimedTarget?.name})");
                player.SimulatePress(true);
                yield return 0.2f;
                Check(player.IsGrabbing, $"[{zone}] 손잡이 잡기");
                Teleport(Flat(cab.position + cab.forward * 1.4f, root), -cab.forward);
                yield return Until(() => drawer.Openness > 0.95f, 3f);
                player.SimulatePress(false);
                Check(drawer.IsOpen, $"[{zone}] 서랍 당겨서 열림 ({drawer.Openness:0.00})");
                yield return 0.3f;
                var card = drawer.GetComponentInChildren<Keycard>();
                Check(card != null, $"[{zone}] 서랍 안 카드");
                if (card == null) yield break;
                Check(card.outline != null && card.outline.enabled, $"[{zone}] 카드 테두리 발광");
                Teleport(Flat(cab.position + cab.forward * 1.05f, root), -cab.forward);
                yield return 0.3f;
                Shot($"{i}_4_DrawerOpen", 45f);

                // 3) 손을 뻗어 카드 집기 (팔 길이 밖이면 실패해야 한다)
                Teleport(Flat(cab.position + cab.forward * 3f, root), -cab.forward);
                yield return 0.2f;
                player.LookAt(card.transform.position);
                yield return 0.1f;
                Check(!player.AimedInReach, $"[{zone}] 3m 밖에서는 손이 닿지 않음");
                Teleport(Flat(cab.position + cab.forward * 0.95f, root), -cab.forward);
                yield return 0.2f;
                // 낮은 서랍의 카드는 서서는 손이 닿지 않으므로, 실제 플레이처럼 웅크린 뒤(C) 손을 뻗는다.
                bool low = card.transform.position.y < player.transform.position.y + 0.6f;
                if (low)
                {
                    player.SimulateCrouch(true);
                    yield return 0.8f;
                }
                player.LookAt(card.transform.position);
                yield return 0.1f;
                float cardDist = Vector3.Distance(Camera.main.transform.position, card.transform.position);
                Check(player.AimedTarget == card && player.AimedInReach, $"[{zone}] 카드 조준 ({player.AimedTarget?.name}, {cardDist:0.00}m/{player.armReach:0.00}m{(low ? ", 웅크림" : "")})");
                player.SimulatePress(true);
                yield return 0.5f;
                player.SimulatePress(false);
                yield return 0.3f;
                if (low)
                {
                    player.SimulateCrouch(false);
                    yield return 0.8f;
                }
                Check(card.Taken && player.Held == card, $"[{zone}] 카드 집기");
                Shot($"{i}_5_HoldingCard", 12f);

                // 4) 카드를 든 손을 리더기에 직접 가져다 대기 (감지 영역 트리거)
                Teleport(Flat(readerBody.position - fwd * 0.6f, root), fwd);
                yield return 0.4f;
                player.LookAt(readerBody.position);
                yield return 0.1f;
                player.SimulatePress(true);
                yield return Until(() => reader.Granted, 2.5f);
                player.SimulatePress(false);
                Check(reader.Granted, $"[{zone}] 카드를 리더기에 대기 → 승인");
                if (!reader.Granted) reader.Grant();
                yield return Until(() => dep.DoorsOpen, 6f);
                Check(dep.DoorsOpen, $"[{zone}] 엘리베이터 문 열림");
                yield return 0.3f;
                Teleport(landing.position - fwd * 1.6f, fwd);
                yield return 0.3f;
                Shot($"{i}_6_DoorsOpen", 6f);

                // 5) 칸 밖에서 버튼 → 무시
                var target = dep.buttons.First(b => b.isTarget);
                var wrong = dep.buttons.First(b => !b.isTarget);
                target.Press();
                yield return 1f;
                Check(!dep.Busy && director.CurrentZone == zone, $"[{zone}] 칸 밖에서 버튼 → 출발 안 함");

                // 6) 칸 안: 손가락으로 틀린 층 → 무시, 목표 층 → 출발
                Teleport(dep.transform.TransformPoint(new Vector3(-0.15f, 0f, dep.cabinCenter.z + 0.2f)), -fwd - dep.transform.right * 0.9f);
                yield return 0.8f;
                Check(dep.PlayerInside(), $"[{zone}] 칸 안 판정");
                player.LookAt(wrong.transform.position);
                yield return 0.1f;
                Check(player.AimedTarget == wrong && player.AimedInReach, $"[{zone}] 버튼 조준 ({player.AimedTarget?.name})");
                player.SimulatePress(true);
                yield return 0.4f;
                player.SimulatePress(false);
                yield return 0.8f;
                Check(!dep.Busy, $"[{zone}] 틀린 층 버튼 → 출발 안 함");
                player.LookAt(target.transform.position);
                yield return 0.1f;
                player.SimulatePress(true);
                yield return 0.4f;
                player.SimulatePress(false);
                yield return Until(() => dep.Busy, 2f);
                Check(dep.Busy, $"[{zone}] 목표 층 버튼 손으로 누름 → 출발");
                if (!dep.Busy) target.Press();
                yield return 0.8f;
                Shot($"{i}_7_Departing", 14f);
                var next = ZoneEvents.Order[i + 1];
                yield return Until(() => director.CurrentZone == next, 15f);
                Check(director.CurrentZone == next, $"[{zone}] → {next} 이동");
                var nextRoot = director.Zone(next);
                var arrival = nextRoot != null ? nextRoot.GetComponentsInChildren<ElevatorController>().FirstOrDefault(e => e.role == ElevatorController.Role.Arrival) : null;
                Check(arrival != null && arrival.PlayerInside(), $"[{next}] 도착 엘리베이터 안에 도착");
                Check(!root.activeSelf, $"[{zone}] 이전 구역 비활성화");
                Check(card == null, $"[{zone}] 사용한 카드 정리");
                if (arrival != null)
                {
                    yield return Until(() => arrival.DoorsOpen, 10f);
                    Check(arrival.DoorsOpen, $"[{next}] 도착 문 열림");
                    yield return 0.6f;
                    Check(ScreenFader.Instance == null || ScreenFader.Instance.Alpha < 0.05f, $"[{next}] 화면 복귀");
                    Teleport(arrival.transform.TransformPoint(new Vector3(0f, 0f, arrival.cabinCenter.z + 0.3f)), -arrival.transform.forward);
                    yield return 0.4f;
                    Shot($"{i + 1}_0_Arrival", 4f);
                }
            }
        }

        // ---------------- helpers ----------------

        static Transform marker;

        // 바닥 높이로 내린 위치 (계단 · 단차가 있는 구역 대비)
        static Vector3 Flat(Vector3 p, GameObject root)
        {
            var from = new Vector3(p.x, root.transform.position.y + 2f, p.z);
            foreach (var hit in Physics.RaycastAll(from, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            {
                if (hit.collider.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() != null) continue;
                if (hit.collider.attachedRigidbody != null && !hit.collider.attachedRigidbody.isKinematic) continue;
                return hit.point;
            }
            return new Vector3(p.x, root.transform.position.y, p.z);
        }

        static void Teleport(Vector3 floorPos, Vector3 forward)
        {
            if (marker == null) marker = new GameObject("FlowTestMarker").transform;
            forward.y = 0f;
            marker.SetPositionAndRotation(floorPos, Quaternion.LookRotation(forward.normalized));
            ZoneDirector.MovePlayer(null, marker);
        }

        // 플레이어 카메라 위치에서 pitch만큼 내려다본 장면을 저장 (데스크톱 조작이 카메라 pitch를 매 프레임 덮어쓰므로 별도 카메라 사용)
        static void Shot(string label, float pitch)
        {
            var main = Camera.main;
            if (main == null) return;
            var go = new GameObject("FlowShotCamera");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(main);
            cam.stereoTargetEye = StereoTargetEyeMask.None;
            go.transform.SetPositionAndRotation(main.transform.position, main.transform.rotation * Quaternion.Euler(pitch, 0f, 0f));
            cam.fieldOfView = 75f;
            cam.nearClipPlane = 0.03f;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            var rt = new RenderTexture(1280, 720, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            Directory.CreateDirectory(OutDir);
            File.WriteAllBytes(Path.Combine(OutDir, $"{shotIndex++:00}_{label}.png"), tex.EncodeToPNG());
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(go);
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
