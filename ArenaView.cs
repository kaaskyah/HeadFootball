using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HeadFootball;

public sealed class ArenaView : FrameworkElement
{
    private const int MatchTurfTop = 391;
    private const int MatchStadiumHeight = 320;

    private static readonly Dictionary<string, SolidColorBrush> Palette = [];
    private static readonly (BitmapSource Back, BitmapSource Front) GoalLayers = SplitGoal();
    private readonly BitmapSource[][] players = Footballer.All.Select(player => LoadFrames(player.Asset)).ToArray();
    private readonly BitmapSource[][] shooters = Footballer.All.Select(player => LoadFrames(player.Asset + "-penalty")).ToArray();
    private readonly BitmapSource[][] keepers = [LoadFrames("cherchesov"), LoadFrames("akinfeev")];
    private readonly DrawingGroup field;
    private readonly DrawingGroup penaltyField;
    private readonly DrawingGroup goalForeground = CacheGoalForeground();
    private readonly DrawingGroup ballSprite = CreateBallSprite();
    private readonly DrawingVisual visual = new();

    public ArenaView()
    {
        BitmapSource stadium = LoadTexture("stadium");
        field = CacheScene(stadium, false);
        penaltyField = CacheScene(stadium, true);
        AddVisualChild(visual);
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        RenderOptions.SetEdgeMode(visual, EdgeMode.Aliased);
    }

    protected override int VisualChildrenCount => 1;

    protected override Visual GetVisualChild(int index) =>
        index == 0 ? visual : throw new ArgumentOutOfRangeException(nameof(index));

    internal void DrawScene(Match match, PenaltyGame? series, int firstCharacter = 0, int secondCharacter = 1)
    {
        BitmapScalingMode scaling = series is null ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality;
        if (RenderOptions.GetBitmapScalingMode(this) != scaling)
            RenderOptions.SetBitmapScalingMode(this, scaling);

        using DrawingContext dc = visual.RenderOpen();
        if (series is not null)
        {
            dc.DrawDrawing(penaltyField);
            DrawPenalty(dc, series, firstCharacter, secondCharacter);
            return;
        }

        dc.DrawDrawing(field);
        for (int i = 0; i < match.Players.Length; i++)
        {
            Match.Player player = match.Players[i];
            int character = i == 0 ? firstCharacter : secondCharacter;
            DrawSprite(dc, players[character][player.Frame], player.Facing < 0, player.X, player.Y, 1, 94);
        }

        DrawBall(dc, match.Ball.X, match.Ball.Y, 1);
        dc.DrawDrawing(goalForeground);
    }

    private void DrawPenalty(DrawingContext dc, PenaltyGame series, int firstCharacter, int secondCharacter)
    {
        Point position = series.KeeperPosition;
        DrawSprite(dc, keepers[series.Keeper][series.KeeperFrame], series.MirrorKeeper,
            position.X, position.Y, PenaltyGame.KeeperScale, PenaltyGame.KeeperBaseline);

        double progress = series.Approach;
        double shooterX = 385 + 73 * progress;
        double shooterY = 458 - 23 * progress;
        int shooter = series.Shooter == 0 ? firstCharacter : secondCharacter;
        DrawSprite(dc, shooters[shooter][series.ShooterFrame], false,
            shooterX, shooterY, PenaltyGame.ShooterScale +
                (PenaltyGame.ShooterStrikeScale - PenaltyGame.ShooterScale) * progress, 92);

        Point spot = PenaltyGame.Spot;
        if (series.State == PenaltyGame.Phase.Aim)
            DrawTimingRing(dc, spot, series.Pulse, TimingBrush(series.AimAccuracy));
        DrawBall(dc, series.BallPosition.X, series.BallPosition.Y, series.BallScale);
    }

    private static void DrawTimingRing(DrawingContext dc, Point center, double pulse, Brush color)
    {
        const int pixel = 2;
        int width = (int)Math.Round((22 + 19 * pulse) / pixel) * pixel;
        int height = (int)Math.Round((7 + 7 * pulse) / pixel) * pixel;
        for (int y = -height - pixel; y < height + pixel; y += pixel)
        for (int x = -width - pixel; x < width + pixel; x += pixel)
        {
            double dx = x + pixel / 2.0, dy = y + pixel / 2.0;
            bool Inside(int rx, int ry) => dx * dx / (rx * rx) + dy * dy / (ry * ry) <= 1;
            if (!Inside(width, height) || Inside(width - pixel, height - pixel))
                continue;
            dc.DrawRectangle(color, null, new Rect(center.X + x, center.Y + y, pixel, pixel));
        }
    }

