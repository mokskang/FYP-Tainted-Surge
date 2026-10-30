using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// Shows the Guardian Drone's state on a UI built in the Editor: the outer
/// ring (an Image set to Filled / Radial 360) fills as the next drone is
/// built, and the text reads stored / max ("2/4"). The display is hidden
/// until the skill is picked. Put this on an object that stays active
/// (e.g. the Canvas), not on 'display' itself.
public class DroneHUD : MonoBehaviour
{
    [Tooltip("Optional: found on the Player when the skill is picked if left empty.")]
    public PlayerDrones drones;
    [Tooltip("The whole drone UI; hidden until the skill is picked.")]
    public GameObject display;
    [Tooltip("Outer ring: Image Type = Filled, Fill Method = Radial 360.")]
    public Image progressRing;
    public TMP_Text countText;
    [Tooltip("Ring colour while building, and once the store is full.")]
    public Color buildingColor = Color.white;
    public Color fullColor = new Color(0.4f, 1f, 0.6f);

    private int shownStored = -1;
    private int shownMax = -1;

    private void Update()
    {
        if (drones == null)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) drones = player.GetComponent<PlayerDrones>();
        }

        bool active = drones != null && drones.level > 0;
        if (display != null && display.activeSelf != active) display.SetActive(active);
        if (!active) return;

        bool full = drones.Stored >= drones.MaxStored;
        if (progressRing != null)
        {
            progressRing.fillAmount = full ? 1f : drones.BuildProgress;
            progressRing.color = full ? fullColor : buildingColor;
        }

        // Only rebuild the text when the numbers change.
        if (countText != null && (drones.Stored != shownStored || drones.MaxStored != shownMax))
        {
            shownStored = drones.Stored;
            shownMax = drones.MaxStored;
            countText.text = shownStored + "/" + shownMax;
        }
    }
}
