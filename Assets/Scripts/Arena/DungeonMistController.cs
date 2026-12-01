using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
[RequireComponent(typeof(ParticleSystem))]
public sealed class DungeonMistController : MonoBehaviour
{
    [Header("Visibility")]
    [SerializeField] private bool mistEnabled = true;
    [SerializeField, Range(0f, 1f)] private float opacity = 0.50f;
    [SerializeField] private Color mistColor = new Color(0.61f, 0.73f, 0.89f, 1f);

    [Header("Density & Scale")]
    [SerializeField, Range(0f, 20f)] private float density = 5.5f;
    [SerializeField, Range(1f, 10f)] private float wispSize = 5.0f;
    [SerializeField, Range(0f, 2.5f)] private float groundHeight = 0.55f;
    [SerializeField] private Vector2 areaSize = new Vector2(9.4f, 9.4f);

    [Header("Motion")]
    [SerializeField, Range(0f, 2f)] private float driftSpeed = 0.25f;

    [Header("Desktop Volume")]
    [SerializeField] private RenderPipelineAsset desktopPipeline;
    [SerializeField] private MeshRenderer fogVolume;
    [SerializeField] private ArenaSpellBoundary boundary;
    [SerializeField] private Light[] braziers;

    private ParticleSystem mistSystem;
    private MaterialPropertyBlock fogProperties;
    private readonly Vector4[] torchPositions = new Vector4[4];
    private bool desktopActive;
    private bool refreshPending;

    private static readonly int FogColor = Shader.PropertyToID("_MistColor");
    private static readonly int FogSettings = Shader.PropertyToID("_MistSettings");
    private static readonly int Torches = Shader.PropertyToID("_TorchPositions");

    private void OnEnable() => ScheduleRefresh();

    private void Update()
    {
        if (refreshPending || desktopActive != UseDesktopVolume())
            ApplySettings();
    }

    private bool UseDesktopVolume() =>
        fogVolume != null && boundary != null && desktopPipeline != null &&
        GraphicsSettings.currentRenderPipeline == desktopPipeline;

    private void OnDisable()
    {
        if (fogVolume != null && (!enabled || Application.isPlaying))
            fogVolume.enabled = false;
    }

    private void OnValidate()
    {
        areaSize.x = Mathf.Max(0.5f, areaSize.x);
        areaSize.y = Mathf.Max(0.5f, areaSize.y);
        ScheduleRefresh();
    }

    private void ScheduleRefresh()
    {
        refreshPending = true;
#if UNITY_EDITOR
        if (!Application.isPlaying)
            UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
#endif
    }

    public void ApplySettings()
    {
        refreshPending = false;
        if (mistSystem == null)
            mistSystem = GetComponent<ParticleSystem>();
        if (mistSystem == null)
            return;

        desktopActive = UseDesktopVolume();
        if (fogVolume != null)
        {
            bool visible = isActiveAndEnabled && desktopActive && mistEnabled && opacity > 0f && density > 0f;
            if (fogVolume.enabled != visible)
                fogVolume.enabled = visible;
        }
        var emission = mistSystem.emission;
        var renderer = mistSystem.GetComponent<ParticleSystemRenderer>();
        if (desktopActive)
        {
            if (emission.enabled)
                emission.enabled = false;
            if (renderer != null && renderer.enabled)
                renderer.enabled = false;
            if (mistSystem.particleCount > 0)
                mistSystem.Clear();
            ApplyVolume();
            return;
        }

        Vector3 localPos = transform.localPosition;
        if (!Mathf.Approximately(localPos.y, groundHeight))
        {
            localPos.y = groundHeight;
            transform.localPosition = localPos;
        }

        var main = mistSystem.main;
        main.startSize = new ParticleSystem.MinMaxCurve(wispSize * 0.76f, wispSize * 1.24f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(driftSpeed * 0.3f, driftSpeed * 0.85f);
        main.maxParticles = Mathf.Max(1, Mathf.CeilToInt(density * 10f));

        Color cMin = mistColor * 0.88f;
        cMin.a = Mathf.Clamp01(opacity * 0.84f);
        Color cMax = mistColor;
        cMax.a = Mathf.Clamp01(opacity * 1.16f);
        main.startColor = new ParticleSystem.MinMaxGradient(cMin, cMax);

        emission.enabled = mistEnabled && density > 0f && opacity > 0f;
        emission.rateOverTime = emission.enabled ? density : 0f;

        var shape = mistSystem.shape;
        shape.scale = new Vector3(areaSize.x, 0.35f, areaSize.y);

        var vel = mistSystem.velocityOverLifetime;
        vel.enabled = true;
        vel.x = new ParticleSystem.MinMaxCurve(-driftSpeed * 0.88f, driftSpeed * 1.12f);
        vel.y = new ParticleSystem.MinMaxCurve(driftSpeed * 0.04f, driftSpeed * 0.20f);
        vel.z = new ParticleSystem.MinMaxCurve(-driftSpeed * 0.72f, driftSpeed * 0.72f);

        if (renderer != null)
            renderer.enabled = mistEnabled && opacity > 0f;

        if (!mistEnabled && mistSystem.isPlaying)
            mistSystem.Clear();
    }

    private void ApplyVolume()
    {
        Bounds bounds = boundary.Interior;
        Transform proxy = fogVolume.transform;
        float height = 0.65f + groundHeight * 1.4f;
        Vector3 position = bounds.center + Vector3.up * (0.02f + height * 0.5f);
        Vector3 scale = new Vector3(bounds.size.x - 0.04f, height, bounds.size.z - 0.04f);
        if (proxy.position != position)
            proxy.position = position;
        if (proxy.localScale != scale)
            proxy.localScale = scale;

        fogProperties ??= new MaterialPropertyBlock();
        fogProperties.SetColor(FogColor, mistColor);
        fogProperties.SetVector(FogSettings, new Vector4(opacity, density, wispSize, driftSpeed));
        for (int i = 0; i < torchPositions.Length; i++)
        {
            Light torch = braziers != null && i < braziers.Length ? braziers[i] : null;
            Vector3 p = torch != null ? torch.transform.position : Vector3.zero;
            torchPositions[i] = new Vector4(p.x, p.y, p.z, torch != null ? 1f : 0f);
        }
        fogProperties.SetVectorArray(Torches, torchPositions);
        fogVolume.SetPropertyBlock(fogProperties);
    }
}
