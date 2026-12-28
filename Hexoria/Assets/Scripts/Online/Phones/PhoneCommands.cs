using System;
using System.Collections.Generic;
using System.Globalization;
using Hexoria.Core.Hex;
using Hexoria.Core.Match;

namespace Hexoria.Online.Phones
{
    /// <summary>
    /// What a phone asks for, as a short line such as "road 1 -2 0". The seat comes from the phone's token, never from the
    /// line. The engine still decides whether it happens.
    /// </summary>
    public static class PhoneCommands
    {
        private const int Largest = 1000;

        public static string Name(EdgeCoord e) => $"{e.Hex.Q} {e.Hex.R} {e.Direction}";
        public static string Name(VertexCoord v) => $"{v.Hex.Q} {v.Hex.R} {(int)v.Side}";
        public static string Name(HexCoord h) => $"{h.Q} {h.R}";

        /// <summary>Null when the line makes no sense.</summary>
        public static MatchCommand Read(string line, int seat, int kinds)
        {
            string[] words = line.Split(' ');
            var n = new int[words.Length];
            var lists = new int[words.Length][];
            for (int i = 1; i < words.Length; i++)
            {
                lists[i] = List(words[i]);
                if (lists[i] == null) return null;
                n[i] = lists[i].Length == 1 ? lists[i][0] : int.MinValue;
            }
            bool Single(int count)
            {
                if (words.Length != count + 1) return false;
                for (int i = 1; i <= count; i++) if (n[i] == int.MinValue) return false;
                return true;
            }
            bool Amounts(int from, int to)
            {
                for (int i = from; i <= to; i++)
                {
                    if (lists[i].Length != kinds) return false;
                    foreach (int amount in lists[i]) if (amount < 0) return false;
                }
                return true;
            }

            switch (words[0])
            {
                case "roll": return Single(0) ? new RollDice(seat) : null;
                case "end": return Single(0) ? new EndTurn(seat) : null;
                case "buy": return Single(0) ? new BuyCard(seat) : null;
                case "road": return Single(3) && n[3] >= 0 && n[3] < 3 ? new BuildRoad(seat, EdgeCoord.Between(new HexCoord(n[1], n[2]), n[3])) : null;
                case "settlement": return Single(3) && n[3] >= 0 && n[3] < 2 ? new BuildSettlement(seat, Vertex(n)) : null;
                case "city": return Single(3) && n[3] >= 0 && n[3] < 2 ? new BuildCity(seat, Vertex(n)) : null;
                case "raider": return Single(3) ? new MoveRaider(seat, new HexCoord(n[1], n[2]), n[3]) : null;
                case "discard": return words.Length == 2 && Amounts(1, 1) ? new DiscardResources(seat, new Bundle(lists[1])) : null;
                case "bank": return words.Length == 3 && Amounts(1, 2) ? new TradeWithBank(seat, new Bundle(lists[1]), new Bundle(lists[2])) : null;
                case "offer":
                    return words.Length == 5 && Amounts(1, 2) && lists[3].Length <= MatchEngine.MaxPlayers && n[4] != int.MinValue
                        ? new OfferTrade(seat, new Bundle(lists[1]), new Bundle(lists[2]), new List<int>(lists[3]), n[4])
                        : null;
                case "answer": return Single(2) ? new AnswerTrade(seat, n[1], n[2] == 1) : null;
                case "cancel": return Single(1) ? new CancelTrade(seat, n[1]) : null;
                case "card":
                    return words.Length == 4 && n[1] != int.MinValue && Amounts(2, 2) && n[3] != int.MinValue
                        ? new PlayCard(seat, n[1], new Bundle(lists[2]), n[3])
                        : null;
                default: return null;
            }
        }

        private static VertexCoord Vertex(int[] n) => new VertexCoord(new HexCoord(n[1], n[2]), (VertexSide)n[3]);

        private static int[] List(string word)
        {
            string[] parts = word.Split(',');
            var numbers = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                if (!int.TryParse(parts[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out numbers[i]) || Math.Abs((long)numbers[i]) > Largest)
                    return null;
            return numbers;
        }
    }
}
