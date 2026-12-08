using System.Windows;

namespace HeadFootball;

internal sealed class PenaltyGame
{
    public const int RegularAttempts = 5;
    // A keeper staying in the center saves 99% of central shots.
    internal const double CenterGoalProbability = 0.01;
    public const int Center = 480;
    public const int GoalWidth = 384;
    public const int GoalHeight = GoalWidth / 3;
    public const int Crossbar = 132;
    public const int GoalLine = Crossbar + GoalHeight;
    // Use the visible sprite heights (59 / 83 units), rather than their transparent 96-unit canvases.
    private const double GoalPixelsPerMeter = GoalWidth / 7.32;
    public const double ShooterScale = 1.88;
    public const double ShooterStrikeScale = 1.75;
    public const double FixedBallScale = 83 * ShooterScale * (0.22 / 1.80) / (2 * Match.BallRadius);
    public const double KeeperScale = GoalPixelsPerMeter * 1.80 / 59;
    public const int KeeperBaseline = 92;
    public static readonly Point Spot = new(Center, 428);
    public static readonly Point CenterCatchPoint = new(Center, GoalLine - 65 * KeeperScale);

    private const double PulsePeriod = 1.36;
    private const double RunUpTime = 0.39;
    private const double FlightTime = 0.46;
    private const double DiveTime = 0.64;
    private const double ContactPause = 0.12;
    private static readonly Point StartBall = Spot - new Vector(0, Match.BallRadius * FixedBallScale);

    // Palm centers in the 96-unit sprite coordinates, ordered Cherchesov / Akinfeev and low / high.
    private static readonly Point[][] GloveAnchors =
    [
        [new(9.25, 71.75), new(16, 31.5)],
        [new(9.5, 74), new(16.25, 31.75)]
    ];

    public readonly record struct Input(int Side, bool Commit);
    public enum Phase { Aim, RunUp, Flight, Feedback }
    public enum Accuracy { Clean, Inaccurate, Poor }
    private enum ShotResult { Goal, Save, Miss }
    private readonly record struct Corner(int Side, bool High);
    private static readonly Corner[] DefenseZones =
    [
        new(-1, false), new(-1, true), new(1, false), new(1, true), new(0, true)
    ];

    public int[] Goals { get; } = [0, 0];
    public int[] Attempts { get; } = [0, 0];
    private readonly List<bool>[] shotHistory = [[], []];
    public IReadOnlyList<bool> ShotHistory(int player) => shotHistory[player];
    public int Shooter { get; private set; }
    public int Keeper => 1 - Shooter;
    public int? Winner { get; private set; }
    public Phase State { get; private set; }
    public double Pulse => (1 + Math.Cos(elapsed * Math.Tau / PulsePeriod)) / 2;
    public Accuracy AimAccuracy => Pulse switch
    {
        <= 0.12 => Accuracy.Clean,
        <= 0.60 => Accuracy.Inaccurate,
        _ => Accuracy.Poor
    };
    public Accuracy Timing { get; private set; }
    public double Approach => State == Phase.Aim ? 0 : State == Phase.RunUp ? elapsed / RunUpTime : 1;
    public int ShooterFrame => State switch
    {
        Phase.Aim => 0,
        Phase.RunUp => 1,
        Phase.Flight when elapsed < 0.05 => 1,
        Phase.Flight when elapsed < 0.26 => 2,
        _ => 3
    };
    private bool SideDiveActive => diveAge >= 0 && diveAge < DiveTime && diveAim.Side != 0;
    public bool HoldingBall => State == Phase.Feedback && result == ShotResult.Save && shotAim.Side == 0;
    public int KeeperFrame
    {
        get
        {
            if (HoldingBall || State == Phase.Flight && !SideDiveActive && elapsed >= 0.20)
                return 3;
            if (diveAge < 0.04 || diveAge >= DiveTime)
                return 0;
            return diveAim.Side == 0 ? 3 : diveAim.High ? 2 : 1;
        }
    }
    public bool MirrorKeeper => SideDiveActive && diveAim.Side > 0;
    public Point KeeperPosition => DivePosition(diveAim, diveAge);
    public Point KeeperGlovesPosition => GlovePosition(SideDiveActive ? diveAim : new Corner(0, true), KeeperPosition);
    public Point BallPosition { get; private set; } = StartBall;
    public double BallScale => FixedBallScale;
    public string Feedback { get; private set; } = "";

