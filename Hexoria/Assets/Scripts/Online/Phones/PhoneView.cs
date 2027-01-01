using System;
using System.Collections.Generic;
using System.Linq;
using Hexoria.Core.Board;
using Hexoria.Core.Hex;
using Hexoria.Core.Match;
using Hexoria.Data;
using UnityEngine;

namespace Hexoria.Online.Phones
{
    /// <summary>
    /// Everything one phone shows, as JSON. A match goes through <see cref="MatchView"/> first, so another player's secrets
    /// never leave this computer. The page draws and asks; it knows no rules.
    /// </summary>
    [Serializable]
    internal sealed class PhoneView
    {
        // Field names are short on purpose: this is sent after every step of the match.
        [Serializable] public struct Seat { public string name, color; public bool away; }
        [Serializable] public struct Kind { public string id, name, color; }
        [Serializable] public struct Card { public int kind, count, playable; public string name, text, picture, effect, obstacle; public int amount; }
        [Serializable] public struct Tile { public float x, y; public int number; public string id; }
        [Serializable] public struct Port { public float x, y, x1, y1, x2, y2; public int ratio, kind; }
        [Serializable] public struct Piece { public float x, y, x2, y2; public int seat; public bool city; }
        [Serializable] public struct Site { public string id; public float x, y, x2, y2; public int[] victims; }
        [Serializable] public struct Offer { public int id, from; public int[] give, want, waiting; public bool payable; }
        [Serializable]
        public struct Player
        {
            public int points, resources, cards, road, patrols;
            public bool longest, watch, awaited;
        }

        public string stage = "lobby";
        public int me;
        public Seat[] seats = Array.Empty<Seat>();
        public PhoneNews[] news = Array.Empty<PhoneNews>();
        public int newsId;

        // The rest only means something during a match.
        public bool busy, rolling;
        public string phase = "";
        public int version, turn, current, dieA, dieB, winner = -1, target, discard, deck, freeRoads;
        public Kind[] kinds = Array.Empty<Kind>();
        public Player[] players = Array.Empty<Player>();
        public int[] hand = Array.Empty<int>(), bank = Array.Empty<int>(), ratios = Array.Empty<int>();
        public int[] roadCost, settlementCost, cityCost, cardCost;
        public Card[] cards = Array.Empty<Card>();
        public Tile[] tiles = Array.Empty<Tile>();
        public Port[] ports = Array.Empty<Port>();
        public Piece[] roads = Array.Empty<Piece>(), buildings = Array.Empty<Piece>();
        public Site[] roadSites = Array.Empty<Site>(), settlementSites = Array.Empty<Site>(), citySites = Array.Empty<Site>(), raiderSites = Array.Empty<Site>();
        public float raiderX, raiderY;
        public Offer[] offers = Array.Empty<Offer>();
        public bool canRoll, canEnd, canBuy, canTrade;

        public string ToJson() => JsonUtility.ToJson(this);

        public static string Color(Color color) => "#" + ColorUtility.ToHtmlStringRGB(color);