    internal static Brush TimingBrush(PenaltyGame.Accuracy accuracy) => Paint(accuracy switch
    {
        PenaltyGame.Accuracy.Clean => "#00F084",
        PenaltyGame.Accuracy.Inaccurate => "#FFD300",
        _ => "#FF0045"
    });

    private static void DrawSprite(DrawingContext dc, BitmapSource sprite, bool mirror,
        double x, double y, double scale, int baseline)
    {
        x = Math.Round(x);
        y = Math.Round(y);
        if (mirror)
            dc.PushTransform(new ScaleTransform(-1, 1, x, y));
        dc.DrawImage(sprite, new Rect(x - 48 * scale, y - baseline * scale, 96 * scale, 96 * scale));
        if (mirror)
            dc.Pop();
    }

    private void DrawBall(DrawingContext dc, double x, double y, double scale)
    {
        double radius = Match.BallRadius * scale;
        dc.PushTransform(new MatrixTransform(radius, 0, 0, radius, x, y));
        dc.DrawDrawing(ballSprite);
        dc.Pop();
    }

    private static DrawingGroup CreateBallSprite()
    {
        var drawing = new DrawingGroup();
        RenderOptions.SetBitmapScalingMode(drawing, BitmapScalingMode.NearestNeighbor);
        drawing.Children.Add(new ImageDrawing(LoadTexture("ball-match"), new Rect(-1, -1, 2, 2)));
        drawing.Freeze();
        return drawing;
    }

    internal static BitmapSource LoadTexture(string name)
    {
        string assembly = typeof(ArenaView).Assembly.GetName().Name!;
        var bitmap = new BitmapImage(new Uri($"pack://application:,,,/{assembly};component/Assets/{name}.png"));
        bitmap.Freeze();
        return bitmap;
    }

    private static BitmapSource[] LoadFrames(string name)
    {
        BitmapSource source = LoadTexture(name);
        int frameSize = source.PixelHeight;
        return Enumerable.Range(0, 4).Select(index =>
        {
            var frame = new CroppedBitmap(source, new Int32Rect(index * frameSize, 0, frameSize, frameSize));
            frame.Freeze();
            return (BitmapSource)frame;
        }).ToArray();
    }

