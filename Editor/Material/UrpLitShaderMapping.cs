using System;
using UnityEngine;
using UnityToRebelFork.Editor.Shaders.UniversalRenderPipeline;

namespace UnityToRebelFork.Editor
{
    /// <summary>
    /// URP's Lit shader (metallic workflow): the base map and colour, the normal map and its scale, the metallic map (R metallic, A smoothness times _Smoothness, or the
    /// albedo's alpha when _SmoothnessTextureChannel says so) and the occlusion map packed by <see cref="MetallicWorkflow"/>, and the emission when the material has it on
    /// (the _EMISSION keyword: the emission colour, HDR, times the map). The specular workflow is read as a dielectric. Without this mapping URP Lit materials fell to
    /// <see cref="DefaultShaderMapping"/>, which keeps only the albedo, normal and emission maps.
    /// </summary>
    public class UrpLitShaderMapping : ShaderMappingBase, IShaderMapping
    {
        public int Priority { get; } = 0;

        public UrpLitShaderMapping(Lazy<ExportOrchestrator> orchestrator, ExportSettings settings) : base(orchestrator, settings)
        {
        }

        public bool CanMap(UnityEngine.Shader shader) => shader.name == LitShaderAdapter.ShaderName;

        public MaterialModel Map(UnityEngine.Material material)
        {
            var model = new MaterialModel();
            var args = new LitShaderAdapter(material);

            MapCommonParameters(material, model, args._BumpMap != null);
            MapDefaultTechnique(material, model);

            model.MatDiffColor = args._BaseColor;
            model.NormalScale = args._BumpScale;
            model.AlphaCutoff = args._Cutoff;

            if (args._BaseMap != null) model.Albedo = orchestrator.Value.ScheduleExport(args._BaseMap);
            if (args._BumpMap != null) model.Normal = orchestrator.Value.ScheduleExport(args._BumpMap);

            if (material.IsKeywordEnabled("_EMISSION"))
            {
                model.MatEmissiveColor = (Vector4)args._EmissionColor;
                if (args._EmissionMap != null) model.Emission = orchestrator.Value.ScheduleExport(args._EmissionMap);
            }
            else model.MatEmissiveColor = new Vector4(0f, 0f, 0f, 1f);

            bool metallicWorkflow = args._WorkflowMode > 0.5f;
            var metallicGloss = metallicWorkflow ? args._MetallicGlossMap : null;
            // _SmoothnessTextureChannel 1: the albedo's alpha.
            var smoothnessSource = args._SmoothnessTextureChannel > 0.5f ? args._BaseMap : metallicWorkflow ? metallicGloss : args._SpecGlossMap;
            MetallicWorkflow.Map(orchestrator.Value, model, metallicGloss, smoothnessSource, args._Smoothness,
                metallicWorkflow ? args._Metallic : 0f, args._Smoothness, args._OcclusionMap, material.HasProperty("_OcclusionStrength") ? args._OcclusionStrength : 1f);
            return model;
        }
    }
}
