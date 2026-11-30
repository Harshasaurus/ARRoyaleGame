using System;
using System.Collections.Generic;

namespace Lanefront.Sim.Ai
{
    /// <summary>Headless match runner evaluating efficiency index and lead-card win rates for all baked cards.</summary>
    public static class BalanceHarness
    {
        /// <summary>Evaluates all cards in rules across matchesPerCard AI-vs-AI matches (alternating A/B lead seats).</summary>
        public static CardBalanceResult[] EvaluateAllCards(
            in MatchRules rules,
            int matchesPerCard = 100,
            AiDifficulty difficulty = AiDifficulty.Normal)
        {
            int count = rules.Cards != null ? rules.Cards.Length : 0;
            CardBalanceResult[] results = new CardBalanceResult[count];
            int maxTicks = (int)MathF.Ceiling((rules.RegulationSeconds + rules.SuddenDeathSeconds + 1f) * rules.TickRateHz);

            List<PlayCardCommand> scratchA = new List<PlayCardCommand>(4);
            List<PlayCardCommand> scratchB = new List<PlayCardCommand>(4);

            for (int c = 0; c < count; c++)
            {
                CardStats card = rules.Cards[c];
                rules.TryGetUnit(card.UnitDefId, out UnitStats unit);
                float efficiency = ThreatMap.ComputeCardEfficiency(in card, in unit);

                int wins = 0;
                int losses = 0;
                int draws = 0;

                for (int m = 0; m < matchesPerCard; m++)
                {
                    bool leadAsA = (m & 1) == 0;
                    uint seedA = (uint)(0x1234567u + (c * 10007) + (m * 97));
                    uint seedB = (uint)(0x89ABCDEFu + (c * 20011) + (m * 131));

                    AiPlayer aiA = new AiPlayer(SimConstants.OwnerA, difficulty, rules.TickRateHz, rules.LaneCount, leadAsA ? card.Id : -1);
                    AiPlayer aiB = new AiPlayer(SimConstants.OwnerB, difficulty, rules.TickRateHz, rules.LaneCount, leadAsA ? -1 : card.Id);

                    SimWorld world = new SimWorld(in rules);
                    world.StartMatch(seedA, seedB, skipCountdown: true);

                    // Put lead card directly in slot 0 of the test side's hand so every match tests leading with it.
                    byte leadSlot = leadAsA ? SimConstants.OwnerA : SimConstants.OwnerB;
                    PlayerData leadPlayer = world.GetPlayer(leadSlot);
                    EnsureCardInHandSlotZero(leadPlayer, card.Id);

                    for (int step = 0; step < maxTicks && world.Phase != MatchPhase.Ended; step++)
                    {
                        scratchA.Clear();
                        scratchB.Clear();
                        aiA.CollectCommands(world, world.Tick, scratchA);
                        aiB.CollectCommands(world, world.Tick, scratchB);

                        for (int k = 0; k < scratchA.Count; k++)
                        {
                            world.Enqueue(scratchA[k]);
                        }

                        for (int k = 0; k < scratchB.Count; k++)
                        {
                            world.Enqueue(scratchB[k]);
                        }

                        world.Step(NullEventSink.Instance);
                    }

                    if (world.WinnerSlot == SimConstants.NoPlayer)
                    {
                        draws++;
                    }
                    else if (world.WinnerSlot == leadSlot)
                    {
                        wins++;
                    }
                    else
                    {
                        losses++;
                    }
                }

                float winRate = matchesPerCard > 0 ? (wins + 0.5f * draws) / matchesPerCard : 0f;
                results[c] = new CardBalanceResult(card.Id, card.Cost, efficiency, matchesPerCard, wins, losses, draws, winRate);
            }

            return results;
        }

        static void EnsureCardInHandSlotZero(PlayerData player, byte targetCardId)
        {
            for (int s = 0; s < SimConstants.HandSize; s++)
            {
                if (player.Hand[s] == targetCardId)
                {
                    if (s != 0)
                    {
                        byte tmp = player.Hand[0];
                        player.Hand[0] = player.Hand[s];
                        player.Hand[s] = tmp;
                    }

                    return;
                }
            }

            // Target card is currently in wait queue; swap slot 0 with slot containing Next or set slot 0 cleanly
            // without duplicating IDs across the 8-card cycle.
            byte displaced = player.Hand[0];
            for (int q = 0; q < SimConstants.WaitQueueSize; q++)
            {
                if (player.GetWaitQueueCard(q) == targetCardId)
                {
                    byte h1 = player.Hand[1];
                    byte h2 = player.Hand[2];
                    byte h3 = player.Hand[3];
                    byte q0 = player.GetWaitQueueCard(0);
                    byte q1 = player.GetWaitQueueCard(1);
                    byte q2 = player.GetWaitQueueCard(2);
                    byte q3 = player.GetWaitQueueCard(3);

                    if (q == 0) q0 = displaced;
                    else if (q == 1) q1 = displaced;
                    else if (q == 2) q2 = displaced;
                    else q3 = displaced;

                    player.SetDeckOrder(targetCardId, h1, h2, h3, q0, q1, q2, q3);
                    return;
                }
            }
        }
    }
}
