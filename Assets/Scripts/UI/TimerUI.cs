using UnityEngine;
using TMPro;

public class TimerUI : MonoBehaviour
{
    public EnemySpawner spawner;
    public TMP_Text text;

    private void Update()
    {
        if (spawner == null || text == null) return;

        int minutes = Mathf.FloorToInt(spawner.RunTime / 60f);
        int seconds = Mathf.FloorToInt(spawner.RunTime % 60f);
        text.text = string.Format("{0:00}:{1:00}", minutes, seconds);
    }
}
