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
    private readonly DrawingGroup field;
    private readonly DrawingGroup goalForeground = CacheGoalForeground();
    private readonly DrawingGroup ballSprite = CreateBallSprite();
    private readonly DrawingVisual visual = new();

    public ArenaView()
    {
        BitmapSource stadium = LoadTexture("stadium");
        field = CacheScene(stadium);
        AddVisualChild(visual);
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        RenderOptions.SetEdgeMode(visual, EdgeMode.Aliased);
    }

    protected override int VisualChildrenCount => 1;

    protected override Visual GetVisualChild(int index) =>
        index == 0 ? visual : throw new ArgumentOutOfRangeException(nameof(index));

    internal void DrawScene(Match match, int firstCharacter = 0, int secondCharacter = 1)
    {
        using DrawingContext dc = visual.RenderOpen();
        dc.DrawDrawing(field);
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
            int character = i == 0 ? firstCharacter : secondCharacter;
            DrawSprite(dc, players[character][player.Frame], player.Facing < 0, player.X, player.Y, 1, 94);
        }
        DrawBall(dc, match.Ball.X, match.Ball.Y, 1);
        dc.DrawDrawing(goalForeground);
    }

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

    private static DrawingGroup CacheScene(BitmapSource stadium)
    {
        var scene = new DrawingGroup();
        using (DrawingContext dc = scene.Open())
        {
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, Match.Width, Match.Height)));
            DrawMatchPitch(dc, stadium);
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

