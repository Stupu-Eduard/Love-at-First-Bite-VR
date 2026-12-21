using System;
using UnityEngine;

/// <summary>A snapshot of the states present for each item on the dinner ticket.</summary>
public struct ServedOrder
{
    [Flags]
    enum Portions { None = 0, Raw = 1, Almost = 2, Cooked = 4, Burned = 8 }
    Portions steak, mushrooms;

    public bool SteakReady => (steak & Portions.Cooked) != 0;
    public bool MushroomsReady => (mushrooms & Portions.Cooked) != 0;
    public bool HasBurned => ((steak | mushrooms) & Portions.Burned) != 0;
    public int Stars => Mathf.Max(1, 1 + (SteakReady ? 1 : 0) + (MushroomsReady ? 1 : 0) - (HasBurned ? 1 : 0));

    public enum Outcome { Empty, Burned, UndercookedSteak, UndercookedMushrooms, MissingSteak, MissingMushrooms, Complete }

    public Outcome Reason
    {
        get
        {
            if ((steak | mushrooms) == Portions.None) return Outcome.Empty;
            if (HasBurned) return Outcome.Burned;
            if (!SteakReady && steak != Portions.None) return Outcome.UndercookedSteak;
            if (!MushroomsReady && mushrooms != Portions.None) return Outcome.UndercookedMushrooms;
            if (!SteakReady) return Outcome.MissingSteak;
            if (!MushroomsReady) return Outcome.MissingMushrooms;
            return Outcome.Complete;
        }
    }

    public string Suggestion => Reason switch
    {
        Outcome.Empty => "Plate the steak and mushrooms before serving.",
        Outcome.Burned => "Remove burned pieces before serving.",
        Outcome.UndercookedSteak => "Cook the steak on both sides.",
        Outcome.UndercookedMushrooms => "Cook the mushrooms a little longer.",
        Outcome.MissingSteak => "Add the steak.",
        Outcome.MissingMushrooms => "Add the mushrooms.",
        _ => string.Empty
    };

    public void Add(IngredientKind kind, CookState state)
    {
        Portions portion = state switch
        {
            CookState.Cooked => Portions.Cooked,
            CookState.Burned => Portions.Burned,
            CookState.AlmostDone => Portions.Almost,
            _ => Portions.Raw
        };
        if (kind == IngredientKind.Steak) steak |= portion;
        if (kind == IngredientKind.Mushroom) mushrooms |= portion;
    }

    public string Summary()
    {
        string summary = "Steak " + Describe(steak) + "\nMushrooms " + Describe(mushrooms);
        if (HasBurned) summary += "\nBurned food (−1 star, minimum 1)";
        return summary;
    }

    static string Describe(Portions p)
    {
        if ((p & Portions.Cooked) != 0) return "• cooked correctly";
        if ((p & Portions.Burned) != 0) return "• burned";
        if ((p & Portions.Almost) != 0) return "• undercooked";
        if ((p & Portions.Raw) != 0) return "• raw";
        return "• missing";
    }
}
