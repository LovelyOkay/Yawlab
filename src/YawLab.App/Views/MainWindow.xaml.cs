using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using Wpf.Ui.Abstractions;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using YawLab.Localization;
using YawLab.Services;
using YawLab.ViewModels;

namespace YawLab.Views
{
    public partial class MainWindow : FluentWindow
    {
        private readonly AppHost _host;
        private readonly Dictionary<Type, object> _pages = new Dictionary<Type, object>();
        private GlobalHotkeys _hotkeys;
        private bool _closed;

        public MainWindow(AppHost host)
        {
            _host = host;
            InitializeComponent();

            _pages[typeof(CalibratePage)] = new CalibratePage(host.Calibration);
            _pages[typeof(ConvertPage)] = new ConvertPage(host.Convert);
            _pages[typeof(LibraryPage)] = new LibraryPage(host.Library);
            _pages[typeof(SettingsPage)] = new SettingsPage(host.SettingsPage);
            RootNavigation.SetPageProviderService(new PageProvider(_pages));
            StatusPanel.DataContext = host.Calibration;
            VersionText.Text = host.SettingsPage.VersionText;
            host.Navigate = type => RootNavigation.Navigate(type);
            host.Snackbar.SetSnackbarPresenter(Snackbar);
            host.Dialogs.SetDialogHost(DialogHost);

            SearchBox.OriginalItemsSource = BuildSearchItems();
            SearchBox.SuggestionChosen += OnSuggestionChosen;
            SearchBox.QuerySubmitted += OnQuerySubmitted;
            host.GamesChanged += delegate { SearchBox.OriginalItemsSource = BuildSearchItems(); };
            InputBindings.Add(new KeyBinding(new RelayKeyCommand(FocusSearch), Key.K, ModifierKeys.Control));

            Loaded += OnLoaded;
            SourceInitialized += OnSourceInitialized;
            Activated += delegate { _host.Calibration.OnMainWindowActivated(); };
            Deactivated += delegate { if (!_closed) _host.Calibration.OnMainWindowDeactivated(); };
            Closing += OnClosing;
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            _hotkeys = new GlobalHotkeys(hwnd);
            _hotkeys.Pressed += (s, action) => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!_closed) _host.Calibration.OnHotkey(action);
            }));
            try { _hotkeys.RegisterDefaults(); }
            catch (Exception ex) { _host.Store.AppendError("RegisterHotkeys", ex); }
            _host.Calibration.Attach(hwnd);
            _host.Calibration.ReportHotkeys(_hotkeys.Bindings);
            if (ThemeHelper.FollowsSystem(_host.Settings.Theme)) SystemThemeWatcher.Watch(this);
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            RootNavigation.Navigate(typeof(CalibratePage));
            if (!string.IsNullOrEmpty(_host.StartupWarning))
                _host.Notify(_host.StartupWarning, ControlAppearance.Caution);
        }

        private void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_closed) return;
            _closed = true;
            _host.Calibration.Shutdown();
            _host.SaveSettingsNow();
            try { if (_hotkeys != null) _hotkeys.Dispose(); } catch { }
        }

        private void FocusSearch()
        {
            SearchBox.Focus();
            Keyboard.Focus(SearchBox);
        }

        private List<SearchItem> BuildSearchItems()
        {
            var items = new List<SearchItem>
            {
                new SearchItem(L.Get("Nav_Calibrate"), () => RootNavigation.Navigate(typeof(CalibratePage))),
                new SearchItem(L.Get("Nav_Convert"), () => RootNavigation.Navigate(typeof(ConvertPage))),
                new SearchItem(L.Get("Nav_Library"), () => RootNavigation.Navigate(typeof(LibraryPage))),
                new SearchItem(L.Get("Nav_Settings"), () => RootNavigation.Navigate(typeof(SettingsPage))),
                new SearchItem(L.Get("Command_Test"), () => _host.Calibration.OnHotkey(HotkeyAction.Test)),
                new SearchItem(L.Get("Command_Verify"), () => _host.Calibration.OnHotkey(HotkeyAction.Verify)),
                new SearchItem(L.Get("Command_ToggleHud"), () => _host.Calibration.OnHotkey(HotkeyAction.ToggleHud))
            };
            foreach (var game in _host.Games)
            {
                var id = game.Id;
                items.Add(new SearchItem(game.Name + " · " + game.SourceText, () =>
                {
                    _host.Library.Select(id);
                    RootNavigation.Navigate(typeof(LibraryPage));
                }));
            }
            return items;
        }

        private void OnSuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
        {
            var item = args.SelectedItem as SearchItem;
            if (item == null) return;
            item.Run();
            sender.Text = string.Empty;
        }

        private void OnQuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
        {
            string text = (args.QueryText ?? string.Empty).Trim();
            if (text.Length == 0) return;
            var items = (IEnumerable<SearchItem>)SearchBox.OriginalItemsSource;
            var match = items.FirstOrDefault(i => i.Text.IndexOf(text, StringComparison.CurrentCultureIgnoreCase) >= 0);
            if (match == null) return;
            match.Run();
            sender.Text = string.Empty;
        }

        private sealed class SearchItem
        {
            private readonly Action _run;

            public SearchItem(string text, Action run)
            {
                Text = text;
                _run = run;
            }

            public string Text { get; private set; }

            public void Run()
            {
                _run();
            }

            public override string ToString()
            {
                return Text;
            }
        }

        private sealed class PageProvider : INavigationViewPageProvider
        {
            private readonly Dictionary<Type, object> _pages;

            public PageProvider(Dictionary<Type, object> pages)
            {
                _pages = pages;
            }

            public object GetPage(Type pageType)
            {
                object page;
                return _pages.TryGetValue(pageType, out page) ? page : null;
            }
        }

        private sealed class RelayKeyCommand : ICommand
        {
            private readonly Action _action;

            public RelayKeyCommand(Action action)
            {
                _action = action;
            }

            public event EventHandler CanExecuteChanged { add { } remove { } }

            public bool CanExecute(object parameter)
            {
                return true;
            }

            public void Execute(object parameter)
            {
                _action();
            }
        }
    }
}
