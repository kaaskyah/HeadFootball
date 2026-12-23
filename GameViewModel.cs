using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace HeadFootball;

public enum GameScreen { Menu, Playing, Result }

public partial class GameViewModel : ObservableObject
{
    internal Match Match { get; private set; } = new();
    internal PenaltyGame? Series { get; private set; }
    internal int[] Characters { get; } = [0, 1];
    private bool penaltyOnly;

    internal event Action? InputResetRequested;
    internal event Action? SceneChanged;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMenu), nameof(IsPlaying), nameof(IsHud), nameof(IsResult))]
    private GameScreen screen;
    public bool IsMenu => Screen == GameScreen.Menu;
    public bool IsPlaying => Screen == GameScreen.Playing;
    public bool IsHud => Screen != GameScreen.Menu;
    public bool IsResult => Screen == GameScreen.Result;

    public Footballer LeftPlayer => Player(0);
    public Footballer RightPlayer => Player(1);
    [ObservableProperty] private string scoreText = "0:0";
    [ObservableProperty] private string clockText = "";
    [ObservableProperty] private string helpText = "";
    [ObservableProperty] private string winnerText = "";
    [ObservableProperty] private string resultScore = "";
    [ObservableProperty] private bool showMarks;

    public ObservableCollection<string> LeftMarks { get; } = CreateMarks();
    public ObservableCollection<string> RightMarks { get; } = CreateMarks();

    public GameViewModel() => ShowMenu();

    [RelayCommand] private void ChangeLeft() => Change(0, 1);
    [RelayCommand] private void ChangeRight() => Change(1, 1);
    [RelayCommand] private void StartMatch() => Start(false);
    [RelayCommand] private void StartSeries() => Start(true);
    [RelayCommand] private void Replay() => Start(penaltyOnly);

    private Footballer Player(int i) => Footballer.All[Characters[i]];

    internal void Change(int player, int direction)
    {
        int count = Footballer.All.Count;
        Characters[player] = (Characters[player] + direction + count) % count;
        OnPropertyChanged(player == 0 ? nameof(LeftPlayer) : nameof(RightPlayer));
        SceneChanged?.Invoke();
    }

    [RelayCommand]
    internal void ShowMenu()
    {
        InputResetRequested?.Invoke();
        Screen = GameScreen.Menu;
        Series = null;
        Match = new Match();
        Match.Players[0].X = 155;
        Match.Players[1].X = 805;
        SceneChanged?.Invoke();
    }

    private void Start(bool penalties)
    {
        InputResetRequested?.Invoke();
        penaltyOnly = penalties;
        Match = new Match();
        Series = penalties ? new PenaltyGame() : null;
        Screen = GameScreen.Playing;
        UpdateHud();
        SceneChanged?.Invoke();
    }

    internal void Advance(double dt, Controls left, Controls right)
    {
        if (Series != null)
        {
            Series.Step(dt, Series.Shooter == 0 ? left : right);
            if (Series.Winner is int winner)
                Finish(winner);
            return;
        }

        Match.Step(dt, left, right);
        if (Match.Seconds > 0)
            return;
        if (Match.Goals[0] == Match.Goals[1])
        {
            InputResetRequested?.Invoke();
            Series = new PenaltyGame();
        }
        else
            Finish(Match.Goals[0] > Match.Goals[1] ? 0 : 1);
    }

    private static string Points((int Left, int Right) goals) => $"{goals.Left}:{goals.Right}";
    private static string Points(int[] goals) => Points((goals[0], goals[1]));

    internal void UpdateHud()
    {
        ScoreText = Series == null ? Points(Match.Goals) : Points(Series.Goals);
        ShowMarks = Series != null;
        if (Series != null)
        {
            int attempt = Series.ShotHistory(Series.Shooter).Count;
            if (Series.State == PenaltyGame.Phase.Feedback)
                attempt--;
            int first = attempt / PenaltyGame.RegularAttempts * PenaltyGame.RegularAttempts;
            ClockText = first == 0 ? "ПЕНАЛЬТИ" : "ДУЭЛЬ";
            UpdateMarks(LeftMarks, Series.ShotHistory(0), first);
            UpdateMarks(RightMarks, Series.ShotHistory(1), first);
            HelpText = Series.Shooter == 0 ? "Игрок 1   A/D сторона   Space удар   Esc меню"
                : "Игрок 2   ←/→ сторона   Enter удар   Esc меню";
            return;
        }

        int seconds = (int)Math.Ceiling(Match.Seconds);
        ClockText = $"{seconds / 60:00}:{seconds % 60:00}";
        HelpText = "A/D бег  W прыжок  Space удар    Esc меню    ←/→ бег  ↑ прыжок  Enter удар";
    }

    private const string EmptyMark = "#68758A";

    private static ObservableCollection<string> CreateMarks() =>
        new(Enumerable.Repeat(EmptyMark, PenaltyGame.RegularAttempts));

    private static void UpdateMarks(ObservableCollection<string> marks, IReadOnlyList<bool> history, int first)
    {
        for (int i = 0; i < marks.Count; i++, first++)
        {
            string color = first >= history.Count ? EmptyMark : history[first] ? "#35C766" : "#E84B4B";
            if (marks[i] != color)
                marks[i] = color;
        }
    }

    private void Finish(int winner)
    {
        InputResetRequested?.Invoke();
        WinnerText = $"Победа · {Player(winner).Name}";
        ResultScore = (penaltyOnly ? "" : $"Матч  {Points(Match.Goals)}") +
            (Series != null ? $"  Пенальти  {Points(Series.Goals)}" : "");
        Screen = GameScreen.Result;
    }
}
