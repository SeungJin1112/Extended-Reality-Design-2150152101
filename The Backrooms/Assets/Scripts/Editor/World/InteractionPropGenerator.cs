using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Backrooms.EditorTools.World
{
    // 구역 전환 이벤트에 쓰는 상호작용 프리팹을 코드로 만든다. (Objects/Common/Prefabs)
    // - Keycard        : 집을 수 있는 출입 카드
    // - KeycardCabinet : 서랍 3칸짜리 철제 캐비닛, 가운데 서랍에 Keycard
    // - Elevator       : QA Elevator 칸(문 · 층 버튼 · 표시판) + 승강장(바깥 문 · 문틀) + 카드 리더기 · 조명 · 효과음
    public static class InteractionPropGenerator
    {
        const string Leaf = "Assets/Objects/Common";
        const string Prefabs = Leaf + "/Prefabs";
        const string Signs = Leaf + "/Textures/Generated/Signs";

        public const string KeycardPath = Prefabs + "/Keycard.prefab";
        public const string CabinetPath = Prefabs + "/KeycardCabinet.prefab";
        public const string ElevatorPath = Prefabs + "/Elevator.prefab";
        public const string FadeMaterialPath = Leaf + "/Materials/World/ScreenFadeMaterial.mat";

        static readonly Mesh Cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        static readonly Mesh QuadMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");

        class Mats
        {
            public Material Steel, SteelDark, Black, LedIdle, LedRed, LedGreen, Cabinet, CabinetInner, Paper, CardBody, CardStripe, Fade;
        }

        [MenuItem("Backrooms/8a. Generate Interaction Props", priority = 24)]
        public static void Run()
        {
            foreach (var f in new[] { Prefabs, Signs }) QuestProjectSetup.EnsureFolder(f);
            var m = CreateMaterials();
            GenerateKeycard(m);
            GenerateCabinet(m);
            GenerateElevator(m);
            AssetDatabase.SaveAssets();
            Debug.Log("[Backrooms] 상호작용 프리팹 생성 완료 (Keycard · KeycardCabinet · Elevator)");
        }

        static Mats CreateMaterials() => new Mats
        {
            Steel = WorldAssets.Lit(Leaf, "ElevatorSteelMaterial", new Color(0.62f, 0.64f, 0.65f), smoothness: 0.55f, metallic: 0.45f),
            SteelDark = WorldAssets.Lit(Leaf, "ElevatorSteelDarkMaterial", new Color(0.26f, 0.27f, 0.28f), smoothness: 0.5f, metallic: 0.7f),
            Black = WorldAssets.Lit(Leaf, "ReaderBodyMaterial", new Color(0.035f, 0.035f, 0.04f), smoothness: 0.7f),
            LedIdle = WorldAssets.Unlit(Leaf, "LedDimMaterial", new Color(0.28f, 0.04f, 0.03f)),
            LedRed = WorldAssets.Unlit(Leaf, "LedRedMaterial", new Color(1f, 0.12f, 0.08f)),
            LedGreen = WorldAssets.Unlit(Leaf, "LedGreenMaterial", new Color(0.25f, 1f, 0.4f)),
            Cabinet = WorldAssets.Lit(Leaf, "CabinetPaintMaterial", new Color(0.47f, 0.5f, 0.47f), smoothness: 0.38f, metallic: 0.45f),
            CabinetInner = WorldAssets.Lit(Leaf, "CabinetInnerMaterial", new Color(0.33f, 0.35f, 0.33f), smoothness: 0.3f, metallic: 0.4f),
            Paper = WorldAssets.Lit(Leaf, "PaperStackMaterial", new Color(0.86f, 0.85f, 0.8f), smoothness: 0.1f),
            CardBody = WorldAssets.Lit(Leaf, "KeycardBodyMaterial", new Color(0.93f, 0.93f, 0.9f), smoothness: 0.6f),
            CardStripe = WorldAssets.Lit(Leaf, "KeycardStripeMaterial", new Color(0.12f, 0.42f, 0.55f), smoothness: 0.6f),
            Fade = WorldAssets.Transparent(Leaf, "ScreenFadeMaterial", new Color(0f, 0f, 0f, 0f), unlit: true),
        };

        // ---------------- Keycard ----------------

        static void GenerateKeycard(Mats m)
        {
            var face = SignMaterial("KeycardFace", "SITE-0\n출입 카드  LV.2", new Color(0.93f, 0.93f, 0.9f), new Color(0.1f, 0.14f, 0.16f), new Vector2(1.6f, 1f));
            Save(KeycardPath, "Keycard", root =>
            {
                // 실제 카드(86×54mm)보다 조금 크게 만들어 VR에서 잡기 쉽게 한다.
                const float w = 0.1f, h = 0.064f, t = 0.004f;
                Box(root, "Body", new Vector3(0, 0, 0), new Vector3(w, h, t), m.CardBody);
                Box(root, "Stripe", new Vector3(0, h * 0.36f, 0.0001f), new Vector3(w * 1.001f, h * 0.22f, t * 1.05f), m.CardStripe);
                Quad(root, "Face", new Vector3(0, -h * 0.1f, -t / 2 - 0.0004f), new Vector2(w * 0.9f, h * 0.6f), Vector3.zero, face);
                Quad(root, "Back", new Vector3(0, 0, t / 2 + 0.0004f), new Vector2(w * 0.96f, h * 0.9f), new Vector3(0, 180, 0), m.CardStripe);
                var col = root.AddComponent<BoxCollider>();
                col.size = new Vector3(w + 0.01f, h + 0.01f, 0.02f);
                var body = root.AddComponent<Rigidbody>();
                body.mass = 0.05f;
                body.isKinematic = true;
                var grab = root.AddComponent<XRGrabInteractable>();
                grab.throwOnDetach = true;
                grab.useDynamicAttach = true;
                root.AddComponent<Keycard>();
            });
        }

        // ---------------- Cabinet ----------------

        static void GenerateCabinet(Mats m)
        {
            var keycard = AssetDatabase.LoadAssetAtPath<GameObject>(KeycardPath);
            string[] labels = { "비품", "출입 카드", "문서" };
            var labelMats = new Material[labels.Length];
            for (int i = 0; i < labels.Length; i++)
                labelMats[i] = SignMaterial($"CabinetLabel{i}", labels[i], new Color(0.9f, 0.89f, 0.84f), new Color(0.12f, 0.12f, 0.12f), new Vector2(0.09f, 0.035f));

            Save(CabinetPath, "KeycardCabinet", root =>
            {
                const float W = 0.47f, D = 0.62f, H = 1.02f, T = 0.015f;
                var body = Child(root, "Body");
                Box(body, "SideLeft", new Vector3(-W / 2 + T / 2, H / 2, 0), new Vector3(T, H, D), m.Cabinet);
                Box(body, "SideRight", new Vector3(W / 2 - T / 2, H / 2, 0), new Vector3(T, H, D), m.Cabinet);
                Box(body, "Back", new Vector3(0, H / 2, -D / 2 + T / 2), new Vector3(W, H, T), m.Cabinet);
                Box(body, "Top", new Vector3(0, H - 0.0125f, 0), new Vector3(W + 0.01f, 0.025f, D + 0.01f), m.Cabinet);
                Box(body, "Kick", new Vector3(0, 0.03f, -0.01f), new Vector3(W - 0.01f, 0.06f, D - 0.02f), m.SteelDark);
                foreach (var y in new[] { 0.375f, 0.69f })
                    Box(body, "Rail", new Vector3(0, y, D / 2 - 0.01f), new Vector3(W - 2 * T, 0.018f, 0.02f), m.Cabinet);
                var bodyCol = root.AddComponent<BoxCollider>();
                bodyCol.center = new Vector3(0, H / 2, -0.005f);
                bodyCol.size = new Vector3(W, H, D - 0.01f);

                float[] centers = { 0.22f, 0.535f, 0.85f };
                for (int i = 0; i < 3; i++)
                {
                    var drawer = Child(root, $"Drawer{i + 1}");
                    drawer.transform.localPosition = new Vector3(0, centers[i], 0);
                    var front = Box(drawer, "Front", new Vector3(0, 0, D / 2 - 0.01f), new Vector3(W - 0.04f, 0.29f, 0.02f), m.Cabinet);
                    front.AddComponent<BoxCollider>();
                    Box(drawer, "TrayBottom", new Vector3(0, -0.125f, 0.005f), new Vector3(W - 0.07f, 0.01f, D - 0.06f), m.CabinetInner, collider: true);
                    Box(drawer, "TrayLeft", new Vector3(-(W - 0.07f) / 2, -0.07f, 0.005f), new Vector3(0.01f, 0.11f, D - 0.06f), m.CabinetInner, collider: true);
                    Box(drawer, "TrayRight", new Vector3((W - 0.07f) / 2, -0.07f, 0.005f), new Vector3(0.01f, 0.11f, D - 0.06f), m.CabinetInner, collider: true);
                    Box(drawer, "TrayBack", new Vector3(0, -0.07f, -D / 2 + 0.035f), new Vector3(W - 0.07f, 0.11f, 0.01f), m.CabinetInner, collider: true);
                    Box(drawer, "LabelHolder", new Vector3(0, 0.085f, D / 2 + 0.002f), new Vector3(0.11f, 0.05f, 0.004f), m.Steel);
                    Quad(drawer, "Label", new Vector3(0, 0.085f, D / 2 + 0.0045f), new Vector2(0.09f, 0.035f), new Vector3(0, 180, 0), labelMats[i]);

                    var handle = Child(drawer, "Handle");
                    handle.transform.localPosition = new Vector3(0, 0.02f, D / 2 + 0.02f);
                    Box(handle, "Bar", new Vector3(0, 0, 0.012f), new Vector3(0.15f, 0.018f, 0.014f), m.Steel);
                    foreach (var x in new[] { -0.065f, 0.065f })
                        Box(handle, "Post", new Vector3(x, 0, 0.003f), new Vector3(0.014f, 0.018f, 0.016f), m.Steel);
                    var hc = handle.AddComponent<BoxCollider>();
                    hc.center = new Vector3(0, 0, 0.012f);
                    hc.size = new Vector3(0.2f, 0.07f, 0.07f);
                    handle.AddComponent<XRSimpleInteractable>();
                    var dc = drawer.AddComponent<DrawerController>();
                    dc.handle = handle.transform;
                    dc.travel = 0.42f;

                    // 서랍 안 소품: 위 · 아래 서랍은 서류 뭉치, 가운데 서랍에 출입 카드
                    var y0 = -0.12f;
                    if (i == 1)
                    {
                        Box(drawer, "Papers", new Vector3(-0.1f, y0 + 0.008f, -0.06f), new Vector3(0.21f, 0.012f, 0.3f), m.Paper).transform.localRotation = Quaternion.Euler(0, 6, 0);
                        if (keycard != null)
                        {
                            var card = (GameObject)PrefabUtility.InstantiatePrefab(keycard, drawer.transform);
                            card.transform.localPosition = new Vector3(0.07f, y0 + 0.003f, 0.08f);
                            card.transform.localRotation = Quaternion.Euler(90f, 0f, 12f);
                        }
                    }
                    else
                        for (int s = 0; s < 3; s++)
                            Box(drawer, "Folder", new Vector3(-0.12f + s * 0.12f, y0 + 0.06f, 0f), new Vector3(0.012f, 0.1f, 0.42f), s == 1 ? m.CardStripe : m.Paper);
                }
            });
        }

        // ---------------- Elevator ----------------

        // 외형은 QA Elevator 에셋(Structure/Common/QAElevator, 오예은 구매)을 쓰고, 동작은 ElevatorController가 맡는다.
        // 로컬 원점: 바깥 문 위치(바닥). +Z가 칸 안쪽, +X는 승강장에서 엘리베이터를 바라볼 때 오른쪽.
        // 구역 벽의 문 구멍(약 1.1m)에 문 폭(1.335m)을 맞추려고 모델을 가로로만 줄인다.
        const string QA = "Assets/Structure/Common/QAElevator";
        const string QACab = QA + "/Prefabs/ElevatorMoving/PassengerElevator/PassengerElevator.prefab";
        const string QALanding = QA + "/Prefabs/ElevatorMoving/PassengerElevator/PassengerElevator_outsideDoors.prefab";
        public const float ModelScaleX = 0.82f;
        public const float CabHalfW = 1f * ModelScaleX, CabDepth = 1.92f, CabH = 2.5f, DoorOpening = 1.335f * ModelScaleX;
        public const float CallPanelX = CabHalfW + 0.17f;
        const float LeafTravel = 0.328f; // QA 문 애니메이션의 문짝 1장 이동량

        static void GenerateElevator(Mats m)
        {
            var tapHere = SignMaterial("CardReaderHint", "카드를 대십시오", new Color(0.66f, 0.68f, 0.69f), new Color(0.08f, 0.08f, 0.08f), new Vector2(0.13f, 0.04f));
            PrepareFloorFont();

            Save(ElevatorPath, "Elevator", root =>
            {
                var ctrl = root.AddComponent<ElevatorController>();
                var leaves = new List<Transform>();
                var offsets = new List<Vector3>();

                // --- 칸 (QA PassengerElevator) ---
                var cab = QAModel(root, QACab, "Cabin");
                foreach (var (name, dir) in new[] { ("Doors/DoorInside_L1", 1f), ("Doors/DoorInside_L1/DoorInside_L2", 1f), ("Doors/DoorInside_R1", -1f), ("Doors/DoorInside_R1/DoorInside_R2", -1f) })
                {
                    var t = cab.transform.Find(name);
                    if (t == null) { Debug.LogWarning($"[Backrooms] QA 칸 문짝 없음: {name}"); continue; }
                    leaves.Add(t);
                    offsets.Add(new Vector3(LeafTravel * dir, 0f, 0f));
                }

                var buttons = new List<ElevatorButton>();
                var pressClip = Clip("ElevatorBtn");
                foreach (Transform t in cab.transform)
                {
                    if (!int.TryParse(t.name, out var floor)) continue;
                    // 발광 판(Quad) 콜라이더에 누를 깊이를 준다. (로컬 크기 0.06 → 약 3cm)
                    var box = t.GetComponent<BoxCollider>();
                    if (box == null) box = t.gameObject.AddComponent<BoxCollider>();
                    box.size = new Vector3(1.2f, 1.2f, 0.5f);
                    t.gameObject.AddComponent<XRSimpleInteractable>();
                    var eb = t.gameObject.AddComponent<ElevatorButton>();
                    eb.floorLabel = floor > 0 ? $"B{floor}" : t.name; // 지하 전용 엘리베이터: 1~9 = B1~B9
                    eb.lamp = t.GetComponent<Renderer>();
                    eb.lampOff = null; // 불 꺼짐 = 발광 판 숨김
                    eb.pressDepth = 0.004f;
                    eb.touchRadius = 0.035f;
                    eb.pressClip = pressClip;
                    buttons.Add(eb);
                }
                ctrl.buttons = buttons.OrderBy(b => b.name).ToArray();

                var light = Child(root, "CabinLight").AddComponent<Light>();
                light.transform.localPosition = new Vector3(0, CabH - 0.2f, CabDepth / 2 + 0.04f);
                light.type = LightType.Point;
                light.color = new Color(1f, 0.96f, 0.9f);
                light.intensity = 2.2f;
                light.range = 4f;
                light.shadows = LightShadows.None;
                light.lightmapBakeType = LightmapBakeType.Realtime;
                ctrl.cabinLight = light;
                ctrl.cabinCenter = new Vector3(0, CabH / 2, CabDepth / 2 + 0.04f);
                ctrl.cabinSize = new Vector3(CabHalfW * 2 - 0.1f, CabH, CabDepth - 0.08f);

                // --- 승강장 (QA 바깥 문 + 문틀). 배치할 때 벽 두께만큼 앞으로 당긴다 ---
                var landing = Child(root, "Landing");
                var outside = QAModel(landing, QALanding, "LandingDoors");
                foreach (var (name, dir) in new[] { ("DoorOutside_L1", 1f), ("DoorOutside_L1/DoorOutside_L2", 1f), ("DoorOutside_R1", -1f), ("DoorOutside_R1/DoorOutside_R2", -1f) })
                {
                    var t = outside.transform.Find(name);
                    if (t == null) { Debug.LogWarning($"[Backrooms] QA 바깥 문짝 없음: {name}"); continue; }
                    leaves.Add(t);
                    offsets.Add(new Vector3(LeafTravel * dir, 0f, 0f));
                }
                ctrl.doorLeaves = leaves.ToArray();
                ctrl.doorOffsets = offsets.ToArray();
                ctrl.doorTime = 1.8f;

                var texts = new List<TMP_Text>();
                foreach (var t in cab.GetComponentsInChildren<TMP_Text>(true)) texts.Add(t);
                foreach (var t in outside.GetComponentsInChildren<TMP_Text>(true)) texts.Add(t);
                foreach (var t in texts) { t.text = ""; t.enableWordWrapping = false; }
                ctrl.floorTexts = texts.ToArray();
                ctrl.basementGlyph = "-"; // 디지털 폰트는 B·b가 8처럼 보여서 지하 층을 -3, -4 … 로 표시

                // 바깥 문 · 문틀은 구역의 어두운 조명 아래에 놓이므로, 금속감을 줄인 사본 재질을 쓴다. (원본 QA 재질은 그대로 둔다)
                var landingMat = LandingMaterial();
                if (landingMat != null)
                    foreach (var r in outside.GetComponentsInChildren<Renderer>(true))
                        r.sharedMaterials = r.sharedMaterials.Select(mt => mt != null && mt.name == "Elevator_mtl" ? landingMat : mt).ToArray();
                var up = outside.transform.Find("ArrowUP");
                if (up != null) up.gameObject.SetActive(false);
                var down = outside.transform.Find("ArrowDOWN");
                ctrl.downArrows = down != null ? new[] { down.gameObject } : new GameObject[0];
                ctrl.displayAnchors = new Transform[0];

                Box(landing, "Sill", new Vector3(0, 0.008f, 0.0f), new Vector3(DoorOpening, 0.016f, 0.1f), m.Steel, collider: true);

                // --- 카드 리더기 (문틀 오른쪽 벽) ---
                var call = Child(landing, "CallPanel");
                call.transform.localPosition = new Vector3(CallPanelX, 1.2f, -0.012f);
                Box(call, "Plate", Vector3.zero, new Vector3(0.16f, 0.36f, 0.024f), m.Steel, collider: true);
                var reader = Child(call, "CardReader");
                reader.transform.localPosition = new Vector3(0, 0.04f, -0.038f);
                var trig = reader.AddComponent<BoxCollider>();
                trig.isTrigger = true;
                trig.center = new Vector3(0, 0, -0.04f);
                trig.size = new Vector3(0.16f, 0.2f, 0.14f);
                var readerBody = Box(reader, "Body", new Vector3(0, 0, 0.0f), new Vector3(0.1f, 0.14f, 0.03f), m.Black, collider: true);
                var readerPanel = readerBody.AddComponent<XRSimpleInteractable>();
                Box(reader, "Window", new Vector3(0, -0.015f, -0.0155f), new Vector3(0.07f, 0.05f, 0.002f), m.SteelDark);
                var led = Quad(reader, "Led", new Vector3(0, 0.05f, -0.0158f), new Vector2(0.06f, 0.012f), Vector3.zero, m.LedIdle);
                Quad(call, "Hint", new Vector3(0, -0.12f, -0.0125f), new Vector2(0.13f, 0.04f), Vector3.zero, tapHere);
                var cr = reader.AddComponent<CardReader>();
                cr.elevator = ctrl;
                cr.led = led.GetComponent<Renderer>();
                cr.ledIdle = m.LedIdle;
                cr.ledDenied = m.LedRed;
                cr.ledGranted = m.LedGreen;
                cr.panel = readerPanel;

                // --- 소리 (QA Elevator 효과음) ---
                ctrl.doorAudio = AudioChild(root, "DoorAudio", new Vector3(0, 1.3f, 0.05f), 1f, 1.2f, 16f);
                ctrl.motorAudio = AudioChild(root, "MotorAudio", new Vector3(0, CabH - 0.1f, CabDepth / 2), 0.7f, 1f, 8f);
                ctrl.dingClip = Clip("ElevatorBell");
                ctrl.doorClip = Clip("ElevatorDoors");
                ctrl.doorCloseClip = Clip("ElevatorDoorsClose");
                ctrl.motorClip = Clip("ElevatorMove");
                ctrl.errorClip = Clip("ElevatorError");
            });
        }

        // QA 프리팹을 풀어서(Unpack) 넣고, 이 프로젝트에서 안 쓰는 부분을 걷어 낸다.
        // - 빠진 스크립트(에셋에서 제외된 데모 스크립트), 레거시 Animation, Rigidbody, 큰 트리거
        // - 실시간 조명 8개 · 반사 프로브 (Quest 부담 → CabinLight 1개로 대체), 자체 AudioSource
        static GameObject QAModel(GameObject parent, string path, string name)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (src == null) throw new System.IO.FileNotFoundException("QA Elevator 프리팹이 없어요. feature/elevator-asset 브랜치가 머지됐는지 확인하세요.", path);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // QA 모델은 칸 안쪽이 -Z
            go.transform.localScale = new Vector3(ModelScaleX, 1f, 1f);

            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            foreach (var c in go.GetComponentsInChildren<Component>(true))
            {
                if (c is Animation || c is Light || c is ReflectionProbe || c is AudioSource || (c is Collider col && col.isTrigger) || (c is MeshCollider && c.transform != go.transform))
                    UnityEngine.Object.DestroyImmediate(c);
            }
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(rb);
            foreach (var t in go.GetComponentsInChildren<Transform>(true).Where(t => t != go.transform && t.childCount == 0 && t.GetComponents<Component>().Length == 1).ToList())
                UnityEngine.Object.DestroyImmediate(t.gameObject); // 조명 · 효과음만 있던 빈 오브젝트
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        static Material LandingMaterial()
        {
            var src = AssetDatabase.LoadAssetAtPath<Material>(QA + "/Models/Materials/Elevator_mtl.mat");
            if (src == null) return null;
            var path = Leaf + "/Materials/World/QAElevatorLandingMaterial.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(src); AssetDatabase.CreateAsset(mat, path); }
            else mat.CopyPropertiesFromMaterial(src);
            mat.SetTexture("_MetallicGlossMap", null);
            mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Metallic", 0.25f);
            mat.SetFloat("_Smoothness", 0.55f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // 층 표시 폰트(동적 TMP)에 쓸 글자를 미리 넣어 둔다. 실행 중에 폰트 에셋이 바뀌지 않게.
        static void PrepareFloorFont()
        {
            var font = AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { QA }).Select(g => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault();
            if (font == null) return;
            const string chars = "B0123456789-";
            if (chars.All(c => font.HasCharacter(c))) return;
            font.TryAddCharacters(chars, out var missing);
            if (!string.IsNullOrEmpty(missing)) Debug.LogWarning($"[Backrooms] 층 표시 폰트에 없는 글자: {missing}");
            EditorUtility.SetDirty(font);
            if (font.atlasTexture != null) EditorUtility.SetDirty(font.atlasTexture);
        }

        // ---------------- helpers ----------------

        static void Save(string path, string name, Action<GameObject> build)
        {
            var root = new GameObject(name);
            try
            {
                build(root);
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    r.receiveGI = ReceiveGI.LightProbes;
                    r.lightProbeUsage = LightProbeUsage.BlendProbes;
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        static GameObject Child(GameObject parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            return go;
        }

        static GameObject Box(GameObject parent, string name, Vector3 center, Vector3 size, Material mat, bool collider = false)
        {
            var go = Child(parent, name);
            go.transform.localPosition = center;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = Cube;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collider) go.AddComponent<BoxCollider>();
            return go;
        }

        static GameObject Quad(GameObject parent, string name, Vector3 center, Vector2 size, Vector3 euler, Material mat)
        {
            var go = Child(parent, name);
            go.transform.localPosition = center;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = QuadMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        static AudioSource AudioChild(GameObject parent, string name, Vector3 pos, float blend, float min, float max)
        {
            var go = Child(parent, name);
            go.transform.localPosition = pos;
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = blend;
            a.minDistance = min;
            a.maxDistance = max;
            a.dopplerLevel = 0f;
            a.rolloffMode = AudioRolloffMode.Logarithmic;
            return a;
        }

        static Material SignMaterial(string name, string text, Color background, Color foreground, Vector2 size)
        {
            var tex = SignBaker.Bake($"{Signs}/{name}Sign.png", text, background, foreground, size);
            var mat = WorldAssets.Lit(Leaf, $"{name}SignMaterial", Color.white, tex, smoothness: 0.35f);
            mat.SetTextureScale("_BaseMap", Vector2.one);
            return mat;
        }

        public static AudioClip Clip(string name)
        {
            foreach (var guid in AssetDatabase.FindAssets($"{name} t:AudioClip", new[] { "Assets/Structure", "Assets/Objects" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(path) == name) return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            }
            Debug.LogWarning($"[Backrooms] 오디오 없음: {name}");
            return null;
        }
    }
}
