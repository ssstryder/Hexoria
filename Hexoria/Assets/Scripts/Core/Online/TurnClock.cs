using System;
using Hexoria.Core.Match;

namespace Hexoria.Core.Online
{
    /// <summary>
    /// Measures how long the match has waited for each seat. The player on turn has one budget for the whole turn, so offering
    /// trade after trade does not buy time; it only stands still while others discard. Answers have a shorter limit of their own.
    /// </summary>
    internal sealed class TurnClock
    {
        public const double AnswerSeconds = 30;

        private readonly double[] _spent;
        private readonly long[] _reason;

        public TurnClock(int seats, int turnSeconds)
        {
            _spent = new double[seats];
            _reason = new long[seats];
            TurnSeconds = turnSeconds;
        }

        public int TurnSeconds { get; }

        internal double Elapsed(int seat) => _spent[seat];

        internal void RestoreElapsed(MatchState state, int seat, double elapsed)
        {
            if (elapsed < 0 || double.IsNaN(elapsed) || double.IsInfinity(elapsed))
                throw new System.IO.InvalidDataException("Invalid turn clock.");
            _reason[seat] = Reason(state, seat);
            _spent[seat] = elapsed;
        }

        public void Advance(MatchState s, double seconds)
        {
            for (int seat = 0; seat < _spent.Length; seat++)
            {
                long reason = Reason(s, seat);
                if (reason != _reason[seat])
                {
                    _reason[seat] = reason;
                    _spent[seat] = 0;
                }
                if (s.WaitsFor(seat)) _spent[seat] += seconds;
            }
        }

        /// <summary>Seconds left before the match goes on without this seat, or infinity.</summary>
        public double Remaining(MatchState s, int seat)
        {
            if (TurnSeconds <= 0 || !s.WaitsFor(seat)) return double.PositiveInfinity;
            double limit = seat == s.CurrentPlayer ? TurnSeconds : Math.Min(TurnSeconds, AnswerSeconds);
            return Math.Max(0, limit - (_reason[seat] == Reason(s, seat) ? _spent[seat] : 0));
        }

        /// <summary>A new reason to wait starts a new measurement.</summary>
        private static long Reason(MatchState s, int seat)
        {
            if (seat == s.CurrentPlayer) return 1 + 4L * (s.IsSetup ? s.SetupStep : 1000L + s.Turn);
            if (s.Phase == MatchPhase.Discard) return s.WaitsFor(seat) ? 2 + 4L * s.Turn : 0;
            TradeOffer offer = s.OfferFor(seat);
            return offer == null ? 0 : 3 + 4L * offer.Id;
        }
    }
}
