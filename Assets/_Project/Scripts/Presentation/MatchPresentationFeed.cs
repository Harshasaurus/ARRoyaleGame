using System;
using Lanefront.Data;
using Lanefront.Sim;
using UnityEngine;

namespace Lanefront.Presentation
{
    /// <summary>Read-only observable battle state bridge exposed to Lanefront.UI without leaking Sim/Net types.</summary>
    public sealed class MatchPresentationFeed
    {
        readonly CardDefinition[] _cardLookup = new CardDefinition[16];
        readonly byte[] _handCardIds = new byte[4];

        Action<byte, byte, float> _sendPlayCard;
        Action<bool> _requestPause;
        Action _requestForfeit;
        Action _requestRematch;
        byte _lastSubmittedSlot;

        public byte LocalPlayerSlot { get; private set; }
        public bool CanPauseLocally { get; private set; }
        public PresentationPhase Phase { get; private set; } = PresentationPhase.Countdown;
        public byte WinnerSlot { get; private set; } = SimConstants.NoPlayer;
        public PresentationEndReason EndReason { get; private set; }
        public bool SurgeActive { get; private set; }
        public int LatestTick { get; private set; }
        public float ElapsedSeconds { get; private set; }
        public float RegulationDurationSeconds { get; private set; } = 180f;
        public float SuddenDeathDurationSeconds { get; private set; } = 60f;
        public float SuddenDeathElapsedSeconds { get; private set; }
        public float CountdownRemaining { get; private set; }

        public float BaseHpA { get; private set; }
        public float BaseMaxHpA { get; private set; }
        public float BaseHpB { get; private set; }
        public float BaseMaxHpB { get; private set; }
        public float SideTowerMaxHp { get; private set; }
        public float LeftTowerHpA { get; private set; }
        public float RightTowerHpA { get; private set; }
        public float LeftTowerHpB { get; private set; }
        public float RightTowerHpB { get; private set; }

        public float Energy { get; private set; }
        public float EnergyMax { get; private set; } = 10f;
        public float EnergyRegenRate { get; private set; } = 0.5f;
        public byte NextCardId { get; private set; }

        public float DeployZoneMin { get; private set; } = 1.0f;
        public float DeployZoneMax { get; private set; } = 6.0f;
        public float LaneLength { get; private set; } = 16.0f;
        public int LaneCount { get; private set; } = 2;
        public bool KingAwakeA { get; private set; }
        public bool KingAwakeB { get; private set; }
        public int CrownsA { get; private set; }
        public int CrownsB { get; private set; }

        public int ActiveUnitCount { get; private set; }
        public int PlayerUnitsPlayed { get; private set; }
        public int PlayerUnitsLost { get; private set; }
        public int EnemyUnitsDestroyed { get; private set; }

        public ushort DebugUnitId { get; private set; }
        public float DebugUnitAuthS { get; private set; }
        public float DebugUnitInterpS { get; private set; }
        public Vector3 DebugUnitWorldPos { get; private set; }

        public event Action StateChanged;
        public event Action<byte, PresentationRejectReason> CardRejected;
        public event Action<byte> CardAccepted;
        public event Action SurgeStarted;
        public event Action SuddenDeathStarted;
        public event Action MatchEnded;
        public event Action<byte, byte> EmoteReceived;
        public event Action<byte> EmoteRequested;

        /// <summary>Configures card metadata lookup, rule dimensions, and outbound transport callbacks.</summary>
        public void Initialize(
            MatchConfig config,
            in MatchRules rules,
            byte localPlayerSlot,
            bool canPauseLocally,
            Action<byte, byte, float> sendPlayCard,
            Action<bool> requestPause,
            Action requestForfeit,
            Action requestRematch)
        {
            LocalPlayerSlot = localPlayerSlot;
            CanPauseLocally = canPauseLocally;
            _sendPlayCard = sendPlayCard;
            _requestPause = requestPause;
            _requestForfeit = requestForfeit;
            _requestRematch = requestRematch;

            RegulationDurationSeconds = rules.RegulationSeconds;
            SuddenDeathDurationSeconds = rules.SuddenDeathSeconds;
            EnergyMax = rules.EnergyMax;
            EnergyRegenRate = rules.EnergyRegenNormal;
            LaneLength = rules.LaneLength;
            LaneCount = rules.LaneCount;
            DeployZoneMin = localPlayerSlot == SimConstants.OwnerA ? rules.DeployZoneMinA : rules.DeployZoneMinB;
            DeployZoneMax = localPlayerSlot == SimConstants.OwnerA ? rules.DeployZoneMaxA : rules.DeployZoneMaxB;

            BaseMaxHpA = rules.BaseHp;
            BaseHpA = rules.BaseHp;
            BaseMaxHpB = rules.BaseHp;
            BaseHpB = rules.BaseHp;
            float sideHp = rules.BaseHp * SimConstants.SideTowerHpRatio;
            SideTowerMaxHp = sideHp;
            LeftTowerHpA = sideHp;
            RightTowerHpA = sideHp;
            LeftTowerHpB = sideHp;
            RightTowerHpB = sideHp;

            Array.Clear(_cardLookup, 0, _cardLookup.Length);
            if (config != null && config.Cards != null)
            {
                for (int i = 0; i < config.Cards.Length; i++)
                {
                    CardDefinition card = config.Cards[i];
                    if (card != null && card.Id < _cardLookup.Length)
                    {
                        _cardLookup[card.Id] = card;
                    }
                }
            }

            ResetMatchCounters();
        }

