using System.Windows;
using System.Windows.Media;
namespace HeadFootball;

public sealed class ArenaView : FrameworkElement
{
    private Match? match;
    internal void DrawScene(Match value)
    {
        match = value;
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc)
    {
        if (match is null)
            return;
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(9, 22, 46)), null, new Rect(0, 0, 960, 540));
        dc.DrawRectangle(Brushes.DarkGreen, null, new Rect(0, Match.Ground, 960, 89));
        dc.DrawLine(new Pen(Brushes.White, 2), new Point(0, Match.Ground), new Point(960, Match.Ground));
                foreach ((double line, int direction) in new[] { ((double)Match.LeftGoal, -1), ((double)Match.RightGoal, 1) })
        {
            Vector[] outline = GoalNet.Outline(line, direction);
            for (int i = 1; i < outline.Length; i++)
                dc.DrawLine(new Pen(Brushes.White, 3), (Point)outline[i - 1], (Point)outline[i]);
            dc.DrawEllipse(Brushes.White, null, new Point(line, Match.GoalTop), 5, 5);
        }
        for (int i = 0; i < match.Players.Length; i++)
        {
            Match.Player player = match.Players[i];
            dc.DrawRectangle(i == 0 ? Brushes.DeepSkyBlue : Brushes.HotPink, null,
                new Rect(player.X - 20, player.Y - 82, 40, 82));
                        dc.DrawLine(new Pen(Brushes.White, 3), new Point(player.X, player.Y - 68),
                new Point(player.X + player.Facing * 22, player.Y - 68));
        }
        dc.DrawEllipse(Brushes.White, new Pen(Brushes.Black, 2), (Point)match.Ball, Match.BallRadius, Match.BallRadius);

    }
}