    private static DrawingGroup CacheScene(BitmapSource stadium, bool penalty)
    {
        var scene = new DrawingGroup();
        using (DrawingContext dc = scene.Open())
        {
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, Match.Width, Match.Height)));
            if (penalty)
            {
                dc.DrawImage(stadium, new Rect(0, -89, Match.Width, 326));
                DrawPenaltyPitch(dc);
                FrontGoal(dc);
            }
            else
            {
                DrawMatchPitch(dc, stadium);
            }
            dc.Pop();
        }
        scene.Freeze();
        return scene;
    }

    private static void DrawMatchPitch(DrawingContext dc, BitmapSource stadium)
    {
        int stadiumTop = MatchTurfTop - MatchStadiumHeight;
        Rect(dc, 0, 0, Match.Width, stadiumTop, "#09162E");
        dc.DrawImage(stadium, new Rect(0, stadiumTop, Match.Width, MatchStadiumHeight));

        BitmapSource pitch = LoadTexture("pitch-match");
        double pitchHeight = Match.Width * (double)pitch.PixelHeight / pitch.PixelWidth;
        dc.DrawImage(pitch, new Rect(0, MatchTurfTop, Match.Width, pitchHeight));

        DrawSideGoal(dc, false);
        dc.PushTransform(new ScaleTransform(-1, 1, Match.Width / 2, 0));
        DrawSideGoal(dc, false);
        dc.Pop();
    }

    private static void DrawSideGoal(DrawingContext dc, bool foreground)
    {
        BitmapSource goal = foreground ? GoalLayers.Front : GoalLayers.Back;
        const int goalTop = Match.GoalTop - 4;
        const int goalHeight = Match.Ground - goalTop;
        double goalWidth = goalHeight * (double)goal.PixelWidth / goal.PixelHeight;
        var goalBounds = new Rect(Match.LeftGoal + 7 - goalWidth, goalTop, goalWidth, goalHeight);
        dc.DrawImage(goal, goalBounds);
    }

    private static (BitmapSource Back, BitmapSource Front) SplitGoal()
    {
        var source = new FormatConvertedBitmap(LoadTexture("goal-side"), PixelFormats.Pbgra32, null, 0);
        int width = source.PixelWidth, height = source.PixelHeight, stride = width * 4;
        var pixels = new byte[height * stride];
        source.CopyPixels(pixels, stride, 0);
        var back = new byte[pixels.Length];
        var front = new byte[pixels.Length];

        var nearSide = new StreamGeometry();
        using (StreamGeometryContext pen = nearSide.Open())
        {
            pen.BeginFigure(new Point(0, height), true, true);
            pen.PolyBezierTo([
                new Point(width * 0.12, height * 0.51),
                new Point(width * 0.42, height * 0.26),
                new Point(width * 0.84, height * 0.24)
            ], true, false);
            pen.LineTo(new Point(width * 0.84, height), true, false);
        }

        // Assign whole source pixels to one layer so translucent net cords keep their original opacity.
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            byte[] layer = nearSide.FillContains(new Point(x + 0.5, y + 0.5)) ? front : back;
            int index = y * stride + x * 4;
            Buffer.BlockCopy(pixels, index, layer, index, 4);
        }
        BitmapSource MakeLayer(byte[] data)
        {
            var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, data, stride);
            bitmap.Freeze();
            return bitmap;
        }
        return (MakeLayer(back), MakeLayer(front));
    }

    private static DrawingGroup CacheGoalForeground()
    {
        var scene = new DrawingGroup();
        using (DrawingContext dc = scene.Open())
        {
            DrawSideGoal(dc, true);
            dc.PushTransform(new ScaleTransform(-1, 1, Match.Width / 2, 0));
            DrawSideGoal(dc, true);
            dc.Pop();
        }
        scene.Freeze();
        return scene;
    }

    private static void DrawPenaltyPitch(DrawingContext dc)
    {
        const int top = 236;
        dc.DrawImage(LoadTexture("pitch-penalty"), new Rect(0, top, Match.Width, Match.Height - top));

        int left = PenaltyGame.Center - PenaltyGame.GoalWidth / 2;
        int right = PenaltyGame.Center + PenaltyGame.GoalWidth / 2;
        const string line = "#ACC99B";
        Rect(dc, 0, PenaltyGame.GoalLine, Match.Width, 2, line);
        Polygon(dc, line, new Point(left - 49, PenaltyGame.GoalLine),
            new Point(left - 46, PenaltyGame.GoalLine), new Point(left - 130, 346), new Point(left - 134, 346));
        Polygon(dc, line, new Point(right + 46, PenaltyGame.GoalLine),
            new Point(right + 49, PenaltyGame.GoalLine), new Point(right + 134, 346), new Point(right + 130, 346));
        Rect(dc, left - 134, 345, right - left + 268, 3, line);
        Rect(dc, PenaltyGame.Spot.X - 3, PenaltyGame.Spot.Y, 6, 2, line);

    }

    private static void FrontGoal(DrawingContext dc)
    {
        int left = PenaltyGame.Center - PenaltyGame.GoalWidth / 2;
        BitmapSource goal = LoadTexture("goal-penalty");
        // Map the opening between the white posts, not the transparent image canvas, to 7.32 : 2.44.
        var opening = new Rect(156, 96, 1860, 604);
        double sx = PenaltyGame.GoalWidth / opening.Width;
        double sy = PenaltyGame.GoalHeight / opening.Height;
        dc.DrawImage(goal, new Rect(left - opening.X * sx, PenaltyGame.Crossbar - opening.Y * sy,
            goal.PixelWidth * sx, goal.PixelHeight * sy));
    }

    private static void Polygon(DrawingContext dc, string color, Point start, params Point[] points)
    {
        var path = new StreamGeometry();
        using (StreamGeometryContext pen = path.Open())
        {
            pen.BeginFigure(start, true, true);
            pen.PolyLineTo(points, true, false);
        }
        dc.DrawGeometry(Paint(color), null, path);
    }

    private static void Rect(DrawingContext dc, double x, double y, double w, double h, string color) =>
        dc.DrawRectangle(Paint(color), null, new Rect(x, y, w, h));

    internal static Brush Paint(string color)
    {
        if (!Palette.TryGetValue(color, out SolidColorBrush? brush))
        {
            brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            brush.Freeze();
            Palette.Add(color, brush);
        }
        return brush;
    }
}

