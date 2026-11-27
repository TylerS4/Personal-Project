using UnityEngine;

/// <summary>Small bin by the tyre rack: a debris piece dropped into its trigger disappears (with a tap).</summary>
public class DebrisBin : MonoBehaviour
{
    [SerializeField] AudioSource audioSource;
    [SerializeField] AudioClip drop;

    public int Collected { get; private set; }

    void OnTriggerEnter(Collider other)
    {
        var piece = other.attachedRigidbody != null ? other.attachedRigidbody.GetComponent<DebrisPiece>() : null;
        if (piece == null || piece.Held || piece.Attached) return;
        Collected++;
        if (audioSource != null && drop != null) audioSource.PlayOneShot(drop);
        Destroy(piece.gameObject);
    }
}
