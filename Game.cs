using System.Windows;

namespace HeadFootball;

internal readonly record struct Controls(int Direction, bool Jump, bool KickPressed);

internal sealed class Match
{
    private enum GoalEntry { Field, Mouth, Behind }

    public const int Width = 960, Height = 540, Ground = 451;
    public const int LeftGoal = 96, RightGoal = Width - LeftGoal, GoalTop = 337;
    public const int BallRadius = 13;

    private const double Gravity = 1120;
    private const double HeadRadius = 20, TorsoRadius = 17, PlayerGap = 75;
    private const double KickDuration = 0.24, KickoffDelay = 0.75, GoalDelay = 0.95;

    // Точки контура сетки относительно перекладины.
    private static readonly Vector[] NetProfile =
    [
        new(-1, -4), new(12.5, 0), new(20.5, 6), new(29, 16),
        new(34.5, 26), new(38, 36), new(45.5, 46), new(49.5, 56),
        new(53.5, 66), new(57.5, 76), new(60, 86), new(62, 96),
        new(63.5, 106), new(63, 114)
    ];

    public sealed class Player
    {
        public double X, Y, Vx, Vy, KickTime, RunTime;
        public int Facing;

        public Vector Motion => new(Vx, Vy);
        public Vector Head => new(X + Facing * 2, Y - 63);
        public Vector Torso => new(X, Y - 27);
        public Vector Foot => new(X + Facing * 22, Y - BallRadius);

        public int Frame => KickTime switch
        {
            > 0.08 => 3,
            _ when Y < Ground - 1 => 2,
            _ when Math.Abs(Vx) > 25 && RunTime % 0.24 < 0.13 => 1,
            _ => 0
        };
    }

    public Player[] Players { get; } = new Player[2];
    public int[] Goals { get; } = [0, 0];
    public double Seconds { get; private set; } = 90;
    public Vector Ball { get; private set; }

    private readonly GoalEntry[] goalEntries = new GoalEntry[2];
    private Vector velocity;
    private double delay;
    private bool resetAfterGoal;

    public Match() => ResetPositions();

    public void Step(double dt, Controls first, Controls second)
    {
        if (delay > 0)
        {
            delay = Math.Max(0, delay - dt);
            if (delay == 0 && resetAfterGoal)
                ResetPositions();
            return;
        }

        Seconds = Math.Max(0, Seconds - dt);
        if (Seconds == 0)
            return;

        Player left = Players[0];
        Player right = Players[1];

        Move(left, first, dt);
        Move(right, second, dt);
        SeparatePlayers(left, right);

        Kick(left, first.KickPressed);
        Kick(right, second.KickPressed);

        // Два подшага мяча на один шаг игры (1/120 с).
        double ballStep = dt / 2;
        for (int step = 0; step < 2 && delay == 0; step++)
        {
            Vector previousBall = Ball;
            velocity.Y += Gravity * ballStep;
            Ball += velocity * ballStep;

            foreach (Player player in Players)
            {
                BounceFrom(player.Head, HeadRadius, player.Motion, 0.64);
                BounceFrom(player.Torso, TorsoRadius, player.Motion, 0.52);
            }

            BounceFrom(new Vector(LeftGoal, GoalTop), 5, default, 0.82);
            BounceFrom(new Vector(RightGoal, GoalTop), 5, default, 0.82);
            BounceFromGoalNet(previousBall, LeftGoal, -1);
            BounceFromGoalNet(previousBall, RightGoal, 1);
            BoundBall(ballStep);

            if (CrossedGoal(previousBall, LeftGoal, -1))
                Score(1);
            else if (CrossedGoal(previousBall, RightGoal, 1))
                Score(0);
            else if (Ball.Y >= Ground - BallRadius &&
                (Ball.X + BallRadius <= LeftGoal || Ball.X - BallRadius >= RightGoal))
                ResetPositions();
        }
    }

    private void BounceFromGoalNet(Vector previous, double line, int direction)
    {
        int index = direction < 0 ? 0 : 1;
        double previousDepth = (previous.X - line) * direction;
        double depth = (Ball.X - line) * direction;
        bool throughMouth = goalEntries[index] == GoalEntry.Mouth && previousDepth < BallRadius ||
            goalEntries[index] == GoalEntry.Field && previousDepth <= 0 && depth >= 0 && depth > previousDepth;
        // Сетка пропускает мяч в глубину ворот, пока он целиком не пересечёт линию.
        if (throughMouth && InsideGoal(previous.Y) && InsideGoal(Ball.Y))
            return;

        for (int i = 1; i < NetProfile.Length; i++)
        {
            Vector start = NetPoint(NetProfile[i - 1]);
            Vector edge = NetPoint(NetProfile[i]) - start;
            double t = Math.Clamp((Ball - start) * edge / edge.LengthSquared, 0, 1);
            BounceFrom(start + edge * t, 1.5, default, 0.60);
        }

        Vector NetPoint(Vector point) => new(line + direction * point.X, GoalTop + point.Y);
    }

