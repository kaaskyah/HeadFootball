using System.Windows;

namespace HeadFootball;

public partial class MainWindow : Window
{
    [STAThread]
    public static void Main() => new Application().Run(new MainWindow());

    public MainWindow()
    {
        InitializeComponent();
        Status.Text = "Head Football";
    }
}
