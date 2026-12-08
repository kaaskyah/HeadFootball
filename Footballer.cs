namespace HeadFootball;

internal readonly record struct Footballer(string Name, string Asset)
{
    public static IReadOnlyList<Footballer> All { get; } =
    [
        new("Мбемо", "mbeumo"),
        new("Койта", "koita"),
    ];
}
