using UnityEditor;
using UnityEngine;

namespace UnityToRebelFork.VertexColorBake
{
    /// <summary>Tools / Toe / Vertex Colour Bake: bakes a prefab or a model into a vertex-coloured prefab (see <see cref="PrefabVertexColorBaker"/>).</summary>
    public sealed class VertexColorBakeWindow : EditorWindow
    {
        private GameObject _asset;
        private string _outFolder = "Assets/Obby/Characters";
        private bool _alsoTextured = true;
        private bool _replace;
        private readonly VertexColorBakeOptions _options = new VertexColorBakeOptions();

        [MenuItem("Tools/Toe/Vertex Colour Bake...")]
        private static void Open() => GetWindow<VertexColorBakeWindow>("Vertex Colour Bake");

        private void OnGUI()
        {
            _asset = (GameObject)EditorGUILayout.ObjectField("Prefab or model", _asset, typeof(GameObject), false);
            _outFolder = EditorGUILayout.TextField("Output folder", _outFolder);
            _options.FlatShading = EditorGUILayout.Toggle(new GUIContent("Flat shading", "One normal and one colour per triangle"), _options.FlatShading);
            _options.KeepExistingVertexColors = EditorGUILayout.Toggle("Keep existing vertex colours", _options.KeepExistingVertexColors);
            _options.DropUVs = EditorGUILayout.Toggle("Drop UVs", _options.DropUVs);
            _alsoTextured = EditorGUILayout.Toggle(new GUIContent("Also make a textured copy", "The same look with satellite materials, to compare with"), _alsoTextured);
            _replace = EditorGUILayout.Toggle(new GUIContent("Replace the original prefab", "Only for a prefab; the model files are never changed"), _replace);

            using (new EditorGUI.DisabledScope(_asset == null))
            {
                if (!GUILayout.Button("Bake")) return;
                var path = AssetDatabase.GetAssetPath(_asset);
                if (_alsoTextured) PrefabVertexColorBaker.Process(path, SatelliteMaterialBuilder.Mode.Textured, _options, _outFolder);
                var result = PrefabVertexColorBaker.Process(path, SatelliteMaterialBuilder.Mode.VertexColor, _options, _outFolder, _replace);
                Selection.activeObject = result;
                EditorGUIUtility.PingObject(result);
            }
        }
    }
}