    private bool CrossedGoal(Vector previous, double line, int direction)
    {
        int index = direction < 0 ? 0 : 1;
        double before = (previous.X - line) * direction;
        double depth = (Ball.X - line) * direction;

        if (depth <= -BallRadius)
            goalEntries[index] = GoalEntry.Field;
        else if (depth > 0 && !InsideGoal(Ball.Y))
            goalEntries[index] = GoalEntry.Behind;
        else if (goalEntries[index] == GoalEntry.Field && before <= 0 && depth > 0)
            goalEntries[index] = InsideGoal(previous.Y) ? GoalEntry.Mouth : GoalEntry.Behind;

        return goalEntries[index] == GoalEntry.Mouth && before < BallRadius && depth >= BallRadius;
    }

    private static bool InsideGoal(double height) =>
        height - BallRadius >= GoalTop && height + BallRadius <= Ground;

    private void ResetPositions()
    {
        Players[0] = new Player { X = 318, Y = Ground, Facing = 1 };
        Players[1] = new Player { X = 642, Y = Ground, Facing = -1 };
        Ball = new Vector(Width / 2, Ground - 116);
        velocity = default;
        Array.Fill(goalEntries, GoalEntry.Field);
        resetAfterGoal = false;
        delay = KickoffDelay;
    }

    private void Score(int player)
    {
        Goals[player]++;
        resetAfterGoal = true;
        delay = GoalDelay;
    }

    private static void Move(Player player, Controls input, double dt)
    {
        const double speed = 270;
        double target = input.Direction * speed;
        double acceleration = (input.Direction == 0 ? 2700 : 2250) * dt;
        player.Vx += Math.Clamp(target - player.Vx, -acceleration, acceleration);
        player.X = Math.Clamp(player.X + player.Vx * dt, LeftGoal + 20, RightGoal - 20);
        if (input.Direction != 0) player.Facing = input.Direction;

        if (input.Jump && player.Y >= Ground) player.Vy = -476;
        player.Vy += Gravity * dt;
        player.Y = Math.Min(Ground, player.Y + player.Vy * dt);
        if (player.Y >= Ground) player.Vy = 0;

        player.RunTime += dt;
        player.KickTime = Math.Max(0, player.KickTime - dt);
    }

    private static void SeparatePlayers(Player left, Player right)
    {
        if (Math.Abs(left.Y - right.Y) > 69 || Math.Abs(left.X - right.X) >= PlayerGap)
            return;
        if (left.X > right.X)
            (left, right) = (right, left);

        const double halfGap = PlayerGap / 2;
        double center = Math.Clamp((left.X + right.X) / 2, LeftGoal + 20 + halfGap,
            RightGoal - 20 - halfGap);
        left.X = center - halfGap;
        right.X = center + halfGap;
    }

    private void Kick(Player player, bool pressed)
    {
        if (!pressed || player.KickTime > 0)
            return;
        player.KickTime = KickDuration;
        Vector contact = Ball - player.Foot;
        if (contact.LengthSquared >= 44 * 44 || (Ball.X - player.X) * player.Facing < -13)
            return;
        double forward = Math.Max(16, contact.X * player.Facing);
        double angle = Math.Clamp(Math.Atan2(contact.Y, forward), -Math.PI / 3, Math.PI / 4);
        Vector normal = new(player.Facing * Math.Cos(angle), Math.Sin(angle));
        double incomingSpeed = velocity * normal;
        Vector tangent = velocity - normal * incomingSpeed;

        // Сохраняем движение вдоль поверхности и часть энергии отскока.
        double carriedSpeed = Math.Abs(incomingSpeed) * (incomingSpeed < 0 ? 0.40 : 0.20);
        velocity = normal * (520 + carriedSpeed) + tangent * 0.35 + player.Motion * 0.30;
        double speed = velocity.Length;
        if (speed > 750)
            velocity *= 750 / speed;
    }

    private void BounceFrom(Vector center, double radius, Vector surfaceVelocity, double bounce)
    {
        Vector offset = Ball - center;
        double distance = offset.Length;
        double limit = radius + BallRadius;
        if (distance >= limit)
            return;

        Vector normal = distance > 0.001 ? offset / distance : new Vector(0, -1);
        Ball = center + normal * limit;
        double inward = (velocity - surfaceVelocity) * normal;
        if (inward >= 0) return;

        velocity -= normal * ((1 + bounce) * inward);
        velocity.X = Math.Clamp(velocity.X, -750, 750);
        velocity.Y = Math.Clamp(velocity.Y, -750, 750);
    }

    private void BoundBall(double dt)
    {
        Vector position = Ball;
        if (position.Y >= Ground - BallRadius)
        {
            position.Y = Ground - BallRadius;
            velocity.Y = velocity.Y > 54 ? -velocity.Y * 0.62 : Math.Min(0, velocity.Y);
            velocity.X *= Math.Pow(0.53, dt);
        }
        if (position.X < BallRadius || position.X > Width - BallRadius)
        {
            velocity.X = Math.Abs(velocity.X) * (position.X < BallRadius ? 0.78 : -0.78);
            position.X = Math.Clamp(position.X, BallRadius, Width - BallRadius);
        }
        Ball = position;
    }
}
