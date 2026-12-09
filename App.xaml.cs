namespace ClipVault;

// Explicitly qualify WPF Application because WinForms is also enabled
// for the system-tray icon and exposes a conflicting Application type.
public partial class App : System.Windows.Application { }
