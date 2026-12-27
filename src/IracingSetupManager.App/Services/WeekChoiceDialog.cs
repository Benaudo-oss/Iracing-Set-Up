using IracingSetupManager.Infrastructure.Iracing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace IracingSetupManager.App.Services;

internal static class WeekChoiceDialog
{
    public static async Task<SetupWeekChoice?> ShowAsync(
        XamlRoot root, string title, string description, string hint, bool wrapHint = false)
    {
        var grid = new Grid { RowSpacing = 8, ColumnSpacing = 8 };
        for (var column = 0; column < 8; column++)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        for (var row = 0; row < 2; row++)
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var content = new StackPanel { Spacing = 12 };
        content.Children.Add(new TextBlock { Text = description, TextWrapping = TextWrapping.Wrap });
        content.Children.Add(new TextBlock
        {
            Text = hint, Opacity = 0.75,
            TextWrapping = wrapHint ? TextWrapping.Wrap : TextWrapping.NoWrap
        });
        content.Children.Add(grid);

        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = title,
            Content = content,
            PrimaryButtonText = "Confirmer",
            CloseButtonText = "Annuler",
            IsPrimaryButtonEnabled = false,
            DefaultButton = ContentDialogButton.Primary
        };
        SetupWeekChoice? selectedWeek = null;
        var buttons = new List<ToggleButton>();
        for (var week = 1; week <= 13; week++)
            AddChoice(new ToggleButton { Content = week.ToString(), Width = 48 },
                SetupWeekChoice.Numeric(week), (week - 1) / 7, (week - 1) % 7);
        AddChoice(new ToggleButton { Content = "NEC", MinWidth = 78 }, SetupWeekChoice.Nec, 0, 7);
        AddChoice(new ToggleButton { Content = "Sans Week", MinWidth = 78 }, SetupWeekChoice.NoWeek, 1, 7);
        return await dialog.ApplyActionStyles().ShowAsync() == ContentDialogResult.Primary ? selectedWeek : null;

        void AddChoice(ToggleButton button, SetupWeekChoice choice, int row, int column)
        {
            button.Height = 40;
            button.Click += (_, _) =>
            {
                foreach (var candidate in buttons) candidate.IsChecked = false;
                button.IsChecked = true;
                selectedWeek = choice;
                dialog.IsPrimaryButtonEnabled = true;
            };
            Grid.SetRow(button, row);
            Grid.SetColumn(button, column);
            buttons.Add(button);
            grid.Children.Add(button);
        }
    }
}
