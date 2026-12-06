using UnityEngine;
using System.IO;

namespace UnityToRebelFork.Editor
{
    /// <summary>Which engine the export is for: Rbfx writes plain rbfx content, Toe adds the files only the Toe engine reads.</summary>
    public enum ExportTarget
    {
        Rbfx,
        Toe,
    }

    [CreateAssetMenu(fileName = "RebelForkExportSettings", menuName = "RebelFork/ExportSettings", order = 1)]
    public class ExportSettings : ScriptableObject
    {
        [Tooltip("Rbfx: plain rbfx content. Toe: also writes <model>.humanoid.json, humanBones in character manifests and effect reports.")]
        public ExportTarget Target = ExportTarget.Rbfx;

        [Tooltip("Toe only: normalize the exported humanoid clips with the toe CLI (anim normalize_all) into Animations/Humanoid/<rig>.")]
        public bool NormalizeHumanoidClips = false;

        [Tooltip("Humanoid clips baked onto a rig are put on the ground: each clip is moved up or down so that its feet come down to the height they have in the rig's bind pose. Retargeting onto a rig with other leg proportions than the source's leaves the feet in the floor or above it otherwise.")]
        public bool GroundHumanoidClips = false;

        [Tooltip("Toe only: path of toe.dll (src/Toe.Cli/bin/Release/net10.0/toe.dll). Normalization and cube map prefiltering are skipped if empty.")]
        public string ToeCliPath;

        [Tooltip("Toe only: after a batch export bake the roughness chain of the exported probes and reflection cube maps into their files with the toe CLI (cubemap prefilter), so a game does not filter them when it loads them. Needs the Toe CLI path.")]
        public bool PrefilterCubemaps = true;

        [Tooltip("Toe only: encode exported audio (WAV, MP3) to Ogg Vorbis after a batch export, with the toe CLI (sound encode, which runs ffmpeg), and remove the original. Without the Toe CLI path or ffmpeg the files are left as they are, with a warning.")]
        public bool EncodeAudio = true;

        [Tooltip("Data folder RebelFork project path")]
        public string path;

        [Tooltip("Force using only ASCII symbols for names")]
        public bool ASCIIOnly = false;

        [Tooltip("Export vertex colors.")]
        public bool VertexColors = true;

        [Tooltip("Export normal map as packed.")]
        public bool PackNormals = false;

        [Tooltip("Keep empty nodes.")]
        public bool EmptyNodes = true;

        [Tooltip("Write prefab instances in a scene as nodes of their own instead of references to exported prefabs (levels: baked collider scale, stable ids per instance).")]
        public bool InlinePrefabs = false;

        [Tooltip("Give scenes rbfx's default sky and zone (CoreData's DefaultSkybox). Off for games that light their levels themselves.")]
        public bool SceneEnvironment = true;

        public string ResolveResourceFileName(string resourcePath)
        {
            if (string.IsNullOrWhiteSpace(resourcePath))
            {
                return null;
            }

            var fullPath = Path.Combine(path, resourcePath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
            return fullPath;
        }

        /// <summary>
        /// Create output file if possible.
        /// </summary>
        /// <param name="resourcePath">Relative resource path.</param>
        /// <returns>Full file path or null if export is not necessary.</returns>
        public Stream CreateFile(string resourcePath)
        {
            var fullPath = ResolveResourceFileName(resourcePath);
            if (fullPath == null)
                return null;
            return System.IO.File.Open(fullPath, FileMode.Create, FileAccess.Write, FileShare.Read);
        }

    }
}