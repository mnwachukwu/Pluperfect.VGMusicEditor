using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Pluperfect.VGMusicEditor.Views;

/// <summary>A yes or no question; closes with true for Yes.</summary>
public sealed class ConfirmWindow : Window
{
    public ConfirmWindow() : this("")
    {
    }

    public ConfirmWindow(string question)
    {
        Title = "VG Music Editor";
        Width = 420;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var yes = new Button { Content = "Yes", IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 8, 0) };
        var no = new Button { Content = "No", IsCancel = true, MinWidth = 80 };
        yes.Click += (_, _) => Close(true);
        no.Click += (_, _) => Close(false);

        Content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 16,
            Children =
            {
                new TextBlock { Text = question, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { yes, no },
                },
            },
        };
    }
}
