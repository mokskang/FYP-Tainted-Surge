using UnityEngine;

/// Marks the hand that rises at the end of Level 4 (the guide's true
/// form). It waits switched off in the scene; StoryDirector switches it
/// on for the ending. Needs an Animator with the HandBoss controller.
public class EndingHand : MonoBehaviour
{
    [Tooltip("The palm side of the model faces local -Z: 180 turns it to the player.")]
    public float faceYaw = 180f;
    [Tooltip("How far from the player it comes up (the reach of its grab).")]
    public float distance = 6f;
    [Tooltip("How far under the ground it starts.")]
    public float depth = 14f;
    public float riseSeconds = 1.3f;
    [Tooltip("The moment in the Grab clip the fingers close.")]
    public float grabCloseAt = 1.05f;
}
