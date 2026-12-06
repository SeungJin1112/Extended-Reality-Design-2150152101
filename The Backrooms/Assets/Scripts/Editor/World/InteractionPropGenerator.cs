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
        public const string DecoyCabinetPath = Prefabs + "/DecoyCabinet.prefab";
        public const string MonsterBackroomsPath = Prefabs + "/MonsterBackrooms.prefab";
        public const string MonsterParkPath = Prefabs + "/MonsterPark.prefab";
        public const string MonsterPoolPath = Prefabs + "/MonsterPool.prefab";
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
            GenerateCabinet(m, CabinetPath, "KeycardCabinet", true);
            GenerateCabinet(m, DecoyCabinetPath, "DecoyCabinet", false);
            GenerateMonsters();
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
                // 아이템 테두리: 카드보다 조금 큰 상자의 뒷면만 그려(앞면 컬링) 가장자리에 발광 띠가 보이게 한다.
                var outlineMat = WorldAssets.Unlit(Leaf, "KeycardOutlineMaterial", new Color(0.25f, 1f, 0.85f));
                outlineMat.SetFloat("_Cull", 1f);
                EditorUtility.SetDirty(outlineMat);
                var outline = Box(root, "Outline", Vector3.zero, new Vector3(w + 0.009f, h + 0.009f, t + 0.005f), outlineMat);
                var outlineRenderer = outline.GetComponent<MeshRenderer>();
                outlineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                outlineRenderer.receiveShadows = false;
                var glowGo = Child(root, "Glow");
                glowGo.transform.localPosition = new Vector3(0, 0, -0.03f);
                var glow = glowGo.AddComponent<Light>();
                glow.type = LightType.Point;
                glow.color = new Color(0.35f, 1f, 0.85f);
                glow.intensity = 0.35f;
                glow.range = 0.45f;
                glow.shadows = LightShadows.None;
                glow.lightmapBakeType = LightmapBakeType.Realtime;
                var col = root.AddComponent<BoxCollider>();
                col.size = new Vector3(w + 0.01f, h + 0.01f, 0.02f);
                var body = root.AddComponent<Rigidbody>();
                body.mass = 0.05f;
                body.isKinematic = true;
                var grab = root.AddComponent<XRGrabInteractable>();
                grab.throwOnDetach = true;
                grab.useDynamicAttach = true;
                var kc = root.AddComponent<Keycard>();
                kc.outline = outlineRenderer;
                kc.glow = glow;
            });
        }

        // ---------------- Cabinet ----------------

        static void GenerateCabinet(Mats m, string path, string prefabName, bool withCard)
        {
            var keycard = AssetDatabase.LoadAssetAtPath<GameObject>(KeycardPath);
            string[] labels = { "비품", "출입 카드", "문서" };
            var labelMats = new Material[labels.Length];
            for (int i = 0; i < labels.Length; i++)
                labelMats[i] = SignMaterial($"CabinetLabel{i}", labels[i], new Color(0.9f, 0.89f, 0.84f), new Color(0.12f, 0.12f, 0.12f), new Vector2(0.09f, 0.035f));

            Save(path, prefabName, root =>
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
                        if (keycard != null && withCard)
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

        // QA Elevator 버튼 발광 재질은 HDR 발광(2~3배)이 판 전체에 걸려 블룸을 받으면 흰 네모로 보인다.
        // 발광 텍스처(둥근 빛)를 발광 맵으로 써서 버튼 테두리만 은은한 초록으로 빛나게 한 사본을 쓴다.
        static Material ButtonLampMaterial(GameObject cab)
        {
            Material source = null;
            foreach (Transform t in cab.transform)
                if (int.TryParse(t.name, out _) && t.GetComponent<Renderer>() != null) { source = t.GetComponent<Renderer>().sharedMaterial; break; }
            if (source == null) return null;
            const string path = Leaf + "/Materials/World/ElevatorButtonLitMaterial.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(source); AssetDatabase.CreateAsset(mat, path); }
            else mat.CopyPropertiesFromMaterial(source);
            var glowTex = source.GetTexture("_BaseMap");
            mat.SetColor("_BaseColor", new Color(0.35f, 1f, 0.5f, 0.55f));
            mat.SetTexture("_EmissionMap", glowTex);
            mat.SetColor("_EmissionColor", new Color(0.3f, 0.85f, 0.4f) * 0.9f);
            mat.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------------- Monsters (마네킹류 괴물) ----------------

        // 연구원 방호복 인체 리그를 구역마다 다르게 늘이고 · 비틀고 · 얼굴을 바꿔 정적 메시로 구운 "움직이지 않는 괴물".
        // - 백룸   : 2.3m로 길쭉하고 마른 검은 형체. 팔이 무릎까지 내려오고, 까만 머리에 하얀 눈 두 점과 이빨 웃음.
        // - 놀이공원: 줄무늬 옷의 광대 마네킹. 한 손을 들어 흔드는 자세, 하얀 얼굴 · 빨간 입 · 검은 눈구멍 · 주름 칼라 · 고깔모자.
        // - 수영장 : 물에 불은 창백한 몸, 고개를 푹 숙이고, 머리 대신 커다란 고무오리 탈을 썼다.
        enum MonsterKind { Backrooms, Park, Pool }

        // 기본 구(반지름 0.5) 메시. (GetBuiltinResource("Sphere.fbx")는 크기가 다른 메시를 돌려주므로 프리미티브에서 가져온다)
        static Mesh sphereMesh;
        static Mesh SphereMesh
        {
            get
            {
                if (sphereMesh == null)
                {
                    var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    sphereMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                    UnityEngine.Object.DestroyImmediate(tmp);
                }
                return sphereMesh;
            }
        }

        static void GenerateMonsters()
        {
            GenerateMonster(MonsterBackroomsPath, "MonsterBackrooms", MonsterKind.Backrooms);
            GenerateMonster(MonsterParkPath, "MonsterPark", MonsterKind.Park);
            GenerateMonster(MonsterPoolPath, "MonsterPool", MonsterKind.Pool);
        }

        static void GenerateMonster(string prefabPath, string name, MonsterKind kind)
        {
            var path = ZoneKit.FindPrefab("ProtectiveSuit");
            var source = path != null ? AssetDatabase.LoadAssetAtPath<GameObject>(path) : null;
            if (source == null) { Debug.LogWarning("[Backrooms] 괴물: ProtectiveSuit 프리팹 없음"); return; }

            Material skin, skin2;
            float height, thin, armStretch, neckStretch, headR;
            switch (kind)
            {
                case MonsterKind.Backrooms:
                    skin = WorldAssets.Lit(Leaf, "MonsterBackroomsSkinMaterial", new Color(0.075f, 0.07f, 0.06f), smoothness: 0.18f);
                    skin2 = WorldAssets.Lit(Leaf, "MonsterBackroomsJointMaterial", new Color(0.05f, 0.045f, 0.04f), smoothness: 0.1f);
                    height = 2.15f; thin = 0.72f; armStretch = 1.45f; neckStretch = 1.9f; headR = 0.15f;
                    break;
                case MonsterKind.Park:
                    var stripes = ProceduralTextures.Stripes(Leaf + "/Textures/Generated/MonsterClownStripes.png",
                        new Color(0.93f, 0.62f, 0.72f), new Color(0.95f, 0.93f, 0.88f), 10);
                    skin = WorldAssets.Lit(Leaf, "MonsterClownSuitMaterial", Color.white, baseMap: stripes, smoothness: 0.45f);
                    skin2 = WorldAssets.Lit(Leaf, "MonsterClownJointMaterial", new Color(0.55f, 0.82f, 0.74f), smoothness: 0.4f);
                    height = 1.95f; thin = 0.9f; armStretch = 1.2f; neckStretch = 1.5f; headR = 0.15f;
                    break;
                default:
                    skin = WorldAssets.Lit(Leaf, "MonsterPoolSkinMaterial", new Color(0.62f, 0.72f, 0.7f), smoothness: 0.92f);
                    skin2 = WorldAssets.Lit(Leaf, "MonsterPoolJointMaterial", new Color(0.45f, 0.55f, 0.54f), smoothness: 0.85f);
                    height = 1.9f; thin = 1.22f; armStretch = 1.25f; neckStretch = 1.3f; headR = 0.2f;
                    break;
            }

            Save(prefabPath, name, root =>
            {
                var body = Child(root, "Body");
                Vector3 headPos = new Vector3(0f, height - 0.2f, 0f), headUp = Vector3.up, neckPos = new Vector3(0f, height - 0.4f, 0f);
                var suit = (GameObject)PrefabUtility.InstantiatePrefab(source);
                try
                {
                    PrefabUtility.UnpackPrefabInstance(suit, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    suit.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    var anim = suit.GetComponentInChildren<Animator>();
                    // 발끝 방향으로 모델의 정면을 찾아 +Z(얼굴 장식 · 플레이어를 바라보는 방향)에 맞춘다.
                    if (anim != null && anim.isHuman)
                    {
                        var foot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                        var toes = anim.GetBoneTransform(HumanBodyBones.LeftToes);
                        if (foot != null && toes != null)
                        {
                            var f = Vector3.ProjectOnPlane(toes.position - foot.position, Vector3.up);
                            if (f.sqrMagnitude > 1e-6f) suit.transform.rotation = Quaternion.FromToRotation(f.normalized, Vector3.forward);
                            Debug.Log($"[Backrooms] {name}: 모델 정면 {f.normalized}");
                        }
                    }
                    var b = ZoneKit.Bounds(suit);
                    if (b.size.y > 0.01f) suit.transform.localScale *= (height * 0.92f) / b.size.y;

                    if (anim != null && anim.isHuman)
                    {
                        Transform Bone(HumanBodyBones h) => anim.GetBoneTransform(h);
                        void Stretch(HumanBodyBones h, float k) { var t = Bone(h); if (t != null) t.localPosition *= k; }
                        void Aim(HumanBodyBones bone, HumanBodyBones child, Vector3 dir)
                        {
                            var a = Bone(bone);
                            var c = Bone(child);
                            if (a == null || c == null) return;
                            var cur = c.position - a.position;
                            if (cur.sqrMagnitude < 1e-6f) return;
                            a.rotation = Quaternion.FromToRotation(cur, dir.normalized) * a.rotation;
                        }
                        Vector3 up = Vector3.up, down = Vector3.down, fwd = Vector3.forward, right = Vector3.right;

                        // 팔 · 목을 사람 비율보다 길게 늘인다 (어딘가 잘못된 사람 형체)
                        Stretch(HumanBodyBones.LeftLowerArm, armStretch);
                        Stretch(HumanBodyBones.RightLowerArm, armStretch);
                        Stretch(HumanBodyBones.LeftHand, armStretch);
                        Stretch(HumanBodyBones.RightHand, armStretch);
                        Stretch(HumanBodyBones.Head, neckStretch);

                        switch (kind)
                        {
                            case MonsterKind.Backrooms:
                                // 축 늘어진 긴 팔, 고개는 옆으로 크게 꺾였다.
                                Aim(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, down - right * 0.1f);
                                Aim(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, down - right * 0.03f + fwd * 0.06f);
                                Aim(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, down + right * 0.1f);
                                Aim(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, down + right * 0.03f + fwd * 0.06f);
                                Aim(HumanBodyBones.Neck, HumanBodyBones.Head, up + right * 0.45f + fwd * 0.15f);
                                break;
                            case MonsterKind.Park:
                                // 한 손을 들어 손을 흔드는 자세, 다른 팔은 축 처짐. 고개는 갸웃.
                                Aim(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, down - right * 0.12f + fwd * 0.05f);
                                Aim(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, down + fwd * 0.08f);
                                Aim(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, right + up * 0.35f + fwd * 0.1f);
                                Aim(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, up + right * 0.12f + fwd * 0.08f);
                                Aim(HumanBodyBones.Neck, HumanBodyBones.Head, up - right * 0.3f + fwd * 0.08f);
                                break;
                            default:
                                // 물에서 막 걸어 나온 듯 팔은 앞으로 늘어뜨리고, 고개는 푹 숙였다.
                                Aim(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, down - right * 0.08f + fwd * 0.3f);
                                Aim(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, down + fwd * 0.35f);
                                Aim(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, down + right * 0.08f + fwd * 0.3f);
                                Aim(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, down + fwd * 0.35f);
                                Aim(HumanBodyBones.Neck, HumanBodyBones.Head, up + fwd * 0.75f);
                                break;
                        }

                        // 원래 머리(방호 두건)는 점으로 접어 없애고, 그 자리에 구역별 머리를 단다.
                        var head = Bone(HumanBodyBones.Head);
                        var neck = Bone(HumanBodyBones.Neck);
                        if (head != null)
                        {
                            headPos = head.position;
                            if (neck != null) neckPos = neck.position;
                            if (neck != null && (head.position - neck.position).sqrMagnitude > 1e-6f) headUp = (head.position - neck.position).normalized;
                            head.localScale = Vector3.one * 0.01f;
                        }
                    }

                    // 자세를 정적 메시로 굽는다 (스킨 메시는 바운드 · 비용 문제)
                    int n = 0;
                    foreach (var smr in suit.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        var baked = new Mesh();
                        smr.BakeMesh(baked, true);
                        baked.RecalculateBounds();
                        var mesh = WorldAssets.SaveMesh(baked, Leaf, $"{name}Mesh{n}");
                        var part = Child(body, $"Body{n}");
                        part.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                        part.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var mats = new Material[Mathf.Max(1, smr.sharedMaterials.Length)];
                        for (int i = 0; i < mats.Length; i++) mats[i] = i == 0 ? skin : skin2;
                        part.AddComponent<MeshRenderer>().sharedMaterials = mats;
                        n++;
                    }
                    foreach (var mr in suit.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var mf = mr.GetComponent<MeshFilter>();
                        if (mf == null || mf.sharedMesh == null || mr.transform.lossyScale.magnitude < 0.05f) continue;
                        var part = Child(body, $"Body{n++}");
                        part.transform.SetPositionAndRotation(mr.transform.position, mr.transform.rotation);
                        part.transform.localScale = mr.transform.lossyScale;
                        part.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                        part.AddComponent<MeshRenderer>().sharedMaterial = skin;
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(suit); }

                // 몸통 굵기 (백룸: 비쩍 마름, 수영장: 퉁퉁 불음). 머리 위치도 같이 옮긴다.
                body.transform.localScale = new Vector3(thin, 1f, thin);
                headPos = Vector3.Scale(headPos, body.transform.localScale);
                neckPos = Vector3.Scale(neckPos, body.transform.localScale);
                BuildMonsterHead(root, kind, headPos, headUp, headR);
                // 목: 몸통 목 아래에서 머리까지 잇는 가는 기둥 (머리가 떠 보이지 않게)
                var neckLen = Vector3.Distance(neckPos, headPos) + headR * 0.6f;
                var neckGo = WorldAssets.MeshGo("Neck", WorldAssets.SaveMesh(WorldAssets.Cylinder(kind == MonsterKind.Pool ? 0.07f : 0.045f, 1f, 12), Leaf, name + "Neck"),
                    skin, root.transform, neckPos - headUp * 0.08f, Vector3.zero, new Vector3(1f, neckLen + 0.08f, 1f), false);
                neckGo.transform.rotation = Quaternion.FromToRotation(Vector3.up, headUp);

                // 바닥에 발을 붙이고, 부딪힐 수 있는 몸통 콜라이더
                var rs = root.GetComponentsInChildren<Renderer>();
                var bb = new Bounds(Vector3.zero, Vector3.zero);
                if (rs.Length > 0)
                {
                    bb = rs[0].bounds;
                    foreach (var r in rs) bb.Encapsulate(r.bounds);
                    var shift = new Vector3(bb.center.x, bb.min.y, bb.center.z);
                    foreach (Transform c in root.transform) c.position -= shift;
                }
                var cap = root.AddComponent<CapsuleCollider>();
                cap.height = Mathf.Max(1.6f, bb.size.y - 0.1f);
                cap.radius = 0.24f;
                cap.center = new Vector3(0f, cap.height * 0.5f, 0f);
            });
        }

        // 머리 · 얼굴 장식. 얼굴 정면은 +Z (MannequinPresence가 +Z를 플레이어 쪽으로 돌린다)
        static void BuildMonsterHead(GameObject root, MonsterKind kind, Vector3 neckTop, Vector3 up, float r)
        {
            var fwd = Vector3.ProjectOnPlane(Vector3.forward, up).normalized;
            var rot = Quaternion.LookRotation(fwd, up);
            var head = Child(root, "Head");
            head.transform.SetPositionAndRotation(neckTop + up * r * 0.7f, rot);
            var ht = head.transform;

            GameObject Sphere(string n, Material mat, Vector3 pos, Vector3 scale) =>
                WorldAssets.MeshGo(n, SphereMesh, mat, ht, pos, Vector3.zero, scale, false);
            GameObject Cube(string n, Material mat, Vector3 pos, Vector3 euler, Vector3 scale) =>
                WorldAssets.MeshGo(n, InteractionPropGenerator.Cube, mat, ht, pos, euler, scale, false);

            // 머리 표면 위 (x, y) 지점 (머리 반지름 기준 정규 좌표) 에서 살짝 앞으로 나온 위치
            Vector3 Face(float x, float y, float sx, float sy, float lift = 0.004f)
            {
                float z = Mathf.Sqrt(Mathf.Max(0f, 1f - (x / sx) * (x / sx) - (y / sy) * (y / sy)));
                return new Vector3(x * r, y * r, z * r * sx + lift);
            }

            switch (kind)
            {
                case MonsterKind.Backrooms:
                {
                    var black = WorldAssets.Lit(Leaf, "MonsterBackroomsHeadMaterial", new Color(0.02f, 0.02f, 0.02f), smoothness: 0.35f);
                    var white = WorldAssets.Unlit(Leaf, "MonsterBackroomsGlowMaterial", new Color(0.95f, 0.95f, 0.9f));
                    Sphere("Skull", black, Vector3.zero, new Vector3(2f * r, 2.3f * r, 2f * r));
                    // 하얀 눈 두 점
                    foreach (var sx in new[] { -1f, 1f })
                        Sphere("Eye", white, Face(sx * 0.3f, 0.32f + sx * 0.05f, 1f, 1.15f, 0.002f), new Vector3(r * 0.16f, r * 0.16f, r * 0.12f));
                    // 귀까지 찢어진 이빨 웃음
                    for (int i = 0; i < 21; i++)
                    {
                        float t = i / 20f * 2f - 1f;        // -1..1
                        float x = t * 0.86f;
                        float y = -0.3f + 0.42f * t * t;
                        var p = Face(x, y, 1f, 1.15f, 0.006f);
                        var tooth = Cube("Tooth", white, p, new Vector3(0f, Mathf.Asin(Mathf.Clamp(x, -0.95f, 0.95f)) * Mathf.Rad2Deg, Mathf.Atan(0.6f * t) * Mathf.Rad2Deg),
                            new Vector3(r * 0.055f, r * (0.42f - 0.18f * Mathf.Abs(t)), r * 0.08f));
                    }
                    break;
                }
                case MonsterKind.Park:
                {
                    var face = WorldAssets.Lit(Leaf, "MonsterClownFaceMaterial", new Color(0.95f, 0.94f, 0.9f), smoothness: 0.65f);
                    var red = WorldAssets.Lit(Leaf, "MonsterClownRedMaterial", new Color(0.7f, 0.04f, 0.05f), smoothness: 0.75f);
                    var hole = WorldAssets.Unlit(Leaf, "MonsterClownHoleMaterial", new Color(0f, 0f, 0f));
                    var ruff = WorldAssets.Lit(Leaf, "MonsterClownRuffMaterial", new Color(0.97f, 0.9f, 0.93f), smoothness: 0.3f);
                    var hat = WorldAssets.Lit(Leaf, "MonsterClownHatMaterial", Color.white,
                        baseMap: ProceduralTextures.Stripes(Leaf + "/Textures/Generated/MonsterClownHatStripes.png", new Color(0.55f, 0.82f, 0.74f), new Color(0.95f, 0.93f, 0.88f), 6), smoothness: 0.3f);
                    Sphere("Face", face, Vector3.zero, new Vector3(2f * r, 2.2f * r, 2f * r));
                    // 깊고 검은 눈구멍 (빛을 안 받는다)
                    foreach (var sx in new[] { -1f, 1f })
                        Sphere("EyeHole", hole, Face(sx * 0.34f, 0.22f, 1f, 1.1f, 0.003f), new Vector3(r * 0.4f, r * 0.55f, r * 0.12f));
                    Sphere("Nose", red, Face(0f, -0.05f, 1f, 1.1f, 0.01f), Vector3.one * r * 0.34f);
                    // 볼까지 올라간 빨간 입
                    for (int i = 0; i < 13; i++)
                    {
                        float t = i / 12f * 2f - 1f;
                        float x = t * 0.66f;
                        float y = -0.42f + 0.34f * t * t;
                        Sphere("Lip", red, Face(x, y, 1f, 1.1f, 0.004f), new Vector3(r * 0.22f, r * 0.17f, r * 0.08f));
                    }
                    // 주름 칼라 (목 아래), 고깔모자 + 방울
                    var ruffGo = WorldAssets.MeshGo("Ruff", WorldAssets.SaveMesh(WorldAssets.Torus(r * 1.05f, r * 0.32f, 24, 8), Leaf, "MonsterClownRuff"),
                        ruff, ht, new Vector3(0f, -r * 1.25f, 0f), Vector3.zero, new Vector3(1f, 0.6f, 1f), false);
                    var cone = WorldAssets.SaveMesh(WorldAssets.Cone(r * 0.6f, r * 2.2f, 20), Leaf, "MonsterClownHat");
                    var hatGo = WorldAssets.MeshGo("Hat", cone, hat, ht, new Vector3(r * 0.25f, r * 0.85f, -r * 0.1f), new Vector3(0f, 0f, -16f), Vector3.one, false);
                    Sphere("Pompom", red, new Vector3(r * 0.25f, r * 0.85f, -r * 0.1f) + Quaternion.Euler(0f, 0f, -16f) * Vector3.up * r * 2.2f, Vector3.one * r * 0.35f);
                    break;
                }
                default:
                {
                    // 커다란 고무오리 탈. 눈은 까맣게 비어 있다.
                    var duckPath = ZoneKit.FindPrefab("RubberDuckToy");
                    var duck = duckPath != null ? AssetDatabase.LoadAssetAtPath<GameObject>(duckPath) : null;
                    if (duck != null)
                    {
                        var go = (GameObject)PrefabUtility.InstantiatePrefab(duck);
                        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                        foreach (var c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                        foreach (var c in go.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(c);
                        foreach (var c in go.GetComponentsInChildren<MonoBehaviour>(true)) UnityEngine.Object.DestroyImmediate(c);
                        go.transform.SetParent(ht, false);
                        go.transform.localRotation = Quaternion.Euler(18f, 0f, 22f); // 고개를 갸웃하게 꺾은 탈
                        go.transform.localPosition = Vector3.zero;
                        var db = ZoneKit.Bounds(go);
                        float k = (r * 3.6f) / Mathf.Max(0.01f, Mathf.Max(db.size.x, db.size.y, db.size.z));
                        go.transform.localScale *= k;
                        db = ZoneKit.Bounds(go);
                        go.transform.position += ht.position - db.center + up * r * 0.25f;
                        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
                    }
                    else
                    {
                        var yellow = WorldAssets.Lit(Leaf, "MonsterPoolDuckMaterial", new Color(0.95f, 0.8f, 0.15f), smoothness: 0.8f);
                        Sphere("DuckHead", yellow, Vector3.zero, Vector3.one * r * 2.4f);
                    }
                    break;
                }
            }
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
                var lampMat = ButtonLampMaterial(cab);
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
                    if (lampMat != null && eb.lamp != null) eb.lamp.sharedMaterial = lampMat;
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
                // 디지털 폰트의 B는 8과 같아 보여서, 같은 폰트의 "6"에서 윗획을 지운 7세그먼트 b 스프라이트로 B3, B4 … 를 표시
                ElevatorFloorGlyph.Build();
                ctrl.basementGlyph = ElevatorFloorGlyph.Tag;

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