        /// <summary>Resets match statistics when starting or restarting a match.</summary>
        public void ResetMatchCounters()
        {
            PlayerUnitsPlayed = 0;
            PlayerUnitsLost = 0;
            EnemyUnitsDestroyed = 0;
            SurgeActive = false;
            KingAwakeA = false;
            KingAwakeB = false;
            CrownsA = 0;
            CrownsB = 0;
            Phase = PresentationPhase.Countdown;
            WinnerSlot = SimConstants.NoPlayer;
            EndReason = PresentationEndReason.None;
            StateChanged?.Invoke();
        }

        /// <summary>Computes per-lane deploy zone bounds dynamically including forward Pocket Unlock when an enemy lane tower falls.</summary>
        public void GetDeployZoneBounds(int lane, out float minS, out float maxS)
        {
            minS = DeployZoneMin;
            maxS = DeployZoneMax;
            int rightLane = Mathf.Max(1, LaneCount - 1);
            if (LocalPlayerSlot == SimConstants.OwnerA)
            {
                bool pocketOpen = (lane == 0 && LeftTowerHpB <= 0f) || (lane == rightLane && RightTowerHpB <= 0f);
                if (pocketOpen)
                {
                    maxS = Mathf.Min(LaneLength - 2.0f, DeployZoneMax + SimConstants.PocketDeployExtensionS);
                }
            }
            else
            {
                bool pocketOpen = (lane == 0 && LeftTowerHpA <= 0f) || (lane == rightLane && RightTowerHpA <= 0f);
                if (pocketOpen)
                {
                    minS = Mathf.Max(2.0f, DeployZoneMin - SimConstants.PocketDeployExtensionS);
                }
            }
        }

        /// <summary>Resolves static CardDefinition metadata for UI cards.</summary>
        public CardDefinition GetCardDefinition(byte cardId)
        {
            return cardId < _cardLookup.Length ? _cardLookup[cardId] : null;
        }

        /// <summary>True when the card held in hand slot 0..3 is an instant spell castable anywhere.</summary>
        public bool IsSlotSpell(int slotIndex)
        {
            CardDefinition def = GetCardDefinition(GetHandCardId(slotIndex));
            return def != null && def.Kind != CardKind.Unit;
        }

        /// <summary>Returns the card ID currently held in hand slot 0..3.</summary>
        public byte GetHandCardId(int slotIndex)
        {
            return slotIndex >= 0 && slotIndex < _handCardIds.Length ? _handCardIds[slotIndex] : (byte)0;
        }

        /// <summary>Applies smooth local client-predicted energy growth between authoritative refreshes.</summary>
        public void AdvancePredictedEnergy(float deltaTime, float regenNormal, float regenSurge)
        {
            if (Phase != PresentationPhase.Regulation && Phase != PresentationPhase.SuddenDeath)
            {
                return;
            }

            float rate = SurgeActive ? regenSurge : regenNormal;
            EnergyRegenRate = rate;
            Energy = Mathf.Min(EnergyMax, Energy + rate * deltaTime);
        }

        /// <summary>Synchronizes owner energy and rotating 4+1 deck state cleanly from PlayerSnapshotState.</summary>
        public void ApplyPlayerState(in PlayerSnapshotState state)
        {
            Energy = state.Energy;
            EnergyMax = state.EnergyMax > 0f ? state.EnergyMax : EnergyMax;
            _handCardIds[0] = state.Hand0;
            _handCardIds[1] = state.Hand1;
            _handCardIds[2] = state.Hand2;
            _handCardIds[3] = state.Hand3;
            NextCardId = state.NextCardId;
            StateChanged?.Invoke();
        }

