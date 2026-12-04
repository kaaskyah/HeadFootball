using System.Windows;
namespace HeadFootball;

internal sealed class Match
{
    public const int Width = 960, Height = 540, Ground = 451, BallRadius = 13;
    public sealed class Player { public double X, Y; }
    public Player[] Players { get; } = [new() { X = 318, Y = Ground }, new() { X = 642, Y = Ground }];
    public double Elapsed { get; private set; }
    public void Step(double dt) => Elapsed += dt;
    public Vector Ball { get; } = new(480, 335);
}
