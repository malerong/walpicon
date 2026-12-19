using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Walpicon.Controls;
using Wpf.Ui.Appearance;
using FluentWindow = Wpf.Ui.Controls.FluentWindow;
using SymbolRegular = Wpf.Ui.Controls.SymbolRegular;

namespace Walpicon;

public partial class MainWindow : FluentWindow
{
    private readonly ProfileStore _store;
    private readonly DesktopIconManager _icons = new();
    private readonly DisplayWatcher _watcher = new();
    private readonly TrayIcon _tray;
    private readonly DesktopVisibility _visibility = new();
    private readonly ShellEvents _shellEvents;
    private Display[] _screens = [];
    private ProfileRow? _current;
    private string? _applied;
    private bool _showApplied;
    private bool _successVisible;
    private DesktopIcon[]? _undo;
    private bool _refreshing;
    private CancellationTokenSource? _pending;
    private bool _busy, _settling, _retry, _exiting, _automatic;

    public MainWindow() : this(ProfileStore.Open()) { }

    internal MainWindow(ProfileStore store)
    {
        _store = store;
        ApplicationAccentColorManager.Apply(Color.FromRgb(144, 172, 255), ApplicationTheme.Dark, false, false);
        InitializeComponent();
        if (!Wpf.Ui.Controls.WindowBackdrop.IsSupported(Wpf.Ui.Controls.WindowBackdropType.Acrylic))
            Background = Brush("#131620");
        RestoreButton.Background = Brush("#293858");
        RestoreButton.BorderBrush = Brush("#51658F");
        _tray = new(ShowMain, Save, () => Restore(_current, false), ToggleWallpaper, ToggleAutoFromTray, Exit);
        _shellEvents = new(ToggleWallpaper, TaskbarReady);
        ArrangeMessage.Text = DesktopIconManager.AutoArrangeWarning;
        Activated += (_, _) => CheckAutoArrange();
        AppDomain.CurrentDomain.ProcessExit += RestoreOnExit;
        AppDomain.CurrentDomain.UnhandledException += RestoreOnExit;
        Application.Current.Exit += RestoreOnExit;
        Application.Current.SessionEnding += RestoreOnExit;
        _watcher.Changing += Changing;
        _watcher.Settled += Settled;
        try { Auto.IsChecked = _store.ReadSettings().AutoRestore; }
        catch (Exception ex) { Auto.IsChecked = false; Report(ex.Message, true); }
        try { StartWithWindows.IsChecked = Startup.Enabled; }
        catch (Exception ex) { StartWithWindows.IsEnabled = false; Report(ex.Message, true); }
        UpdateMode();
        Refresh();
        if (!_shellEvents.Registered)
            Report("Ctrl+Alt+H недоступна. Используйте «Чистые обои» в окне или трее.", true);
        if (_store.MigrationWarning is string warning) Report(warning, true);
    }

    private void RestoreOnExit(object? sender, EventArgs e) => _visibility.Restore();

    private void TaskbarReady()
    {
        if (_exiting) return;
        _tray.Recreate();
        CheckAutoArrange();
        try { ShowWallpaperState(_visibility.IsHidden); }
        catch (InvalidOperationException) { /* Explorer may still be rebuilding the desktop. */ }
    }

    private void CheckAutoArrange() => ArrangeWarning.Visibility =
        DesktopListView.AutoArrangeEnabled() ? Visibility.Visible : Visibility.Collapsed;

    private void WallpaperClick(object sender, RoutedEventArgs e) => ToggleWallpaper();

    private void ToggleWallpaper()
    {
        if (_exiting) return;
        try
        {
            bool hidden = _visibility.Toggle();
            ShowWallpaperState(hidden);
            Report(hidden ? "Значки скрыты. Вернуть их можно в окне или через меню трея." : "Значки снова видны.");
        }
        catch (InvalidOperationException ex) { Report(ex.Message, true, true); }
    }

    private void ShowWallpaperState(bool hidden)
    {
        HeroMonitor.Tag = hidden;
        WallpaperLabel.Text = hidden ? "Показать значки" : "Чистые обои";
        WallpaperIcon.Symbol = hidden ? SymbolRegular.Eye20 : SymbolRegular.EyeOff20;
        WallpaperButton.ToolTip = (hidden ? "Показать значки" : "Скрыть значки рабочего стола") +
            (_shellEvents.Registered ? "  ·  Ctrl+Alt+H" : "  ·  Ctrl+Alt+H недоступна");
        _tray.SetWallpaper(hidden, _shellEvents.Registered);
    }

