using System.Collections;
using UnityEngine;

/// An item handed to the player as a reward (LevelRewards): the game stands still on a card - the same card the
/// character's weapon is shown on - with the item's picture, its name and what it does, until it is clicked away.
/// It waits its turn: never over a level-up's skill cards, the pause screen, a title card or another of these.
/// (The item is given here, when its card is clicked away - not by whoever asks for the card.)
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
        // (another card may have given this very item while this one waited its turn)
        if (items != null && items.Has(item.name)) item = items.RandomUnowned();

        // The card. The item is the player's when they click it away - or, once in a level, they press R and are
        // shown another one instead (and that one it is).
        while (item != null)
        {
            bool canSwap = items != null && items.itemSwaps > 0 && items.AnotherUnowned(item) != null;
            string note = item.pollution != null && item.pollution.Length > 0 ? item.pollutionText : "";
            IEnumerator card = WeaponIntroCard.Present(transform, string.IsNullOrEmpty(reason) ? "ITEM" : reason.ToUpper(),
                                                       items != null ? items.PictureOf(item.name) : null, item.name, item.description, note, Gold,
                                                       canSwap ? "CLICK TO TAKE  -  R TO SWAP (ONCE)" : "CLICK TO CONTINUE");
            bool swap = false;
            float up = 0f;
            // (held still under it, whatever else lets the game run on meanwhile)
            while (card.MoveNext())
            {
                Time.timeScale = 0f;
                up += Time.unscaledDeltaTime;
                if (canSwap && up > 0.5f && Input.GetKeyDown(KeyCode.R)) { swap = true; break; }
                yield return card.Current;
            }
            if (!swap) break;

            items.itemSwaps--;
            item = items.AnotherUnowned(item);
            foreach (Transform old in transform) Destroy(old.gameObject);   // the card that was turned down
            AudioManager.Play("ItemPickup");
        }
        if (items != null && item != null) items.Grant(item);

        mine = false;
        showing = false;
        Time.timeScale = 1f;
        Destroy(gameObject);
    }
}
