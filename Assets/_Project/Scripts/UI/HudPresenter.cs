using System;
using Lanefront.Data;
using Lanefront.Presentation;

namespace Lanefront.UI
{
    /// <summary>Unit-testable pure C# MVP presenter driving the battle HUD and card hand state.</summary>
    public sealed class HudPresenter
    {
        readonly MatchPresentationFeed _feed;

        int _selectedSlot = -1;
        bool _pauseMenuOpen;
        bool _helpOpen;

        public int SelectedSlot => _selectedSlot;
        public bool PauseMenuOpen => _pauseMenuOpen;
        public bool HelpOpen => _helpOpen;

        public event Action<int> SelectionChanged;
        public event Action<int> CardDeploySubmitted;
        public event Action<int, PresentationRejectReason, string> RejectionFeedback;
        public event Action<string> BannerToast;
        public event Action ViewDirty;

        /// <summary>Binds presenter cleanly to the presentation state feed.</summary>
        public HudPresenter(MatchPresentationFeed feed)
        {
            _feed = feed ?? throw new ArgumentNullException(nameof(feed));
            _feed.StateChanged += HandleFeedChanged;
            _feed.CardRejected += HandleCardRejected;
            _feed.CardAccepted += HandleCardAccepted;
            _feed.SurgeStarted += HandleSurgeStarted;
            _feed.SuddenDeathStarted += HandleSuddenDeathStarted;
            _feed.MatchEnded += HandleMatchEnded;
        }

        /// <summary>Detaches all event listeners cleanly on scene teardown.</summary>
        public void Dispose()
        {
            _feed.StateChanged -= HandleFeedChanged;
            _feed.CardRejected -= HandleCardRejected;
            _feed.CardAccepted -= HandleCardAccepted;
            _feed.SurgeStarted -= HandleSurgeStarted;
            _feed.SuddenDeathStarted -= HandleSuddenDeathStarted;
            _feed.MatchEnded -= HandleMatchEnded;
        }

        /// <summary>Toggles or assigns card hand selection (0..3 or -1 to clear).</summary>
        public void SelectSlot(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex > 3)
            {
                SetSelectedSlot(-1);
                return;
            }

            if (_selectedSlot == slotIndex)
            {
                SetSelectedSlot(-1);
                return;
            }

            byte cardId = _feed.GetHandCardId(slotIndex);
            CardDefinition def = _feed.GetCardDefinition(cardId);
            if (def != null && _feed.Energy + 1e-4f < def.Cost)
            {
                // Still allow selecting or give instant feedback without locking player out; GDD allows selecting and warns on drop,
                // or warns immediately if unaffordable. Selecting while dimmed keeps UX responsive and triggers feedback on drop.
            }

            SetSelectedSlot(slotIndex);
        }

        /// <summary>Validates lane coordinates and emits PlayCard or rejection feedback.</summary>
        public bool TryDeployAt(int slotIndex, int lane, float rawS, bool insideArenaBounds)
        {
            if (slotIndex < 0 || slotIndex > 3)
            {
                return false;
            }

            if (_feed.Phase == PresentationPhase.Ended)
            {
                return false;
            }

            if (!insideArenaBounds)
            {
                SetSelectedSlot(-1);
                return false;
            }

            if (_feed.Phase != PresentationPhase.Regulation && _feed.Phase != PresentationPhase.SuddenDeath)
            {
                EmitLocalReject(slotIndex, PresentationRejectReason.WrongPhase);
                return false;
            }

            bool isSpell = _feed.IsSlotSpell(slotIndex);
            float minS;
            float maxS;
            if (isSpell)
            {
                minS = 0f;
                maxS = _feed.LaneLength;
            }
            else
            {
                _feed.GetDeployZoneBounds(lane, out minS, out maxS);
            }

            float lowerTol = !isSpell && minS <= 0.01f ? 0.35f : 0.02f;
            float upperTol = !isSpell && maxS >= _feed.LaneLength - 0.30f ? 0.35f : 0.02f;
            if (rawS < minS - lowerTol || rawS > maxS + upperTol)
            {
                EmitLocalReject(slotIndex, PresentationRejectReason.OutsideDeployZone);
                return false;
            }

            byte cardId = _feed.GetHandCardId(slotIndex);
            CardDefinition def = _feed.GetCardDefinition(cardId);
            if (def != null && _feed.Energy + 1e-4f < def.Cost)
            {
                EmitLocalReject(slotIndex, PresentationRejectReason.NotEnoughEnergy);
                return false;
            }

            float clampedS = Math.Clamp(rawS, minS, maxS);
            CardDeploySubmitted?.Invoke(slotIndex);
            _feed.SubmitPlayCard((byte)slotIndex, (byte)lane, clampedS);
            SetSelectedSlot(-1);
            return true;
        }

