using System;
using System.Collections.Generic;
using System.IO;
using Hexoria.Core.Match;

namespace Hexoria.Core.Online
{
    /// <summary>
    /// Commands and events as bytes. A command never carries its player: the host fills that in from the connection, so nobody
    /// can act for someone else.
    /// </summary>
    internal static class MatchWire
    {
        private const int MostPartners = MatchEngine.MaxPlayers;
        private const int MostEvents = 1000;

        public static void Write(BinaryWriter w, MatchCommand command)
        {
            switch (command)
            {
                case RollDice _: w.Write((byte)1); break;
                case EndTurn _: w.Write((byte)2); break;
                case BuildRoad c: w.Write((byte)3); w.WriteEdge(c.Edge); break;
                case BuildSettlement c: w.Write((byte)4); w.WriteVertex(c.Vertex); break;
                case BuildCity c: w.Write((byte)5); w.WriteVertex(c.Vertex); break;
                case BuyCard _: w.Write((byte)6); break;
                case PlayCard c: w.Write((byte)7); w.Write(c.Card); w.WriteBundle(c.Take); w.Write(c.Resource); break;
                case DiscardResources c: w.Write((byte)8); w.WriteBundle(c.Resources); break;
                case MoveRaider c: w.Write((byte)9); w.WriteHex(c.Hex); w.Write(c.Victim); break;
                case TradeWithBank c: w.Write((byte)10); w.WriteBundle(c.Give); w.WriteBundle(c.Take); break;
                case OfferTrade c: w.Write((byte)11); w.WriteBundle(c.Give); w.WriteBundle(c.Want); w.WriteInts(c.To); w.Write(c.CounterTo); break;
                case AnswerTrade c: w.Write((byte)12); w.Write(c.Offer); w.Write(c.Accept); break;
                case CancelTrade c: w.Write((byte)13); w.Write(c.Offer); break;
                default: throw new ArgumentException($"No message for {command.GetType().Name}.", nameof(command));
            }
        }

        public static MatchCommand ReadCommand(BinaryReader r, int player)
        {
            byte kind = r.ReadByte();
            switch (kind)
            {
                case 1: return new RollDice(player);
                case 2: return new EndTurn(player);
                case 3: return new BuildRoad(player, r.ReadEdge());
                case 4: return new BuildSettlement(player, r.ReadVertex());
                case 5: return new BuildCity(player, r.ReadVertex());
                case 6: return new BuyCard(player);
                case 7: return new PlayCard(player, r.ReadInt32(), r.ReadBundle(), r.ReadInt32());
                case 8: return new DiscardResources(player, r.ReadBundle());
                case 9: return new MoveRaider(player, r.ReadHex(), r.ReadInt32());
                case 10: return new TradeWithBank(player, r.ReadBundle(), r.ReadBundle());
                case 11: return new OfferTrade(player, r.ReadBundle(), r.ReadBundle(), r.ReadInts(MostPartners), r.ReadInt32());
                case 12: return new AnswerTrade(player, r.ReadInt32(), r.ReadBoolean());
                case 13: return new CancelTrade(player, r.ReadInt32());
                default: throw new InvalidDataException("Unknown command.");
            }
        }

        public static void Write(BinaryWriter w, IReadOnlyList<MatchEvent> events)
        {
            w.Write(events.Count);
            foreach (MatchEvent e in events) Write(w, e);
        }

        public static List<MatchEvent> ReadEvents(BinaryReader r)
        {
            int count = r.ReadInt32();
            if (count < 0 || count > MostEvents) throw new InvalidDataException("Bad number of events.");
            var events = new List<MatchEvent>();
            for (int i = 0; i < count; i++) events.Add(ReadEvent(r));
            return events;
        }

