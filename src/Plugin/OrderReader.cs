using System;
using System.Collections.Generic;

namespace SpellBrigadeMinimap
{
    /// <summary>
    /// Reads the order objective's sequence (the glyphs on the swamp map, the mushrooms and bonfires elsewhere): the
    /// pillar indices (into <c>OrderObjective.interactableObjects</c>) in the order they have to be lit, and how far
    /// the party has got. Plain reads of the game's order determiner, no patches.
    /// <para>
    /// The game has two kinds. "Simon says" fixes the whole order (the game plays it to the players as a tease), so
    /// every number is shown. "Random" decides each press by chance as it happens, so there is no order to show
    /// ahead: only the glyphs already lit get their number.
    /// </para>
    /// </summary>
    internal static class OrderReader
    {
        /// <summary>
        /// Fills <paramref name="order"/> with the pillar indices to show numbers for, in order, and returns how many
        /// of them are lit already (<paramref name="position"/>). False if the order can't be read (no determiner
        /// on this player's game, or it has nothing yet).
        /// </summary>
        public static bool TryRead(OrderObjective objective, List<int> order, out int position, out bool wholeOrder)
        {
            order.Clear();
            position = 0;
            wholeOrder = false;
            var determiner = objective.currentOrderDeterminer;
            if (determiner == null) return false;

            var simon = determiner.TryCast<SimonSaysOrderDeterminer>();
            var random = simon == null ? determiner.TryCast<RandomOrderDeterminer>() : null;
            wholeOrder = simon != null;
            position = Math.Max(0, determiner.GetSequencePosition());
            // The determiners' own lists (GetDeterminedOrder() hands back an IReadOnlyList view of the same).
            var list = simon != null ? simon.determinedOrder : random != null ? random.correctOrder : null;
            if (list == null)
            {
                LogOnce.Warn("order-kind", "The order objective uses an order kind the minimap doesn't know; glyph numbers are off.");
                return false;
            }
            for (int i = 0; i < list.Count; i++) order.Add(list[i]);
            if (!wholeOrder && order.Count > position) order.RemoveRange(position, order.Count - position);
            position = Math.Min(position, order.Count);
            return order.Count > 0;
        }
    }
}
