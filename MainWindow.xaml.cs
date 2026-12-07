using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace HeadFootball;

public partial class MainWindow : Window
{
    private const double StepTime = 1.0 / 120;
    private readonly HashSet<Key> held = [];
    private readonly HashSet<Key> pressed = [];
    private Match match = new();
    private TimeSpan? lastFrame;
    private double accumulator;

    [STAThread]
    public static void Main() => new Application().Run(new MainWindow());

    public MainWindow()
    {
        InitializeComponent();
        CompositionTarget.Rendering += RenderFrame;
        Draw();
    }

    protected override void OnClosed(EventArgs e)
    {
        CompositionTarget.Rendering -= RenderFrame;
        base.OnClosed(e);
    }

    protected override void OnDeactivated(EventArgs e)
    {
        held.Clear();
        pressed.Clear();
        lastFrame = null;
        accumulator = 0;
        base.OnDeactivated(e);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.R && !e.IsRepeat)
        {
            match = new Match();
            held.Clear();
            pressed.Clear();
            accumulator = 0;
        }
        if (e.Key is Key.A or Key.D or Key.W or Key.Space or Key.Left or Key.Right or Key.Up or Key.Enter)
        {
            if (!e.IsRepeat && held.Add(e.Key))
                pressed.Add(e.Key);
            e.Handled = true;
        }
    }

    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        base.OnPreviewKeyUp(e);
        held.Remove(e.Key);
    }

    private Controls ReadControls(Key left, Key right, Key jump, Key kick) => new(
        Convert.ToInt32(held.Contains(right)) - Convert.ToInt32(held.Contains(left)),
        pressed.Contains(jump), pressed.Contains(kick));

    private void RenderFrame(object? sender, EventArgs e)
    {
        TimeSpan now = ((RenderingEventArgs)e).RenderingTime;
        if (now == lastFrame)
            return;
        if (IsActive && lastFrame is TimeSpan previous)
        {
            // Большую задержку ограничиваем: окно не должно догонять минуты симуляции.
            accumulator += Math.Clamp((now - previous).TotalSeconds, 0, 0.10);
            while (accumulator >= StepTime)
            {
                accumulator -= StepTime;
                match.Step(StepTime, ReadControls(Key.A, Key.D, Key.W, Key.Space),
                        ReadControls(Key.Left, Key.Right, Key.Up, Key.Enter));
                pressed.Clear();
            }
        }
        lastFrame = now;
        Draw();
    }

    private void Draw()
    {
        Arena.DrawScene(match);
        Status.Text = match.Seconds > 0
                ? $"{match.Goals[0]} : {match.Goals[1]}   ·   {Math.Ceiling(match.Seconds):0} с"
                : $"Матч окончен · {match.Goals[0]} : {match.Goals[1]} · R — реванш";
    }
}
