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
        string summary = "Friptură " + Describe(steak) + "\nCiuperci " + Describe(mushrooms);
        if (HasBurned) summary += "\nPorții arse pe farfurie (−1 stea, minimum 1).";
        return summary;
    }

    static string Describe(Portions p)
    {
        if ((p & Portions.Cooked) != 0) return "• porție gătită corect";
        if ((p & Portions.Burned) != 0) return "• porție arsă";
        if ((p & Portions.Almost) != 0) return "• gătire incompletă";
        if ((p & Portions.Raw) != 0) return "• porție crudă";
        return "• lipsește";
    }
}
