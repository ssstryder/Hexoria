using Hexoria.Core.Match;
using Hexoria.Presentation.Match;

namespace Hexoria.UI.Match
{
    /// <summary>
    /// Decides whose secrets may be on the shared screen. When another seat has to act, everything secret is covered until that
    /// player confirms. Online, everyone has a screen and the viewer is always the local player.
    /// </summary>
    public sealed class SeatGuard
    {
        public const int Nobody = -1;

        /// <summary>When false, the table plays with open hands and nothing is ever covered.</summary>
        public bool HidesHands { get; set; } = true;

        /// <summary>The player at this screen in an online match, <see cref="MatchSession.Table"/> when all play from phones, otherwise <see cref="Nobody"/>.</summary>
        public int LocalSeat { get; set; } = Nobody;

        /// <summary>Player whose hand is on show, or <see cref="Nobody"/>.</summary>
        public int Viewer { get; private set; } = Nobody;

        /// <summary>Player who has to confirm before play goes on, or <see cref="Nobody"/>.</summary>
        public int WaitingFor { get; private set; } = Nobody;

        public void Update(MatchState state)
        {
            if (state == null)
            {
                Viewer = WaitingFor = Nobody;
                return;
            }
            if (LocalSeat == MatchSession.Table)
            {
                Viewer = WaitingFor = Nobody; // everyone holds their own hand on a phone
                return;
            }
            if (LocalSeat != Nobody)
            {
                Viewer = LocalSeat;
                WaitingFor = Nobody;
                return;
            }
            int seat = state.Phase == MatchPhase.Finished ? state.Winner : state.SeatToAct;
            // Setup has no secrets: starting resources can be read from the board.
            if (!HidesHands || state.IsSetup || state.Phase == MatchPhase.Finished || seat == Viewer)
            {
                Viewer = seat;
                WaitingFor = Nobody;
                return;
            }
            Viewer = Nobody;
            WaitingFor = seat;
        }

        public void Confirm()
        {
            if (WaitingFor == Nobody) return;
            Viewer = WaitingFor;
            WaitingFor = Nobody;
        }
    }
}