    public void StartInTray() => _watcher.Schedule();

    public void ShowMain()
    {
        if (_exiting) return;
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        if (!_busy && !_settling) Refresh();
    }

    private void WindowClosing(object sender, CancelEventArgs e)
    {
        if (_exiting) return;
        e.Cancel = true;
        Hide();
    }

    private void Exit()
    {
        _exiting = true;
        _visibility.Restore();
        Application.Current.Shutdown();
    }

    protected override void OnClosed(EventArgs e)
    {
        _exiting = true;
        _visibility.Restore();
        _shellEvents.Dispose();
        _pending?.Cancel();
        _watcher.Dispose();
        _tray.Dispose();
        base.OnClosed(e);
    }

    private void Changing()
    {
        _settling = true;
        _applied = null;
        _undo = null;
        _retry = false;
        _pending?.Cancel();
        UpdateActions();
        Report("Ожидание стабилизации экранов…");
    }

    private void Settled()
    {
        _settling = false;
        if (_busy) { _retry = true; return; }
        if (!Refresh()) return;
        if (Auto.IsChecked != true) Report("Экраны обновлены. Автоподстановка выключена.");
        else if (_current == null) Report("Для этой конфигурации пока нет профиля.");
        else Restore(_current, true);
    }

    private bool Refresh()
    {
        _refreshing = true;
        try
        {
            var screens = DisplayWatcher.Current();
            if (!_screens.SequenceEqual(screens))
            {
                _applied = null;
                _undo = null;
            }
            _screens = screens;
            CheckAutoArrange();
            try { ShowWallpaperState(_visibility.IsHidden); }
            catch (InvalidOperationException) { ShowWallpaperState(false); }
            ScreenCount.Text = Layout.Count(_screens.Length, "монитор", "монитора", "мониторов");
            Resolution.Text = Layout.Caption(_screens);
            Resolution.ToolTip = Layout.Details(_screens);
            var rows = _store.List(out int invalid)
                .Select(p => new ProfileRow(p, _screens.SequenceEqual(p.Data.Displays), p.Path == _applied))
                .OrderByDescending(p => p.Current).ToArray();
            _current = rows.FirstOrDefault(p => p.Current);
            Profiles.ItemsSource = rows;
            Profiles.SelectedItem = rows.FirstOrDefault(p => p.Applied) ?? _current ?? rows.FirstOrDefault();
            if (Profiles.SelectedItem != null) Profiles.ScrollIntoView(Profiles.SelectedItem);
            _tray.SetProfiles(rows, row => Restore(row, false));
            ProfileCount.Text = rows.Length.ToString();
            Empty.Visibility = rows.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (invalid > 0) Report($"Не удалось прочитать профилей: {invalid}. Проверьте папку профилей.", true);
            return true;
        }
        catch (Exception ex)
        {
            _screens = [];
            _current = null;
            Report(ex.Message, true);
            return false;
        }
        finally { _refreshing = false; UpdateActions(); }
    }

    private void UpdateActions()
    {
        bool ready = !_busy && !_settling && _screens.Length != 0;
        SaveButton.IsEnabled = ready;
        Profiles.IsEnabled = ready;
        var selected = Profiles.SelectedItem as ProfileRow;
        bool done = _showApplied && selected is { Applied: true };
        RestoreButton.IsEnabled = ready && selected != null && !done;
        ApplyLabel.Text = selected is { Current: true } ? "Восстановить" : "Применить профиль";
        System.Windows.Automation.AutomationProperties.SetName(RestoreButton, done ? "Применено ✓" : ApplyLabel.Text);
        ShowApplyResult(done);
        UndoButton.Visibility = _undo == null ? Visibility.Collapsed : Visibility.Visible;
        UndoButton.IsEnabled = ready;
        _tray.Update(ready, ready && _current != null);
    }

