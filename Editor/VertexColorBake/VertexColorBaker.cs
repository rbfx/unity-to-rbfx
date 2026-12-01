using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityToRebelFork.VertexColorBake
{
    [Serializable]
    public class VertexColorBakeOptions
    {
        /// <summary>Every triangle gets its own three vertices, one normal (the face's) and one colour (sampled at the middle of its UVs): the faceted low-poly look.</summary>
        public bool FlatShading;

        /// <summary>Colours already in the mesh are multiplied into the baked ones.</summary>
        public bool KeepExistingVertexColors = true;

        /// <summary>The UVs are not needed once the texture is gone: leaving them out makes the mesh smaller.</summary>
        public bool DropUVs = true;

        /// <summary>Textures bigger than this are sampled from a reduced copy.</summary>
        public int MaxTextureSize = 2048;
    }

    /// <summary>
    /// Bakes the albedo of a mesh's materials into its vertex colours. Smooth mode: one colour per vertex, sampled at the vertex's UV (a vertex shared by submeshes with different materials is split).
    /// Flat mode: per triangle (see <see cref="VertexColorBakeOptions.FlatShading"/>). Skinning (bone weights, bind poses) and blend shapes are carried over; the colours are in the colour space the
    /// shaders work in (linear in a linear project), which is what the vertex colour is multiplied with in <c>RBFX/URP/LitOpaque</c> and in rbfx.
    /// </summary>
    public static class VertexColorBaker
    {
        public static Mesh Bake(Mesh source, Material[] materials, VertexColorBakeOptions options)
        {
            var vertexCount = source.vertexCount;
            var positions = source.vertices;
            var normals = source.normals;
            var uvs = source.uv;
            var existing = source.colors32;
            var hasNormals = normals.Length == vertexCount;
            var hasUvs = uvs.Length == vertexCount;
            var hasExisting = options.KeepExistingVertexColors && existing.Length == vertexCount;
            var weights = source.boneWeights;
            var skinned = weights.Length == vertexCount && source.bindposes.Length > 0;

            var samplers = new AlbedoSampler[source.subMeshCount];
            for (var s = 0; s < samplers.Length; s++)
            {
                var material = materials != null && materials.Length > 0 ? materials[Mathf.Min(s, materials.Length - 1)] : null;
                samplers[s] = new AlbedoSampler(material, options.MaxTextureSize);
            }

            var newPositions = new List<Vector3>();
            var newNormals = new List<Vector3>();
            var newUvs = new List<Vector2>();
            var newColors = new List<Color32>();
            var newWeights = new List<BoneWeight>();
            var origin = new List<int>();
            var triangles = new List<int>[source.subMeshCount];

            Color Existing(int vertex) => hasExisting ? (Color)existing[vertex] : Color.white;
            Vector2 Uv(int vertex) => hasUvs ? uvs[vertex] : Vector2.zero;

            void AddVertex(int vertex, Vector3 normal, Color color)
            {
                newPositions.Add(positions[vertex]);
                newNormals.Add(normal);
                newUvs.Add(Uv(vertex));
                newColors.Add((Color32)color);
                if (skinned) newWeights.Add(weights[vertex]);
                origin.Add(vertex);
            }

            for (var s = 0; s < source.subMeshCount; s++)
            {
                triangles[s] = new List<int>();
                if (source.GetTopology(s) != MeshTopology.Triangles)
                {
                    Debug.LogWarning($"VertexColorBaker: submesh {s} of '{source.name}' is not made of triangles and is left out.");
                    continue;
                }

                var indices = source.GetTriangles(s);
                var sampler = samplers[s];
                if (options.FlatShading)
                {
                    for (var i = 0; i + 2 < indices.Length; i += 3)
                    {
                        int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                        var normal = Vector3.Cross(positions[b] - positions[a], positions[c] - positions[a]).normalized;
                        var centre = (Uv(a) + Uv(b) + Uv(c)) / 3f;
                        var color = sampler.Sample(centre);
                        var tint = (Existing(a) + Existing(b) + Existing(c)) / 3f;
                        color = new Color(color.r * tint.r, color.g * tint.g, color.b * tint.b, color.a * tint.a);
                        var first = newPositions.Count;
                        AddVertex(a, normal, color);
                        AddVertex(b, normal, color);
                        AddVertex(c, normal, color);
                        triangles[s].Add(first);
                        triangles[s].Add(first + 1);
                        triangles[s].Add(first + 2);
                    }
                }
                else
                {
                    // A vertex is shared inside a submesh; the same vertex in another submesh (another material, another colour) becomes a vertex of its own.
                    var remap = new Dictionary<int, int>();
                    foreach (var index in indices)
                    {
                        if (!remap.TryGetValue(index, out var mapped))
                        {
                            mapped = newPositions.Count;
                            remap[index] = mapped;
                            var color = sampler.Sample(Uv(index));
                            var tint = Existing(index);
                            color = new Color(color.r * tint.r, color.g * tint.g, color.b * tint.b, color.a * tint.a);
                            AddVertex(index, hasNormals ? normals[index] : Vector3.up, color);
                        }
                        triangles[s].Add(mapped);
                    }
                }
            }

            var mesh = new Mesh { name = source.name + (options.FlatShading ? "_VColFlat" : "_VCol") };
            if (newPositions.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(newPositions);
            mesh.SetNormals(newNormals);
            if (!options.DropUVs) mesh.SetUVs(0, newUvs);
            mesh.SetColors(newColors);
            if (skinned)
            {
                mesh.boneWeights = newWeights.ToArray();
                mesh.bindposes = source.bindposes;
            }
            mesh.subMeshCount = source.subMeshCount;
            for (var s = 0; s < source.subMeshCount; s++) mesh.SetTriangles(triangles[s], s);
            mesh.bounds = source.bounds;
            CopyBlendShapes(source, mesh, origin, options.FlatShading);
            return mesh;
        }

        /// <summary>Blend shapes move vertices: each new vertex gets the delta of the vertex it came from. A flat mesh has its own normals, so the normal deltas are left out.</summary>
        private static void CopyBlendShapes(Mesh source, Mesh target, List<int> origin, bool flat)
        {
            var count = source.vertexCount;
            var deltaVertices = new Vector3[count];
            var deltaNormals = new Vector3[count];
            var deltaTangents = new Vector3[count];
            var newVertices = new Vector3[origin.Count];
            var newNormals = new Vector3[origin.Count];
            var newTangents = new Vector3[origin.Count];
            for (var shape = 0; shape < source.blendShapeCount; shape++)
            {
                var name = source.GetBlendShapeName(shape);
                for (var frame = 0; frame < source.GetBlendShapeFrameCount(shape); frame++)
                {
                    source.GetBlendShapeFrameVertices(shape, frame, deltaVertices, deltaNormals, deltaTangents);
                    for (var i = 0; i < origin.Count; i++)
                    {
                        newVertices[i] = deltaVertices[origin[i]];
                        newNormals[i] = flat ? Vector3.zero : deltaNormals[origin[i]];
                        newTangents[i] = Vector3.zero;
                    }
                    target.AddBlendShapeFrame(name, source.GetBlendShapeFrameWeight(shape, frame), newVertices, newNormals, newTangents);
                }
            }
        }
    }
}
