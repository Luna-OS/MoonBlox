using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Voidstrap.Integrations;
using Voidstrap.UI.Elements.Settings;
using Voidstrap.UI.ViewModels.Settings;

namespace Voidstrap.UI.Elements.Controls
{
    public partial class LibraryTestGamesControl : UserControl
    {
        internal sealed record TestGameRow(RobloxTestGames.TestGame Game, string Name, string Details, string IconUrl);

        private CancellationTokenSource? _cts;

        private bool _active;

        public LibraryTestGamesControl()
        {
            InitializeComponent();
        }

        public void SetActive(bool active)
        {
            if (_active == active)
                return;
            _active = active;
            if (active)
            {
                _ = LoadAsync(false);
                return;
            }
            Cancel();
            SetBusy(false);
        }

        public void ReloadForAccount()
        {
            GamesList.ItemsSource = null;
            if (_active)
                _ = LoadAsync(false);
        }

        internal void Show(RobloxTestGames.ScanResult result)
        {
            GamesList.ItemsSource = result.Games.Select(CreateRow).ToList();
            ShowStatus(
                !result.SignedIn ? Strings.Library_TestGames_SignIn
                : !result.Complete ? Strings.Library_TestGames_Incomplete
                : result.Games.Count == 0 ? Strings.Library_TestGames_Empty
                : string.Empty
            );
        }

        private static TestGameRow CreateRow(RobloxTestGames.TestGame game)
        {
            string name = game.Name.Length > 0 ? game.Name : string.Format(Strings.ContextMenu_ServerBrowser_Place, game.PlaceId);
            string updated = new LibraryGameEntry { Updated = game.Updated }.UpdatedAgoDisplay;
            string details = string.Join("  ·  ", new[] { game.CreatorName, updated }.Where(static part => part.Length > 0));
            return new TestGameRow(game, name, details, game.IconUrl);
        }

        private void Cancel()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
        }

        private CancellationToken Restart()
        {
            Cancel();
            _cts = new CancellationTokenSource();
            return _cts.Token;
        }

        private void SetBusy(bool busy)
        {
            LoadingBar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            RefreshButton.IsEnabled = !busy;
            AddButton.IsEnabled = !busy;
        }

        private void ShowStatus(string text)
        {
            StatusText.Text = text;
            StatusText.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        private async Task LoadAsync(bool force)
        {
            const string LOG_IDENT = "LibraryTestGamesControl::LoadAsync";

            CancellationToken token = Restart();
            SetBusy(true);
            ShowStatus(Strings.Library_TestGames_Searching);
            try
            {
                if (GamesList.ItemsSource == null)
                {
                    List<RobloxTestGames.TestGame> cached = await Task.Run(() => RobloxTestGames.ReadCachedAsync(token), token);
                    if (token.IsCancellationRequested)
                        return;
                    GamesList.ItemsSource = cached.Select(CreateRow).ToList();
                }
                RobloxTestGames.ScanResult result = await Task.Run(() => RobloxTestGames.ScanAsync(force, token), token);
                if (!token.IsCancellationRequested)
                    Show(result);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
                if (!token.IsCancellationRequested)
                    ShowStatus(Strings.Library_TestGames_Failed);
            }
            finally
            {
                if (!token.IsCancellationRequested)
                    SetBusy(false);
            }
        }

        private async Task AddAsync()
        {
            const string LOG_IDENT = "LibraryTestGamesControl::AddAsync";

            string text = LinkBox.Text.Trim();
            if (text.Length == 0 || !AddButton.IsEnabled)
                return;
            CancellationToken token = Restart();
            SetBusy(true);
            ShowStatus(string.Empty);
            try
            {
                RobloxTestGames.AddResult result = await Task.Run(() => RobloxTestGames.AddAsync(text, token), token);
                if (token.IsCancellationRequested)
                    return;
                if (result.Status is TestGameAddStatus.Added or TestGameAddStatus.NoAccess)
                {
                    LinkBox.Text = string.Empty;
                    List<RobloxTestGames.TestGame> games = await Task.Run(() => RobloxTestGames.ReadCachedAsync(token), token);
                    if (token.IsCancellationRequested)
                        return;
                    GamesList.ItemsSource = games.Select(CreateRow).ToList();
                }
                ShowStatus(Describe(result));
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
                if (!token.IsCancellationRequested)
                    ShowStatus(Strings.Library_TestGames_Failed);
            }
            finally
            {
                if (!token.IsCancellationRequested)
                    SetBusy(false);
            }
        }

        private static string Describe(RobloxTestGames.AddResult result) =>
            result.Status switch
            {
                TestGameAddStatus.Added => string.Format(Strings.Library_TestGames_Added, result.Name),
                TestGameAddStatus.AlreadyPublic => string.Format(Strings.Library_TestGames_AlreadyPublic, result.Name),
                TestGameAddStatus.NoAccess => string.Format(Strings.Library_TestGames_NoAccess, result.Name),
                TestGameAddStatus.NotFound => Strings.Library_PlaceNotFound,
                TestGameAddStatus.InvalidLink => Strings.Library_InvalidPlace,
                TestGameAddStatus.NotSignedIn => Strings.Library_TestGames_SignIn,
                _ => Strings.Library_TestGames_Failed,
            };

        private static RobloxTestGames.TestGame? GameOf(object sender) => ((sender as FrameworkElement)?.DataContext as TestGameRow)?.Game;

        private void Refresh_Click(object sender, RoutedEventArgs e) => _ = LoadAsync(true);

        private void Add_Click(object sender, RoutedEventArgs e) => _ = AddAsync();

        private void LinkBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter)
                return;
            e.Handled = true;
            _ = AddAsync();
        }

        private void Card_Click(object sender, MouseButtonEventArgs e)
        {
            if (GameOf(sender) is RobloxTestGames.TestGame game && Window.GetWindow(this) is MainWindow window)
                window.ShowGameDetail(game.PlaceId, game.UniverseId, game.Name);
        }

        private void CopyLink_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            if (GameOf(sender) is RobloxTestGames.TestGame game)
                ClipboardService.SetDataObject("https://www.roblox.com/games/" + game.PlaceId.ToString(CultureInfo.InvariantCulture), true);
        }

        private void Play_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            if (GameOf(sender) is not { PlaceId: > 0 } game)
                return;
            if (
                LibraryViewModel.TryLaunchPlayer("roblox://experiences/start?placeId=" + game.PlaceId.ToString(CultureInfo.InvariantCulture))
                && !LaunchHandler.ShouldKeepCurrentSettingsWindow()
            )
                Application.Current.Shutdown();
        }
    }
}
