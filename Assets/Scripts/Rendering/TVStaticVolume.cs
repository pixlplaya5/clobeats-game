using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[System.Serializable]
[VolumeComponentMenu("Clobeats/TV Static")]
public sealed class TVStaticVolume : VolumeComponent, IPostProcessComponent
{
    public ClampedFloatParameter intensity = new ClampedFloatParameter(0f, 0f, 1f);
    public ClampedFloatParameter scanlineStrength = new ClampedFloatParameter(0f, 0f, 1f);

    public bool IsActive()
    {
        return intensity.value > 0f || scanlineStrength.value > 0f;
    }

    public bool IsTileCompatible()
    {
        return false;
    }
}
