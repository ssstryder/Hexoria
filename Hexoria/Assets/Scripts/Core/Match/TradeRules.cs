namespace Hexoria.Core.Match
{
    /// <summary>Trade checks shared by the engine and by previews in the interface.</summary>
    public static class TradeRules
    {
        public static Refusal CheckSides(MatchRules rules, Bundle give, Bundle take)
        {
            int kinds = rules.Resources.Count;
            bool valid = give.IsValid(kinds) && take.IsValid(kinds) && !give.IsEmpty && !take.IsEmpty && !give.Overlaps(take);
            return valid ? Refusal.None : Refusal.InvalidAmount;
        }

        public static Refusal CheckBank(MatchState state, int player, Bundle give, Bundle take)
        {
            Refusal refusal = CheckSides(state.Rules, give, take);
            if (refusal != Refusal.None) return refusal;
            int bought = 0;
            for (int r = 0; r < give.Length; r++)
            {
                if (give[r] == 0) continue;
                int ratio = state.BankRatioFor(player, r);
                if (give[r] % ratio != 0) return Refusal.InvalidRatio;
                bought += give[r] / ratio;
            }
            if (bought != take.Total) return Refusal.InvalidRatio;
            if (!state.Players[player].Hand.Covers(give)) return Refusal.NotEnoughResources;
            return state.Bank.Covers(take) ? Refusal.None : Refusal.BankCannotPay;
        }
    }
}
