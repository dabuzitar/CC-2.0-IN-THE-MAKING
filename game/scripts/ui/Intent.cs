using Meridian.Sim;
using V2 = System.Numerics.Vector2;

namespace Meridian.Ui;

public enum Tool
{
    None,
    AttackMove,
    Secure,
    Rally,
    Place,
    Operation,
    Strike,
    Sell,
    Repair,
}

/// <summary>What a click means.</summary>
public enum Deed
{
    None,
    Select,
    Clear,
    Move,
    Advance,
    Attack,
    Bombard,
    Capture,
    Repair,
    Board,
    Land,
    Build,
    Harvest,
    Rally,

    /// <summary>Selects a secured area.</summary>
    Area,

    /// <summary>Sends units to a secured area, where they join the guard.</summary>
    Secure,
}

/// <summary>A click translated into an action: what, where and on what. The mouse pointer, the hint and the order all follow from it.</summary>
public readonly record struct Intent(Deed Deed, V2 Pos, Entity? At = null, int Area = 0);
