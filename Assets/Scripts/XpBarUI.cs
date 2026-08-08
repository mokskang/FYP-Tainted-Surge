using UnityEngine;
using UnityEngine.UI;

public class XpBarUI : MonoBehaviour
{
    public PlayerXP player;
    public Slider slider;

    private void Update()
    {
        if (player == null || slider == null) return;
        slider.value = player.XpRatio;
    }
}
