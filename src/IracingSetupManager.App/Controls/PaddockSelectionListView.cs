using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace IracingSetupManager.App.Controls;

public sealed class PaddockSelectionListView : ListView
{
    protected override DependencyObject GetContainerForItemOverride() => new PaddockSelectionListItem();

    private sealed class PaddockSelectionListItem : ListViewItem
    {
        protected override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            if (GetTemplateChild("Root") is not ListViewItemPresenter presenter) return;

            var accent = (Brush)Application.Current.Resources["PaddockAccentBrush"];
            var uncheckedFill = (Brush)Application.Current.Resources["PaddockSelectionBoxFillBrush"];
            presenter.CheckBoxBorderBrush = accent;
            presenter.CheckBoxPointerOverBorderBrush = accent;
            presenter.CheckBoxPressedBorderBrush = accent;
            presenter.CheckBoxBrush = uncheckedFill;
            presenter.CheckBoxPointerOverBrush = uncheckedFill;
            presenter.CheckBoxPressedBrush = uncheckedFill;
        }
    }
}
