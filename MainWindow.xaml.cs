using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;
using Clipboard = System.Windows.Clipboard;
using MessageBox = System.Windows.MessageBox;
using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;

namespace ClipVault;

public partial class MainWindow : Window
{
    private readonly string dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kappoz", "ClipVault");
    private string DataFile => Path.Combine(dataDir, "clipvault.json");
    private Store store = new();
    private readonly ObservableCollection<string> shownClips = new();
    private readonly ObservableCollection<string> shownNotes = new();
    private readonly List<NoteWindow> noteWindows = new();
    private readonly DispatcherTimer clipboardTimer = new() { Interval = TimeSpan.FromMilliseconds(700) };
    private readonly DispatcherTimer pickerTimer = new() { Interval = TimeSpan.FromMilliseconds(70) };
    private Forms.NotifyIcon? tray;
    private HwndSource? hwndSource;
    private const int WM_HOTKEY = 0x0312;
    private const int MOD_ALT = 0x0001, MOD_CONTROL = 0x0002, MOD_SHIFT = 0x0004, MOD_WIN = 0x0008;
    private const int HK_MAIN = 1, HK_NOTES = 2, HK_COLOR = 3, HK_CLIP = 4;
    private bool wasMouseDown;
    private string currentHex = "#0878D7", currentRgb = "RGB(8, 120, 215)";

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern uint GetPixel(IntPtr hdc, int x, int y);

    public MainWindow()
    {
        InitializeComponent();
        Directory.CreateDirectory(dataDir);
        LoadStore();
        ClipboardList.ItemsSource = shownClips;
        NotesList.ItemsSource = shownNotes;
        var clipMenu = new ContextMenu();
        var pinItem = new MenuItem { Header = "Pin / unpin entry" }; pinItem.Click += (_, _) => TogglePinSelected();
        var deleteItem = new MenuItem { Header = "Delete entry" }; deleteItem.Click += (_, _) => DeleteSelectedClip();
        clipMenu.Items.Add(pinItem); clipMenu.Items.Add(deleteItem); ClipboardList.ContextMenu = clipMenu;
        SavedColorsList.MouseDoubleClick += (_, _) => { if (SavedColorsList.SelectedItem is string color) Clipboard.SetText(color); };
        SavedColorsList.ItemsSource = store.SavedColors;
        StartupCheck.IsChecked = IsStartupEnabled();
        ClipboardCheck.IsChecked = store.MonitorClipboard;
        MainHotkeyBox.Text = store.MainHotkey; NotesHotkeyBox.Text = store.NotesHotkey; ColorHotkeyBox.Text = store.ColorHotkey; ClipboardHotkeyBox.Text = store.ClipboardHotkey;
        LocationChanged += (_, _) => { if (IsLoaded) SaveWindowPosition(); };
        clipboardTimer.Tick += (_, _) => CaptureClipboard();
        clipboardTimer.Start();
        pickerTimer.Tick += PickerTimer_Tick;
        Loaded += MainWindow_Loaded;
        SourceInitialized += (_, _) => RegisterHotkeys();
        StateChanged += (_, _) => { if (WindowState == WindowState.Minimized) Hide(); };
        Closing += MainWindow_Closing;
        SetupTray();
        RefreshLists();
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        if (store.MainLeft >= 0 && store.MainTop >= 0)
        {
            Left = Math.Clamp(store.MainLeft, 0, Math.Max(0, SystemParameters.WorkArea.Width - Width));
            Top = Math.Clamp(store.MainTop, 0, Math.Max(0, SystemParameters.WorkArea.Height - Height));
        }
        if (!store.FirstRunShown) { store.FirstRunShown = true; SaveStore(); }
        if (store.Notes.Count > 0) Dispatcher.BeginInvoke(new Action(ShowAllNotes), DispatcherPriority.Background);
    }

