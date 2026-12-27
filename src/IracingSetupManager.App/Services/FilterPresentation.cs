using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace IracingSetupManager.App.Services;

internal sealed record TableFilter(string Key, string Label, ComboBox Control, int? ResetIndex = null);

internal static class FilterPresentation
{
    public static string CountText(int visible, int total) =>
        $"{visible} affiché{(visible > 1 ? "s" : string.Empty)} sur {total}";

    public static void Clear(TextBox search, IReadOnlyList<TableFilter> filters, string? key)
    {
        if (key is null or "search") search.Text = string.Empty;
        foreach (var filter in filters)
        {
            if (key is not null && key != filter.Key) continue;
            if (filter.ResetIndex is int index) filter.Control.SelectedIndex = index;
            else filter.Control.SelectedItem = null;
        }
    }

    public static void Rebuild(
        StackPanel panel,
        TextBox search,
        IReadOnlyList<TableFilter> filters,
        RoutedEventHandler removeHandler,
        Func<ComboBox, string?>? selection = null)
    {
        panel.Children.Clear();
        if (!string.IsNullOrWhiteSpace(search.Text)) AddChip("search", $"Recherche : {search.Text.Trim()}");
        foreach (var filter in filters)
        {
            var value = selection is null ? filter.Control.SelectedItem as string : selection(filter.Control);
            if (!string.IsNullOrWhiteSpace(value)) AddChip(filter.Key, $"{filter.Label} : {value}");
        }

        void AddChip(string key, string label)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            content.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
            content.Children.Add(new FontIcon { Glyph = "\uE711", FontSize = 11 });
            var button = new Button
            {
                Tag = key,
                Content = content,
                Padding = new Thickness(10, 5, 9, 5),
                MinHeight = 30,
                CornerRadius = new CornerRadius(15),
                Background = new SolidColorBrush(Color.FromArgb(255, 36, 63, 78))
            };
            button.Click += removeHandler;
            panel.Children.Add(button);
        }
    }

    public static void ResetOptions(ObservableCollection<string> target, IEnumerable<string> values)
    {
        target.Clear();
        foreach (var value in values) target.Add(value);
    }

    public static void AddOption(ObservableCollection<string> target, string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || target.Any(item => item.Equals(value, StringComparison.OrdinalIgnoreCase))) return;
        var index = 0;
        while (index < target.Count && StringComparer.CurrentCultureIgnoreCase.Compare(target[index], value) < 0) index++;
        target.Insert(index, value);
    }
}