    private double elapsed, reactionDelay;
    private double diveAge = -1;
    private int centerGoalSide;
    private Corner shotAim, plannedDive, diveAim;
    private Point target, segmentStart = StartBall;
    private double segmentTime;
    private double goalRoll;
    private ShotResult result;

    public void Step(double dt, Input first, Input second)
    {
        if (Winner is not null)
            return;

        elapsed += dt;
        if (State == Phase.Feedback)
        {
            UpdateFeedback(dt);
            return;
        }

        Input shot = Shooter == 0 ? first : second;
        if (State == Phase.Aim && shot.Commit)
            StartRunUp(shot.Side);

        if (State == Phase.RunUp && elapsed >= RunUpTime)
        {
            elapsed -= RunUpTime;
            State = Phase.Flight;
        }

        UpdateKeeper(dt);
        if (State == Phase.Flight)
            UpdateFlight();
    }

    private void StartRunUp(int side)
    {
        Timing = AimAccuracy;
        shotAim = new Corner(side, Random.Shared.Next(2) == 0);
        // Один случайный бросок определяет результат на протяжении всего удара.
        goalRoll = Random.Shared.NextDouble();
        centerGoalSide = Random.Shared.Next(2) * 2 - 1;
        plannedDive = ChooseDefense(shotAim);
        reactionDelay = 0.08 + Random.Shared.NextDouble() * 0.12;
        PlanTrajectory(plannedDive, FlightTime - reactionDelay);
        segmentStart = StartBall;
        segmentTime = 0;
        elapsed = 0;
        State = Phase.RunUp;
    }

    private void PlanTrajectory(Corner defense, double ageAtContact)
    {
        bool matched = defense.Side == shotAim.Side &&
            (shotAim.Side == 0 || defense.High == shotAim.High);
        bool inTime = shotAim.Side == 0 || ageAtContact is >= 0.18 and <= 0.54;
        double goalProbability = shotAim.Side == 0 && defense.Side == 0
            ? CenterGoalProbability
            : Timing switch
            {
                Accuracy.Clean => 0.80,
                Accuracy.Inaccurate => 0.50,
                _ => 0.20
            };
        result = goalRoll < goalProbability ? ShotResult.Goal
            : matched && inTime ? ShotResult.Save : ShotResult.Miss;

        double ballRadius = Match.BallRadius * FixedBallScale;
        double height = shotAim.High ? Crossbar + ballRadius + 9 : GoalLine - ballRadius - 9;
        target = result switch
        {
            ShotResult.Save => GlovePosition(defense, DivePosition(defense, ageAtContact)),
            ShotResult.Goal when shotAim.Side == 0 => CenterCatchPoint + new Vector(centerGoalSide * 34, 0),
            ShotResult.Goal => new Point(Center + shotAim.Side * (GoalWidth / 2 - ballRadius - 11), height),
            _ when shotAim.Side == 0 => new Point(Center, Crossbar - ballRadius - 14),
            _ => new Point(Center + shotAim.Side * (GoalWidth / 2 + ballRadius + 18), height)
        };
    }

    // Вратарь реагирует автоматически; клавиши второго игрока не управляют им.
    private void UpdateKeeper(double dt)
    {
        if (diveAge >= 0)
        {
            diveAge += dt;
            return;
        }
        if (State != Phase.Flight || elapsed < reactionDelay)
            return;
        diveAim = plannedDive;
        diveAge = 0;
    }

