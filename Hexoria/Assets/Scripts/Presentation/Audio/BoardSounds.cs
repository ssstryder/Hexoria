using System.Collections.Generic;
using Hexoria.Core.Hex;
using Hexoria.Core.Match;
using Hexoria.Data;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.Match;
using UnityEngine;

namespace Hexoria.Presentation.Audio
{
    /// <summary>
    /// Gives the board and the match their sounds. Things that move are heard when they touch the board, not when the rules
    /// decided them. Skipped shows and instant matches are silent.
    /// </summary>
    public sealed class BoardSounds : MonoBehaviour
    {
        // Same order as the resources of the base game. Resources added later share the last sound.
        private static readonly SoundId[] Resources = { SoundId.Timber, SoundId.Clay, SoundId.Grain, SoundId.Wool, SoundId.Ore };

        [SerializeField] private SoundPlayer player;
        [SerializeField] private MatchSession session;
        [SerializeField] private MatchPresenter presenter;
        [SerializeField] private BoardAssembly assembly;
        [SerializeField] private TileSelector selector;
        [SerializeField] private DiceView dice;
        [SerializeField] private PieceView pieces;
        [SerializeField] private ProductionEffects production;
        [SerializeField] private BoardEffects effects;

        private void OnEnable()
        {
            assembly.Landed += OnPartLanded;
            selector.SelectionChanged += OnSelected;
            dice.Thrown += OnThrown;
            dice.Bounced += OnBounced;
            pieces.Landed += OnPieceLanded;
            pieces.RaiderLeft += OnRaiderLeft;
            production.Gained += OnGained;
            effects.FireworkBurst += OnFirework;
            presenter.Presented += OnPresented;
            session.Refused += OnRefused;
        }

        private void OnDisable()
        {
            assembly.Landed -= OnPartLanded;
            selector.SelectionChanged -= OnSelected;
            dice.Thrown -= OnThrown;
            dice.Bounced -= OnBounced;
            pieces.Landed -= OnPieceLanded;
            pieces.RaiderLeft -= OnRaiderLeft;
            production.Gained -= OnGained;
            effects.FireworkBurst -= OnFirework;
            presenter.Presented -= OnPresented;
            session.Refused -= OnRefused;
        }

        private void OnPartLanded(PartKind kind, Vector3 at)
        {
            if (kind == PartKind.Beach) player.Play(SoundId.Beach);
            else if (kind == PartKind.Tile) player.Play(SoundId.TileLand, 1f, at);
            else if (kind == PartKind.Harbor) player.Play(SoundId.Harbor, 1f, at);
        }

        private void OnSelected(HexCoord? hex)
        {
            if (hex.HasValue) player.Play(SoundId.Select);
        }

        private void OnThrown() => player.Play(SoundId.DiceThrow);
        private void OnBounced(float strength, Vector3 at) => player.Play(SoundId.DiceHit, strength, at);
        private void OnRaiderLeft(Vector3 at) => player.Play(SoundId.RaiderMove, 1f, at);
        private void OnFirework(Vector3 at) => player.Play(SoundId.Firework, 1f, at);
        private void OnGained(int resource, Vector3 at) => player.Play(Resources[Mathf.Min(resource, Resources.Length - 1)], 1f, at);
        private void OnRefused(Refusal _)
        {
            if (session.LocalSeat != MatchSession.Table) player.Play(SoundId.Refused); // or else the phone shows it
        }

        private void OnPieceLanded(BuildTool piece, Vector3 at)
        {
            if (piece == BuildTool.Road) player.Play(SoundId.Road, 1f, at);
            else if (piece == BuildTool.Settlement) player.Play(SoundId.Settlement, 1f, at);
            else if (piece == BuildTool.City) player.Play(SoundId.City, 1f, at);
        }

        private void OnPresented(IReadOnlyList<MatchEvent> events)
        {
            if (presenter.Instant) return;
            int me = session.LocalSeat;
            bool shared = session.IsForEveryone;
            foreach (MatchEvent e in events)
                switch (e)
                {
                    case TurnStarted turn when shared || turn.Player == me: player.Play(SoundId.Turn); break;
                    case CardBought _: player.Play(SoundId.CardBuy); break;
                    case CardPlayed _: player.Play(SoundId.CardPlay); break;
                    case ResourcesDiscarded _: player.Play(SoundId.Discard); break;
                    case ResourceStolen _: player.Play(SoundId.Steal); break;
                    case TradeOffered offer when shared || Contains(offer.To, me): player.Play(SoundId.Offer); break;
                    case TradeDeclined declined when shared || declined.Player != me: player.Play(SoundId.Declined); break;
                    case BankTraded _:
                    case TradeCompleted _: player.Play(SoundId.Trade); break;
                    case TitleChanged title when title.Player >= 0: player.Play(SoundId.Title); break;
                }
        }

        private static bool Contains(IReadOnlyList<int> list, int value)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == value) return true;
            return false;
        }
    }
}
