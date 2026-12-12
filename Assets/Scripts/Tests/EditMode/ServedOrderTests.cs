using NUnit.Framework;

public class ServedOrderTests
{
    [TestCase(false, false, 1, 1)]
    [TestCase(true, false, 2, 1)]
    [TestCase(false, true, 2, 1)]
    [TestCase(true, true, 3, 2)]
    public void StarsUseDistinctCookedKindsAndOneBurnPenalty(bool steak, bool mushrooms, int clean, int burned)
    {
        var order = new ServedOrder();
        order.Add(IngredientKind.Mushroom, CookState.AlmostDone);
        order.Add(IngredientKind.Steak, CookState.Raw);
        if (steak) order.Add(IngredientKind.Steak, CookState.Cooked);
        if (mushrooms) order.Add(IngredientKind.Mushroom, CookState.Cooked);
        Assert.AreEqual(clean, order.Stars);

        order.Add(IngredientKind.Steak, CookState.Burned);
        Assert.AreEqual(burned, order.Stars);
        order.Add(IngredientKind.Mushroom, CookState.Burned);
        Assert.AreEqual(burned, order.Stars);
        Assert.AreEqual(steak, order.SteakReady);
        Assert.AreEqual(mushrooms, order.MushroomsReady);
    }

    [Test]
    public void EmptyPlateAndRepeatedSlices()
    {
        var order = new ServedOrder();
        Assert.AreEqual(1, order.Stars);
        order.Add(IngredientKind.Steak, CookState.Cooked);
        order.Add(IngredientKind.Steak, CookState.Cooked);
        Assert.AreEqual(2, order.Stars);
        Assert.IsFalse(order.MushroomsReady);
    }
}