public sealed class PixelFrame : Decorator
{
    private static readonly (string Face, string Edge, string Highlight)[] Colors =
    [
        ("#010056", "#0232FF", "#00EEFF"),
        ("#0232FF", "#00EEFF", "#FFFFFF"),
        ("#00EEFF", "#FFFFFF", "#FFFFFF"),
        ("#010056", "#9A00FF", "#FF51A2"),
        ("#010056", "#00EEFF", "#00EEFF"),
        ("#010056", "#FF51A2", "#FF51A2")
    ];

    public static readonly DependencyProperty VariantProperty = DependencyProperty.Register(
        nameof(Variant), typeof(int), typeof(PixelFrame), new FrameworkPropertyMetadata(0,
            FrameworkPropertyMetadataOptions.AffectsRender));

    public int Variant
    {
        get => (int)GetValue(VariantProperty);
        set => SetValue(VariantProperty, value);
    }

    public PixelFrame() => RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 16 || h < 16)
            return;

        var (face, edge, highlight) = Colors[Variant];
        if (Variant >= 4)
        {
            DrawSteppedPlate(dc, edge, 0, 0, w, h, 3);
            DrawSteppedPlate(dc, face, 4, 4, w - 8, h - 8, 2);
            return;
        }
        DrawPlate(dc, edge, 0, 0, w, h - 3, 5);
        DrawPlate(dc, face, 1, 1, w - 2, h - 5, 4);
        dc.DrawRectangle(ArenaView.Paint(highlight), null, new Rect(7, 1, w - 14, 1));
    }

    private static void DrawSteppedPlate(DrawingContext dc, string color, double x, double y,
        double width, double height, int steps)
    {
        const int pixel = 4;
        for (int row = 0; row <= steps; row++)
        {
            int insetX = (steps - row) * pixel;
            int insetY = row * pixel;
            dc.DrawRectangle(ArenaView.Paint(color), null,
                new Rect(x + insetX, y + insetY, width - 2 * insetX, height - 2 * insetY));
        }
    }

    private static void DrawPlate(DrawingContext dc, string color, double x, double y, double w, double h, int corner)
    {
        Brush brush = ArenaView.Paint(color);
        dc.DrawRectangle(brush, null, new Rect(x + corner, y, w - 2 * corner, h));
        dc.DrawRectangle(brush, null, new Rect(x + 2, y + 2, w - 4, h - 4));
        dc.DrawRectangle(brush, null, new Rect(x, y + corner, w, h - 2 * corner));
    }
}

public sealed class PenaltyMark : FrameworkElement
{
    public bool? Outcome { get; private set; }
    public bool IsCurrent { get; private set; }

    public PenaltyMark()
    {
        Width = Height = 22;
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
    }

    internal void Update(bool? outcome, bool current)
    {
        if (Outcome == outcome && IsCurrent == current)
            return;
        Outcome = outcome;
        IsCurrent = current;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        Brush fill = ArenaView.Paint(Outcome switch { true => "#00DD00", false => "#FF2020", _ => "#010056" });
        Brush border = Outcome is not null ? fill : ArenaView.Paint(IsCurrent ? "#FFFFFF" : "#255BFF");
        dc.DrawRectangle(border, null, new Rect(0, 0, 22, 22));
        dc.DrawRectangle(fill, null, new Rect(2, 2, 18, 18));
        Brush white = ArenaView.Paint("#FFFFFF");
        if (Outcome == true)
        {
            foreach ((int x, int y) in new[] { (3, 9), (5, 11), (7, 13), (9, 11), (11, 9), (13, 7), (15, 5) })
                dc.DrawRectangle(white, null, new Rect(x, y, 4, 4));
        }
        else if (Outcome == false)
        {
            for (int i = 0; i < 6; i++)
            {
                dc.DrawRectangle(white, null, new Rect(4 + i * 2, 4 + i * 2, 4, 4));
                dc.DrawRectangle(white, null, new Rect(14 - i * 2, 4 + i * 2, 4, 4));
            }
        }
    }
}