    private void SetupTray()
    {
        tray = new Forms.NotifyIcon { Text = "ClipVault 0.1", Visible = true, Icon = Drawing.Icon.ExtractAssociatedIcon(Process.GetCurrentProcess().MainModule!.FileName!) ?? Drawing.SystemIcons.Application };
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open ClipVault", null, (_, _) => Dispatcher.Invoke(ShowMain));
        menu.Items.Add("Show Notes", null, (_, _) => Dispatcher.Invoke(ShowAllNotes));
        menu.Items.Add("Settings", null, (_, _) => Dispatcher.Invoke(() => { ShowMain(); ShowPage("Settings"); }));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Dispatcher.Invoke(ExitApp));
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (_, _) => Dispatcher.Invoke(ShowMain);
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!allowExit) { e.Cancel = true; Hide(); return; }
        SaveWindowPosition(); SaveStore(); clipboardTimer.Stop(); pickerTimer.Stop(); tray?.Dispose(); UnregisterHotkeys();
    }
    private bool allowExit;
    private void ExitApp() { allowExit = true; foreach (var n in noteWindows.ToArray()) n.CloseFromOwner(); Close(); }

    private void RegisterHotkeys()
    {
        hwndSource = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        hwndSource?.AddHook(HwndHook);
        ApplyHotkeys();
    }
    private void UnregisterHotkeys()
    {
        if (hwndSource != null) { foreach (int id in new[] { HK_MAIN, HK_NOTES, HK_COLOR, HK_CLIP }) UnregisterHotKey(hwndSource.Handle, id); hwndSource.RemoveHook(HwndHook); }
    }
    private void ApplyHotkeys()
    {
        if (hwndSource == null) return;
        foreach (int id in new[] { HK_MAIN, HK_NOTES, HK_COLOR, HK_CLIP }) UnregisterHotKey(hwndSource.Handle, id);
        RegisterFromText(HK_MAIN, store.MainHotkey); RegisterFromText(HK_NOTES, store.NotesHotkey); RegisterFromText(HK_COLOR, store.ColorHotkey); RegisterFromText(HK_CLIP, store.ClipboardHotkey);
    }
    private void RegisterFromText(int id, string shortcut)
    {
        if (!TryParseHotkey(shortcut, out uint mods, out uint key)) return;
        if (!RegisterHotKey(hwndSource!.Handle, id, mods, key)) tray?.ShowBalloonTip(2500, "ClipVault shortcut unavailable", $"Could not register {shortcut}. It may already be in use.", Forms.ToolTipIcon.Warning);
    }
    private static bool TryParseHotkey(string value, out uint modifiers, out uint key)
    {
        modifiers = 0; key = 0;
        var parts = value.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        foreach (var p in parts)
        {
            switch (p.ToLowerInvariant())
            {
                case "ctrl": case "control": modifiers |= MOD_CONTROL; break;
                case "shift": modifiers |= MOD_SHIFT; break;
                case "alt": modifiers |= MOD_ALT; break;
                case "win": case "windows": modifiers |= MOD_WIN; break;
                case "space": key = 0x20; break;
                default:
                    if (p.Length == 1 && char.IsLetterOrDigit(p[0])) key = char.ToUpperInvariant(p[0]);
                    else if (p.Length >= 2 && p[0] == 'F' && int.TryParse(p[1..], out int f) && f is >= 1 and <= 12) key = (uint)(0x70 + f - 1);
                    break;
            }
        }
        return modifiers != 0 && key != 0;
    }
    private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY)
        {
            handled = true;
            switch (wParam.ToInt32()) { case HK_MAIN: if (IsVisible) Hide(); else ShowMain(); break; case HK_NOTES: ToggleNotes(); break; case HK_COLOR: BeginColorPick(); break; case HK_CLIP: ShowMain(); ShowPage("Clipboard"); break; }
        }
        return IntPtr.Zero;
    }

    private void CaptureClipboard()
    {
        if (store.MonitorClipboard == false || !IsLoaded) return;
        try
        {
            if (!Clipboard.ContainsText()) return;
            string text = Clipboard.GetText();
            if (string.IsNullOrWhiteSpace(text) || (store.Clips.Count > 0 && store.Clips[0].Text == text)) return;
            store.Clips.Insert(0, new ClipEntry { Text = text, Date = DateTime.Now });
            if (store.Clips.Count > 250) store.Clips.RemoveRange(250, store.Clips.Count - 250);
            SaveStore(); RefreshLists();
        }
        catch { /* Clipboard may be temporarily locked by another process. */ }
    }
    private void RefreshLists(string? filter = null)
    {
        shownClips.Clear();
        foreach (var c in store.Clips
            .Where(c => string.IsNullOrEmpty(filter) || c.Text.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(c => c.Pinned).ThenByDescending(c => c.Date))
        {
            var preview = c.Text.Replace("\r", " ").Replace("\n", " ");
            if (preview.Length > 180) preview = preview[..180] + "…";
            shownClips.Add((c.Pinned ? "📌  " : "") + preview);
        }
        shownNotes.Clear();
        foreach (var n in store.Notes)
        {
            var preview = n.Text.Replace("\r", " ").Replace("\n", " ");
            if (preview.Length > 100) preview = preview[..100] + "…";
            shownNotes.Add(string.IsNullOrWhiteSpace(preview) ? "(Empty note)" : preview);
        }
        SavedColorsList.Items.Refresh();
    }
    private void SaveStore()
    {
        try
        {
            Directory.CreateDirectory(dataDir);
            var tempFile = DataFile + ".tmp";
            File.WriteAllText(tempFile, JsonSerializer.Serialize(store, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(tempFile, DataFile, true);
        }
        catch (Exception ex)
        {
            tray?.ShowBalloonTip(2500, "ClipVault could not save", ex.Message, Forms.ToolTipIcon.Error);
        }
    }
    private void LoadStore()
    {
        try { if (File.Exists(DataFile)) store = JsonSerializer.Deserialize<Store>(File.ReadAllText(DataFile)) ?? new Store(); } catch { store = new Store(); }
    }
    private void SaveWindowPosition() { store.MainLeft = Left; store.MainTop = Top; SaveStore(); }

    private void ShowMain() { Show(); WindowState = WindowState.Normal; Activate(); }
    private void ShowPage(string page)
    {
        HomePage.Visibility = ClipboardPage.Visibility = NotesPage.Visibility = ColorsPage.Visibility = SettingsPage.Visibility = Visibility.Collapsed;
        PageTitle.Text = page switch { "Home" => "Welcome to ClipVault", "Clipboard" => "Clipboard Manager", "Notes" => "Sticky Notes", "Colors" => "Color Picker", _ => "Settings" };
        PageSubtitle.Text = page switch { "Home" => "Your small collection of useful Windows tools.", "Clipboard" => "Your recent copied text, stored on this PC.", "Notes" => "Quick reminders without the folder hunt.", "Colors" => "Sample and save colors from your screen.", _ => "Make ClipVault work the way you like." };
        switch (page) { case "Home": HomePage.Visibility = Visibility.Visible; break; case "Clipboard": ClipboardPage.Visibility = Visibility.Visible; break; case "Notes": NotesPage.Visibility = Visibility.Visible; break; case "Colors": ColorsPage.Visibility = Visibility.Visible; break; default: SettingsPage.Visibility = Visibility.Visible; break; }
    }
    private void Nav_Click(object sender, RoutedEventArgs e) => ShowPage((string)((Button)sender).Tag);
    private void OpenClipboard_Click(object sender, RoutedEventArgs e) => ShowPage("Clipboard");
    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => RefreshLists(SearchBox.Text);
    private ClipEntry? SelectedClip
    {
        get
        {
            var filtered = store.Clips
                .Where(c => string.IsNullOrEmpty(SearchBox.Text) || c.Text.Contains(SearchBox.Text, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(c => c.Pinned).ThenByDescending(c => c.Date).ToList();
            int i = ClipboardList.SelectedIndex;
            return i >= 0 && i < filtered.Count ? filtered[i] : null;
        }
    }
    private void ClipboardList_DoubleClick(object sender, MouseButtonEventArgs e) => CopySelectedClip();
    private void CopySelectedClip_Click(object sender, RoutedEventArgs e) => CopySelectedClip();
    private void PinSelectedClip_Click(object sender, RoutedEventArgs e) => TogglePinSelected();
    private void DeleteSelectedClip_Click(object sender, RoutedEventArgs e) => DeleteSelectedClip();
    private void CopySelectedClip()
    {
        var clip = SelectedClip;
        if (clip == null) return;
        try { Clipboard.SetText(clip.Text); tray?.ShowBalloonTip(1200, "ClipVault", "Copied to clipboard.", Forms.ToolTipIcon.Info); }
        catch (Exception ex) { MessageBox.Show("Could not copy this entry: " + ex.Message, "ClipVault"); }
    }
    private void TogglePinSelected()
    {
        var clip = SelectedClip;
        if (clip == null) return;
        clip.Pinned = !clip.Pinned;
        SaveStore(); RefreshLists(SearchBox.Text);
    }
    private void DeleteSelectedClip()
    {
        var clip = SelectedClip;
        if (clip == null) return;
        store.Clips.Remove(clip); SaveStore(); RefreshLists(SearchBox.Text);
    }
    private void ClearHistory_Click(object sender, RoutedEventArgs e) { if (MessageBox.Show("Delete all clipboard history?", "ClipVault", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes) { store.Clips.Clear(); SaveStore(); RefreshLists(); } }

    private void AddNote_Click(object sender, RoutedEventArgs e) { var note = new NoteData { Id = Guid.NewGuid().ToString("N"), Text = "New note...", Left = 180 + noteWindows.Count * 35, Top = 140 + noteWindows.Count * 35, Color = "#FFF29A" }; store.Notes.Add(note); SaveStore(); RefreshLists(); OpenNote(note); }
    private void OpenNote(NoteData data) { if (noteWindows.Any(n => n.Note.Id == data.Id)) { var existing = noteWindows.First(n => n.Note.Id == data.Id); existing.Show(); existing.Topmost = true; existing.Activate(); return; } var w = new NoteWindow(data, SaveStore, () => { store.Notes.RemoveAll(n => n.Id == data.Id); SaveStore(); RefreshLists(); }, () => noteWindows.RemoveAll(n => n.Note.Id == data.Id)); noteWindows.Add(w); w.Show(); }
    private void ShowAllNotes() { foreach (var n in store.Notes) OpenNote(n); }
    private void ShowNotes_Click(object sender, RoutedEventArgs e) => ShowAllNotes();
    private void NotesList_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        int index = NotesList.SelectedIndex;
        if (index >= 0 && index < store.Notes.Count) OpenNote(store.Notes[index]);
    }
    private void ToggleNotes() { if (noteWindows.Any(n => n.IsVisible)) { foreach (var n in noteWindows) n.Hide(); } else { ShowAllNotes(); foreach (var n in noteWindows) { n.Topmost = true; n.Show(); } } }

    private void PickColor_Click(object sender, RoutedEventArgs e) => BeginColorPick();
    private void BeginColorPick()
    {
        ShowMain(); ShowPage("Colors"); MessageBox.Show("Click OK, then click anywhere on your screen to sample that pixel. Press Esc to cancel.", "ClipVault Color Picker", MessageBoxButton.OK, MessageBoxImage.Information);
        wasMouseDown = false; pickerTimer.Start();
    }
    private void PickerTimer_Tick(object? sender, EventArgs e)
    {
        bool down = (Forms.Control.MouseButtons & Forms.MouseButtons.Left) != 0;
        if (down && !wasMouseDown)
        {
            var p = Forms.Cursor.Position; IntPtr dc = GetDC(IntPtr.Zero); uint c = GetPixel(dc, p.X, p.Y); ReleaseDC(IntPtr.Zero, dc);
            int r = (int)(c & 0xFF), g = (int)((c >> 8) & 0xFF), b = (int)((c >> 16) & 0xFF);
            currentHex = $"#{r:X2}{g:X2}{b:X2}"; currentRgb = $"RGB({r}, {g}, {b})";
            HexBox.Text = currentHex; RgbBox.Text = currentRgb; ColorPreview.Background = new SolidColorBrush(Color.FromRgb((byte)r, (byte)g, (byte)b)); pickerTimer.Stop();
        }
        wasMouseDown = down;
    }
    private void CopyHex_Click(object sender, RoutedEventArgs e) { Clipboard.SetText(currentHex); }
    private void CopyRgb_Click(object sender, RoutedEventArgs e) { Clipboard.SetText(currentRgb); }
    private void SaveColor_Click(object sender, RoutedEventArgs e) { if (!store.SavedColors.Contains(currentHex)) store.SavedColors.Add(currentHex); SaveStore(); SavedColorsList.Items.Refresh(); }

    private void Startup_Changed(object sender, RoutedEventArgs e) { if (!IsLoaded) return; SetStartup(StartupCheck.IsChecked == true); }
    private static bool IsStartupEnabled() { using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"); return k?.GetValue("ClipVault") != null; }
    private static void SetStartup(bool enabled)
    {
        try { using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true) ?? Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"); if (enabled) k.SetValue("ClipVault", '"' + Process.GetCurrentProcess().MainModule!.FileName! + '"'); else k.DeleteValue("ClipVault", false); }
        catch (Exception ex) { MessageBox.Show("Could not update startup setting: " + ex.Message, "ClipVault"); }
    }
    private void Clipboard_Changed(object sender, RoutedEventArgs e) { if (!IsLoaded) return; store.MonitorClipboard = ClipboardCheck.IsChecked == true; SaveStore(); }
    private void SaveSettings_Click(object sender, RoutedEventArgs e)
    {
        store.MainHotkey = MainHotkeyBox.Text.Trim(); store.NotesHotkey = NotesHotkeyBox.Text.Trim(); store.ColorHotkey = ColorHotkeyBox.Text.Trim(); store.ClipboardHotkey = ClipboardHotkeyBox.Text.Trim();
        var shortcuts = new[] { store.MainHotkey, store.NotesHotkey, store.ColorHotkey, store.ClipboardHotkey };
        if (shortcuts.Any(x => !TryParseHotkey(x, out _, out _)))
        {
            MessageBox.Show("A shortcut is invalid. Use formats like Ctrl+Shift+Space or Ctrl+Alt+N.", "ClipVault Settings");
            return;
        }
        if (shortcuts.Distinct(StringComparer.OrdinalIgnoreCase).Count() != shortcuts.Length)
        {
            MessageBox.Show("Each ClipVault action needs a different shortcut.", "ClipVault Settings");
            return;
        }
        SaveStore(); ApplyHotkeys(); MessageBox.Show("Settings saved. If a shortcut is already used by Windows or another app, choose a different one.", "ClipVault");
    }
    private void OpenDataFolder_Click(object sender, RoutedEventArgs e) { Process.Start(new ProcessStartInfo(dataDir) { UseShellExecute = true }); }
}

public class Store
{
    public List<ClipEntry> Clips { get; set; } = new(); public List<NoteData> Notes { get; set; } = new(); public ObservableCollection<string> SavedColors { get; set; } = new();
    public bool MonitorClipboard { get; set; } = true; public bool FirstRunShown { get; set; }
    public double MainLeft { get; set; } = -1;
    public double MainTop { get; set; } = -1;
    public string MainHotkey { get; set; } = "Ctrl+Shift+Space";
    public string NotesHotkey { get; set; } = "Ctrl+Shift+N";
    public string ColorHotkey { get; set; } = "Ctrl+Shift+C";
    public string ClipboardHotkey { get; set; } = "Ctrl+Shift+V";
}
public class ClipEntry { public string Text { get; set; } = ""; public DateTime Date { get; set; } public bool Pinned { get; set; } }
public class NoteData { public string Id { get; set; } = ""; public string Text { get; set; } = ""; public double Left { get; set; } public double Top { get; set; } public string Color { get; set; } = "#FFF29A"; }