    private void ShowApplyResult(bool done)
    {
        if (done == _successVisible) return;
        _successVisible = done;
        RestoreButton.Tag = done ? "Applied" : null;
        Motion.Tint((SolidColorBrush)RestoreButton.Background, done ? "#143C38" : "#293858");
        Motion.Tint((SolidColorBrush)RestoreButton.BorderBrush, done ? "#418E78" : "#51658F");
        ApplyContent.BeginAnimation(OpacityProperty, Motion.Fade(done ? 0 : 1, 180));
        SuccessContent.BeginAnimation(OpacityProperty, Motion.Fade(done ? 1 : 0, 220));
        var scale = (ScaleTransform)CheckMark.RenderTransform;
        var pop = Motion.Fade(done ? 1 : 0, done ? 310 : 140);
        if (done) pop.EasingFunction = new BackEase { Amplitude = 1.6, EasingMode = EasingMode.EaseOut };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
    }

    private void SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_refreshing) return;
        if (Profiles.SelectedItem is ProfileRow selected && !selected.Applied)
            _showApplied = false;
        UpdateActions();
        if (Profiles.SelectedItem is ProfileRow { Current: false })
            Report("Значки подстроятся под текущие экраны. Разрешение не изменится.");
        else if (e.RemovedItems.OfType<ProfileRow>().Any(r => !r.Current))
            Report("Выбран профиль для текущих экранов.");
    }

    private void SaveClick(object sender, RoutedEventArgs e) => Save();
    private void RestoreClick(object sender, RoutedEventArgs e) => Restore(Profiles.SelectedItem as ProfileRow, false);

    private void ProfileDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || sender is not ListBoxItem { DataContext: ProfileRow row }) return;
        for (var element = e.OriginalSource as DependencyObject; element != null && element != sender;
             element = VisualTreeHelper.GetParent(element))
            if (element is System.Windows.Controls.Primitives.ButtonBase) return;
        e.Handled = true;
        Restore(row, false);
    }

    private void ProfileKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || e.IsRepeat || Keyboard.FocusedElement is not ListBoxItem) return;
        e.Handled = true;
        Restore(Profiles.SelectedItem as ProfileRow, false);
    }

    private bool Confirm(string message)
    {
        if (!IsVisible) ShowMain();
        return System.Windows.MessageBox.Show(this, message, "Walpicon",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
    }

    private void Save()
    {
        if (_busy || _settling || !Refresh()) return;
        var screens = _screens;
        if (_current != null && !Confirm($"Заменить профиль «{_current.Title}» текущим расположением значков?")) return;
        Run(false, token =>
        {
            var icons = _icons.Capture();
            CheckScreens(screens, token);
            _store.Save(new(screens, DateTimeOffset.Now, icons));
            return "Профиль сохранён · " + Layout.Count(icons.Length, "значок", "значка", "значков");
        }, () => { _applied = null; _undo = null; });
    }

    private void Restore(ProfileRow? row, bool automatic)
    {
        if (row == null || (automatic && !row.Current)) return;
        if (!automatic && _showApplied && row.Profile.Path == _applied) return;
        var screens = _screens;
        DesktopIcon[]? before = null;
        Run(automatic, token =>
        {
            var data = _store.Read(row.Profile.Path);
            bool exact = screens.SequenceEqual(data.Displays);
            if (automatic && !exact) throw new InvalidOperationException("Профиль больше не соответствует экранам.");
            if (!automatic) before = _icons.Capture();
            var areas = DisplayWatcher.Areas();
            if (!screens.SequenceEqual(areas.Select(a => a.Screen)))
                throw new InvalidOperationException("Экраны изменились. Повторите переключение.");
            token.ThrowIfCancellationRequested();
            int placed = exact ? _icons.Restore(data.Icons, token) :
                _icons.Restore(data.Icons, data.Displays, areas, token);
            if (placed == 0) throw new InvalidOperationException("Позиции не восстановлены. Проверьте состав значков и выравнивание по сетке.");
            return $"{(automatic ? "Автоподстановка" : row.Title)} · На своих местах {placed} из {data.Icons.Length}";
        }, () => { _applied = row.Profile.Path; _showApplied = !automatic; _undo = before; });
    }

    private void UndoClick(object sender, RoutedEventArgs e)
    {
        if (_undo is not { } icons) return;
        var screens = _screens;
        Run(false, token =>
        {
            CheckScreens(screens, token);
            int placed = _icons.Restore(icons, token);
            if (placed == 0) throw new InvalidOperationException("Не удалось вернуть предыдущую раскладку.");
            return $"Отмена переключения · На своих местах {placed} из {icons.Length}";
        }, () => { _applied = null; _showApplied = false; _undo = null; });
    }

    private static void CheckScreens(Display[] expected, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!DisplayWatcher.Current().SequenceEqual(expected))
            throw new InvalidOperationException("Конфигурация экранов изменилась. Выберите подходящий профиль.");
    }

    private async void Run(bool automatic, Func<CancellationToken, string> action, Action onSuccess)
    {
        if (_busy || _settling || _exiting) return;
        _busy = true;
        _automatic = automatic;
        UpdateActions();
        Report("Работа со значками…");
        using var cancellation = new CancellationTokenSource();
        _pending = cancellation;
        try
        {
            string message = await RunSta(() => action(cancellation.Token));
            if (!cancellation.IsCancellationRequested && !_exiting)
            {
                onSuccess();
                Report(message, notify: !automatic);
                Refresh();
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (!_exiting && !cancellation.IsCancellationRequested)
            {
                if (ex.GetBaseException().Message == DesktopIconManager.AutoArrangeWarning)
                    ArrangeWarning.Visibility = Visibility.Visible;
                Report(ex.GetBaseException().Message, true, true);
            }
        }
        finally
        {
            _busy = false;
            _automatic = false;
            _pending = null;
            if (!_exiting)
            {
                UpdateActions();
                if (_retry) { _retry = false; Settled(); }
            }
        }
    }

    private static Task<T> RunSta<T>(Func<T> action)
    {
        var result = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { result.SetResult(action()); }
            catch (Exception ex) { result.SetException(ex); }
        }) { IsBackground = true, Name = "Walpicon.Shell" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return result.Task;
    }

    private void DeleteClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not ProfileRow row ||
            !Confirm($"Удалить профиль «{row.Title}»? Значки останутся на своих местах.")) return;
        try
        {
            File.Delete(row.Profile.Path);
            Report("Профиль удалён.");
            Refresh();
        }
        catch (Exception ex) { Report(ex.Message, true); }
    }

    private void OpenFolder(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(_store.Folder);
            Process.Start(new ProcessStartInfo(_store.Folder) { UseShellExecute = true });
        }
        catch (Exception ex) { Report(ex.Message, true); }
    }

    private void ToggleAutoFromTray()
    {
        Auto.IsChecked = Auto.IsChecked != true;
        SaveAuto();
    }

    private void AutoClick(object sender, RoutedEventArgs e) => SaveAuto();

    private void SaveAuto()
    {
        try
        {
            _store.SaveSettings(new(Auto.IsChecked == true));
            if (Auto.IsChecked != true && _automatic) _pending?.Cancel();
            Report(Auto.IsChecked == true ? "Автоподстановка включена." : "Автоподстановка выключена.");
        }
        catch (Exception ex) { Auto.IsChecked = Auto.IsChecked != true; Report(ex.Message, true, true); }
        UpdateMode();
    }

    private void UpdateMode()
    {
        bool active = Auto.IsChecked == true;
        _tray.SetAuto(active);
        ModeText.Text = active ? "Автоподстановка включена" : "Автоподстановка выключена";
        ModeBadge.Background = Brush(active ? "#166DE7BD" : "#12FFFFFF");
        ModeBadge.BorderBrush = Brush(active ? "#296DE7BD" : "#18FFFFFF");
        ModeDot.Fill = ModeText.Foreground = active ? Brush("#83E7C3") : (Brush)FindResource("Hint");
    }

    private void StartupClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Startup.Enabled = StartWithWindows.IsChecked == true;
            Report(Startup.Enabled ? "При входе в Windows программа запустится в трее." : "Автозапуск выключен.");
        }
        catch (Exception ex) { StartWithWindows.IsChecked = StartWithWindows.IsChecked != true; Report(ex.Message, true); }
    }

    private void Report(string message, bool error = false, bool notify = false)
    {
        Status.Text = message;
        Status.Foreground = StatusIcon.Foreground = error ? Brush("#FFB39F") : (Brush)FindResource("Hint");
        StatusIcon.Symbol = error ? SymbolRegular.Warning20 : SymbolRegular.Info20;
        if (notify && !IsVisible) _tray.Notify(message, error);
    }

    private static SolidColorBrush Brush(string color) => new((Color)ColorConverter.ConvertFromString(color));
}
