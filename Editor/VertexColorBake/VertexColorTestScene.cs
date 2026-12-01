using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityToRebelFork.VertexColorBake
{
    /// <summary>
    /// Builds the comparison scene of a character: the original look (satellite materials with the texture), the smooth vertex-colour bake and the flat-shaded bake, side by side on a plane,
    /// each posed with an idle clip (and animated in play mode). <c>Tools/Toe/Vertex Colour Test (KayKit Rogue)</c> builds it for the KayKit Rogue; batch: <c>-executeMethod
    /// UnityToRebelFork.VertexColorBake.VertexColorTestScene.BuildRogueBatch</c>.
    /// </summary>
    public static class VertexColorTestScene
    {
        public const string OutFolder = "Assets/Obby/Characters";
        public const string ScenePath = "Assets/Obby/Scenes/VertexColorTest.unity";

        [MenuItem("Tools/Toe/Vertex Colour Test (KayKit Rogue)")]
        public static void BuildRogue() => BuildRogueScene(screenshotPath: null);

        public static void BuildRogueBatch()
        {
            var root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
            BuildRogueScene(Path.Combine(root, "artifacts", "vcol-test.png"));
        }

        private static void BuildRogueScene(string screenshotPath)
        {
            var source = FindPrefab("Rogue", "Adventurers");
            if (source == null) throw new FileNotFoundException("The KayKit Adventurers Rogue prefab was not found.");

            AlbedoSampler.ClearCache();
            var smooth = new VertexColorBakeOptions { FlatShading = false };
            var flat = new VertexColorBakeOptions { FlatShading = true };
            var textured = PrefabVertexColorBaker.Process(source, SatelliteMaterialBuilder.Mode.Textured, smooth, OutFolder);
            var vcol = PrefabVertexColorBaker.Process(source, SatelliteMaterialBuilder.Mode.VertexColor, smooth, OutFolder);
            var vcolFlat = PrefabVertexColorBaker.Process(source, SatelliteMaterialBuilder.Mode.VertexColor, flat, OutFolder);

            var idle = FindClip("Rig_Medium_General", "Idle_A");
            Build(new[] { ("Textured (original look)", textured), ("Vertex colour (smooth)", vcol), ("Vertex colour (flat)", vcolFlat) }, idle, ScenePath, screenshotPath);
            Debug.Log($"Vertex colour test scene: {ScenePath}");
        }

        /// <summary>Puts the prefabs side by side (left to right) in a new scene, saves it and optionally renders a picture.</summary>
        public static void Build(IReadOnlyList<(string Label, GameObject Prefab)> items, AnimationClip idle, string scenePath, string screenshotPath)
        {
            PrefabVertexColorBaker.EnsureFolder(Path.GetDirectoryName(scenePath)?.Replace('\\', '/'));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(45f, 160f, 0f);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(2f, 1f, 1f);
            var groundMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { name = "TestGround" };
            groundMaterial.SetColor("_BaseColor", new Color(0.55f, 0.62f, 0.58f));
            groundMaterial.SetColor("_Color", new Color(0.55f, 0.62f, 0.58f));
            PrefabVertexColorBaker.EnsureFolder("Assets/Obby/Scenes");
            AssetDatabase.DeleteAsset("Assets/Obby/Scenes/TestGround.mat");
            AssetDatabase.CreateAsset(groundMaterial, "Assets/Obby/Scenes/TestGround.mat");
            ground.GetComponent<Renderer>().sharedMaterial = groundMaterial;

            AnimatorController controller = null;
            if (idle != null)
            {
                var controllerPath = OutFolder + "/Rogue_Idle.controller";
                AssetDatabase.DeleteAsset(controllerPath);
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                controller.layers[0].stateMachine.AddState("Idle").motion = idle;
            }

            const float spacing = 2.3f;
            for (var i = 0; i < items.Count; i++)
            {
                var x = ((items.Count - 1) / 2f - i) * spacing; // The camera is in front (+Z) and looks back: the first item is on its left.
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(items[i].Prefab);
                instance.transform.position = new Vector3(x, 0f, 0f);
                var animator = instance.GetComponentInChildren<Animator>();
                if (animator != null && controller != null) animator.runtimeAnimatorController = controller;
                if (idle != null)
                {
                    // A pose in the edit mode too (the clip is sampled onto the bones); in play mode the animator takes over.
                    try { idle.SampleAnimation(animator != null ? animator.gameObject : instance, 0.5f); }
                    catch (Exception e) { Debug.LogWarning($"Posing '{instance.name}' failed: {e.Message}"); }
                }
                AddLabel(items[i].Label, new Vector3(x, 2.4f, 0f));
            }

            var camera = new GameObject("Main Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.fieldOfView = 35f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.62f, 0.78f, 0.95f);
            camera.transform.position = new Vector3(0f, 1.35f, 8.5f);
            camera.transform.LookAt(new Vector3(0f, 0.95f, 0f));
            camera.gameObject.AddComponent<AudioListener>();

            EditorSceneManager.SaveScene(scene, scenePath);
            AssetDatabase.SaveAssets();
            if (screenshotPath != null) Capture(camera, screenshotPath);
        }

        private static void AddLabel(string text, Vector3 position)
        {
            var label = new GameObject("Label " + text);
            label.transform.position = position;
            label.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // A TextMesh reads from -Z; the camera is at +Z.
            var mesh = label.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.characterSize = 0.04f;
            mesh.fontSize = 48;
            mesh.color = Color.black;
            mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.GetComponent<MeshRenderer>().sharedMaterial = mesh.font.material;
        }

        private static void Capture(Camera camera, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
            var target = new RenderTexture(1600, 700, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.aspect = (float)target.width / target.height;
                camera.Render();
                RenderTexture.active = target;
                picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                File.WriteAllBytes(path, picture.EncodeToPNG());
                Debug.Log($"Picture: {path}");
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(target);
                UnityEngine.Object.DestroyImmediate(picture);
            }
        }

        private static string FindPrefab(string name, string folderPart)
        {
            return AssetDatabase.FindAssets(name + " t:Prefab")
                .Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == name && p.Contains(folderPart));
        }

        private static AnimationClip FindClip(string modelName, string clipName)
        {
            foreach (var guid in AssetDatabase.FindAssets(modelName + " t:Model"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) != modelName) continue;
                var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => c.name == clipName);
                if (clip != null) return clip;
            }
            return null;
        }
    }
}
