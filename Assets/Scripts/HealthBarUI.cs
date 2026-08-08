using UnityEngine;
using UnityEngine.UI;

public class HealthBarUI : MonoBehaviour
{
    public PlayerHealth player;
    public Slider slider;

    private void Update()
    {
        if (player == null || slider == null) return;
        slider.value = player.HpRatio;
    }
}
