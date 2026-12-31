using Avalonia;
using Avalonia.Controls;

namespace Pluperfect.VGMusicEditor.Views;

/// <summary>A text block that shows its whole text on hover once an ellipsis cuts it short.</summary>
public sealed class TrimmedTextBlock : TextBlock
{
    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override Size ArrangeOverride(Size finalSize)
    {
        var arranged = base.ArrangeOverride(finalSize);
        ToolTip.SetTip(this, TextLayout.TextLines.Any(i => i.HasCollapsed) ? Text : null);
        return arranged;
    }
}