        /// <summary>Sends a quick battle emote during live play or match end.</summary>
        public void SendEmote(byte emoteId)
        {
            _feed?.SubmitEmote(emoteId);
        }

        /// <summary>Opens or closes pause/menu modal; only pauses simulation in local vs-AI matches.</summary>
        public void TogglePause()
        {
            if (_feed.Phase == PresentationPhase.Ended)
            {
                return;
            }

            _pauseMenuOpen = !_pauseMenuOpen;
            if (_feed.CanPauseLocally)
            {
                _feed.RequestPause(_pauseMenuOpen);
            }
            ViewDirty?.Invoke();
        }

        /// <summary>Resumes gameplay cleanly from the pause/menu modal.</summary>
        public void ResumeGame()
        {
            if (!_pauseMenuOpen)
            {
                return;
            }

            _pauseMenuOpen = false;
            if (_feed.CanPauseLocally)
            {
                _feed.RequestPause(false);
            }
            ViewDirty?.Invoke();
        }

        /// <summary>Toggles compact rules summary modal.</summary>
        public void ToggleHelp()
        {
            _helpOpen = !_helpOpen;
            ViewDirty?.Invoke();
        }

        /// <summary>Requests rematch cleanly and clears transient selection/pause flags.</summary>
        public void RequestRematch()
        {
            _pauseMenuOpen = false;
            _helpOpen = false;
            SetSelectedSlot(-1);
            _feed.RequestRematch();
        }

        /// <summary>Requests quit/forfeit back to menu.</summary>
        public void RequestQuitMatch()
        {
            _pauseMenuOpen = false;
            _feed.RequestForfeit();
        }

        /// <summary>Maps simulation rejection reason codes to canonical GDD microcopy.</summary>
        public static string GetRejectionMessage(PresentationRejectReason reason)
        {
            return reason switch
            {
                PresentationRejectReason.NotEnoughEnergy => "Not enough energy",
                PresentationRejectReason.LaneCrowded => "That lane is crowded",
                PresentationRejectReason.OutsideDeployZone => "Place units on your side",
                PresentationRejectReason.UnitCap => "Too many units on the board",
                PresentationRejectReason.RateLimited => "Too fast! Wait a moment",
                PresentationRejectReason.WrongPhase => "Wait for battle start",
                PresentationRejectReason.InvalidLane => "Tap a valid lane",
                PresentationRejectReason.InvalidSlot => "Invalid card slot",
                _ => "Cannot deploy there"
            };
        }

        void SetSelectedSlot(int slot)
        {
            if (_selectedSlot == slot)
            {
                return;
            }

            _selectedSlot = slot;
            SelectionChanged?.Invoke(_selectedSlot);
            ViewDirty?.Invoke();
        }

        void EmitLocalReject(int slotIndex, PresentationRejectReason reason)
        {
            string msg = GetRejectionMessage(reason);
            RejectionFeedback?.Invoke(slotIndex, reason, msg);
            BannerToast?.Invoke(msg);
        }

        void HandleFeedChanged() => ViewDirty?.Invoke();

        void HandleCardAccepted(byte slotIndex)
        {
            if (_selectedSlot == slotIndex)
            {
                SetSelectedSlot(-1);
            }
        }

        void HandleCardRejected(byte slotIndex, PresentationRejectReason reason)
        {
            string msg = GetRejectionMessage(reason);
            RejectionFeedback?.Invoke(slotIndex, reason, msg);
            BannerToast?.Invoke(msg);
        }

        void HandleSurgeStarted() => BannerToast?.Invoke("Surge! Energy x2");
        void HandleSuddenDeathStarted() => BannerToast?.Invoke("Sudden death!");

        void HandleMatchEnded()
        {
            _pauseMenuOpen = false;
            SetSelectedSlot(-1);
            ViewDirty?.Invoke();
        }
    }
}
