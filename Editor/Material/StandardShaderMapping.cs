using System;
using UnityEngine;
using UnityToRebelFork.Editor.Shaders;

namespace UnityToRebelFork.Editor
{
    public class StandardShaderMapping: ShaderMappingBase, IShaderMapping
    {

        public int Priority { get; } = 0;

        public StandardShaderMapping(Lazy<ExportOrchestrator> orchestrator, ExportSettings settings) : base(orchestrator, settings)
        {
        }

        public bool CanMap(UnityEngine.Shader shader)
        {
            if (shader.name == StandardShaderAdapter.ShaderName)
                return true;
            return false;
        }

        public MaterialModel Map(UnityEngine.Material material)
        {
            var model = new MaterialModel();

            var shaderArgs = new Shaders.StandardShaderAdapter(material);

            MapCommonParameters(material, model, shaderArgs._BumpMap != null);
            MapDefaultTechnique(material, model);

            model.MatDiffColor = shaderArgs._Color;
            model.MatEmissiveColor = (Vector4)shaderArgs._EmissionColor;
            model.NormalScale = shaderArgs._BumpScale;
            model.AlphaCutoff = shaderArgs._Cutoff;

            if(shaderArgs._BumpMap != null)
                model.Normal = orchestrator.Value.ScheduleExport(shaderArgs._BumpMap);

            if (shaderArgs._EmissionMap != null)
                model.Emission = orchestrator.Value.ScheduleExport(shaderArgs._EmissionMap);

            if (shaderArgs._MainTex != null)
                model.Albedo = orchestrator.Value.ScheduleExport(shaderArgs._MainTex);

            // With a metallic map Unity reads metallic from its red channel and smoothness from its alpha (or the albedo's) times _GlossMapScale, and ignores _Metallic and
            // _Glossiness (often left at 0 and 0.5: multiplying the map by them made such materials dielectric).
            var metallicGloss = shaderArgs._MetallicGlossMap;
            var albedoSmoothness = shaderArgs._SmoothnessTextureChannel >= 0.5f;
            var smoothnessSource = albedoSmoothness ? shaderArgs._MainTex : metallicGloss;
            var smoothnessScale = metallicGloss != null || albedoSmoothness ? shaderArgs._GlossMapScale : shaderArgs._Glossiness;
            MetallicWorkflow.Map(orchestrator.Value, model, metallicGloss, smoothnessSource, smoothnessScale, shaderArgs._Metallic, shaderArgs._Glossiness,
                shaderArgs._OcclusionMap, shaderArgs._OcclusionStrength);

            return model;
        }
    }
}