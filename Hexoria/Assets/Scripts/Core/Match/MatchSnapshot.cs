using System;
using System.Collections.Generic;
using System.IO;
using Hexoria.Core.Board;
using Hexoria.Core.Hex;

namespace Hexoria.Core.Match
{
    /// <summary>
    /// Turns a match into bytes and back, for saving, reconnection and moving a match to another host. The board and rules are
    /// not included: the reader must supply the same ones. Contains secrets: a player's client only ever gets the
    /// snapshot of a copy filtered by <see cref="MatchView"/>.
    /// </summary>
    public static class MatchSnapshot
    {
        private const int Format = 2;

        public static byte[] Write(MatchState s)
        {
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream))
            {
                w.Write(Format);
                w.Write(s.Viewer);
                w.Write(s.Board.Seed);
                w.Write(s.Board.Tiles.Count);
                w.Write(s.Rules.Resources.Count);
                w.Write(s.Rules.Cards.Count);
                w.Write(s.PlayerArray.Length);
                foreach (PlayerState p in s.PlayerArray)
                {
                    w.Write(p.Name);
                    w.WriteCounts(p.Hand, s.Rules.Resources.Count + 1); // the last one counts resources the viewer may not know
                    w.WriteInts(p.CardList);
                    w.WriteInts(p.FreshCards);
                    foreach (int v in new[] { p.RoadsLeft, p.SettlementsLeft, p.CitiesLeft, p.LongestRoad, p.PatrolsPlayed, p.MustDiscard })
                        w.Write(v);
                }

                w.WriteCounts(s.Bank, s.Rules.Resources.Count);
                w.WriteInts(s.Deck);
                foreach (int v in new[]
                         {
                             s.Version, s.FirstPlayer, s.CurrentPlayer, s.SetupStep, s.Turn, s.DieA, s.DieB, s.FreeRoads, s.NextOfferId,
                             s.LongestRoadHolder, s.WatchHolder, s.Winner
                         }) w.Write(v);
                w.Write((byte)s.Phase);
                w.Write((byte)s.PhaseAfterRaider);
                w.Write(s.CardPlayedThisTurn);
                w.WriteHex(s.Raider);
                w.WriteVertex(s.LastSetupSettlement);

                // Sorted, so equal matches always give equal bytes.
                var vertices = new List<VertexCoord>(s.BuildingMap.Keys);
                vertices.Sort();
                w.Write(vertices.Count);
                foreach (VertexCoord v in vertices)
                {
                    w.WriteVertex(v);
                    w.Write(s.BuildingMap[v].Player);
                    w.Write((byte)s.BuildingMap[v].Kind);
                }
                var edges = new List<EdgeCoord>(s.RoadMap.Keys);
                edges.Sort();
                w.Write(edges.Count);
                foreach (EdgeCoord e in edges)
                {
                    w.WriteEdge(e);
                    w.Write(s.RoadMap[e]);
                }

                w.Write(s.OfferList.Count);
                foreach (TradeOffer o in s.OfferList)
                {
                    w.Write(o.Id);
                    w.Write(o.From);
                    w.WriteCounts(o.Give, s.Rules.Resources.Count);
                    w.WriteCounts(o.Want, s.Rules.Resources.Count);
                    w.WriteInts(o.WaitingList);
                }
                w.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>Restores a match. Throws <see cref="InvalidDataException"/> for anything a real match could not contain.</summary>
        public static MatchState Read(byte[] data, BoardState board, MatchRules rules) => Read(data, board, rules, -1);

        /// <summary>Restores the copy that was filtered for one seat.</summary>
        public static MatchState ReadView(byte[] data, BoardState board, MatchRules rules, int seat) => Read(data, board, rules, seat);

        private static MatchState Read(byte[] data, BoardState board, MatchRules rules, int viewer)
        {
            MatchState state;
            try
            {
                state = Parse(data, board, rules);
            }
            catch (Exception e) when (e is EndOfStreamException || e is ArgumentException || e is FormatException || e is IOException)
            {
                throw new InvalidDataException("This snapshot is damaged.", e);
            }
            if (state.Viewer != viewer) throw new InvalidDataException("This snapshot was made for someone else.");
            string problem = MatchStateCheck.FindProblem(state);
            if (problem != null) throw new InvalidDataException("This snapshot is not a possible match: " + problem);
            return state;
        }

        internal static MatchState Parse(byte[] data, BoardState board, MatchRules rules)
        {
            using (var stream = new MemoryStream(data, false))
            using (var r = new BinaryReader(stream))
            {
                if (r.ReadInt32() != Format) throw new InvalidDataException("This snapshot was written by another version.");
                int viewer = r.ReadInt32();
                if (r.ReadUInt64() != board.Seed || r.ReadInt32() != board.Tiles.Count)
                    throw new InvalidDataException("This snapshot belongs to another board.");
                if (r.ReadInt32() != rules.Resources.Count || r.ReadInt32() != rules.Cards.Count)
                    throw new InvalidDataException("This snapshot was made with other rules.");
                int players = r.ReadInt32();
                if (players < MatchEngine.MinPlayers || players > MatchEngine.MaxPlayers) throw new InvalidDataException("Bad player count.");

                int kinds = rules.Resources.Count;
                var names = new string[players];
                var restore = new Action<PlayerState>[players];
                for (int i = 0; i < players; i++)
                {
                    names[i] = r.ReadText(BinaryMatch.LongestText);
                    Bundle hand = r.ReadCounts(kinds + 1);
                    int[] cards = r.ReadInts(), fresh = r.ReadInts();
                    int roads = r.ReadInt32(), settlements = r.ReadInt32(), cities = r.ReadInt32();
                    int longest = r.ReadInt32(), patrols = r.ReadInt32(), discard = r.ReadInt32();
                    restore[i] = p =>
                    {
                        p.Hand = hand;
                        p.CardList.AddRange(cards);
                        p.FreshCards.AddRange(fresh);
                        p.RoadsLeft = roads;
                        p.SettlementsLeft = settlements;
                        p.CitiesLeft = cities;
                        p.LongestRoad = longest;
                        p.PatrolsPlayed = patrols;
                        p.MustDiscard = discard;
                    };
                }

                if (viewer < -1 || viewer >= players) throw new InvalidDataException("Unknown viewer.");
                var s = new MatchState(board, rules, names) { Viewer = viewer };
                for (int i = 0; i < players; i++) restore[i](s.PlayerArray[i]);
                s.Bank = r.ReadCounts(kinds);
                s.Deck.AddRange(r.ReadInts());
                s.Version = r.ReadInt32();
                s.FirstPlayer = r.ReadInt32();
                s.CurrentPlayer = r.ReadInt32();
                s.SetupStep = r.ReadInt32();
                s.Turn = r.ReadInt32();
                s.DieA = r.ReadInt32();
                s.DieB = r.ReadInt32();
                s.FreeRoads = r.ReadInt32();
                s.NextOfferId = r.ReadInt32();
                s.LongestRoadHolder = r.ReadInt32();
                s.WatchHolder = r.ReadInt32();
                s.Winner = r.ReadInt32();
                s.Phase = (MatchPhase)r.ReadByte();
                s.PhaseAfterRaider = (MatchPhase)r.ReadByte();
                s.CardPlayedThisTurn = r.ReadBoolean();
                s.Raider = r.ReadHex();
                s.LastSetupSettlement = r.ReadVertex();
                for (int n = r.ReadInt32(); n > 0; n--)
                    s.BuildingMap.Add(r.ReadVertex(), new Building(r.ReadInt32(), (BuildingKind)r.ReadByte()));
                for (int n = r.ReadInt32(); n > 0; n--) s.RoadMap.Add(r.ReadEdge(), r.ReadInt32());
                for (int n = r.ReadInt32(); n > 0; n--)
                    s.OfferList.Add(new TradeOffer(r.ReadInt32(), r.ReadInt32(), r.ReadCounts(kinds), r.ReadCounts(kinds), r.ReadInts()));
                if (stream.Position != stream.Length) throw new InvalidDataException("There is extra data after the snapshot.");
                return s;
            }
        }
    }
}
