using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Wpf.Ui;
using Wpf.Ui.Controls;
using YawLab.Core;
using YawLab.Localization;
using YawLab.Services;

namespace YawLab.ViewModels
{
    /// <summary>Composition root: shared data, persistence and the view models of every page.</summary>
    public sealed class AppHost
    {
        private const string CatalogResource = "YawLab.assets.games.json";

        private readonly DispatcherTimer _saveTimer;

        private AppHost()
        {
            Store = new LocalDataStore();
            Settings = Store.LoadSettings();
            Catalog = new GameCatalog();
            Games = new ObservableCollection<GameItem>();
            Snackbar = new SnackbarService();
            Dialogs = new ContentDialogService();
            _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) };
            _saveTimer.Tick += delegate { _saveTimer.Stop(); SaveSettingsNow(); };
        }

        public static AppHost Create()
        {
            return new AppHost();
        }

        public LocalDataStore Store { get; private set; }
        public AppSettings Settings { get; private set; }
        public GameCatalog Catalog { get; private set; }
        public ObservableCollection<GameItem> Games { get; private set; }
        public SnackbarService Snackbar { get; private set; }
        public ContentDialogService Dialogs { get; private set; }
        public string StartupWarning { get; private set; }

        public CalibrationViewModel Calibration { get; private set; }
        public ConvertViewModel Convert { get; private set; }
        public LibraryViewModel Library { get; private set; }
        public SettingsViewModel SettingsPage { get; private set; }

        /// <summary>Set by the main window: navigates to a page type.</summary>
        public Action<Type> Navigate { get; set; }

        public event EventHandler GamesChanged;

        /// <summary>Second phase, after the interface language is applied.</summary>
        public void Initialize()
        {
            LoadCatalog();
            RebuildGames();
            Convert = new ConvertViewModel(this);
            Library = new LibraryViewModel(this);
            SettingsPage = new SettingsViewModel(this);
            Calibration = new CalibrationViewModel(this);
        }

        private void LoadCatalog()
        {
            var assembly = typeof(AppHost).Assembly;
            using (Stream stream = assembly.GetManifestResourceStream(CatalogResource))
            {
                if (stream == null) throw new InvalidOperationException(CatalogResource);
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                    Catalog.LoadBuiltins(reader.ReadToEnd());
            }
            try
            {
                Store.LoadCustomInto(Catalog);
            }
            catch (Exception ex)
            {
                StartupWarning = L.F("Store_PresetsCorrupt", ex.Message);
                Store.AppendError("LoadCustomInto", ex);
            }
            if (Store.Warnings.Count > 0 && string.IsNullOrEmpty(StartupWarning))
                StartupWarning = Store.Warnings[0];
        }

        public void RebuildGames()
        {
            Games.Clear();
            foreach (var preset in Catalog.All) Games.Add(new GameItem(preset));
            var handler = GamesChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        public GameItem FindGame(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            foreach (var game in Games)
                if (string.Equals(game.Id, id, StringComparison.OrdinalIgnoreCase)) return game;
            return null;
        }

        public void SaveCustomPresets()
        {
            Store.SaveCustom(Catalog);
            RebuildGames();
        }

        public void ScheduleSave()
        {
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        public void SaveSettingsNow()
        {
            try
            {
                Store.SaveSettings(Settings);
            }
            catch (Exception ex)
            {
                Store.AppendError("SaveSettings", ex);
            }
        }

        public void Notify(string message, ControlAppearance appearance = ControlAppearance.Secondary)
        {
            try
            {
                if (Snackbar.GetSnackbarPresenter() == null) return;
                Snackbar.Show("YawLab", message, appearance, null, TimeSpan.FromSeconds(3));
            }
            catch (Exception ex)
            {
                Store.AppendError("Notify", ex);
            }
        }

        public async Task<bool> ConfirmAsync(string title, string message, string primary)
        {
            var dialog = new ContentDialog
            {
                Title = title,
                Content = message,
                PrimaryButtonText = primary,
                CloseButtonText = L.Get("Common_Cancel"),
                DefaultButton = ContentDialogButton.Close
            };
            var result = await Dialogs.ShowAsync(dialog, CancellationToken.None);
            return result == ContentDialogResult.Primary;
        }
    }
}
