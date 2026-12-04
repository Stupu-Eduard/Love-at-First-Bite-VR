using UnityEngine;

/// <summary>
/// A sound when the object hits something: pans clang, plates clink, food lands with a soft wet thump, other
/// things knock. Harder hits are louder. Light touches (below <see cref="m_MinSpeed"/>) and the first half second
/// after the object appears (things settling on the counter at start, items spawned in the fridge) are silent.
///
/// The kind is guessed from the object when it is left on Auto (see <see cref="Guess"/>).
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public class ImpactSound : MonoBehaviour
{
    public enum Kind { Auto, Generic, Metal, Utensil, Ceramic, Food }

    [SerializeField] Kind m_Kind = Kind.Auto;

    [Tooltip("Impact speed (m/s) below which nothing is heard.")]
    [SerializeField, Min(0f)] float m_MinSpeed = 0.6f;

    [Tooltip("Impact speed (m/s) that gives the full volume.")]
    [SerializeField, Min(0.1f)] float m_FullSpeed = 3f;

    [SerializeField, Range(0f, 1f)] float m_Volume = 1f;

    const float Cooldown = 0.15f;
    const float QuietAfterEnable = 0.5f;

    float m_EnabledAt;
    float m_NextAllowed;

    /// <summary>The kind in use (Auto resolved).</summary>
    public Kind Resolved { get; private set; }

    void Awake() => Resolved = m_Kind == Kind.Auto ? Guess(gameObject) : m_Kind;

    void OnEnable() => m_EnabledAt = Time.time;

    void OnCollisionEnter(Collision collision)
    {
        if (Time.time - m_EnabledAt < QuietAfterEnable || Time.time < m_NextAllowed) return;

        float speed = collision.relativeVelocity.magnitude;
        float strength = Strength(speed, m_MinSpeed, m_FullSpeed);
        if (strength <= 0f) return;

        m_NextAllowed = Time.time + Cooldown;
        var point = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;

        Sfx.PlayAt(ClipFor(Resolved, out float baseVolume, out float pitch), point,
                   baseVolume * strength * m_Volume, pitch * Random.Range(0.93f, 1.07f));
    }

    /// <summary>0 below minSpeed, then grows (a bit faster than linear) to 1 at fullSpeed.</summary>
    public static float Strength(float speed, float minSpeed, float fullSpeed)
    {
        if (speed < minSpeed) return 0f;
        float t = Mathf.InverseLerp(minSpeed, Mathf.Max(fullSpeed, minSpeed + 0.01f), speed);
        return Mathf.Max(0.05f, Mathf.Pow(t, 1.3f));
    }

    /// <summary>
    /// Kind from the object: a Pan clangs; food (Cookable, Meltable, Sliceable) thumps; otherwise the name decides
    /// (plate, bowl, cup, mug, glass, salt, pepper: ceramic; knife, fork, spoon, spatula: utensil; skillet, saucepan: metal).
    /// </summary>
    public static Kind Guess(GameObject go)
    {
        if (go.GetComponentInParent<Pan>() != null) return Kind.Metal;
        if (go.GetComponentInParent<Cookable>() != null || go.GetComponentInParent<Meltable>() != null ||
            go.GetComponentInParent<LoveAtFirstBite.Slicing.Sliceable>() != null) return Kind.Food;

        string name = go.name.ToLowerInvariant();
        if (ContainsAny(name, "plate", "bowl", "cup", "mug", "glass", "salt", "pepper")) return Kind.Ceramic;
        if (ContainsAny(name, "knife", "fork", "spoon", "spatula", "ladle")) return Kind.Utensil;
        if (ContainsAny(name, "skillet", "saucepan", "frying")) return Kind.Metal;
        return Kind.Generic;
    }

    static bool ContainsAny(string text, params string[] words)
    {
        foreach (var word in words)
            if (text.Contains(word)) return true;
        return false;
    }

    static AudioClip ClipFor(Kind kind, out float volume, out float pitch)
    {
        pitch = 1f;
        switch (kind)
        {
            case Kind.Metal: volume = 0.45f; return SfxLibrary.Clang;
            case Kind.Utensil: volume = 0.25f; pitch = 1.3f; return SfxLibrary.Clink;
            case Kind.Ceramic: volume = 0.3f; return SfxLibrary.Clink;
            case Kind.Food: volume = 0.45f; return SfxLibrary.Thud;
            default: volume = 0.35f; return SfxLibrary.Knock;
        }
    }
}
