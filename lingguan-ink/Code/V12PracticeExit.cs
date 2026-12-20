using Godot;

namespace LingguanInk;

public partial class InkGame
{
    private Button? _v12PracticeExit;

    private void V12CreatePracticeExit()
    {
        var button = new Button
        {
            Name = "PracticeExit", Visible = false, Disabled = true,
            MouseFilter = Control.MouseFilterEnum.Stop,
            ActionMode = BaseButton.ActionModeEnum.Release
        };
        _v12PracticeExit = button;
        button.AddThemeFontOverride("font", InkUiTheme.BodyFont());
        button.AddThemeFontSizeOverride("font_size", 17);
        button.AddThemeStyleboxOverride("normal", InkUiTheme.MakeFlatBox(InkUiTheme.InkPaperBg, InkUiTheme.BrassDim, 1, 4, 10, 5));
        _v12Pane.AddChild(button);
        button.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
        button.OffsetLeft = 20; button.OffsetRight = 185;
        // Above the standard action strip, away from the arena and status text.
        button.OffsetTop = -125; button.OffsetBottom = -89;
        button.Pressed += () =>
        {
            if (V12CanUsePracticeExit()) V12EndTrial();
        };
    }

    private bool V12CanUsePracticeExit() =>
        !_v12Home.Active && !_v12EntryError && _v12 is { Practice: true, Clock.Phase: V12Phase.Fighting } &&
        _v12PracticeExit is { Disabled: false } button && button.IsVisibleInTree();

    private void V12ShowPracticeExit(V12Run? run)
    {
        if (_v12PracticeExit is not { } button) return;
        bool active = run is { Practice: true, Clock.Phase: V12Phase.Fighting };
        button.Disabled = !active;
        button.Visible = active;
        if (active) button.Text = _v12SuspendedAtRest != null ? "返回休整 [Esc]" : "归府 [Esc]";
    }

    private bool V12PracticeExitHit(Vector2 point) =>
        V12CanUsePracticeExit() && _v12PracticeExit!.GetGlobalRect().HasPoint(point);

    private bool V12PracticeExitConsumesSpace(InputEvent e) =>
        V12CanUsePracticeExit() && e is InputEventKey k &&
        (k.Keycode == Key.Space || k.PhysicalKeycode == Key.Space) &&
        ReferenceEquals(GetViewport().GuiGetFocusOwner(), _v12PracticeExit);
}
