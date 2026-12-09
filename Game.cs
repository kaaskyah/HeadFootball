using System.Windows;

namespace HeadFootball;

internal readonly record struct Controls(int Direction, bool Jump, bool KickPressed);

internal sealed class Match
{
    private enum GoalEntry { Field, Mouth, Behind }

    public const int Width = 960;
    public const int Height = 540;
    public const int Ground = 451;
    public const int LeftGoal = 96;
    public const int RightGoal = Width - LeftGoal;
    public const int GoalTop = 337;
    public const int BallRadius = 13;

    private const double Gravity = 1120;
    private const double HeadRadius = 20;
    private const double TorsoRadius = 17;
    private const double PlayerGap = 40;
    private const double ReliefGap = 72;
    private const double KickDuration = 0.24;
    private const double KickoffDelay = 0.75;
    private const double GoalDelay = 0.95;
    private const double BallPhysicsStep = 1.0 / 240;

    public sealed class Player
    {
        public double X, Y, Vx, Vy, KickTime, RunTime;
        public int Facing;

        public int Frame => KickTime > 0.08 ? 3 : Y < Ground - 1 ? 2
            : Math.Abs(Vx) > 25 && RunTime % 0.24 < 0.13 ? 1 : 0;
    }

    public Player[] Players { get; } = [new(), new()];
    public int[] Goals { get; } = [0, 0];
    public double Seconds { get; private set; } = 90;
    public int? Scorer { get; private set; }
    public Vector Ball { get; private set; }
    public bool Kickoff => delay > 0 && Scorer is null;

    private readonly GoalEntry[] goalEntries = new GoalEntry[2];
    private Vector velocity;
    private double delay;
    private double reliefTime;

    public Match()
    {
        ResetPositions();
    }

