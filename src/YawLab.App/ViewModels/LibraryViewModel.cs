using System;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Wpf.Ui.Controls;
using YawLab.Core;
using YawLab.Localization;
using YawLab.Views;

namespace YawLab.ViewModels
{
    public sealed partial class LibraryViewModel : ObservableObject
    {
        private static readonly string[] SourceFilters = { null, "measured", "verified", "community", "pending" };
        private readonly AppHost _host;

        public LibraryViewModel(AppHost host)
        {
            _host = host;
            Items = CollectionViewSource.GetDefaultView(host.Games);
            Items.Filter = Matches;
            host.GamesChanged += delegate { Items.Refresh(); OnPropertyChanged(nameof(CountText)); };
        }

        public ICollectionView Items { get; private set; }

        public string[] FilterOptions
        {
            get
            {
                return new[]
                {
                    L.Get("Library_FilterAll"), L.Get("Source_Measured"), L.Get("Source_Verified"),
                    L.Get("Source_Community"), L.Get("Source_Pending")
                };
            }
        }

        public string CountText { get { return L.F("Library_Count", _host.Games.Count, _host.Catalog.Custom.Count); } }

        [ObservableProperty] private string _searchText = string.Empty;
        [ObservableProperty] private int _filterIndex;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(UseAsSourceCommand), nameof(UseAsTargetCommand), nameof(DeleteCommand))]
        private GameItem _selectedItem;

        partial void OnSearchTextChanged(string value) { Items.Refresh(); }
        partial void OnFilterIndexChanged(int value) { Items.Refresh(); }

        private bool Matches(object item)
        {
            var game = item as GameItem;
            if (game == null) return false;
            string source = FilterIndex > 0 && FilterIndex < SourceFilters.Length ? SourceFilters[FilterIndex] : null;
            if (source != null && !string.Equals(game.Preset.Source, source, StringComparison.OrdinalIgnoreCase)) return false;
            string text = (SearchText ?? string.Empty).Trim();
            if (text.Length == 0) return true;
            var p = game.Preset;
            return Contains(p.Name, text) || Contains(p.NameZh, text) || Contains(p.Id, text) ||
                (p.Aliases != null && p.Aliases.Any(a => Contains(a, text)));
        }

        private static bool Contains(string value, string text)
        {
            return value != null && value.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private bool HasSelection() { return SelectedItem != null; }
        private bool CanDelete() { return SelectedItem != null && SelectedItem.Preset.IsCustom; }

        [RelayCommand(CanExecute = nameof(HasSelection))]
        private void UseAsSource()
        {
            _host.Convert.UseAsSource(SelectedItem.Id);
            if (_host.Navigate != null) _host.Navigate(typeof(ConvertPage));
        }

        [RelayCommand(CanExecute = nameof(HasSelection))]
        private void UseAsTarget()
        {
            _host.Convert.UseAsTarget(SelectedItem.Id);
            if (_host.Navigate != null) _host.Navigate(typeof(ConvertPage));
        }

        [RelayCommand(CanExecute = nameof(CanDelete))]
        private async Task DeleteAsync()
        {
            var game = SelectedItem;
            bool ok = await _host.ConfirmAsync(L.Get("Library_DeleteTitle"),
                L.F("Library_DeleteMessage", game.Name), L.Get("Library_Delete"));
            if (!ok) return;
            _host.Catalog.RemoveCustom(game.Id);
            _host.SaveCustomPresets();
            _host.Notify(L.F("Library_Deleted", game.Name));
        }

        [RelayCommand]
        private async Task AddAsync()
        {
            var name = new Wpf.Ui.Controls.TextBox { PlaceholderText = L.Get("Library_AddName"), Margin = new System.Windows.Thickness(0, 0, 0, 12) };
            var yaw = new NumberBox { PlaceholderText = L.Get("Library_AddYaw"), MaxDecimalPlaces = 8, Minimum = 0, Margin = new System.Windows.Thickness(0, 0, 0, 12) };
            var ads = new NumberBox { Value = 1.0, MaxDecimalPlaces = 4, Minimum = 0, Margin = new System.Windows.Thickness(0, 0, 0, 12) };
            var error = new System.Windows.Controls.TextBlock { Foreground = System.Windows.Media.Brushes.IndianRed, TextWrapping = System.Windows.TextWrapping.Wrap };
            var panel = new StackPanel();
            panel.Children.Add(new System.Windows.Controls.TextBlock { Text = L.Get("Library_AddName"), Margin = new System.Windows.Thickness(0, 0, 0, 4) });
            panel.Children.Add(name);
            panel.Children.Add(new System.Windows.Controls.TextBlock { Text = L.Get("Library_AddYaw"), Margin = new System.Windows.Thickness(0, 0, 0, 4) });
            panel.Children.Add(yaw);
            panel.Children.Add(new System.Windows.Controls.TextBlock { Text = L.Get("Library_AddAds"), Margin = new System.Windows.Thickness(0, 0, 0, 4) });
            panel.Children.Add(ads);
            panel.Children.Add(error);

            var dialog = new ContentDialog
            {
                Title = L.Get("Library_AddTitle"),
                Content = panel,
                PrimaryButtonText = L.Get("Common_Save"),
                CloseButtonText = L.Get("Common_Cancel"),
                DefaultButton = ContentDialogButton.Primary
            };
            dialog.ButtonClicked += (sender, args) =>
            {
                if (args.Button != ContentDialogButton.Primary) return;
                string message = Validate(name.Text, yaw.Value, ads.Value);
                error.Text = message ?? string.Empty;
            };
            dialog.Closing += (sender, args) =>
            {
                if (args.Result == ContentDialogResult.Primary && Validate(name.Text, yaw.Value, ads.Value) != null)
                    args.Cancel = true;
            };
            var result = await _host.Dialogs.ShowAsync(dialog, CancellationToken.None);
            if (result != ContentDialogResult.Primary) return;
            try
            {
                var preset = _host.Catalog.AddCustom(name.Text.Trim(), yaw.Value.Value, ads.Value.Value, null, null, null);
                _host.SaveCustomPresets();
                SelectedItem = _host.FindGame(preset.Id);
                _host.Notify(L.F("Save_Done", preset.Name), ControlAppearance.Success);
            }
            catch (Exception ex)
            {
                _host.Store.AppendError("AddCustomPreset", ex);
                _host.Notify(L.F("Save_Failed", ex.Message), ControlAppearance.Danger);
            }
        }

        private string Validate(string name, double? yaw, double? ads)
        {
            name = (name ?? string.Empty).Trim();
            if (name.Length == 0) return L.Get("Save_NameRequired");
            if (name.Length > 40) return L.Get("Save_NameTooLong");
            if (!yaw.HasValue || yaw.Value <= 0 || yaw.Value > 10) return L.Get("Save_YawRange");
            if (!ads.HasValue || ads.Value <= 0 || ads.Value > 100) return L.Get("Save_AdsRange");
            if (_host.Catalog.IsNameTaken(name, null)) return L.Get("Save_NameTaken");
            return null;
        }

        public void Select(string id)
        {
            SearchText = string.Empty;
            FilterIndex = 0;
            SelectedItem = _host.FindGame(id);
        }
    }
}
