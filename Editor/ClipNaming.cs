namespace UnityToRebelFork.Editor
{
    /// <summary>How an exported clip is named (see <c>HumanoidClipBaker.ClipName</c>). No Unity types: tested as plain NUnit.</summary>
    public static class ClipNaming
    {
        /// <summary>
        /// The name of a clip from its file's name, its take's name and how many takes the file holds: the part after '@' of a "Model@Clip.fbx" file
        /// (with the take's name after it when the file has several), the file's name when a file without '@' holds only this clip (Blender exports
        /// name every take "Armature|Action": the files of a pack would all give the same name and overwrite each other), otherwise the take's name.
        /// </summary>
        /// <param name="clipAsset">The file is a .anim asset: Unity names its one clip after the file already.</param>
        public static string Name(string file, string take, int takes, bool clipAsset = false)
        {
            int at = file.IndexOf('@');
            if (at >= 0 && at + 1 < file.Length)
                return takes <= 1 ? file.Substring(at + 1) : file.Substring(at + 1) + "_" + take;
            if (!clipAsset && takes == 1 && at < 0) return file;
            return take;
        }
    }
}
