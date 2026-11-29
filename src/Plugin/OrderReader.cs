using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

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
            wholeOrder = simon != null;
            position = Math.Max(0, determiner.GetSequencePosition());
            object raw = determiner.GetDeterminedOrder();
            Copy(raw, order);
            if (!wholeOrder && order.Count > position) order.RemoveRange(position, order.Count - position);
            position = Math.Min(position, order.Count);
            return order.Count > 0;
        }

        /// <summary>Copies a list or array of ints from the game, whichever shape it comes back in.</summary>
        static void Copy(object raw, List<int> into)
        {
            switch (raw)
            {
                case null:
                    return;
                case Il2CppSystem.Collections.Generic.List<int> list:
                    for (int i = 0; i < list.Count; i++) into.Add(list[i]);
                    return;
                case Il2CppStructArray<int> array:
                    for (int i = 0; i < array.Length; i++) into.Add(array[i]);
                    return;
                case IEnumerable<int> managed:
                    into.AddRange(managed);
                    return;
                default:
                    LogOnce.Warn("order-shape", $"The order objective's order came back as {raw.GetType().FullName}; glyph numbers are off.");
                    return;
            }
        }
    }
}
