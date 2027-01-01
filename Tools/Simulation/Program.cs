using System.Globalization;
using Hexoria.Core.Generation;
using Hexoria.Core.Match;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
if (args.Length != 4 || !int.TryParse(args[0], out int seeds) || seeds is < 1 or > 100000 ||
    !int.TryParse(args[1], out int start) || start is < 0 or > 2000000000 ||
    !int.TryParse(args[2], out int workers) || workers is < 1 or > 64)
{
    Console.Error.WriteLine("Usage: Simulation <seed-count> <first-seed> <workers> <csv-path>");
    return 2;
}

var games = new Game[seeds * 5];
Parallel.For(0, games.Length, new ParallelOptions { MaxDegreeOfParallelism = workers }, i =>
{
    var game = new Game(2 + i % 5, start + i / 5);
    games[i] = game;
    try { game.Play(); }
    catch (Exception ex)
    {
        game.Status = ex.GetType().Name;
        Console.Error.WriteLine($"Seed {game.Seed}, {game.Players} players: {ex}");
    }
});

string output = Path.GetFullPath(args[3]);
Directory.CreateDirectory(Path.GetDirectoryName(output)!);
using (var csv = new StreamWriter(output))
{
    csv.WriteLine("players,seed,fair,bots_in_turn_order,winner_position,winner_bot,turns,commands,offers,deals,bank_trades,raider_moves,bank_shortages,wait_samples,wait_commands,max_wait_commands,status");
    foreach (var g in games)
        csv.WriteLine($"{g.Players},{g.Seed},{g.Fair},{string.Join('|', g.Bots)},{g.Winner + 1},{g.WinningBot},{g.Turns},{g.Commands},{g.Offers},{g.Deals},{g.Bank},{g.Raids},{g.Shortages},{g.Samples},{g.Wait},{g.MaxWait},{g.Status}");
}

foreach (var table in games.GroupBy(g => g.Players))
{
    var won = table.Where(g => g.Status == "won").OrderBy(g => g.Turns).ToArray();
    Console.WriteLine($"{table.Key}P: {won.Length}/{seeds} finished, {table.Count(g => !g.Fair)} outside fairness limits");
    if (won.Length == 0) continue;
    var positions = Enumerable.Range(0, table.Key).Select(p => won.Count(g => g.Winner == p));
    var strategies = Enum.GetNames<BotDifficulty>().Select(b =>
        $"{b} {won.Count(g => g.WinningBot == b)}/{won.Sum(g => g.Bots.Count(name => name == b))}");
    Console.WriteLine($"  Wins by position {string.Join('/', positions)}. Wins per seat entered: {string.Join(", ", strategies)}");
    Console.WriteLine($"  Turns avg {won.Average(g => g.Turns):F1}, p95 {won[(won.Length * 95 - 1) / 100].Turns}, max {won[^1].Turns} (seed {won[^1].Seed})");
    Console.WriteLine($"  Deals/offers {won.Sum(g => g.Deals)}/{won.Sum(g => g.Offers)}, bank trades {won.Sum(g => g.Bank)}, raider moves {won.Sum(g => g.Raids)}, shortages {won.Sum(g => g.Shortages)}");
    Console.WriteLine($"  Commands between turns avg {(double)won.Sum(g => g.Wait) / Math.Max(1L, won.Sum(g => g.Samples)):F1}, max {won.Max(g => g.MaxWait)}");
}
Console.WriteLine(output);
return games.Any(g => g.Status != "won") ? 1 : 0;

sealed class Game(int players, int seed)
{
    public int Players => players;
    public int Seed => seed;
    public bool Fair;
    public string[] Bots = [];
    public int Winner = -1;
    public string WinningBot => Winner < 0 ? "" : Bots[Winner];
    public string Status = "blocked";
    public int Turns, Commands, Offers, Deals, Bank, Raids, Shortages, MaxWait;
    public long Wait, Samples;

    public void Play()
    {
        var map = MapGenerator.Generate(Standard.Map(players), (ulong)seed);
        Fair = map.Fairness.IsFair;
        ulong stream = ((ulong)seed << 8) | (uint)(players << 4);
        var seats = Enumerable.Range(0, players).ToArray();
        var engine = new MatchEngine(map.Board, Standard.Rules(players),
            seats.Select(i => $"P{i + 1}").ToArray(), new SeededRandomSource(stream));
        var state = engine.State;
        int Position(int seat) => (seat + players - state.FirstPlayer) % players;
        // Rotate difficulty relative to the first mover, independent of the shuffled seat numbers.
        BotDifficulty Difficulty(int position) => (BotDifficulty)((seed + position) % 3);
        Bots = seats.Select(i => Difficulty(i).ToString()).ToArray();
        var bots = seats.Select(i => new ComputerPlayer(stream + (uint)i + 1, Difficulty(Position(i)))).ToArray();
        var ended = new int[players];
        while (state.Phase != MatchPhase.Finished)
        {
            if (Commands >= 10000 || state.Turn > 1000)
            {
                Status = "limit-" + state.Phase;
                return;
            }
            int actor = state.SeatToAct;
            var move = bots[actor].Next(MatchView.For(state, actor));
            var result = engine.Execute(move);
            if (!result.Accepted)
            {
                Status = $"rejected-{move.GetType().Name}-{result.Refusal}";
                return;
            }
            Commands++;
            Turns = state.Turn;
            if (move is EndTurn) ended[actor] = Commands;
            foreach (var e in result.Events)
            {
                switch (e)
                {
                    case TradeOffered: Offers++; break;
                    case TradeCompleted: Deals++; break;
                    case BankTraded: Bank++; break;
                    case RaiderMoved: Raids++; break;
                    case BankRanShort: Shortages++; break;
                    case TurnStarted turn when ended[turn.Player] > 0:
                        int gap = Commands - ended[turn.Player];
                        Wait += gap;
                        Samples++;
                        MaxWait = Math.Max(MaxWait, gap);
                        break;
                }
            }
        }
        string problem = MatchStateCheck.FindProblem(state);
        if (problem != null) throw new InvalidOperationException(problem);
        Winner = Position(state.Winner);
        Status = "won";
    }
}