    public void Step(double dt, Controls first, Controls second)
    {
        if (delay > 0)
        {
            delay = Math.Max(0, delay - dt);
            if (delay == 0 && Scorer is not null)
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
        if (reliefTime > 0)
            reliefTime = Math.Max(0, reliefTime - dt);
        SeparatePlayers(reliefTime > 0 ? ReliefGap : PlayerGap);

        Kick(left, first.KickPressed);
        Kick(right, second.KickPressed);

        int steps = Math.Max(1, (int)Math.Ceiling(dt / BallPhysicsStep));
        double ballStep = dt / steps;
        for (int step = 0; step < steps; step++)
        {
            Vector previousBall = Ball;
            velocity.Y += Gravity * ballStep;
            Ball += velocity * ballStep;

            ReleasePinchedBall();
            foreach (Player player in Players)
            {
                Vector motion = new(player.Vx, player.Vy);
                BounceFrom(HeadCenter(player), HeadRadius, motion, 0.64);
                BounceFrom(TorsoCenter(player), TorsoRadius, motion, 0.52);
            }

            BounceFrom(new Vector(LeftGoal, GoalTop), 5, default, 0.82);
            BounceFrom(new Vector(RightGoal, GoalTop), 5, default, 0.82);
            BounceFromGoalNet(previousBall, LeftGoal, -1);
            BounceFromGoalNet(previousBall, RightGoal, 1);
            BoundBall(ballStep);

            if (CrossedGoal(previousBall, LeftGoal, -1))
            {
                Score(1);
                break;
            }
            if (CrossedGoal(previousBall, RightGoal, 1))
            {
                Score(0);
                break;
            }
            if (Ball.Y >= Ground - BallRadius &&
                (Ball.X + BallRadius <= LeftGoal || Ball.X - BallRadius >= RightGoal))
            {
                ResetPositions();
                break;
            }
        }
    }

    private void BounceFromGoalNet(Vector previous, double line, int direction)
    {
        int index = direction < 0 ? 0 : 1;
        double previousDepth = (previous.X - line) * direction;
        double depth = (Ball.X - line) * direction;
        bool throughMouth = goalEntries[index] == GoalEntry.Mouth && previousDepth < BallRadius;
        if (goalEntries[index] == GoalEntry.Field && previousDepth <= 0 && depth >= 0 && depth > previousDepth)
        {
            double progress = -previousDepth / (depth - previousDepth);
            throughMouth = InsideGoal(previous.Y + (Ball.Y - previous.Y) * progress);
        }
        // The net can flex behind a legitimate shot while the whole ball crosses the goal line.
        if (throughMouth && InsideGoal(previous.Y) && InsideGoal(Ball.Y))
            return;

        Vector position = Ball;
        GoalNet.Bounce(ref position, ref velocity, previous, line, direction);
        Ball = position;
    }

    private bool CrossedGoal(Vector previous, double line, int direction)
    {
        int index = direction < 0 ? 0 : 1;
        double previousDepth = (previous.X - line) * direction;
        double depth = (Ball.X - line) * direction;
        GoalEntry entry = goalEntries[index];

        // A return from behind the goal cannot count as a fresh entry through its mouth.
        if (previousDepth >= BallRadius)
            entry = GoalEntry.Behind;
        if (previousDepth <= -BallRadius || depth <= -BallRadius)
            entry = GoalEntry.Field;
        else if (previousDepth >= 0 && depth < 0 && entry == GoalEntry.Field)
            entry = GoalEntry.Behind;

        double HeightAt(double crossingDepth)
        {
            double progress = (crossingDepth - previousDepth) / (depth - previousDepth);
            return previous.Y + (Ball.Y - previous.Y) * progress;
        }

        // Remember entry through the actual opening, before waiting for the whole ball to cross.
        if (entry == GoalEntry.Field && previousDepth <= 0 && depth >= 0 && depth > previousDepth)
            entry = InsideGoal(HeightAt(0)) ? GoalEntry.Mouth : GoalEntry.Behind;
        if (depth > 0 && !InsideGoal(Ball.Y))
            entry = GoalEntry.Behind;

        bool goal = entry == GoalEntry.Mouth && previousDepth < BallRadius &&
            depth >= BallRadius && depth > previousDepth && InsideGoal(HeightAt(BallRadius));
        if (depth >= BallRadius)
            entry = GoalEntry.Behind;
        goalEntries[index] = entry;
        return goal;
    }

    private static bool InsideGoal(double height) =>
        height - BallRadius >= GoalTop && height + BallRadius <= Ground;

    private void ResetPositions()
    {
        for (int i = 0; i < Players.Length; i++)
        {
            Player player = Players[i];
            player.X = i == 0 ? 318 : 642;
            player.Y = Ground;
            player.Vx = player.Vy = player.KickTime = player.RunTime = 0;
            player.Facing = i == 0 ? 1 : -1;
        }
        Ball = new Vector(Width / 2, Ground - 116);
        velocity = default;
        reliefTime = 0;
        Array.Fill(goalEntries, GoalEntry.Field);
        Scorer = null;
        delay = KickoffDelay;
    }

    private void Score(int player)
    {
        Goals[player]++;
        Scorer = player;
        delay = GoalDelay;
    }

    private static void Move(Player player, Controls input, double dt)
    {
        const double speed = 270;
        double target = input.Direction * speed;
        double acceleration = (input.Direction == 0 ? 2700 : 2250) * dt;
        player.Vx += Math.Clamp(target - player.Vx, -acceleration, acceleration);
        player.X = Math.Clamp(player.X + player.Vx * dt, LeftGoal + 20, RightGoal - 20);
        if (input.Direction != 0)
            player.Facing = input.Direction;

        if (input.Jump && player.Y >= Ground)
            player.Vy = -476;
        player.Vy += Gravity * dt;
        player.Y = Math.Min(Ground, player.Y + player.Vy * dt);
        if (player.Y >= Ground)
            player.Vy = 0;

        player.RunTime += dt;
        player.KickTime = Math.Max(0, player.KickTime - dt);
    }

    private void SeparatePlayers(double gap)
    {
        Player a = Players[0];
        Player b = Players[1];
        if (Math.Abs(a.Y - b.Y) > 69 || Math.Abs(a.X - b.X) >= gap)
            return;

        Player left = a.X <= b.X ? a : b;
        Player right = a.X <= b.X ? b : a;
        double center = Math.Clamp((left.X + right.X) / 2, LeftGoal + 20 + gap / 2,
            RightGoal - 20 - gap / 2);
        left.X = center - gap / 2;
        right.X = center + gap / 2;
    }

    private void ReleasePinchedBall()
    {
        Player a = Players[0];
        Player b = Players[1];
        if (reliefTime > 0 || Math.Abs(a.Y - b.Y) > 30 ||
            Ball.X <= Math.Min(a.X, b.X) || Ball.X >= Math.Max(a.X, b.X) ||
            !TouchesPlayer(a) || !TouchesPlayer(b))
            return;

        // Leave room for the ball to rise past both heads while the players are still pressing in.
        reliefTime = 0.28;
        double momentum = velocity.X + a.Vx + b.Vx;
        int direction = Math.Abs(momentum) >= 15 ? Math.Sign(momentum) : Random.Shared.Next(2) * 2 - 1;
        SeparatePlayers(ReliefGap);
        Ball = new Vector((a.X + b.X) / 2, Ball.Y);
        velocity = new Vector((a.Vx + b.Vx) / 2 + direction * 180, Math.Min(velocity.Y, -465));
    }

    private bool TouchesPlayer(Player player)
    {
        double headReach = HeadRadius + BallRadius + 1;
        double torsoReach = TorsoRadius + BallRadius + 1;
        return (Ball - HeadCenter(player)).LengthSquared <= headReach * headReach ||
            (Ball - TorsoCenter(player)).LengthSquared <= torsoReach * torsoReach;
    }

    private static Vector HeadCenter(Player player) => new(player.X + player.Facing * 2, player.Y - 63);

    private static Vector TorsoCenter(Player player) => new(player.X, player.Y - 27);

    private bool CanKick(Player player, int facing)
    {
        Vector offset = Ball - FootCenter(player, facing);
        return offset.LengthSquared < 44 * 44 && (Ball.X - player.X) * facing >= -13;
    }

    private static Vector FootCenter(Player player, int facing) =>
        new(player.X + facing * 22, player.Y - BallRadius);

    private void Kick(Player player, bool pressed)
    {
        if (!pressed || player.KickTime > 0)
            return;
        player.KickTime = KickDuration;
        if (!CanKick(player, player.Facing))
            return;

        Vector contact = Ball - FootCenter(player, player.Facing);
        double forward = Math.Max(16, contact.X * player.Facing);
        double angle = Math.Clamp(Math.Atan2(contact.Y, forward), -Math.PI / 3, Math.PI / 4);
        Vector normal = new(player.Facing * Math.Cos(angle), Math.Sin(angle));
        double incomingSpeed = velocity * normal;
        Vector tangent = velocity - normal * incomingSpeed;

        // Retain tangential motion and return part of the incoming ball speed along the kick direction.
        double carriedSpeed = Math.Abs(incomingSpeed) * (incomingSpeed < 0 ? 0.40 : 0.20);
        Vector playerMotion = new(player.Vx, player.Vy);
        velocity = normal * (520 + carriedSpeed) + tangent * 0.35 + playerMotion * 0.30;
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
        if (inward < 0)
        {
            velocity -= normal * ((1 + bounce) * inward);
            velocity.X = Math.Clamp(velocity.X, -750, 750);
            velocity.Y = Math.Clamp(velocity.Y, -750, 750);
        }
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
        if (position.X < BallRadius)
        {
            position.X = BallRadius;
            velocity.X = Math.Abs(velocity.X) * 0.78;
        }
        else if (position.X > Width - BallRadius)
        {
            position.X = Width - BallRadius;
            velocity.X = -Math.Abs(velocity.X) * 0.78;
        }
        Ball = position;
    }
}