        /// <summary>Takes the complete match and shows only what this seat may know.</summary>
        public void Show(MatchState all, int seat, ContentCatalog catalog)
        {
            MatchState s = MatchView.For(all, seat);
            PlayerState own = s.Players[seat];
            int kindCount = s.Rules.Resources.Count;
            int[] Amounts(Bundle b) => Enumerable.Range(0, kindCount).Select(r => b[r]).ToArray();
            bool myTurn = s.CurrentPlayer == seat, main = myTurn && s.Phase == MatchPhase.Main;

            stage = "match";
            phase = s.Phase.ToString();
            version = s.Version;
            turn = s.Turn;
            current = s.CurrentPlayer;
            dieA = s.Phase == MatchPhase.Roll ? 0 : s.DieA;
            dieB = s.Phase == MatchPhase.Roll ? 0 : s.DieB;
            winner = s.Winner;
            target = s.Rules.VictoryTarget;
            discard = own.MustDiscard;
            deck = s.DeckCount;
            freeRoads = s.FreeRoads;
            kinds = catalog.Resources.Select(r => new Kind { id = r.Id.Value, name = r.DisplayName, color = Color(r.Color) }).ToArray();
            players = s.Players.Select(p => new Player
            {
                points = p.Index == seat || s.Phase == MatchPhase.Finished ? s.TotalPoints(p.Index) : s.PublicPoints(p.Index),
                resources = p.Hand.Total, cards = p.Cards.Count, road = p.LongestRoad, patrols = p.PatrolsPlayed,
                longest = s.LongestRoadHolder == p.Index, watch = s.WatchHolder == p.Index, awaited = s.WaitsFor(p.Index)
            }).ToArray();
            hand = Amounts(own.Hand);
            bank = Amounts(s.Bank);
            ratios = Enumerable.Range(0, kindCount).Select(r => s.BankRatioFor(seat, r)).ToArray();
            roadCost = Amounts(s.Rules.RoadCost);
            settlementCost = Amounts(s.Rules.SettlementCost);
            cityCost = Amounts(s.Rules.CityCost);
            cardCost = Amounts(s.Rules.CardCost);
            cards = own.Cards.Distinct().OrderBy(c => c).Select(c => Describe(s, seat, c, catalog)).ToArray();
            offers = s.Offers.Where(o => o.From == seat || o.Waiting.Contains(seat)).Select(o => new Offer
            {
                id = o.Id, from = o.From, give = Amounts(o.Give), want = Amounts(o.Want), waiting = o.Waiting.ToArray(), payable = own.Hand.Covers(o.Want)
            }).ToArray();

            canRoll = myTurn && s.Phase == MatchPhase.Roll;
            canEnd = main;
            canBuy = main && s.DeckCount > 0 && own.Hand.Covers(s.Rules.CardCost);
            canTrade = main && own.Hand.Total > 0;
            ShowBoard(s, catalog);
            ShowSites(s, seat, myTurn, main);
        }

        private static Card Describe(MatchState s, int seat, int card, ContentCatalog catalog)
        {
            PlayerState own = s.Players[seat];
            CardSpec spec = s.Rules.Cards[card];
            CardDefinition definition = catalog.MatchRules.Cards[card];
            bool points = spec.Effect == CardEffect.VictoryPoints;
            string obstacle = points ? "It counts by itself and stays secret until you win."
                : s.CurrentPlayer != seat || s.Phase != MatchPhase.Main && s.Phase != MatchPhase.Roll ? "You can play it on your own turn."
                : s.CardPlayedThisTurn ? "You can play one card each turn."
                : own.CountPlayable(card) == 0 ? "A new card has to wait until your next turn."
                : s.Phase == MatchPhase.Roll && !spec.PlayableBeforeRoll ? "Roll the dice before you play this card."
                : spec.Effect == CardEffect.TakeFromBank && s.Bank.IsEmpty ? "The bank does not have that."
                : spec.Effect == CardEffect.FreeRoads && (own.RoadsLeft == 0 || Placement.LegalRoads(s, seat).Count == 0) ? "You have nowhere to build a road."
                : "";
            return new Card
            {
                kind = card, count = own.CountCard(card), playable = own.CountPlayable(card), name = definition.DisplayName, text = definition.Description,
                picture = definition.Art.name, effect = spec.Effect.ToString(), obstacle = obstacle,
                amount = spec.Effect == CardEffect.TakeFromBank ? Math.Min(spec.Amount, s.Bank.Total) : spec.Amount
            };
        }

        // Screens count downwards, so every y changes its sign here.
        private static readonly HexLayout Layout = new HexLayout(1f);

