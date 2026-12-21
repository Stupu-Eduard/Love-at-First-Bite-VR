using NUnit.Framework;
using static ServedOrder;

public class OrderFeedbackTests
{
    [Test]
    public void MissingAndUndercookedGiveDifferentAdvice()
    {
        var order = new ServedOrder();
        Assert.AreEqual(Outcome.Empty, order.Reason);
        order.Add(IngredientKind.Mushroom, CookState.AlmostDone);
        Assert.AreEqual(Outcome.UndercookedMushrooms, order.Reason);
        order.Add(IngredientKind.Steak, CookState.Raw);
        Assert.AreEqual(Outcome.UndercookedSteak, order.Reason);
        StringAssert.Contains("both sides", order.Suggestion);
        order.Add(IngredientKind.Steak, CookState.Cooked);
        Assert.AreEqual(Outcome.UndercookedMushrooms, order.Reason);
        order.Add(IngredientKind.Mushroom, CookState.Cooked);
        Assert.AreEqual(Outcome.Complete, order.Reason);
        Assert.IsEmpty(order.Suggestion);
    }

    [TestCase(IngredientKind.Steak, Outcome.MissingMushrooms)]
    [TestCase(IngredientKind.Mushroom, Outcome.MissingSteak)]
    public void TwoStarsExplainMissingVersusBurned(IngredientKind first, Outcome missing)
    {
        var order = new ServedOrder();
        order.Add(first, CookState.Cooked);
        Assert.AreEqual(missing, order.Reason);
        Assert.AreEqual(2, order.Stars);
        order.Add(IngredientKind.Steak, CookState.Cooked);
        order.Add(IngredientKind.Mushroom, CookState.Cooked);
        order.Add(first, CookState.Burned);
        order.Add(first, CookState.Burned);
        Assert.AreEqual(Outcome.Burned, order.Reason);
        Assert.AreEqual(2, order.Stars);
        StringAssert.Contains("burned", order.Suggestion);
    }
}
