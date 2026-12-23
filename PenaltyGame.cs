using System.Windows;

namespace HeadFootball;

internal sealed class PenaltyGame
{
    public const int RegularAttempts = 5;
    private const int Center = 480, GoalLine = 260;
    private const double FlightTime = 0.46;
    public const double ShooterStrikeScale = 1.75;
    public const double KeeperScale = 384 / 7.32 * 1.80 / 59;
    public const int KeeperBaseline = 92;
    public const double FixedBallScale = 83 * ShooterStrikeScale * (0.22 / 1.80) / (2 * Match.BallRadius);
    public static readonly Point Spot = new(Center, 428);
    private static readonly Point StartBall = Spot - new Vector(0, Match.BallRadius * FixedBallScale);
    private static readonly Point CenterCatch = new(Center, GoalLine - 65 * KeeperScale);

    public enum Phase { Aim, Flight, Feedback }
    public enum Accuracy { Clean, Inaccurate, Poor }

    private readonly List<bool>[] shotHistory = [[], []];
    public (int Left, int Right) Goals => (CountGoals(0), CountGoals(1));
    private int CountGoals(int player) => shotHistory[player].Count(goal => goal);
    public IReadOnlyList<bool> ShotHistory(int player) => shotHistory[player];
    public int Shooter { get; private set; }
    public int Keeper => 1 - Shooter;
    public int? Winner { get; private set; }
    public Phase State { get; private set; }
    private double elapsed;
    private bool scored;
    private int keeperSide;
    private Point target;

    public double Pulse => (1 + Math.Cos(elapsed * Math.Tau / 1.36)) / 2;
    private (Accuracy Level, double Chance) Aim => Pulse switch
    {
        <= 0.12 => (Accuracy.Clean, 0.80),
        <= 0.60 => (Accuracy.Inaccurate, 0.50),
        _ => (Accuracy.Poor, 0.20)
    };
    public Accuracy AimAccuracy => Aim.Level;

    private double Progress => State switch
    {
        Phase.Aim => 0,
        Phase.Flight => elapsed / FlightTime,
        _ => 1
    };
    public int ShooterFrame => State switch
    {
        Phase.Aim => 0,
        Phase.Flight => 2,
        _ => 3
    };
    public int KeeperFrame => State switch
    {
        Phase.Aim => 0,
        _ when keeperSide == 0 => 3,
        _ => 2
    };
    public bool MirrorKeeper => keeperSide > 0 && State != Phase.Aim;
    public Point KeeperPosition => new(Center + keeperSide * 84 * Progress,
        GoalLine - Math.Abs(keeperSide) * 20 * Progress);
    public Point BallPosition => StartBall + (target - StartBall) * Progress;

    public void Step(double dt, Controls shot)
    {
        if (Winner != null) return;
        elapsed += dt;

        if (State == Phase.Aim && shot.KickPressed)
        {
            PlanShot(shot.Direction);
            State = Phase.Flight;
            elapsed = 0;
        }
        else if (State == Phase.Flight && elapsed >= FlightTime)
        {
            shotHistory[Shooter].Add(scored);
            State = Phase.Feedback;
            elapsed = 0;
        }
        else if (State == Phase.Feedback && elapsed >= 0.92)
        {
            Winner = FindWinner();
            if (Winner != null) return;
            Shooter = Keeper;
            State = Phase.Aim;
            elapsed = 0;
        }
    }

    private void PlanShot(int side)
    {
        keeperSide = side;
        if (Random.Shared.Next(2) == 0)
        {
            while (keeperSide == side)
                keeperSide = Random.Shared.Next(-1, 2);
        }

        bool matched = keeperSide == side;
        double chance = side == 0 && matched ? 0.01 : Aim.Chance;
        scored = Random.Shared.NextDouble() < chance;

        if (scored)
            target = side == 0 ? CenterCatch + new Vector(Random.Shared.Next(2) == 0 ? -34 : 34, 0)
                : new Point(Center + side * 172, 151);
        else if (matched)
            target = side == 0 ? CenterCatch : new Point(Center + side * 140, 147);
        else
            target = new Point(Center + side * 220, side == 0 ? 108 : 151);
    }

    private int? FindWinner()
    {
        var (left, right) = Goals;
        // В дуэли каждая новая пара ударов даёт по попытке обоим игрокам.
        int rounds = Math.Max(RegularAttempts, Math.Max(shotHistory[0].Count, shotHistory[1].Count));
        int leftRemaining = rounds - shotHistory[0].Count;
        int rightRemaining = rounds - shotHistory[1].Count;

        if (left > right + rightRemaining) return 0;
        if (right > left + leftRemaining) return 1;
        return null;
    }
}
