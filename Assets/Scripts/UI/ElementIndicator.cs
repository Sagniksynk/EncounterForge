using UnityEngine;
using UnityEngine.UI;

public sealed class ElementIndicator : MonoBehaviour
{
    [SerializeField] private PlayerElement element;
    [SerializeField] private Text label;

    private static readonly Color FireColor = new(1f, 0.55f, 0.2f);
    private static readonly Color IceColor = new(0.5f, 0.85f, 1f);

    private void Update()
    {
        if (element == null || label == null)
            return;

        bool fire = element.Current == PlayerElement.Element.Fire;
        float remaining = element.ReadyAt - Time.time;
        string state = remaining > 0.05f ? remaining.ToString("0.0") + "s" : "READY";
        string name = fire ? "FIRE" : element.CurrentIce == PlayerElement.IceAttack.Spikes ? "ICE · SPIKES" : "ICE · NOVA";
        string hint = fire ? "TAB / Y to swap" : "1 / 2 attack  ·  TAB / Y to swap";
        label.text = name + "  " + state + "\n<size=11>" + hint + "</size>";
        label.color = fire ? FireColor : IceColor;
    }
}
