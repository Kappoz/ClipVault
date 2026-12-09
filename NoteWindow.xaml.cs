using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
namespace ClipVault;

public partial class NoteWindow : Window
{
    public NoteData Note { get; }
    private readonly Action save;
    private readonly Action deleted;
    private readonly Action closed;
    private bool closingForExit;
    private bool initializing = true;
    private readonly string[] colors = { "#FFF29A", "#BDE7FF", "#C9F2C7", "#F8C9D8", "#DCCBFF", "#FFD8A8" };
    public NoteWindow(NoteData note, Action saveAction, Action deleteAction, Action closedAction)
    {
        InitializeComponent(); Topmost = true; Note = note; save = saveAction; deleted = deleteAction; closed = closedAction;
        NoteText.Text = note.Text; Background = (Brush)new BrushConverter().ConvertFromString(note.Color)!; ((Border)Content).Background = Background;
        var workArea = SystemParameters.WorkArea;
        Left = Math.Clamp(note.Left, workArea.Left, Math.Max(workArea.Left, workArea.Right - Width));
        Top = Math.Clamp(note.Top, workArea.Top, Math.Max(workArea.Top, workArea.Bottom - Height));
        Note.Left = Left; Note.Top = Top;
        initializing = false;
        LocationChanged += (_, _) => SavePosition(); SizeChanged += (_, _) => SavePosition();
        Closing += (_, e) => { if (!closingForExit) { e.Cancel = true; Hide(); SavePosition(); } else closed(); };
    }
    private void SavePosition() { if (initializing) return; Note.Left = Left; Note.Top = Top; save(); }
    private void NoteText_TextChanged(object sender, TextChangedEventArgs e) { if (initializing) return; Note.Text = NoteText.Text; save(); }
    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); }
    private void Hide_Click(object sender, RoutedEventArgs e) => Hide();
    private void Color_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        foreach (var color in colors)
        {
            var item = new MenuItem { Header = color, Background = (Brush)new BrushConverter().ConvertFromString(color)!, Tag = color };
            item.Click += (_, _) => { Note.Color = color; Background = item.Background; ((Border)Content).Background = item.Background; save(); };
            menu.Items.Add(item);
        }
        menu.Items.Add(new Separator()); var delete = new MenuItem { Header = "Delete note" }; delete.Click += (_, _) => { closingForExit = true; deleted(); Close(); }; menu.Items.Add(delete); menu.IsOpen = true;
    }
    public void CloseFromOwner() { closingForExit = true; Close(); }
}
