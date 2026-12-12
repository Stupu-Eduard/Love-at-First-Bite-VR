using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(BoxCollider))]
public sealed class ServingPlate : MonoBehaviour
{
    // Match the small separation PhysX can leave between two resting colliders.
    const float ContactTolerance = 0.006f;
    const float ServingHeight = 0.18f;

    BoxCollider surface;
    Collider[] overlaps = new Collider[16];
    readonly List<(Cookable food, Collider shape)> candidates = new List<(Cookable, Collider)>();
    readonly HashSet<Cookable> served = new HashSet<Cookable>();

    void Awake() => surface = GetComponent<BoxCollider>();

    public ServedOrder Read(List<CookState> states = null)
    {
        states?.Clear();
        served.Clear();
        candidates.Clear();
        Vector3 half = Vector3.Scale(surface.size * 0.5f, transform.lossyScale);
        Vector3 up = transform.up;
        Vector3 top = transform.TransformPoint(surface.center) + up * half.y;
        Vector3 center = top + up * (ServingHeight * 0.5f - ContactTolerance);
        Vector3 extent = new Vector3(half.x, ServingHeight * 0.5f, half.z);
        int count;
        while (true)
        {
            count = Physics.OverlapBoxNonAlloc(center, extent, overlaps, transform.rotation,
                ~0, QueryTriggerInteraction.Ignore);
            if (count < overlaps.Length) break;
            Array.Resize(ref overlaps, overlaps.Length * 2);
        }

        for (int i = 0; i < count; i++)
        {
            var shape = overlaps[i];
            var body = shape.attachedRigidbody;
            if (body == null || body.isKinematic || !body.TryGetComponent<Cookable>(out var food)) continue;
            if (body.TryGetComponent<XRGrabInteractable>(out var grab) && grab.isSelected) continue;
            Vector3 offset = body.worldCenterOfMass - top;
            if (Vector3.Dot(offset, up) < -ContactTolerance) continue;
            // The plate is round even though its physics collider is a box.
            float x = Vector3.Dot(offset, transform.right) / half.x;
            float z = Vector3.Dot(offset, transform.forward) / half.z;
            if (x * x + z * z > 1f) continue;
            candidates.Add((food, shape));
            if (RestsOn(shape, surface, up)) served.Add(food);
        }

        // Garnishes may rest on the steak. Only count a stack supported by this plate.
        int previous;
        do
        {
            previous = served.Count;
            foreach (var item in candidates)
            {
                if (served.Contains(item.food)) continue;
                foreach (var support in candidates)
                {
                    if (!served.Contains(support.food)) continue;
                    if (Vector3.Dot(item.shape.bounds.center - support.shape.bounds.center, up) <= 0f) continue;
                    if (!RestsOn(item.shape, support.shape, up)) continue;
                    served.Add(item.food);
                    break;
                }
            }
        } while (previous != served.Count);

        var order = new ServedOrder();
        foreach (var food in served)
        {
            var state = food.ServingState;
            order.Add(food.Kind, state);
            states?.Add(state);
        }
        return order;
    }

    static bool RestsOn(Collider item, Collider support, Vector3 up)
    {
        return Physics.ComputePenetration(item, item.transform.position - up * ContactTolerance,
            item.transform.rotation, support, support.transform.position, support.transform.rotation,
            out var separation, out _) && Vector3.Dot(separation, up) > 0.1f;
    }
}
