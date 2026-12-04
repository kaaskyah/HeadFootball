using System.Windows;
namespace HeadFootball;

internal readonly record struct Controls(int Direction, bool Jump, bool KickPressed);

internal sealed class Match
{
    public const int Width = 960, Height = 540, Ground = 451, BallRadius = 13;
    public const int LeftGoal = 96, RightGoal = 864, GoalTop = 337;
    private const double Gravity = 1120;
    public sealed class Player
    {
        public double X, Y, Vx, Vy;
        public int Facing;
    }
    public Player[] Players { get; } =
        [new() { X = 318, Y = Ground, Facing = 1 }, new() { X = 642, Y = Ground, Facing = -1 }];
    public Vector Ball { get; private set; } = new(480, 335);
    private Vector velocity = new(140, 0);

    public void Step(double dt, Controls first, Controls second)
    {
        Move(Players[0], first, dt);
        Move(Players[1], second, dt);
        int steps = Math.Max(1, (int)Math.Ceiling(dt / (1.0 / 240)));
            double substep = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                velocity.Y += Gravity * substep;
                Ball += velocity * substep;
                BoundBall(substep);
            }
    }

    private static void Move(Player player, Controls input, double dt)
    {
        double target = input.Direction * 270;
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