        private void ShowBoard(MatchState s, ContentCatalog catalog)
        {
            tiles = s.Board.Tiles.Select(t =>
            {
                PlanePoint p = Layout.Center(t.Coord);
                TerrainDefinition terrain = catalog.GetTerrain(t.Terrain);
                return new Tile { x = p.X, y = -p.Y, number = t.IsProducing ? t.Number : 0, id = terrain.Resource ? terrain.Resource.Id.Value : "" };
            }).ToArray();
            ports = s.Board.Harbors.Select(h =>
            {
                PlanePoint a = Layout.Position(h.Edge.Start), b = Layout.Position(h.Edge.End), middle = Layout.Midpoint(h.Edge);
                PlanePoint land = Layout.Center(s.Board.Topology.Contains(h.Edge.Hex) ? h.Edge.Hex : h.Edge.OppositeHex);
                return new Port
                {
                    x = middle.X + (middle.X - land.X) * 0.62f, y = -(middle.Y + (middle.Y - land.Y) * 0.62f),
                    x1 = a.X, y1 = -a.Y, x2 = b.X, y2 = -b.Y, ratio = h.Ratio, kind = h.IsGeneric ? -1 : IndexOf(s.Rules.Resources, h.Resource)
                };
            }).ToArray();
            roads = s.Roads.Select(r =>
            {
                Site at = At(r.Key);
                return new Piece { x = at.x, y = at.y, x2 = at.x2, y2 = at.y2, seat = r.Value };
            }).ToArray();
            buildings = s.Buildings.Select(b =>
            {
                Site at = At(b.Key);
                return new Piece { x = at.x, y = at.y, seat = b.Value.Player, city = b.Value.Kind == BuildingKind.City };
            }).ToArray();
            PlanePoint raider = Layout.Center(s.Raider);
            raiderX = raider.X;
            raiderY = -raider.Y;
        }

        /// <summary>Every place this player could build now, asked from the same code the engine checks with.</summary>
        private void ShowSites(MatchState s, int seat, bool myTurn, bool main)
        {
            PlayerState own = s.Players[seat];
            roadSites = myTurn && (s.Phase == MatchPhase.SetupRoad || s.Phase == MatchPhase.Roll && s.FreeRoads > 0) || main && own.RoadsLeft > 0 && (s.FreeRoads > 0 || own.Hand.Covers(s.Rules.RoadCost))
                ? Placement.LegalRoads(s, seat).Select(At).ToArray() : Array.Empty<Site>();
            settlementSites = myTurn && s.Phase == MatchPhase.SetupSettlement
                              || main && own.SettlementsLeft > 0 && own.Hand.Covers(s.Rules.SettlementCost)
                ? Placement.LegalSettlements(s, seat).Select(At).ToArray() : Array.Empty<Site>();
            citySites = main && own.CitiesLeft > 0 && own.Hand.Covers(s.Rules.CityCost)
                ? Placement.LegalCities(s, seat).Select(At).ToArray() : Array.Empty<Site>();
            raiderSites = myTurn && s.Phase == MatchPhase.MoveRaider
                ? s.Board.Topology.Hexes.Where(h => h != s.Raider).Select(h =>
                {
                    PlanePoint p = Layout.Center(h);
                    return new Site { id = PhoneCommands.Name(h), x = p.X, y = -p.Y, victims = Placement.Victims(s, seat, h).ToArray() };
                }).ToArray() : Array.Empty<Site>();
        }

        private static Site At(EdgeCoord e)
        {
            PlanePoint a = Layout.Position(e.Start), b = Layout.Position(e.End);
            return new Site { id = PhoneCommands.Name(e), x = a.X, y = -a.Y, x2 = b.X, y2 = -b.Y };
        }

        private static Site At(VertexCoord v)
        {
            PlanePoint p = Layout.Position(v);
            return new Site { id = PhoneCommands.Name(v), x = p.X, y = -p.Y };
        }

        private static int IndexOf(IReadOnlyList<ResourceId> list, ResourceId id)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == id) return i;
            return -1;
        }
    }
}
