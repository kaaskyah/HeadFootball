using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HeadFootball;

public sealed class ArenaView : FrameworkElement
{
    private static readonly Dictionary<string, BitmapSource> images = new();

    // Картинку читаем один раз, потом берём из словаря.
    internal static BitmapSource Load(string name)
    {
        if (!images.TryGetValue(name, out var image))
        {
            image = new BitmapImage(new Uri($"pack://application:,,,/Assets/{name}.png"));
            images[name] = image;
        }
        return image;
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (DataContext is not GameViewModel vm)
            return;

        var field = new Rect(0, 0, Match.Width, Match.Height);
        if (vm.Series is PenaltyGame series)
        {
            dc.DrawImage(Load("penalty-bg"), field);
            DrawPenalty(dc, series, vm.Characters);
            return;
        }

        var match = vm.Match;
        dc.DrawImage(Load("match-bg"), field);
        for (int i = 0; i < 2; i++)
        {
            var player = match.Players[i];
            string name = Footballer.All[vm.Characters[i]].Asset;
            DrawSprite(dc, name, player.Frame, player.Facing < 0, player.X, player.Y, 1, 94);
        }
        DrawBall(dc, match.Ball.X, match.Ball.Y, 1);
        dc.DrawImage(Load("match-front"), field);
    }

    private static void DrawPenalty(DrawingContext dc, PenaltyGame game, int[] characters)
    {
        string keeper = game.Keeper == 0 ? "cherchesov" : "akinfeev";
        var pos = game.KeeperPosition;
        DrawSprite(dc, keeper, game.KeeperFrame, game.MirrorKeeper,
            pos.X, pos.Y, PenaltyGame.KeeperScale, PenaltyGame.KeeperBaseline);

        string shooter = Footballer.All[characters[game.Shooter]].Asset + "-penalty";
        int shooterX = game.State == PenaltyGame.Phase.Aim ? 407 : 458;
        DrawSprite(dc, shooter, game.ShooterFrame, false, shooterX, 435, PenaltyGame.ShooterStrikeScale, 92);

        if (game.State == PenaltyGame.Phase.Aim)
        {
            double x = 22 + 19 * game.Pulse;
            double y = 7 + 7 * game.Pulse;
            var spot = PenaltyGame.Spot;
            dc.DrawImage(Load("ring-" + game.AimAccuracy), new Rect(spot.X - x, spot.Y - y, 2 * x, 2 * y));
        }
        DrawBall(dc, game.BallPosition.X, game.BallPosition.Y, PenaltyGame.FixedBallScale);
    }

    private static void DrawBall(DrawingContext dc, double x, double y, double scale)
    {
        double r = Match.BallRadius * scale;
        dc.DrawImage(Load("ball-match"), new Rect(x - r, y - r, 2 * r, 2 * r));
    }

    private static void DrawSprite(DrawingContext dc, string name, int frame, bool mirror,
        double x, double y, double scale, int baseline)
    {
        // На каждом листе четыре квадратных кадра в один ряд.
        string key = name + frame;
        if (!images.TryGetValue(key, out var sprite))
        {
            var sheet = Load(name);
            int size = sheet.PixelHeight;
            sprite = new CroppedBitmap(sheet, new Int32Rect(frame * size, 0, size, size));
            images[key] = sprite;
        }
        x = Math.Round(x);
        y = Math.Round(y);
        if (mirror)
            dc.PushTransform(new ScaleTransform(-1, 1, x, y));
        dc.DrawImage(sprite, new Rect(x - 48 * scale, y - baseline * scale, 96 * scale, 96 * scale));
        if (mirror)
            dc.Pop();
    }
}
