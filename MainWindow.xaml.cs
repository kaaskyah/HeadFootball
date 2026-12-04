using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace HeadFootball;

public partial class MainWindow : Window
{
    private const double StepTime = 1.0 / 120;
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
                match.Step(StepTime);
            }
        }
        lastFrame = now;
        Draw();
    }

    private void Draw()
    {
        Arena.DrawScene(match);
        Status.Text = $"Шаг 1/120 с · время {match.Elapsed:0.00}";
    }
}
