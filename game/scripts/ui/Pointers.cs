using Godot;
using Meridian.App;

namespace Meridian.Ui;

/// <summary>The mouse pointers of the battlefield. The pictures lie in "icons/pointer_*.png"; their middle is the hot spot, except for the arrow.</summary>
public static class Pointers
{
    private static readonly (Input.CursorShape Shape, string Name, bool Middle)[] All =
    [
        (Input.CursorShape.Arrow, "arrow", false),
        (Input.CursorShape.Cross, "attack", true),
        (Input.CursorShape.Help, "target", true),
        (Input.CursorShape.PointingHand, "select", true),
        (Input.CursorShape.Move, "move", true),
        (Input.CursorShape.CanDrop, "use", true),
        (Input.CursorShape.Forbidden, "no", true),
    ];

    public static void Install()
    {
        foreach (var (shape, name, middle) in All)
            if (Content.Texture("icons/pointer_" + name, false) is { } t)
                Input.SetCustomMouseCursor(t, shape, middle ? t.GetSize() / 2 : new Vector2(3, 2));
    }

    public static void Remove()
    {
        foreach (var (shape, _, _) in All)
            Input.SetCustomMouseCursor(null, shape);
    }
}
