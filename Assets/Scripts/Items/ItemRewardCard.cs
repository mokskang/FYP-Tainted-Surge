using System.Collections;
using UnityEngine;

/// An item handed to the player as a reward (LevelRewards): the game stands still on a card - the same card the
/// character's weapon is shown on - with the item's picture, its name and what it does, until it is clicked away.
/// It waits its turn: never over a level-up's skill cards, the pause screen, a title card or another of these.
public class ItemRewardCard : MonoBehaviour
{
    private static readonly Color Gold = new Color(1f, 0.82f, 0.3f);
    private static bool showing;
    private bool mine;

    public static void Show(ItemSystem.Item item, string reason)
    {
        if (item == null || EndingSequence.Active) return;   // (nobody is playing during the ending)
        var go = new GameObject("ItemRewardCard");
        var card = go.AddComponent<ItemRewardCard>();
        card.StartCoroutine(card.Run(item, reason));
    }

    private void OnDestroy()
    {
        // (the level left while the card was up: the game must not stay frozen)
        if (!mine) return;
        showing = false;
        if (Time.timeScale == 0f) Time.timeScale = 1f;
    }

    private IEnumerator Run(ItemSystem.Item item, string reason)
    {
        yield return null;
        // Its turn: nothing else is holding the game still.
        while (showing || Time.timeScale == 0f || StageTitleCard.Showing || WeaponIntroCard.Waiting) yield return null;
        showing = true;
        mine = true;
        Time.timeScale = 0f;
        AudioManager.Play("ItemPickup");

        var items = ItemSystem.Instance;
        string note = item.pollution != null && item.pollution.Length > 0 ? item.pollutionText : "";
        IEnumerator card = WeaponIntroCard.Present(transform, string.IsNullOrEmpty(reason) ? "ITEM" : reason.ToUpper(),
                                                   items != null ? items.PictureOf(item.name) : null, item.name, item.description, note, Gold, "CLICK TO CONTINUE");
        // (held still under it, whatever else lets the game run on meanwhile)
        while (card.MoveNext())
        {
            Time.timeScale = 0f;
            yield return card.Current;
        }

        mine = false;
        showing = false;
        Time.timeScale = 1f;
        Destroy(gameObject);
    }
}
