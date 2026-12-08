using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HeadFootball;

public partial class MainWindow : Window
{
    private enum Screen { Menu, Match, Penalty, Result }
    private enum Mode { MatchLocal, PenaltyLocal }

    private const double StepTime = 1.0 / 120;
    private readonly HashSet<Key> held = [];
    private readonly HashSet<Key> pressed = [];
    private readonly int[] characters = [0, 1];
    private readonly List<(Border First, Border Second)> characterCursors = [];
    private readonly List<Button> characterButtons = [];
    private readonly List<PenaltyMark>[] penaltyMarks = [[], []];
    private int selectionPlayer;
    private Screen screen;
    private Mode mode;
    private Match match = new();
    private PenaltyGame? penalties;
    private TimeSpan? lastFrame;
    private double timeToSimulate;

    [STAThread]
    public static void Main()
    {
        new Application().Run(new MainWindow());
    }

    public MainWindow()
    {
        InitializeComponent();
        BuildCharacterGrid();
        BuildPenaltyMarks();
        ShowMenu();
        CompositionTarget.Rendering += RenderFrame;
    }

    protected override void OnClosed(EventArgs e)
    {
        CompositionTarget.Rendering -= RenderFrame;
        base.OnClosed(e);
    }

    protected override void OnDeactivated(EventArgs e)
    {
        ClearInput();
        lastFrame = null;
        timeToSimulate = 0;
        base.OnDeactivated(e);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (CharacterPicker.Visibility == Visibility.Visible)
        {
            if (e.Key == Key.Escape)
            {
                CloseCharacterPicker();
                e.Handled = true;
            }
            return;
        }
        if (screen == Screen.Menu && e.Key is Key.A or Key.D or Key.Left or Key.Right)
        {
            if (!e.IsRepeat)
            {
                int player = e.Key is Key.A or Key.D ? 0 : 1;
                int direction = e.Key is Key.A or Key.Left ? -1 : 1;
                selectionPlayer = player;
                characters[player] = (characters[player] + direction + Footballer.All.Count) % Footballer.All.Count;
                UpdateCharacterSelection();
            }
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && screen != Screen.Menu)
        {
            ShowMenu();
            e.Handled = true;
        }
        else if (screen is Screen.Match or Screen.Penalty && IsControl(e.Key))
        {
            if (!e.IsRepeat && held.Add(e.Key))
                pressed.Add(e.Key);
            e.Handled = true;
        }
    }

    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        base.OnPreviewKeyUp(e);
        held.Remove(e.Key);
        if (screen is Screen.Match or Screen.Penalty && IsControl(e.Key))
            e.Handled = true;
    }

    private static bool IsControl(Key key) =>
        key is Key.A or Key.D or Key.W or Key.Space or Key.Left or Key.Right or Key.Up or Key.Enter;

    private void ClearInput()
    {
        held.Clear();
        pressed.Clear();
    }

    private int Direction(Key left, Key right) =>
        Convert.ToInt32(held.Contains(right)) - Convert.ToInt32(held.Contains(left));

    private Controls ReadControls(Key left, Key right, Key jump, Key kick) =>
        new(Direction(left, right), pressed.Contains(jump), pressed.Contains(kick));

    private PenaltyGame.Input ReadPenalty(Key left, Key right, Key action) =>
        new(Direction(left, right), pressed.Contains(action));

    private void RenderFrame(object? sender, EventArgs e)
    {
        TimeSpan now = ((RenderingEventArgs)e).RenderingTime;
        if (lastFrame == now)
            return;

        if (IsActive && lastFrame is TimeSpan previous && screen is Screen.Match or Screen.Penalty)
        {
            timeToSimulate += Math.Clamp((now - previous).TotalSeconds, 0, 0.10);
            while (timeToSimulate >= StepTime)
            {
                timeToSimulate -= StepTime;
                Advance();
                pressed.Clear();
            }
            Draw();
        }
        lastFrame = now;
    }

    private void Advance()
    {
        if (screen == Screen.Match)
        {
            match.Step(StepTime, ReadControls(Key.A, Key.D, Key.W, Key.Space),
                ReadControls(Key.Left, Key.Right, Key.Up, Key.Enter));
            if (match.Seconds <= 0)
            {
                if (match.Goals[0] == match.Goals[1])
                    StartPenalties();
                else
                    Finish(match.Goals[0] > match.Goals[1] ? 0 : 1);
            }
        }
        else if (screen == Screen.Penalty && penalties is not null)
        {
            penalties.Step(StepTime, ReadPenalty(Key.A, Key.D, Key.Space),
                ReadPenalty(Key.Left, Key.Right, Key.Enter));
            if (penalties.Winner is int winner)
                Finish(winner);
        }
    }

    private void Draw()
    {
        Arena.DrawScene(match, penalties, characters[0], characters[1]);
        Scoreboard.Visibility = penalties is null ? Visibility.Visible : Visibility.Collapsed;
        PenaltyScoreboard.Visibility = penalties is null ? Visibility.Collapsed : Visibility.Visible;

        if (penalties is PenaltyGame series)
        {
            PenaltyLeftName.Text = PlayerName(0).ToUpperInvariant();
            PenaltyRightName.Text = PlayerName(1).ToUpperInvariant();
            PenaltyScore.Text = $"{series.Goals[0]}:{series.Goals[1]}";
            // Keep the last kick visible through feedback; extra rounds use the next block of five slots.
            int currentAttempt = series.Attempts[series.Shooter] -
                (series.State == PenaltyGame.Phase.Feedback ? 1 : 0);
            int first = Math.Max(0, currentAttempt) / PenaltyGame.RegularAttempts * PenaltyGame.RegularAttempts;
            PenaltyTitle.Text = first == 0 ? "ПЕНАЛЬТИ" : "ДУЭЛЬ";
            for (int player = 0; player < 2; player++)
            {
                IReadOnlyList<bool> history = series.ShotHistory(player);
                for (int slot = 0; slot < PenaltyGame.RegularAttempts; slot++)
                {
                    int index = first + slot;
                    bool? result = index < history.Count ? history[index] : null;
                    bool current = series.Winner is null && series.State != PenaltyGame.Phase.Feedback &&
                        series.Shooter == player && index == series.Attempts[player];
                    penaltyMarks[player][slot].Update(result, current);
                }
            }
            StatusBadge.Visibility = Visibility.Collapsed;
            LeftHelp.Text = series.Shooter == 0 ? "A/D сторона  Space удар" : "Вратарь · автоматически";
            RightHelp.Text = series.Shooter == 1 ? "←/→ сторона  Enter удар" : "Вратарь · автоматически";
            return;
        }

        LeftRole.Text = "ИГРОК 1";
        RightRole.Text = "ИГРОК 2";
        LeftName.Text = PlayerName(0).ToUpperInvariant();
        RightName.Text = PlayerName(1).ToUpperInvariant();
        LeftScore.Text = match.Goals[0].ToString();
        RightScore.Text = match.Goals[1].ToString();
        ScoreLabel.Text = "МАТЧ 1 НА 1";
        int seconds = (int)Math.Ceiling(match.Seconds);
        Clock.Text = $"{seconds / 60:00}:{seconds % 60:00}";
        SetStatus(match.Scorer is int scorer ? $"ГОЛ!  {PlayerName(scorer)}"
            : match.Kickoff ? "СТАРТ С ЦЕНТРА" : "");
        LeftHelp.Text = "A/D бег  W прыжок  Space удар";
        RightHelp.Text = "←/→ бег  ↑ прыжок  Enter удар";
    }

    private void SetStatus(string text)
    {
        Status.Text = text;
        StatusBadge.Visibility = screen == Screen.Match && text.Length > 0
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private string PlayerName(int player) => Footballer.All[characters[player]].Name;

    private void BuildPenaltyMarks()
    {
        var rows = new[] { LeftPenaltyAttempts, RightPenaltyAttempts };
        for (int player = 0; player < rows.Length; player++)
        for (int slot = 0; slot < PenaltyGame.RegularAttempts; slot++)
        {
            var mark = new PenaltyMark { HorizontalAlignment = HorizontalAlignment.Center };
            rows[player].Children.Add(mark);
            penaltyMarks[player].Add(mark);
        }
    }

    private void BuildCharacterGrid()
    {
        foreach (Footballer player in Footballer.All)
        {
            var second = new Border { Child = CharacterPortrait(player), BorderThickness = new Thickness(2) };
            var first = new Border { Child = second, BorderThickness = new Thickness(2) };
            var button = new Button
            {
                Tag = characterCursors.Count, Content = first, Width = 104, Height = 104,
                Margin = new Thickness(3), Padding = new Thickness(4, 3, 4, 6),
                ToolTip = player.Name
            };
            AutomationProperties.SetName(button, player.Name);
            button.Click += ChooseCharacter;
            CharacterGrid.Children.Add(button);
            characterCursors.Add((first, second));
            characterButtons.Add(button);
        }
    }

    private static StackPanel CharacterPortrait(Footballer player)
    {
        BitmapSource sheet = ArenaView.LoadTexture(player.Asset);
        var portrait = new CroppedBitmap(sheet, new Int32Rect(20, 3, 58, 55));
        portrait.Freeze();
        var image = new Image { Source = portrait, Width = 62, Height = 58 };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
        var name = new TextBlock { Text = player.Name.ToUpperInvariant(), FontSize = 8 };
        var label = new Viewbox
        {
            Child = name, Width = 80, Height = 11, Stretch = Stretch.Uniform,
            StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(0, 4, 0, 1)
        };
        var content = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        content.Children.Add(image);
        content.Children.Add(label);
        return content;
    }

    private void ChooseSelectionPlayer(object sender, RoutedEventArgs e)
    {
        selectionPlayer = int.Parse((string)((Button)sender).Tag);
        UpdateCharacterSelection();
        CharacterPickerPlayer.Text = $"ИГРОК {selectionPlayer + 1}";
        CharacterPickerPlayer.Foreground = ArenaView.Paint(selectionPlayer == 0 ? "#00EEFF" : "#FF51A2");
        ClearInput();
        Menu.IsEnabled = false;
        CharacterPicker.Visibility = Visibility.Visible;
        characterButtons[characters[selectionPlayer]].Focus();
    }

    private void ChooseCharacter(object sender, RoutedEventArgs e)
    {
        characters[selectionPlayer] = (int)((Button)sender).Tag;
        UpdateCharacterSelection();
        CloseCharacterPicker();
    }

    private void CloseCharacterPicker(bool restoreFocus = true)
    {
        CharacterPicker.Visibility = Visibility.Collapsed;
        Menu.IsEnabled = true;
        if (restoreFocus)
            (selectionPlayer == 0 ? FirstPick : SecondPick).Focus();
    }

    private void CloseCharacterPickerClick(object sender, RoutedEventArgs e) => CloseCharacterPicker();

    private void DismissCharacterPicker(object sender, MouseButtonEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, CharacterPicker))
            CloseCharacterPicker();
    }

    private void UpdateCharacterSelection()
    {
        UpdateSelectionTile(FirstPick, 0);
        UpdateSelectionTile(SecondPick, 1);
        for (int i = 0; i < characterCursors.Count; i++)
        {
            characterCursors[i].First.BorderBrush = characters[0] == i ? ArenaView.Paint("#00EEFF") : Brushes.Transparent;
            characterCursors[i].Second.BorderBrush = characters[1] == i ? ArenaView.Paint("#FF51A2") : Brushes.Transparent;
        }
        Matchup.Text = $"{PlayerName(0)} против {PlayerName(1)}";
        Arena.DrawScene(match, null, characters[0], characters[1]);
    }

    private void UpdateSelectionTile(Button button, int player)
    {
        button.Content = new Border
        {
            Child = CharacterPortrait(Footballer.All[characters[player]]),
            BorderBrush = ArenaView.Paint(player == 0 ? "#00EEFF" : "#FF51A2"),
            BorderThickness = new Thickness(2), Padding = new Thickness(2)
        };
        button.ToolTip = $"Игрок {player + 1}: {PlayerName(player)}";
        AutomationProperties.SetName(button, $"Выбрать персонажа игрока {player + 1}: {PlayerName(player)}");
    }

    private void ShowMenu()
    {
        CloseCharacterPicker(false);
        screen = Screen.Menu;
        ClearInput();
        penalties = null;
        match = new Match();
        match.Players[0].X = 155;
        match.Players[1].X = 805;
        Menu.Visibility = Visibility.Visible;
        Result.Visibility = Scoreboard.Visibility = PenaltyScoreboard.Visibility =
            StatusBadge.Visibility = HelpBar.Visibility = Visibility.Collapsed;
        UpdateCharacterSelection();
    }

    private void ChooseMode(object sender, RoutedEventArgs e)
    {
        mode = Enum.Parse<Mode>((string)((Button)sender).Tag);
        Start();
    }

    private void Replay(object sender, RoutedEventArgs e) => Start();

    private void BackToMenu(object sender, RoutedEventArgs e) => ShowMenu();

    private void Start()
    {
        ClearInput();
        timeToSimulate = 0;
        lastFrame = null;
        match = new Match();
        penalties = null;
        screen = Screen.Match;
        if (mode is Mode.PenaltyLocal)
            StartPenalties();

        Menu.Visibility = Result.Visibility = Visibility.Collapsed;
        HelpBar.Visibility = Visibility.Visible;
        Keyboard.Focus(this);
        Draw();
    }

    private void StartPenalties()
    {
        ClearInput();
        penalties = new PenaltyGame();
        screen = Screen.Penalty;
    }

    private void Finish(int winner)
    {
        screen = Screen.Result;
        ClearInput();
        StatusBadge.Visibility = Visibility.Collapsed;
        WinnerText.Text = $"Победа · {PlayerName(winner)}";
        string matchScore = $"Матч  {match.Goals[0]} : {match.Goals[1]}";
        if (penalties is PenaltyGame series)
        {
            string penaltyScore = $"Пенальти  {series.Goals[0]} : {series.Goals[1]}";
            ResultScore.Text = mode is Mode.MatchLocal
                ? $"{matchScore}   /   {penaltyScore}" : penaltyScore;
        }
        else
        {
            ResultScore.Text = matchScore;
        }
        Result.Visibility = Visibility.Visible;
    }
}
