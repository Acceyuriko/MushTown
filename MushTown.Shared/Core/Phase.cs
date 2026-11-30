namespace MushTown.Shared;

// One phase of a tick: a component on a container object whose children are the things the phase steps. Update walks the children in one fixed order and steps each one
// (TreeUpdate.UpdateObject), then removes the ones that died. The world calls the phases one after another, in the order they were added.
// Reverse: the walk goes from the last child to the first (the lists that remove while they walk).
// VisitAppended: a child added during the walk is stepped in the same walk (the list grew under the loop). Without it, only the children there at the start are stepped.
// Add is immediate (a query during the tick sees the new child, as a list does); only the removal waits for the end of the walk. A dead child is skipped by the walk and by Live() at once.
// Remove takes a child out the way a list does: gone for every query at once, and physically gone at once too unless the walk is running (then at its end).
// Not thread safe: the caller holds the world lock.
public sealed class Phase : Component, IOwnsChildStep
{
    public bool Reverse;
    public bool VisitAppended;

    private bool _walking;

    public void Add(GameObject child) => Owner.AddChild(child);

    // A new child object that holds only c (the way the server's containers add their things).
    public T Add<T>(T c) where T : Component
    {
        var child = new GameObject();
        child.Add(c);
        Owner.AddChild(child);
        return c;
    }

    // The component of type T on each child that is not dead, in the order of the children.
    public IEnumerable<T> Live<T>() where T : Component
    {
        var children = Owner.Children;
        for (int i = 0; i < children.Count; i++)
        {
            if (children[i].Dead) continue;
            var c = children[i].Get<T>();
            if (c != null) yield return c;
        }
    }

    // c must be a component of a child of this phase (an object it holds). The child that holds c is dead from now on; it leaves the child list now, or at the end of the walk when one is running. A caller that walks Live while it removes must copy the walk first.
    public void Remove(Component c)
    {
        c.Owner.Dead = true;
        if (!_walking) Owner.RemoveChild(c.Owner);
    }

    // The children that are not dead (a query must never see a body that died earlier in this tick). An index walk: an Add during the walk does not throw.
    public IEnumerable<GameObject> Live()
    {
        var children = Owner.Children;
        for (int i = 0; i < children.Count; i++)
            if (!children[i].Dead) yield return children[i];
    }

    public override void Update(float dt)
    {
        var children = Owner.Children;
        int count = children.Count;
        _walking = true;
        if (Reverse)
            for (int i = count - 1; i >= 0; i--) TreeUpdate.UpdateObject(children[i], dt);
        else if (VisitAppended)
            for (int i = 0; i < children.Count; i++) TreeUpdate.UpdateObject(children[i], dt);
        else
            for (int i = 0; i < count; i++) TreeUpdate.UpdateObject(children[i], dt);
        _walking = false;
        for (int i = children.Count - 1; i >= 0; i--)
            if (children[i].Dead) Owner.RemoveChild(children[i]);
    }
}
