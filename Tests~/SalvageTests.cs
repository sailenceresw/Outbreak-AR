// The workbench: salvage is only spent when there's enough of all of it, and the bag has a limit.
public static class SalvageTests
{
    public static void TestNewPlayerHasNoSalvage()
    {
        foreach (SalvageType type in Salvage.Types) Assert.Equal(0, Salvage.Count(type), "fresh save holds no " + type);
    }

    public static void TestCraftingSpendsExactlyTheRecipe()
    {
        Recipe trap = Salvage.Recipes[0];
        Salvage.Add(SalvageType.Scrap, 5);
        Salvage.Add(SalvageType.Wire, 1);
        Salvage.Add(SalvageType.Cloth, 2);
        Assert.True(Salvage.Spend(trap), "2 scrap and 1 wire should make a trap");
        Assert.Equal(5 - trap.scrap, Salvage.Count(SalvageType.Scrap), "scrap spent");
        Assert.Equal(1 - trap.wire, Salvage.Count(SalvageType.Wire), "wire spent");
        Assert.Equal(2, Salvage.Count(SalvageType.Cloth), "cloth the trap doesn't use is left alone");
    }

    public static void TestNotEnoughOfOneKindSpendsNothing()
    {
        Recipe adrenaline = System.Array.Find(Salvage.Recipes, r => r.result == ItemId.Adrenaline);
        Salvage.Add(SalvageType.Cloth, 5);
        Salvage.Add(SalvageType.Chemicals, 5);
        Assert.True(!Salvage.CanAfford(adrenaline), "no wire, no adrenaline");
        Assert.True(!Salvage.Spend(adrenaline), "spending must fail without wire");
        Assert.Equal(5, Salvage.Count(SalvageType.Cloth), "a failed craft keeps the cloth");
        Assert.Equal(5, Salvage.Count(SalvageType.Chemicals), "a failed craft keeps the chemicals");
    }

    public static void TestBagHasALimit()
    {
        Salvage.Add(SalvageType.Scrap, Salvage.MaxHeld + 50);
        Assert.Equal(Salvage.MaxHeld, Salvage.Count(SalvageType.Scrap), "salvage stops at the limit");
    }

    public static void TestEveryRecipeMakesAShopItemAndCostsSomething()
    {
        foreach (Recipe recipe in Salvage.Recipes)
        {
            int total = 0;
            foreach (SalvageType type in Salvage.Types) total += recipe.Needs(type);
            Assert.True(total >= 3, recipe.result + " should take at least three pieces");
            Assert.Equal(recipe.result, Inventory.Get(recipe.result).id, recipe.result + " must be in the shop's catalogue");
        }
    }

    public static void TestDropsCoverEveryKind()
    {
        Assert.Equal(SalvageType.Scrap, Salvage.Roll(0f), "lowest roll is scrap");
        Assert.Equal(SalvageType.Wire, Salvage.Roll(0.99f), "highest roll is wire, the rarest");
        bool[] seen = new bool[Salvage.Types.Length];
        for (int i = 0; i < 100; i++) seen[(int)Salvage.Roll(i / 100f)] = true;
        foreach (SalvageType type in Salvage.Types) Assert.True(seen[(int)type], type + " can drop");
    }
}
