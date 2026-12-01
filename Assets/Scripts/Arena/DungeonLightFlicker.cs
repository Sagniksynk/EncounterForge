using UnityEngine;

[RequireComponent(typeof(Light))]
public sealed class DungeonLightFlicker : MonoBehaviour
{
    [SerializeField, Min(0f)] private float baseIntensity = 8.5f;
    [SerializeField, Range(0f, 0.5f)] private float intensityVariance = 0.12f;
    [SerializeField, Min(0.1f)] private float flickerSpeed = 6.5f;
    [SerializeField, Range(0f, 0.15f)] private float positionJitter = 0.035f;
    [SerializeField] private float noiseSeed;

    private Light targetLight;
    private Vector3 baseLocalPosition;

    private void Awake()
    {
        targetLight = GetComponent<Light>();
        baseLocalPosition = transform.localPosition;
        if (baseIntensity <= 0f && targetLight != null)
            baseIntensity = targetLight.intensity;
    }

    private void Update()
    {
        if (targetLight == null)
            return;

        float t = Time.time * flickerSpeed + noiseSeed;
        float n1 = Mathf.PerlinNoise(t, noiseSeed * 0.37f) * 2f - 1f;
        float n2 = Mathf.PerlinNoise(t * 2.15f + 13.7f, noiseSeed * 0.71f) * 2f - 1f;
        float wave = n1 * 0.7f + n2 * 0.3f;

        targetLight.intensity = Mathf.Max(0.1f, baseIntensity * (1f + wave * intensityVariance));

        if (positionJitter > 0f)
        {
            float dx = (Mathf.PerlinNoise(t * 0.8f + 5.1f, noiseSeed) - 0.5f) * 2f * positionJitter;
            float dy = (Mathf.PerlinNoise(t * 0.9f + 19.3f, noiseSeed + 2.4f) - 0.5f) * 2f * positionJitter;
            float dz = (Mathf.PerlinNoise(t * 0.8f + 31.7f, noiseSeed + 4.9f) - 0.5f) * 2f * positionJitter;
            transform.localPosition = baseLocalPosition + new Vector3(dx, dy, dz);
        }
    }

    public void Configure(float intensity, float variance, float speed, float jitter, float seed)
    {
        baseIntensity = intensity;
        intensityVariance = variance;
        flickerSpeed = speed;
        positionJitter = jitter;
        noiseSeed = seed;
        if (targetLight != null)
            targetLight.intensity = baseIntensity;
    }
}
