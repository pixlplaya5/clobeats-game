using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed class TVStaticRendererFeature : ScriptableRendererFeature
{
    [SerializeField] Shader shader;

    Material material;
    TVStaticPass pass;

    public override void Create()
    {
        pass?.Dispose();
        CoreUtils.Destroy(material);
        material = null;

        if (shader == null)
        {
            shader = Shader.Find("Hidden/Clobeats/TVStatic");
        }

        if (shader == null)
        {
            Debug.LogError("TV Static renderer feature could not find its shader.");
            pass = null;
            return;
        }

        material = CoreUtils.CreateEngineMaterial(shader);
        pass = new TVStaticPass(material)
        {
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing
        };
    }

    public override void SetupRenderPasses(
        ScriptableRenderer renderer,
        in RenderingData renderingData)
    {
        pass?.SetTarget(renderer.cameraColorTargetHandle);
    }

    public override void AddRenderPasses(
        ScriptableRenderer renderer,
        ref RenderingData renderingData)
    {
        if (pass == null || material == null)
        {
            return;
        }

        TVStaticVolume volume = VolumeManager.instance.stack.GetComponent<TVStaticVolume>();
        if (volume == null || !volume.IsActive())
        {
            return;
        }

        pass.SetEffect(volume.intensity.value, volume.scanlineStrength.value);
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        pass?.Dispose();
        CoreUtils.Destroy(material);
        material = null;
        pass = null;
    }

    sealed class TVStaticPass : ScriptableRenderPass
    {
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly int ScanlineStrengthId = Shader.PropertyToID("_ScanlineStrength");

        readonly Material material;
        readonly ProfilingSampler profilingSampler = new ProfilingSampler("TV Static");
        RTHandle source;
        RTHandle temporaryColor;
        float intensity;
        float scanlineStrength;

        public TVStaticPass(Material material)
        {
            this.material = material;
        }

        public void SetTarget(RTHandle target)
        {
            source = target;
        }

        public void SetEffect(float effectIntensity, float effectScanlineStrength)
        {
            intensity = effectIntensity;
            scanlineStrength = effectScanlineStrength;
        }

        public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
        {
            RenderTextureDescriptor descriptor = renderingData.cameraData.cameraTargetDescriptor;
            descriptor.depthBufferBits = 0;
            descriptor.msaaSamples = 1;
            RenderingUtils.ReAllocateIfNeeded(
                ref temporaryColor,
                descriptor,
                FilterMode.Bilinear,
                TextureWrapMode.Clamp,
                name: "_TVStaticTemporaryColor");
        }

        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
            if (source == null || temporaryColor == null)
            {
                return;
            }

            CommandBuffer cmd = CommandBufferPool.Get();
            using (new ProfilingScope(cmd, profilingSampler))
            {
                material.SetFloat(IntensityId, intensity);
                material.SetFloat(ScanlineStrengthId, scanlineStrength);
                Blitter.BlitCameraTexture(cmd, source, temporaryColor, material, 0);
                Blitter.BlitCameraTexture(cmd, temporaryColor, source);
            }

            context.ExecuteCommandBuffer(cmd);
            CommandBufferPool.Release(cmd);
        }

        public override void OnCameraCleanup(CommandBuffer cmd)
        {
            source = null;
        }

        public void Dispose()
        {
            temporaryColor?.Release();
            temporaryColor = null;
        }
    }
}