    private void UpdateFlight()
    {
        double progress = Math.Clamp((elapsed - segmentTime) / (FlightTime - segmentTime), 0, 1);
        double depth = progress * (1.23 - 0.23 * progress);
        BallPosition = segmentStart + (target - segmentStart) * depth
            - new Vector(0, 26 * Math.Sin(Math.PI * progress));
        if (elapsed < FlightTime)
            return;

        if (result == ShotResult.Save)
            BallPosition = target = KeeperGlovesPosition;
        shotHistory[Shooter].Add(result == ShotResult.Goal);
        Attempts[Shooter]++;
        if (result == ShotResult.Goal)
            Goals[Shooter]++;
        Feedback = result switch
        {
            ShotResult.Goal => "ГОЛ!",
            ShotResult.Save => "СЕЙВ!",
            _ => "МИМО"
        };
        elapsed = 0;
        State = Phase.Feedback;
    }

    private void UpdateFeedback(double dt)
    {
        bool contact = result == ShotResult.Save && elapsed <= ContactPause;
        if (diveAge >= 0 && !contact)
            diveAge += dt;
        if (HoldingBall)
        {
            BallPosition = CenterCatchPoint;
        }
        else if (result == ShotResult.Save)
        {
            double bounce = Math.Clamp((elapsed - ContactPause) / 0.55, 0, 1);
            BallPosition = target + new Vector(shotAim.Side * 110 * bounce,
                150 * bounce - 24 * Math.Sin(Math.PI * bounce));
        }
        else if (result == ShotResult.Goal)
        {
            double settle = Math.Min(1, elapsed / 0.14);
            BallPosition = target + new Vector(shotAim.Side * 3 * settle, 3 * settle);
        }
        if (elapsed >= 0.92)
            NextAttempt();
    }

    private static Point DivePosition(Corner defense, double age)
    {
        if (age < 0 || age >= DiveTime || defense.Side == 0)
            return new Point(Center, GoalLine);
        double reach = Math.Min(Math.Clamp(age / 0.23, 0, 1), Math.Clamp((DiveTime - age) / 0.16, 0, 1));
        return new Point(Center + defense.Side * 84 * reach,
            GoalLine - (defense.High ? 20 : -16) * reach);
    }

    private Point GlovePosition(Corner defense, Point position)
    {
        if (defense.Side == 0)
            return CenterCatchPoint;
        Point palm = GloveAnchors[Keeper][defense.High ? 1 : 0];
        return new Point(Math.Round(position.X) + (48 - palm.X) * defense.Side * KeeperScale,
            Math.Round(position.Y) + (palm.Y - KeeperBaseline) * KeeperScale);
    }

    private void NextAttempt()
    {
        Winner = FindWinner();
        if (Winner is not null)
            return;

        Shooter = Keeper;
        State = Phase.Aim;
        elapsed = 0;
        diveAge = -1;
        Feedback = "";
        BallPosition = StartBall;
    }

    private static Corner ChooseDefense(Corner shot)
    {
        Corner correct = shot.Side == 0 ? new Corner(0, true) : shot;
        if (Random.Shared.NextDouble() < 0.50)
            return correct;

        int correctIndex = Array.IndexOf(DefenseZones, correct);
        int otherIndex = Random.Shared.Next(DefenseZones.Length - 1);
        if (otherIndex >= correctIndex)
            otherIndex++;
        return DefenseZones[otherIndex];
    }

    private int? FindWinner()
    {
        if (Attempts[0] >= RegularAttempts && Attempts[1] >= RegularAttempts)
            return Attempts[0] == Attempts[1] && Goals[0] != Goals[1]
                ? (Goals[0] > Goals[1] ? 0 : 1) : null;

        for (int player = 0; player < 2; player++)
        {
            int other = 1 - player;
            if (Goals[player] > Goals[other] + RegularAttempts - Attempts[other])
                return player;
        }
        return null;
    }
}
