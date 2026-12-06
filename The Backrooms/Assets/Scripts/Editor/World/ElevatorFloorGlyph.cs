using System.Collections.Generic;
using System.IO;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;

namespace Backrooms.EditorTools.World
{
    // 엘리베이터 층 표시판의 지하 표시 "b".
    // 디지털 폰트(digital-dream)는 B·b를 8과 똑같이 그려서, 같은 폰트의 "6"에서 윗획만 지운 7세그먼트 b 이미지를 쓴다.
    // 이 이미지를 TMP 스프라이트 에셋(Resources/Sprite Assets/ElevatorSegments)으로 만들고,
    // 숫자 "6"과 같은 크기 · 위치 정보를 넣어 숫자 옆에 놓아도 크기와 굵기가 맞게 한다.
    // 사용: <sprite="ElevatorSegments" name="b">  (색은 스프라이트 재질에 고정: 표시판 글자색 × 폰트 밝기)
    public static class ElevatorFloorGlyph
    {
        public const string AssetName = "ElevatorSegments";
        public const string Tag = "<sprite=\"" + AssetName + "\" name=\"b\">";
        const string TexturePath = "Assets/Objects/Common/Textures/Generated/ElevatorSegmentB.png";
        const string AssetDir = "Assets/Objects/Common/Resources/Sprite Assets";
        const string AssetPath = AssetDir + "/" + AssetName + ".asset";
        const string FontPath = "Assets/Structure/Common/QAElevator/Textures/Elevator/digital-dream.fat-narrow SDF.asset";
        const int Pad = 4; // 이미지 가장자리 여백(px)
        static readonly Color DisplayColor = new Color(0.36f, 1f, 0.03f, 1f); // QA 표시판 글자색 (칸 안 · 승강장 평균)

        public static void Build()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(TexturePath);
            if (importer == null) { Debug.LogError($"[Backrooms] 표시판 b 이미지 없음: {TexturePath}"); return; }
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);

            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null || !font.characterLookupTable.TryGetValue('6', out var six))
            { Debug.LogError("[Backrooms] 디지털 폰트의 '6' 글리프를 찾지 못함"); return; }

            Directory.CreateDirectory(AssetDir);
            var asset = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(AssetPath);
            bool created = asset == null;
            if (created) asset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();

            // 폰트와 같은 face 정보를 쓰면 스프라이트 크기가 글자 크기 공식과 똑같이 계산된다.
            typeof(TMP_SpriteAsset).GetField("m_FaceInfo", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(asset, font.faceInfo);
            asset.spriteSheet = tex;

            var m = six.glyph.metrics;
            var rect = new GlyphRect(Pad, Pad, tex.width - Pad * 2, tex.height - Pad * 2);
            var glyph = new TMP_SpriteGlyph(0, new GlyphMetrics(m.width, m.height, m.horizontalBearingX, m.horizontalBearingY, m.horizontalAdvance), rect, 1f, 0);
            var character = new TMP_SpriteCharacter(0xE000, glyph) { name = "b" };
            asset.spriteGlyphTable.Clear();
            asset.spriteGlyphTable.Add(glyph);
            asset.spriteCharacterTable.Clear();
            asset.spriteCharacterTable.Add(character);

            if (asset.material == null)
            {
                var mat = new Material(Shader.Find("TextMeshPro/Sprite")) { name = AssetName + " Material" };
                asset.material = mat;
            }
            asset.material.SetTexture(ShaderUtilities.ID_MainTex, tex);
            // 숫자는 글자색(초록) × 폰트 재질의 밝기(Face Color, HDR)로 빛나 보이므로, b 재질에 같은 색을 곱해 둔다.
            var face = font.material != null && font.material.HasProperty(ShaderUtilities.ID_FaceColor) ? font.material.GetColor(ShaderUtilities.ID_FaceColor) : Color.white;
            asset.material.SetColor("_Color", face * DisplayColor);
            typeof(TMP_SpriteAsset).GetField("m_Version", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(asset, "1.1.0");

            if (created)
            {
                AssetDatabase.CreateAsset(asset, AssetPath);
                AssetDatabase.AddObjectToAsset(asset.material, asset);
            }
            asset.UpdateLookupTables();
            EditorUtility.SetDirty(asset);
            EditorUtility.SetDirty(asset.material);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Backrooms] 표시판 b 스프라이트 준비 완료 ({tex.width}x{tex.height}, 글리프 {m.width}x{m.height})");
        }
    }
}
