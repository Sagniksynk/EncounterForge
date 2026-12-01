using UnityEngine;

public sealed class ArenaWallOcclusion : MonoBehaviour
{
    [SerializeField] private Camera viewCamera;
    [SerializeField] private CharacterController player;
    [SerializeField] private MeshRenderer[] walls;
    [SerializeField] private Collider[] occlusionColliders;
    [SerializeField] private Material translucentMaterial;
    [SerializeField, Range(0f, 1f)] private float occludedOpacity = 0.25f;
    [SerializeField, Min(0.01f)] private float fadeDuration = 0.125f;

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly float[] SampleHeights = { -0.75f, 0f, 0.75f };
    private readonly Ray[] sightlines = new Ray[SampleHeights.Length];
    private readonly float[] sightlineLengths = new float[SampleHeights.Length];
    private MaterialPropertyBlock fadeProperties;
    private Wall[] wallStates;
    private Color wallColor;

    private sealed class Wall
    {
        public MeshRenderer Renderer;
        public Collider Collider;
        public Material OriginalMaterial;
        public MaterialPropertyBlock OriginalProperties;
        public float Opacity = 1f;
    }

    private void Awake()
    {
        if (viewCamera == null || player == null || translucentMaterial == null || walls == null || walls.Length == 0)
        {
            Debug.LogError("Arena wall occlusion requires a camera, player, translucent material, and wall renderers.", this);
            enabled = false;
            return;
        }

        wallColor = translucentMaterial.GetColor(BaseColor);
        fadeProperties = new MaterialPropertyBlock();
        wallStates = new Wall[walls.Length];

        for (int i = 0; i < walls.Length; i++)
        {
            MeshRenderer wall = walls[i];
            Collider collider = occlusionColliders != null && i < occlusionColliders.Length
                ? occlusionColliders[i]
                : wall != null ? wall.GetComponent<Collider>() : null;
            if (wall == null || collider == null)
            {
                Debug.LogError("Each arena wall renderer requires an occlusion collider.", this);
                enabled = false;
                return;
            }

            var originalProperties = new MaterialPropertyBlock();
            wall.GetPropertyBlock(originalProperties);
            wallStates[i] = new Wall
            {
                Renderer = wall,
                Collider = collider,
                OriginalMaterial = wall.sharedMaterial,
                OriginalProperties = originalProperties
            };
        }
    }

    private void LateUpdate()
    {
        Vector3 center = player.transform.TransformPoint(player.center);
        Vector3 vertical = player.transform.TransformVector(Vector3.up * (player.height * 0.5f));

        for (int i = 0; i < SampleHeights.Length; i++)
        {
            Vector3 sample = center + vertical * SampleHeights[i];
            Vector3 viewport = viewCamera.WorldToViewportPoint(sample);
            // Start on the near plane so the sightline matches the rendered view in either projection.
            sightlines[i] = viewCamera.ViewportPointToRay(viewport);
            sightlineLengths[i] = Vector3.Dot(sample - sightlines[i].origin, sightlines[i].direction);
        }

        float fadeStep = (1f - occludedOpacity) * Time.deltaTime / fadeDuration;
        foreach (Wall wall in wallStates)
        {
            if (wall.Renderer == null || wall.Collider == null)
                continue;

            float targetOpacity = BlocksPlayer(wall.Collider) ? occludedOpacity : 1f;
            float opacity = Mathf.MoveTowards(wall.Opacity, targetOpacity, fadeStep);
            if (opacity == wall.Opacity)
                continue;

            if (opacity == 1f)
            {
                Restore(wall);
                continue;
            }

            if (wall.Opacity == 1f)
                wall.Renderer.sharedMaterial = translucentMaterial;

            wall.Opacity = opacity;
            wallColor.a = opacity;
            fadeProperties.SetColor(BaseColor, wallColor);
            wall.Renderer.SetPropertyBlock(fadeProperties);
        }
    }

    private bool BlocksPlayer(Collider wall)
    {
        for (int i = 0; i < sightlines.Length; i++)
        {
            if (sightlineLengths[i] > 0f && wall.Raycast(sightlines[i], out _, sightlineLengths[i]))
                return true;
        }

        return false;
    }

    private void OnDisable()
    {
        if (wallStates == null)
            return;

        foreach (Wall wall in wallStates)
        {
            if (wall?.Renderer != null && wall.Opacity < 1f)
                Restore(wall);
        }
    }

    private static void Restore(Wall wall)
    {
        wall.Renderer.sharedMaterial = wall.OriginalMaterial;
        wall.Renderer.SetPropertyBlock(wall.OriginalProperties);
        wall.Opacity = 1f;
    }
}