        /// <summary>Synchronizes authoritative phase, tower HPs, clock, and debug unit sample without allocating.</summary>
        public void ApplyWorldState(
            MatchPhase simPhase,
            byte winnerSlot,
            MatchEndReason endReason,
            bool surgeActive,
            int tick,
            float elapsedSeconds,
            float suddenDeathElapsed,
            float countdownRemaining,
            float baseHpA,
            float baseMaxHpA,
            float baseHpB,
            float baseMaxHpB,
            int activeUnitCount,
            ushort debugUnitId,
            float debugAuthS,
            float debugInterpS,
            Vector3 debugWorldPos,
            float sideMaxHp = -1f,
            float leftHpA = -1f,
            float rightHpA = -1f,
            float leftHpB = -1f,
            float rightHpB = -1f,
            bool kingAwakeA = false,
            bool kingAwakeB = false)
        {
            PresentationPhase prevPhase = Phase;
            Phase = (PresentationPhase)(byte)simPhase;
            WinnerSlot = winnerSlot;
            EndReason = (PresentationEndReason)(byte)endReason;
            SurgeActive = surgeActive;
            LatestTick = tick;
            ElapsedSeconds = elapsedSeconds;
            SuddenDeathElapsedSeconds = suddenDeathElapsed;
            CountdownRemaining = countdownRemaining;
            BaseHpA = baseHpA;
            BaseMaxHpA = baseMaxHpA;
            BaseHpB = baseHpB;
            BaseMaxHpB = baseMaxHpB;
            if (sideMaxHp > 0f) SideTowerMaxHp = sideMaxHp;
            if (leftHpA >= 0f) LeftTowerHpA = leftHpA;
            if (rightHpA >= 0f) RightTowerHpA = rightHpA;
            if (leftHpB >= 0f) LeftTowerHpB = leftHpB;
            if (rightHpB >= 0f) RightTowerHpB = rightHpB;
            KingAwakeA = kingAwakeA;
            KingAwakeB = kingAwakeB;
            CrownsA = baseHpB <= 0f ? 3 : (leftHpB <= 0f ? 1 : 0) + (rightHpB <= 0f ? 1 : 0);
            CrownsB = baseHpA <= 0f ? 3 : (leftHpA <= 0f ? 1 : 0) + (rightHpA <= 0f ? 1 : 0);
            ActiveUnitCount = activeUnitCount;
            DebugUnitId = debugUnitId;
            DebugUnitAuthS = debugAuthS;
            DebugUnitInterpS = debugInterpS;
            DebugUnitWorldPos = debugWorldPos;

            if (prevPhase != Phase && Phase == PresentationPhase.SuddenDeath)
            {
                SuddenDeathStarted?.Invoke();
            }

            StateChanged?.Invoke();
        }

        /// <summary>Processes simulation events for card feedback, counters, surge, and match end.</summary>
        public void HandleSimEvent(in MatchEvent ev)
        {
            if (ev.Type == MatchEventType.CommandRejected && ev.PlayerSlot == LocalPlayerSlot)
            {
                byte slot = FindSlotForCard(ev.CardOrDefId);
                CardRejected?.Invoke(slot, (PresentationRejectReason)ev.SubReason);
            }
            else if (ev.Type == MatchEventType.CardPlayed && ev.PlayerSlot == LocalPlayerSlot)
            {
                PlayerUnitsPlayed++;
                CardAccepted?.Invoke(ev.SubReason);
            }
            else if (ev.Type == MatchEventType.UnitDied)
            {
                if (ev.PlayerSlot == LocalPlayerSlot)
                {
                    PlayerUnitsLost++;
                }
                else
                {
                    EnemyUnitsDestroyed++;
                }
            }
            else if (ev.Type == MatchEventType.SurgeStarted)
            {
                SurgeActive = true;
                SurgeStarted?.Invoke();
            }
            else if (ev.Type == MatchEventType.MatchEnded)
            {
                Phase = PresentationPhase.Ended;
                WinnerSlot = ev.PlayerSlot;
                EndReason = (PresentationEndReason)ev.SubReason;
                MatchEnded?.Invoke();
            }
        }

        public void SubmitPlayCard(byte handSlot, byte lane, float deployS)
        {
            _lastSubmittedSlot = handSlot;
            _sendPlayCard?.Invoke(handSlot, lane, deployS);
        }

        /// <summary>Requests sending a quick battle emote to the opponent or triggering local AI response.</summary>
        public void SubmitEmote(byte emoteId)
        {
            EmoteRequested?.Invoke(emoteId);
        }

        /// <summary>Dispatches a received or echoed battle emote cleanly to HUD subscribers.</summary>
        public void NotifyEmoteReceived(byte senderSlot, byte emoteId)
        {
            EmoteReceived?.Invoke(senderSlot, emoteId);
        }

        byte FindSlotForCard(byte cardId)
        {
            for (int i = 0; i < _handCardIds.Length; i++)
            {
                if (_handCardIds[i] == cardId)
                {
                    return (byte)i;
                }
            }

            return _lastSubmittedSlot;
        }
        public void SubmitLocalRejected(byte handSlot, PresentationRejectReason reason) => CardRejected?.Invoke(handSlot, reason);
        public void RequestPause(bool pause) => _requestPause?.Invoke(pause);
        public void RequestForfeit() => _requestForfeit?.Invoke();
        public void RequestRematch() => _requestRematch?.Invoke();
    }
}
