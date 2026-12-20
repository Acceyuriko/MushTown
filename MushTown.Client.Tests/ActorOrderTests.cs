namespace MushTown.Client.Tests;

// The order the scene draws the actors in (the user's call, T-20261201161935; drop in front of the character, T-20261221002830): the line
// lower on the screen (bigger y) is in front; on one line mob, pet, character, drop, pet on his back, NPC, summon from the back to the front.
[TestClass]
public class ActorOrderTests
{
    [TestMethod]
    public void BackToFront_OnOneLine_MobPetCharacterDropPetOnBackNpcSummon_WhateverTheOrderTheyCameIn()
    {
        var actors = new List<(int y, ActorLayer layer, string item)>
        {
            (100, ActorLayer.Summon, "ifrit"), (100, ActorLayer.Avatar, "me"), (100, ActorLayer.Npc, "npc"),
            (100, ActorLayer.Drop, "drop"), (100, ActorLayer.Mob, "mob"), (100, ActorLayer.Avatar, "peer"),
            (100, ActorLayer.Pet, "pet"), (100, ActorLayer.PetOnBack, "back pet"),
        };
        CollectionAssert.AreEqual(new[] { "mob", "pet", "me", "peer", "drop", "back pet", "npc", "ifrit" }, ActorOrder.BackToFront(actors).ToList());
    }

    [TestMethod]
    public void Line_IsTheFloor_ANegativeYRoundsDown()
    {
        Assert.AreEqual(200, ActorOrder.Line(200.9f));
        Assert.AreEqual(-414, ActorOrder.Line(-413.5f));
        Assert.AreEqual(-414, ActorOrder.Line(-413.1f));
    }

    [TestMethod]
    public void BackToFront_TheLineLowerOnTheScreenIsInFront_ForEveryLayer()
    {
        var actors = new List<(int y, ActorLayer layer, string item)>
        {
            (101, ActorLayer.Drop, "near drop"), (100, ActorLayer.Summon, "far ifrit"), (-5, ActorLayer.Mob, "high mob"),
        };
        CollectionAssert.AreEqual(new[] { "high mob", "far ifrit", "near drop" }, ActorOrder.BackToFront(actors).ToList());
    }
}
