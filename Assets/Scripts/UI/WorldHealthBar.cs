using UnityEngine;

public sealed class WorldHealthBar : MonoBehaviour
{
    [SerializeField] private Health health;
    [SerializeField] private RectTransform fill;
    [SerializeField] private Transform viewCamera;

    private void OnEnable()
    {
        if (viewCamera == null)
            viewCamera = Camera.main?.transform;

        if (health == null || fill == null || viewCamera == null)
        {
            Debug.LogError("World health bar requires health, a fill, and a camera.", this);
            enabled = false;
            return;
        }

        health.Changed += Refresh;
        Refresh();
    }

    private void LateUpdate()
    {
        transform.rotation = viewCamera.rotation;
    }

    private void OnDisable()
    {
        if (health != null)
            health.Changed -= Refresh;
    }

    private void Refresh()
    {
        float fraction = (float)health.Current / health.Max;
        fill.anchorMax = new Vector2(fraction, 1f);
        fill.gameObject.SetActive(health.Current > 0);
    }
}
