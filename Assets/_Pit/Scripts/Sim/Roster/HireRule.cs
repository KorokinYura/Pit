using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Progression;
using Unity.Collections;

namespace Pit.Sim.Roster
{
    /// <summary>HireRule's answer, in the order it checks; each refusal has its words in RosterRefusals.</summary>
    public enum HireCheck
    {
        Allowed = 0,
        /// <summary>There are SimConfig.CharacterLimit characters or more.</summary>
        TooMany = 5,
        /// <summary>The name is empty or only spaces.</summary>
        NoName = 10,
        /// <summary>The content has no such class.</summary>
        UnknownClass = 20,
        /// <summary>No one is hired yet and the class is not a starter class.</summary>
        NotStarter = 30,
        /// <summary>A chosen look that AppearanceOptions.IsValid refuses.</summary>
        UnknownLook = 40,
        /// <summary>The wallet holds less than EconomyRules.CalculateHireCost.</summary>
        NoGold = 50,
    }

    /// <summary>
    /// Whether a hire is taken now: the limit of all characters, the name, the class, the starter rule, a chosen look and
    /// the gold, in that order. The limit and the starter rule count the characters there are, the price those ever hired.
    /// HireCharacterSystem asks it once per request with the count and the wallet as the requests before it left them, and
    /// the tavern window asks the same call, so the window offers only what the simulation takes (the QuestTakeRule
    /// precedent).
    /// </summary>
    public readonly struct HireRule
    {
        private readonly int _characterLimit;

        /// <param name="characterLimit">SimConfig.CharacterLimit.</param>
        public HireRule(int characterLimit)
        {
            _characterLimit = characterLimit;
        }

        /// <param name="characterCount">Every character there is, the dead too.</param>
        /// <param name="classIndex">The class's index in the content's classes once it is found; -1 before.</param>
        public HireCheck Check(in FixedString64Bytes name, ContentId classId, bool isLookChosen, in Appearance look, ref ContentBlob content, in EconomyRules economy, int characterCount, in PlayerWallet wallet, out int classIndex)
        {
            classIndex = -1;
            if (characterCount >= _characterLimit)
            {
                return HireCheck.TooMany;
            }

            if (new CharacterNames().IsEmpty(name))
            {
                return HireCheck.NoName;
            }

            classIndex = content.FindClass(classId);
            if (classIndex < 0)
            {
                return HireCheck.UnknownClass;
            }

            if (characterCount == 0 && !content.Classes[classIndex].IsStarter)
            {
                return HireCheck.NotStarter;
            }

            if (isLookChosen && !content.Appearance.IsValid(look))
            {
                return HireCheck.UnknownLook;
            }

            return wallet.Gold < economy.CalculateHireCost(wallet.HiredCount, wallet.FreeHires) ? HireCheck.NoGold : HireCheck.Allowed;
        }

        /// <summary>A refusal's words (RosterRefusals); empty for Allowed.</summary>
        public FixedString128Bytes ReasonOf(HireCheck answer)
        {
            FixedString128Bytes reason = default;
            switch (answer)
            {
                case HireCheck.TooMany:
                    reason = RosterRefusals.TooMany;
                    break;
                case HireCheck.NoName:
                    reason = RosterRefusals.NoName;
                    break;
                case HireCheck.UnknownClass:
                    reason = RosterRefusals.UnknownClass;
                    break;
                case HireCheck.NotStarter:
                    reason = RosterRefusals.NotStarter;
                    break;
                case HireCheck.UnknownLook:
                    reason = RosterRefusals.UnknownLook;
                    break;
                case HireCheck.NoGold:
                    reason = RosterRefusals.NoGold;
                    break;
            }

            return reason;
        }
    }
}