        private static void Write(BinaryWriter w, MatchEvent e)
        {
            switch (e)
            {
                case TurnStarted x: w.Write((byte)1); w.Write(x.Player); w.Write(x.Turn); break;
                case DiceRolled x: w.Write((byte)2); w.Write(x.Player); w.Write(x.DieA); w.Write(x.DieB); break;
                case ResourcesProduced x: w.Write((byte)3); w.Write(x.Player); w.WriteHex(x.Hex); w.WriteBundle(x.Gained); break;
                case BankRanShort x: w.Write((byte)4); w.Write(x.Resource); break;
                case RoadBuilt x: w.Write((byte)5); w.Write(x.Player); w.WriteEdge(x.Edge); break;
                case SettlementBuilt x: w.Write((byte)6); w.Write(x.Player); w.WriteVertex(x.Vertex); break;
                case CityBuilt x: w.Write((byte)7); w.Write(x.Player); w.WriteVertex(x.Vertex); break;
                case CardBought x: w.Write((byte)8); w.Write(x.Player); w.Write(x.Card); break;
                case CardPlayed x: w.Write((byte)9); w.Write(x.Player); w.Write(x.Card); w.WriteBundle(x.Gained); break;
                case ResourcesDiscarded x: w.Write((byte)10); w.Write(x.Player); w.WriteBundle(x.Lost); break;
                case RaiderMoved x: w.Write((byte)11); w.Write(x.Player); w.WriteHex(x.From); w.WriteHex(x.To); break;
                case ResourceStolen x: w.Write((byte)12); w.Write(x.Thief); w.Write(x.Victim); w.Write(x.Resource); break;
                case BankTraded x: w.Write((byte)13); w.Write(x.Player); w.WriteBundle(x.Gave); w.WriteBundle(x.Took); break;
                case TradeOffered x:
                    w.Write((byte)14); w.Write(x.Offer); w.Write(x.From); w.WriteBundle(x.Give); w.WriteBundle(x.Want); w.WriteInts(x.To);
                    break;
                case TradeDeclined x: w.Write((byte)15); w.Write(x.Offer); w.Write(x.Player); break;
                case TradeClosed x: w.Write((byte)16); w.Write(x.Offer); w.Write(x.From); break;
                case TradeCompleted x:
                    w.Write((byte)17); w.Write(x.Offer); w.Write(x.From); w.Write(x.With); w.WriteBundle(x.Gave); w.WriteBundle(x.Took);
                    break;
                case TitleChanged x: w.Write((byte)18); w.Write((byte)x.Title); w.Write(x.Player); break;
                case MatchWon x: w.Write((byte)19); w.Write(x.Player); w.Write(x.Points); break;
                default: throw new ArgumentException($"No message for {e.GetType().Name}.", nameof(e));
            }
        }

        // Initialisers run from left to right, so the order here is the order above.
        private static MatchEvent ReadEvent(BinaryReader r)
        {
            byte kind = r.ReadByte();
            switch (kind)
            {
                case 1: return new TurnStarted { Player = r.ReadInt32(), Turn = r.ReadInt32() };
                case 2: return new DiceRolled { Player = r.ReadInt32(), DieA = Die(r), DieB = Die(r) };
                case 3: return new ResourcesProduced { Player = r.ReadInt32(), Hex = r.ReadHex(), Gained = r.ReadBundle() };
                case 4: return new BankRanShort { Resource = r.ReadInt32() };
                case 5: return new RoadBuilt { Player = r.ReadInt32(), Edge = r.ReadEdge() };
                case 6: return new SettlementBuilt { Player = r.ReadInt32(), Vertex = r.ReadVertex() };
                case 7: return new CityBuilt { Player = r.ReadInt32(), Vertex = r.ReadVertex() };
                case 8: return new CardBought { Player = r.ReadInt32(), Card = r.ReadInt32() };
                case 9: return new CardPlayed { Player = r.ReadInt32(), Card = r.ReadInt32(), Gained = r.ReadBundle() };
                case 10: return new ResourcesDiscarded { Player = r.ReadInt32(), Lost = r.ReadBundle() };
                case 11: return new RaiderMoved { Player = r.ReadInt32(), From = r.ReadHex(), To = r.ReadHex() };
                case 12: return new ResourceStolen { Thief = r.ReadInt32(), Victim = r.ReadInt32(), Resource = r.ReadInt32() };
                case 13: return new BankTraded { Player = r.ReadInt32(), Gave = r.ReadBundle(), Took = r.ReadBundle() };
                case 14:
                    return new TradeOffered
                    {
                        Offer = r.ReadInt32(), From = r.ReadInt32(), Give = r.ReadBundle(), Want = r.ReadBundle(), To = r.ReadInts(MostPartners)
                    };
                case 15: return new TradeDeclined { Offer = r.ReadInt32(), Player = r.ReadInt32() };
                case 16: return new TradeClosed { Offer = r.ReadInt32(), From = r.ReadInt32() };
                case 17:
                    return new TradeCompleted
                    {
                        Offer = r.ReadInt32(), From = r.ReadInt32(), With = r.ReadInt32(), Gave = r.ReadBundle(), Took = r.ReadBundle()
                    };
                case 18: return new TitleChanged { Title = (MatchTitle)r.ReadByte(), Player = r.ReadInt32() };
                case 19: return new MatchWon { Player = r.ReadInt32(), Points = r.ReadInt32() };
                default: throw new InvalidDataException("Unknown event.");
            }
        }

        private static int Die(BinaryReader r)
        {
            int face = r.ReadInt32();
            if (face < 1 || face > 6) throw new InvalidDataException("Impossible die.");
            return face;
        }
    }
}
