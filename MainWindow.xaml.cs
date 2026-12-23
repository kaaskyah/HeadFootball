using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace HeadFootball;

public partial class MainWindow : Window
{
    private const double StepTime = 1.0 / 120;
    private readonly HashSet<Key> held = [];
    private readonly HashSet<Key> pressed = [];
    private readonly GameViewModel vm = new();
    private TimeSpan? lastFrame;
    private double remaining;

    [STAThread]
    public static void Main() => new Application().Run(new MainWindow());

    public MainWindow()
    {
        InitializeComponent();
        DataContext = vm;
        vm.InputResetRequested += ResetInput;
        vm.SceneChanged += () =>
        {
            if (vm.IsPlaying)
                Keyboard.Focus(this);
            Arena.InvalidateVisual();
        };
        PreviewKeyDown += ReadKey;
        PreviewKeyUp += (_, e) => held.Remove(e.Key);
        Deactivated += (_, _) => ResetInput();
        CompositionTarget.Rendering += RenderFrame;
        Closed += (_, _) => CompositionTarget.Rendering -= RenderFrame;
    }

    private void ResetInput()
    {
        held.Clear();
        pressed.Clear();
        remaining = 0;
        lastFrame = null;
    }

    private void ReadKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            vm.ShowMenu();
            e.Handled = true;
        }
        else if (vm.IsMenu && e.Key is Key.A or Key.D or Key.Left or Key.Right)
        {
            int player = e.Key is Key.A or Key.D ? 0 : 1;
            if (!e.IsRepeat)
                vm.Change(player, e.Key is Key.A or Key.Left ? -1 : 1);
            e.Handled = true;
        }
        else if (vm.IsPlaying && e.Key is Key.A or Key.D or Key.W or Key.Space or Key.Left or Key.Right or Key.Up or Key.Enter)
        {
            if (!e.IsRepeat && held.Add(e.Key))
                pressed.Add(e.Key);
            e.Handled = true;
        }
    }

    private Controls ReadControls(Key left, Key right, Key jump, Key kick)
    {
        int direction = (held.Contains(right) ? 1 : 0) - (held.Contains(left) ? 1 : 0);
        return new Controls(direction, pressed.Contains(jump), pressed.Contains(kick));
    }

    private void RenderFrame(object? sender, EventArgs e)
    {
        if (!vm.IsPlaying || !IsActive)
            return;
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (lastFrame is TimeSpan previous)
            remaining += Math.Min(0.1, (now - previous).TotalSeconds);
        lastFrame = now;

        // При низком FPS за один кадр может пройти несколько шагов физики.
        while (remaining >= StepTime && vm.IsPlaying)
        {
            remaining -= StepTime;
            vm.Advance(StepTime, ReadControls(Key.A, Key.D, Key.W, Key.Space),
                ReadControls(Key.Left, Key.Right, Key.Up, Key.Enter));
            pressed.Clear();
        }
        vm.UpdateHud();
        Arena.InvalidateVisual();
    }
}
