using System.IO;
using Lanefront.Presentation;
using Lanefront.Sim;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Lanefront.App.Editor
{
    /// <summary>Renders 256x256 studio 3D portraits of the actual miniature troop models into battle card icons.</summary>
    public static class UnitCardIconRenderer
    {
        const int IconSize = 256;

        /// <summary>Renders defId's real 3D model onto a beveled Clash backdrop PNG if GPU rendering is available.</summary>
        public static bool TryRenderModelIcon(string assetPath, byte defId, Color bgTop, Color bgBot, Color ink)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                return false;
            }

            Scene previewScene = EditorSceneManager.NewPreviewScene();
            if (!previewScene.IsValid())
            {
                return false;
            }

            RenderTexture rt = null;
            Texture2D cutout = null;
            Texture2D finalTex = null;

            var stageRoot = new GameObject("IconStudioStage");
            var camGo = new GameObject("StudioCamera");
            var keyGo = new GameObject("KeyLight");
            var rimGo = new GameObject("RimLight");

            try
            {
                EditorSceneManager.MoveGameObjectToScene(stageRoot, previewScene);
                EditorSceneManager.MoveGameObjectToScene(camGo, previewScene);
                EditorSceneManager.MoveGameObjectToScene(keyGo, previewScene);
                EditorSceneManager.MoveGameObjectToScene(rimGo, previewScene);

                if (defId == 8 || defId == 9 || defId == 10)
                {
                    GameObject prop = BuildSpellIconProp(stageRoot.transform, defId);
                    prop.transform.localRotation = Quaternion.Euler(14f, 24f, 0f);
                }
                else
                {
                    byte meshDefId = defId == 11 ? (byte)8 : defId;
                    UnitView model = UnitView.CreatePreviewModel(stageRoot.transform, meshDefId, SimConstants.OwnerA, Color.white);
                    // Unit models face +Z in local space; studio camera sits at +Z looking toward origin, so ~18-28 deg faces front toward camera.
                    float yaw = meshDefId == 6 ? -38f : (meshDefId == 4 ? 26f : 22f);
                    model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                }

                GetFraming(defId, out Vector3 focusOffset, out Vector3 camOffset, out float fov);

                Camera cam = camGo.AddComponent<Camera>();
                cam.scene = previewScene;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.orthographic = false;
                cam.fieldOfView = fov;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 20f;
                cam.transform.position = focusOffset + camOffset;
                cam.transform.LookAt(focusOffset, Vector3.up);

                Light key = keyGo.AddComponent<Light>();
                key.type = LightType.Directional;
                key.color = new Color(1f, 0.97f, 0.92f);
                key.intensity = 1.65f;
                key.transform.rotation = Quaternion.Euler(36f, -38f, 0f);

                Light rim = rimGo.AddComponent<Light>();
                rim.type = LightType.Directional;
                rim.color = new Color(0.65f, 0.85f, 1.0f);
                rim.intensity = 0.95f;
                rim.transform.rotation = Quaternion.Euler(22f, 145f, 0f);

                rt = RenderTexture.GetTemporary(IconSize, IconSize, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = null;

                RenderTexture prevActive = RenderTexture.active;
                RenderTexture.active = rt;
                cutout = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
                cutout.ReadPixels(new Rect(0, 0, IconSize, IconSize), 0, 0);
                cutout.Apply();
                RenderTexture.active = prevActive;

                finalTex = CompositeClashCardFrame(cutout, bgTop, bgBot, ink);
                string fullPath = Path.GetFullPath(assetPath);
                string dir = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                File.WriteAllBytes(fullPath, finalTex.EncodeToPNG());
                return true;
            }
            finally
            {
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (cutout != null) Object.DestroyImmediate(cutout);
                if (finalTex != null) Object.DestroyImmediate(finalTex);
                Object.DestroyImmediate(stageRoot);
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(keyGo);
                Object.DestroyImmediate(rimGo);
                EditorSceneManager.ClosePreviewScene(previewScene);
            }
        }

        static void GetFraming(byte defId, out Vector3 focus, out Vector3 camOffset, out float fov)
        {
            switch (defId)
            {
                case 2: // Swarm
                    focus = new Vector3(0f, 0.42f, 0f);
                    camOffset = new Vector3(0f, 0.42f, 2.25f);
                    fov = 30f;
                    break;
                case 3: // Bulwark
                case 7: // Warlord
                    focus = new Vector3(0f, 0.72f, 0f);
                    camOffset = new Vector3(0f, 0.56f, 3.65f);
                    fov = 31f;
                    break;
                case 4: // Skyraider (wide glider wings)
                    focus = new Vector3(0f, 0.54f, 0f);
                    camOffset = new Vector3(0f, 0.62f, 3.45f);
                    fov = 31f;
                    break;
                case 5: // Mender (tall wizard hat)
                    focus = new Vector3(0f, 0.68f, 0f);
                    camOffset = new Vector3(0f, 0.48f, 3.10f);
                    fov = 31f;
                    break;
                case 6: // Mortar catapult
                    focus = new Vector3(0f, 0.36f, 0f);
                    camOffset = new Vector3(0f, 0.72f, 2.35f);
                    fov = 30f;
                    break;
                case 8: // Fireball Spell
                case 9: // Frost Spell
                case 10: // Rage Spell
                    focus = new Vector3(0f, 0.38f, 0f);
                    camOffset = new Vector3(0f, 0.25f, 1.85f);
                    fov = 30f;
                    break;
                case 11: // Lancer (Unit 8 - tall plume & lance)
                    focus = new Vector3(0f, 0.72f, 0f);
                    camOffset = new Vector3(0f, 0.55f, 3.45f);
                    fov = 31f;
                    break;
                default: // Footman, Archer
                    focus = new Vector3(0f, 0.62f, 0f);
                    camOffset = new Vector3(0f, 0.48f, 2.95f);
                    fov = 31f;
                    break;
            }
        }

        static GameObject BuildSpellIconProp(Transform parent, byte cardId)
        {
            var root = new GameObject($"SpellProp_{cardId}");
            root.transform.SetParent(parent, false);
            Material mat = MiniVisualMaterials.GetSharedOpaqueLit();
            var block = new MaterialPropertyBlock();

            if (cardId == 8) // Fireball meteor sphere + blazing tail cones
            {
                AddStudioPart(root.transform, "Core", PrimitiveType.Sphere, new Vector3(0f, 0.34f, 0f), Vector3.one * 0.62f, Quaternion.identity, mat, block, new Color(1f, 0.72f, 0.14f));
                AddStudioPart(root.transform, "ShellA", PrimitiveType.Capsule, new Vector3(-0.14f, 0.46f, -0.06f), new Vector3(0.32f, 0.36f, 0.32f), Quaternion.Euler(-22f, 0f, 26f), mat, block, new Color(1f, 0.36f, 0.08f));
                AddStudioPart(root.transform, "ShellB", PrimitiveType.Capsule, new Vector3(0.16f, 0.48f, -0.04f), new Vector3(0.28f, 0.38f, 0.28f), Quaternion.Euler(-18f, 0f, -24f), mat, block, new Color(0.95f, 0.22f, 0.06f));
                AddStudioPart(root.transform, "EmberCrown", PrimitiveType.Sphere, new Vector3(0f, 0.16f, 0.12f), Vector3.one * 0.28f, Quaternion.identity, mat, block, new Color(1f, 0.92f, 0.42f));
            }
            else if (cardId == 9) // Frost crystal cluster
            {
                Color iceLight = new Color(0.75f, 0.96f, 1.0f);
                Color iceDeep = new Color(0.18f, 0.72f, 0.98f);
                AddStudioPart(root.transform, "CrystalMain", PrimitiveType.Cube, new Vector3(0f, 0.42f, 0f), new Vector3(0.28f, 0.72f, 0.28f), Quaternion.Euler(8f, 45f, 0f), mat, block, iceLight);
                AddStudioPart(root.transform, "CrystalL", PrimitiveType.Cube, new Vector3(-0.22f, 0.28f, 0.06f), new Vector3(0.20f, 0.48f, 0.20f), Quaternion.Euler(0f, 20f, 24f), mat, block, iceDeep);
                AddStudioPart(root.transform, "CrystalR", PrimitiveType.Cube, new Vector3(0.22f, 0.30f, -0.04f), new Vector3(0.20f, 0.50f, 0.20f), Quaternion.Euler(-8f, -20f, -22f), mat, block, iceDeep);
                AddStudioPart(root.transform, "FrostRing", PrimitiveType.Cylinder, new Vector3(0f, 0.10f, 0f), new Vector3(0.76f, 0.04f, 0.76f), Quaternion.identity, mat, block, new Color(0.45f, 0.90f, 1f));
            }
            else // Rage purple rune elixir flask
            {
                Color rageBright = new Color(0.90f, 0.30f, 1.0f);
                Color gold = new Color(0.96f, 0.78f, 0.24f);
                AddStudioPart(root.transform, "FlaskBody", PrimitiveType.Sphere, new Vector3(0f, 0.32f, 0f), new Vector3(0.58f, 0.54f, 0.58f), Quaternion.identity, mat, block, rageBright);
                AddStudioPart(root.transform, "Neck", PrimitiveType.Cylinder, new Vector3(0f, 0.62f, 0f), new Vector3(0.22f, 0.14f, 0.22f), Quaternion.identity, mat, block, new Color(0.85f, 0.92f, 1f));
                AddStudioPart(root.transform, "Cork", PrimitiveType.Cylinder, new Vector3(0f, 0.74f, 0f), new Vector3(0.24f, 0.07f, 0.24f), Quaternion.identity, mat, block, gold);
                AddStudioPart(root.transform, "RuneRing", PrimitiveType.Cylinder, new Vector3(0f, 0.10f, 0f), new Vector3(0.76f, 0.04f, 0.76f), Quaternion.identity, mat, block, gold);
            }

            return root;
        }

        static void AddStudioPart(
            Transform parent,
            string partName,
            PrimitiveType type,
            Vector3 localPos,
            Vector3 localScale,
            Quaternion localRot,
            Material mat,
            MaterialPropertyBlock block,
            Color color)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = partName;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            Renderer r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            MiniVisualMaterials.SetRendererColor(r, block, color);
        }

        static Texture2D CompositeClashCardFrame(Texture2D cutout, Color bgTop, Color bgBot, Color ink)
        {
            Color32[] fg = cutout.GetPixels32();
            var outPixels = new Color32[IconSize * IconSize];
            float cx = (IconSize - 1) * 0.5f;
            float cy = (IconSize - 1) * 0.5f;

            for (int y = 0; y < IconSize; y++)
            {
                float v = y / (float)(IconSize - 1);
                for (int x = 0; x < IconSize; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float dCard = SdRoundedBox(dx, dy, 118f, 118f, 28f);
                    if (dCard > 1.5f)
                    {
                        outPixels[y * IconSize + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    Color bg = Color.Lerp(bgBot, bgTop, v);
                    float glow = Mathf.Clamp01(1f - new Vector2(dx, dy).magnitude / 120f);
                    bg = Color.Lerp(bg, Color.white, glow * 0.24f);

                    Color modelCol = fg[y * IconSize + x];
                    float fgAlpha = Mathf.Clamp01(modelCol.a * 1.15f);
                    Color blended = Color.Lerp(bg, new Color(modelCol.r, modelCol.g, modelCol.b, 1f), fgAlpha);

                    if (dCard > -4.5f)
                    {
                        blended = ink;
                    }

                    blended.a = Mathf.Clamp01(0.85f - dCard);
                    outPixels[y * IconSize + x] = blended;
                }
            }

            var res = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
            res.SetPixels32(outPixels);
            res.Apply();
            return res;
        }

        static float SdRoundedBox(float x, float y, float bx, float by, float r)
        {
            float qx = Mathf.Abs(x) - (bx - r);
            float qy = Mathf.Abs(y) - (by - r);
            float ox = Mathf.Max(qx, 0f);
            float oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }
    }
}
